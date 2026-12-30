using System.Diagnostics;
using System.Text.Json;
using System.Text.RegularExpressions;
using Jint.Native;
using Jint.Native.Json;
using Jint.Runtime;
using Jint.Runtime.Interop;

namespace Jint.TypeScript.Sample;

public sealed record RunRequest(Dictionary<string, string> Files, string EntryFile, JsonElement Input);
public sealed record ScriptDiagnostic(string Code, string Message, string? File = null, int? Line = null,
    int? Column = null, string? Stack = null);
public sealed record RunResponse(bool Success, JsonElement? Result, IReadOnlyList<string> Logs,
    ScriptDiagnostic? Diagnostic, double ElapsedMilliseconds);

/// <summary>Runs a bounded editor snapshot with a fresh engine and virtual module loader for each request.</summary>
public sealed class PlaygroundRunner
{
    private static readonly TimeSpan RegexTimeout = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(3);
    private static readonly TypeScriptCompiler Compiler = new(new()
    {
        MaxSourceLength = 100_000, MaxNodeCount = 10_000, MaxTokenCount = 50_000,
        // Constraints are checked between statements, so one pathological match would outlast them.
        RegexTimeout = RegexTimeout
    });
    private readonly SemaphoreSlim _executionSlots = new(2);

    public async Task<RunResponse> RunAsync(RunRequest request, CancellationToken cancellationToken = default)
    {
        if (!await _executionSlots.WaitAsync(0, cancellationToken))
            return new(false, null, [], new("Busy", "Two scripts are already running. Try again shortly."), 0);
        try
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            deadline.CancelAfter(Deadline);
            return await Task.Run(() => ExecuteAsync(request, deadline.Token, cancellationToken), CancellationToken.None);
        }
        finally { _executionSlots.Release(); }
    }

    private static async Task<RunResponse> ExecuteAsync(RunRequest request, CancellationToken cancellationToken, CancellationToken callerToken)
    {
        var started = Stopwatch.GetTimestamp();
        var logs = new List<string>();
        try
        {
            ArgumentNullException.ThrowIfNull(request.Files);
            if (!request.Files.ContainsKey(request.EntryFile ?? ""))
                throw new ArgumentException("Choose an entry file that exists in the editor.");
            var loader = new TypeScriptModuleLoader(request.Files, Compiler,
                new() { MaxModuleCount = 32, MaxTotalSourceLength = 200_000 }, cancellationToken);
            var engine = new Engine(options =>
            {
                options.UseModules(loader).LimitStatements(50_000).LimitMemory(16_000_000)
                    .LimitExecutionTime(TimeSpan.FromSeconds(2)).ObserveCancellation(cancellationToken);
                options.Constraints.MaxRecursionDepth = 64;
                options.Constraints.RegexTimeout = RegexTimeout;
                options.Modules.MaxModuleCount = 32;
            });
            var services = engine.Evaluate("({})").AsObject();
            services.Set("RequestId", "playground-request");
            services.Set("ReceivedAt", DateTimeOffset.UtcNow.ToString("O"));
            engine.SetValue("host", services);
            // A ClrFunction rather than a delegate: it needs no reflection, so the trimmed WebAssembly build runs it too.
            services.Set("Log", new ClrFunction(engine, "Log", (_, arguments) =>
            {
                if (logs.Count >= 64) throw new InvalidOperationException("Log limit exceeded (64 messages).");
                var message = TypeConverter.ToString(arguments.At(0));
                logs.Add(message.Length > 1000 ? message[..1000] + "…" : message);
                return JsValue.Undefined;
            }));
            var entry = "./" + string.Join('/', request.EntryFile!.Split('/').Select(Uri.EscapeDataString));
            var exports = await engine.Modules.ImportAsync(entry, cancellationToken);
            if (!exports.Get("run").IsCallable())
                throw new ArgumentException("The entry file must export a function named run(input).");
            engine.SetValue("__playgroundRun", exports.Get("run"));
            engine.SetValue("__playgroundInput", new JsonParser(engine).Parse(
                request.Input.ValueKind == JsonValueKind.Undefined ? "null" : request.Input.GetRawText()));
            // This fixed JS adapter awaits both sync and async exports. User TypeScript is parsed natively by the loader.
            var output = await engine.EvaluateAsync("(async () => JSON.stringify(await __playgroundRun(__playgroundInput)))()",
                cancellationToken: cancellationToken);
            var json = output.IsUndefined() ? "null" : output.AsString();
            if (json.Length > 32_000) throw new InvalidOperationException("Result exceeds the 32,000-character display limit.");
            // The response nests the result inside its own object, and JSON output rejects what parsing accepts:
            // more than 64 levels, or half of a surrogate pair. Report the first and replace the second here.
            using var document = JsonDocument.Parse(ReplaceLoneSurrogates(json), new() { MaxDepth = 60 });
            return new(true, document.RootElement.Clone(), logs, null, Elapsed());
        }
        // The caller canceled nothing: the deadline ended a script that was still waiting.
        catch (Exception error) when (error is OperationCanceledException or ExecutionCanceledException
            && cancellationToken.IsCancellationRequested && !callerToken.IsCancellationRequested)
        {
            return new(false, null, logs, new("Timeout", $"The script did not finish within {Deadline.TotalSeconds:0} seconds. "
                + "Check for a promise that never settles."), Elapsed());
        }
        catch (Exception error) when (error is not OutOfMemoryException)
        {
            return new(false, null, logs, Describe(error), Elapsed());
        }
        double Elapsed() => Math.Round(Stopwatch.GetElapsedTime(started).TotalMilliseconds, 2);
    }

    // JSON.stringify writes a lone surrogate as a \ud8xx escape and a valid pair as text.
    private static string ReplaceLoneSurrogates(string json) => !json.Contains("\\ud", StringComparison.Ordinal) ? json
        : Regex.Replace(json, @"(?<!\\)((?:\\\\)*)\\ud[89a-f][0-9a-f]{2}", @"$1\ufffd", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));

    public static ScriptDiagnostic Describe(Exception error)
    {
        if (JintException.TryGetClrException(error, out var cause)) error = cause;
        if (error is TypeScriptParseException parse)
            return new(parse.Code, parse.Description, DisplayPath(parse.SourceFile), parse.Position.Line, parse.Position.Column + 1);
        if (error is PromiseRejectedException rejected) error = new JavaScriptException(rejected.RejectedValue);
        JintException.TryGetJavaScriptCallStack(error, out var stack);
        if (JintException.TryGetJavaScriptLocation(error, out var location))
            return new(error.GetType().Name, error.Message, DisplayPath(location.SourceFile),
                location.Start.Line, location.Start.Column + 1, stack);
        // A rejected promise retains its error stack, but Jint's rejection exception has no typed location.
        // Only recognize our own virtual file frames, leaving arbitrary stack text as display text.
        if (stack is not null)
        {
            var frame = Regex.Match(stack, @"(file:///__jint_typescript__/[^\r\n)]+):(\d+):(\d+)",
                RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
            if (frame.Success && int.TryParse(frame.Groups[2].Value, out var line) && int.TryParse(frame.Groups[3].Value, out var column))
                return new(error.GetType().Name, error.Message, DisplayPath(frame.Groups[1].Value), line, column, stack);
        }
        return new(error.GetType().Name, error.Message, Stack: stack);
    }

    private static string? DisplayPath(string? source) => source?.StartsWith("file:///__jint_typescript__/", StringComparison.Ordinal) == true
        ? Uri.UnescapeDataString(source["file:///__jint_typescript__/".Length..]) : source;
}
