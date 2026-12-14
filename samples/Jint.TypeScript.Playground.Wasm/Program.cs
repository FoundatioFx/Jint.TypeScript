using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using System.Text.Json.Serialization;
using Jint.TypeScript.Sample;

[assembly: System.Runtime.Versioning.SupportedOSPlatform("browser")]

namespace Jint.TypeScript.Playground;

internal static class Program
{
    // The runtime calls Main when it starts; the worker then calls the exports below.
    public static void Main()
    {
    }
}

/// <summary>The functions wwwroot/worker.js calls. Requests and responses use the ASP.NET sample's JSON shapes.</summary>
public static partial class PlaygroundExports
{
    private static readonly PlaygroundRunner Runner = new();

    /// <summary>The informational versions of Jint.TypeScript and Jint, as JSON.</summary>
    [JSExport]
    public static string Version() => JsonSerializer.Serialize(
        new PlaygroundVersion(InformationalVersion(typeof(TypeScriptCompiler)), InformationalVersion(typeof(Engine)), Environment.Version.ToString()),
        PlaygroundJsonContext.Default.PlaygroundVersion);

    /// <summary>The sample's examples, read from embedded copies of its Scripts and Inputs folders.</summary>
    [JSExport]
    public static string Examples() => JsonSerializer.Serialize(
        ExampleCatalog.Load(path => Resource("Scripts/" + path), name => Resource("Inputs/" + name)),
        PlaygroundJsonContext.Default.IReadOnlyListPlaygroundExample);

    /// <summary>Runs a <see cref="RunRequest"/> (JSON) and returns its <see cref="RunResponse"/> as JSON.</summary>
    [JSExport]
    public static async Task<string> Run(string request)
    {
        RunResponse response;
        try
        {
            var parsed = JsonSerializer.Deserialize(request, PlaygroundJsonContext.Default.RunRequest)
                ?? throw new JsonException("The request is empty.");
            response = await Runner.RunAsync(parsed).ConfigureAwait(false);
        }
        catch (JsonException error)
        {
            response = new(false, null, [], new("InvalidRequest", error.Message), 0);
        }
        return JsonSerializer.Serialize(response, PlaygroundJsonContext.Default.RunResponse);
    }

    private static string InformationalVersion(Type type)
    {
        var version = type.Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "";
        var metadata = version.IndexOf('+');
        return metadata < 0 ? version : version[..Math.Min(version.Length, metadata + 8)];
    }

    private static string Resource(string name)
    {
        using var stream = typeof(PlaygroundExports).Assembly.GetManifestResourceStream(name)
            ?? throw new FileNotFoundException("The playground does not embed " + name + ".");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}

public sealed record PlaygroundVersion(string TypeScript, string Jint, string Runtime);

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(RunRequest))]
[JsonSerializable(typeof(RunResponse))]
[JsonSerializable(typeof(IReadOnlyList<PlaygroundExample>))]
[JsonSerializable(typeof(PlaygroundVersion))]
internal sealed partial class PlaygroundJsonContext : JsonSerializerContext;
