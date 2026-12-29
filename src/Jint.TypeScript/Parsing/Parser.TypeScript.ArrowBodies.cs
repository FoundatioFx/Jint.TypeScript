using Acornima.Ast;
using static System.Runtime.CompilerServices.Unsafe;

namespace Jint.TypeScript.Parsing;

// In the branches of `c ? (x): T => body : z`, the first colon starts a return type
// only when another colon follows the arrow body. This finds that colon by scanning
// tokens on the lookahead parser, without building an AST or touching scope state.
internal sealed partial class Parser
{
    // What the colon in `(x): T =>` means while it is unknown whether a colon follows the body.
    private enum PendingColon : byte
    {
        None,
        // It separates an open conditional's branches, unless a later colon does.
        Separator,
        // No conditional is open, so it ends the enclosing arrow's body if this is not a return type.
        Enclosing
    }

    // As in tsc, `(x: T) =>` can only be an arrow, and in its body `(y): U =>` is always a
    // return type. The body of any other arrow inherits this from where the arrow stands.
    private readonly record struct OpenArrow(int Position, int Conditionals, PendingColon Pending, bool AllowsReturnType = false);

    // What can come next in delimiters that may hold bindings, as in `(a, { b: [c] = [] })`.
    private enum BindingState : byte { NotBindings, Element, Target, AfterKey, AfterLiteralKey, AfterTarget, Default }

    // Where a block is in a declaration. From Target on, as in `let x` or `let x: T`, it can
    // end a line without a semicolon, and a slash then starts a regex instead of dividing.
    private enum DeclarationState : byte { None, Keyword, Initializer, Target, VariableType, OtherType }

    private struct OpenDelimiter
    {
        public int Position, Conditionals;
        public TokenType Type;
        public BindingState Bindings;
        public DeclarationState Declaration;
        // `(x: T): U` can only be an arrow's parameters. `(x): U` can also be an operand.
        public bool StartsExpression, FollowsAsync, HasTypedParameters, IsNestedPattern, IsArrowBody, ContainsArrow;
    }

    private readonly record struct ClosedDelimiter(int Position, int Line, int Column, bool HasTypedParameters, bool HoldsBindings);

    // The first scan answers for every arrow at its own nesting level, and remembers where
    // delimiters that contain other arrows end. Later scans then never read a suffix again.
    private List<OpenArrow>? _openArrows;
    // In a script, these can be variables unless an async function or a generator is involved.
    private bool _awaitIsKeyword, _yieldIsKeyword;
    private List<OpenDelimiter>? _openDelimiters;
    private Dictionary<int, bool>? _colonAfterArrowBody;
    private Dictionary<int, ClosedDelimiter>? _closedDelimiters;

    private bool HasColonAfterArrowBody()
    {
        var position = _tokenizer._start;
        var results = _colonAfterArrowBody ??= new();
        if (results.TryGetValue(position, out var result)) return result;

        var arrows = _openArrows ??= new();
        arrows.Add(new OpenArrow(position, Conditionals: 0, PendingColon.None));
        // Probes do not advance monotonically, so an earlier scan's candidates do not apply.
        _typeArgumentScanEnd = 0;
        _divisionAfterTypeArguments = -1;
        // No parser drives this scan, so let the tokenizer tell a regex from a division,
        // as it does when used on its own. The body starts inside an expression.
        _tokenizer._trackRegExpContext = _tokenizer._expressionAllowed = true;
        _tokenizer._contextStack.Push(TokenContext.ParensInExpression);
        try { ScanArrowBody(); }
        finally
        {
            _tokenizer._trackRegExpContext = false;
            foreach (var arrow in arrows) results[arrow.Position] = false;
            arrows.Clear();
            foreach (var delimiter in _openDelimiters!) (_closedDelimiters ??= new())[delimiter.Position] = new(-1, 0, 0, false, false);
            _openDelimiters.Clear();
        }
        return results[position];
    }

    private void ScanArrowBody()
    {
        var arrows = _openArrows!;
        var delimiters = _openDelimiters ??= new();
        var conditionals = 0;
        // A function or class head outside delimiters can contain commas and a return type.
        var inHead = false;
        var pending = PendingColon.None;
        // Describes the last closed delimiter; relevant only directly after it.
        bool closedBindings = false, closedTypedParameters = false, closedStartsExpression = false, closedFollowsAsync = false;
        bool afterOperand = false, afterAsync = false, asyncStartsExpression = false, afterTypeParameters = false, afterTypedReturn = false;
        TokenType beforePrevious, previous = TokenType.Arrow, type = previous;
        var tokenContext = _tokenizer.CurrentContext;
        for (NextInArrowBody(); _tokenizer._type != TokenType.EOF;)
        {
            beforePrevious = previous;
            previous = type;
            type = _tokenizer._type;
            UpdateArrowBodyContext(beforePrevious, previous, tokenContext, afterOperand, afterAsync);
            var followsOperand = afterOperand;
            afterOperand = !_tokenizer._expressionAllowed;
            var afterDot = previous == TokenType.Dot || previous == TokenType.QuestionDot;
            var startsExpression = previous == TokenType.Arrow || previous == TokenType.Question || previous == TokenType.Colon
                || previous.IsAssignment || (afterAsync && asyncStartsExpression);
            // A statement on the next line ends the body without a semicolon.
            if (delimiters.Count == 0 && followsOperand && !afterDot && !inHead && StartsStatement(type) && CanInsertSemicolon()) break;

            if (delimiters.Count > 0 && delimiters[^1].Type == TokenType.BraceLeft) AdvanceDeclaration(ref AsSpan(delimiters)[^1].Declaration, previous, afterDot);
            var opensPattern = delimiters.Count > 0 && AdvanceBindings(ref AsSpan(delimiters)[^1]);
            var skippedTypes = false;
            var skippedTypeParameters = false;
            if (IsOpeningDelimiter(type))
            {
                if (delimiters.Count == 0 && type == TokenType.BraceLeft) inHead = false;
                var opened = new OpenDelimiter
                {
                    Position = _tokenizer._start,
                    Type = type,
                    Bindings = opensPattern || (type == TokenType.ParenLeft && !inHead && startsExpression) ? BindingState.Element : BindingState.NotBindings,
                    FollowsAsync = afterAsync,
                    HasTypedParameters = afterTypeParameters,
                    IsNestedPattern = opensPattern,
                    StartsExpression = type == TokenType.ParenLeft && !inHead && (startsExpression || afterTypeParameters),
                    IsArrowBody = type == TokenType.BraceLeft && previous == TokenType.Arrow
                };
                if (_closedDelimiters is not null && _closedDelimiters.TryGetValue(opened.Position, out var closed))
                {
                    // An earlier scan stopped before this delimiter closed.
                    if (closed.Position < 0) break;
                    opened.HasTypedParameters |= closed.HasTypedParameters;
                    opened.Bindings = closed.HoldsBindings ? BindingState.Default : BindingState.NotBindings;
                    opened.ContainsArrow = true;
                    _tokenizer._position = closed.Position;
                    _tokenizer._currentLine = closed.Line;
                    _tokenizer._lineStart = closed.Position - closed.Column;
                    type = TokenType.Comma;
                }
                delimiters.Add(opened);
            }
            else if (IsClosingDelimiter(type))
            {
                if (delimiters.Count == 0) break;
                var closed = delimiters[^1];
                delimiters.RemoveAt(delimiters.Count - 1);
                closedBindings = closed.Bindings != BindingState.NotBindings;
                closedStartsExpression = closed.StartsExpression;
                closedTypedParameters = closed.HasTypedParameters || previous == TokenType.ParenLeft;
                closedFollowsAsync = closed.FollowsAsync;
                if (closed.IsNestedPattern && !closedBindings) AsSpan(delimiters)[^1].Bindings = BindingState.NotBindings;
                if (closed.ContainsArrow)
                {
                    (_closedDelimiters ??= new())[closed.Position] =
                        new(_tokenizer._start, _tokenizer._startLocation.Line, _tokenizer._startLocation.Column, closedTypedParameters, closedBindings);
                    if (delimiters.Count > 0) AsSpan(delimiters)[^1].ContainsArrow = true;
                }
                if (delimiters.Count == 0 && closed.IsArrowBody) afterOperand = true;
            }
            else if (followsOperand && !afterDot && IsAssertionInArrowBody(previous, canBeDeclaration: delimiters.Count > 0))
            {
                SkipAssertionInArrowBody();
                skippedTypes = afterOperand = true;
            }
            else if (delimiters.Count > 0)
            {
                ref var delimiter = ref AsSpan(delimiters)[^1];
                if (type == TokenType.Arrow) delimiter.ContainsArrow = true;
                // `(x?)` and `(x?, y)` can only be parameters.
                else if (type == TokenType.Question)
                {
                    if (delimiter.Type == TokenType.ParenLeft && IsOptionalParameterQuestion()) delimiter.HasTypedParameters = true;
                    else delimiter.Conditionals++;
                }
                // A colon after `)` is a nested function's return type, or belongs to a conditional.
                else if (type == TokenType.Ellipsis
                    || (type == TokenType.Colon && previous != TokenType.ParenRight && (previous == TokenType.Question || delimiter.Conditionals-- == 0)))
                    delimiter.HasTypedParameters = true;
                // Type arguments are read as plain tokens here, but a slash after them still divides.
                else if (followsOperand && IsExpressionTypeArgumentStart()) HasExpressionTypeArguments(maybeTypeParameters: false);
                else if (_divisionAfterTypeArguments >= 0 && (type == TokenType.Relational || type == TokenType.BitShift)
                    && _tokenizer.NextTokenPosition(out _, out _) == _divisionAfterTypeArguments)
                    _tokenizer._expressionAllowed = false;
            }
            else if (type == TokenType.Semicolon || (type == TokenType.Comma && !inHead)) break;
            else if (type == TokenType.Question) conditionals++;
            else if (type == TokenType.Colon)
            {
                var afterParameters = previous == TokenType.ParenRight && closedStartsExpression;
                // `async()` and `async(...x)` can also be calls, which no return type follows.
                if (inHead || (afterParameters && closedTypedParameters
                    && (!closedFollowsAsync || IsArrowReturnType(inConsequent: true, requireColonAfterBody: false))))
                {
                    afterTypedReturn = !inHead;
                    skippedTypes = ParseTypeAnnotation(returnType: true);
                }
                else if (afterParameters && closedBindings && IsArrowReturnType(inConsequent: true, requireColonAfterBody: false))
                {
                    // Resolve this arrow first, as tsc does. Its body starts right after the type.
                    if (conditionals > arrows[^1].Conditionals) { pending = PendingColon.Separator; conditionals--; }
                    else if (!arrows[^1].AllowsReturnType) pending = PendingColon.Enclosing;
                    skippedTypes = ParseTypeAnnotation(returnType: true);
                }
                else if (EndArrowsAtColon(ref conditionals)) return;
            }
            else if (type == TokenType.Arrow)
            {
                var typedParameters = afterTypedReturn || (previous == TokenType.ParenRight && closedStartsExpression && closedTypedParameters);
                arrows.Add(new OpenArrow(_tokenizer._start, conditionals, pending,
                    typedParameters || (conditionals == arrows[^1].Conditionals && arrows[^1].AllowsReturnType)));
                pending = PendingColon.None;
            }
            else if ((type == TokenType.Function || type == TokenType.Class) && !afterDot) inHead = true;
            else if (IsExpressionTypeArgumentStart())
            {
                skippedTypes = SkipTypeListInArrowBody(beforePrevious, previous, ref afterOperand, followsOperand, inHead, afterAsync);
                skippedTypeParameters = skippedTypes && !afterOperand;
            }

            afterTypeParameters = skippedTypeParameters;
            afterAsync = !skippedTypes && !afterDot && IsContextual("async");
            asyncStartsExpression = startsExpression;
            tokenContext = _tokenizer.CurrentContext;
            if (skippedTypes) continue;
            afterTypedReturn = false;
            if (afterAsync) _awaitIsKeyword = true;
            // A star that does not multiply starts a generator, as in `static *m() { }`.
            else if (type == TokenType.Star && (!followsOperand || previous == TokenType.Name || previous == TokenType.BraceRight)) _yieldIsKeyword = true;
            else if (!afterDot && ((_awaitIsKeyword && IsContextual("await")) || (_yieldIsKeyword && IsContextual("yield"))))
            {
                // The tokenizer takes these for names, but they are operators that precede an operand.
                afterOperand = false;
                if (IsBeforeSlash()) _tokenizer._expressionAllowed = true;
            }
            if (delimiters.Count > 0 && delimiters[^1].Declaration >= DeclarationState.Target && IsBeforeSlash()) _tokenizer._expressionAllowed = true;
            NextInArrowBody();
        }
        EndArrows();
    }

    private void AdvanceDeclaration(ref DeclarationState state, TokenType previous, bool afterDot)
    {
        var type = _tokenizer._type;
        if (type == TokenType.Semicolon) state = DeclarationState.None;
        else if (!afterDot && (type == TokenType.Const || type == TokenType.Var || IsContextual("let") || IsContextual("using"))) state = DeclarationState.Keyword;
        // Only a declaration has two names in a row on one line.
        else if (type == TokenType.Name && previous == TokenType.Name && !CanInsertSemicolon() && !IsContextual("as") && !IsContextual("satisfies")
            && _tokenizer._input.AsSpan(0, _tokenizer._lastTokenEnd)[_tokenizer._lastTokenStart..] is "type" or "interface")
            state = DeclarationState.OtherType;
        else
            state = state switch
            {
                DeclarationState.Keyword => type == TokenType.Name || type == TokenType.BraceLeft || type == TokenType.BracketLeft
                    ? DeclarationState.Target
                    // The comma can also separate type arguments in an initializer.
                    : previous == TokenType.Comma ? DeclarationState.Initializer : DeclarationState.None,
                DeclarationState.Target when type == TokenType.Colon => DeclarationState.VariableType,
                DeclarationState.Target when type == TokenType.PrefixOp => state,
                DeclarationState.Target or DeclarationState.Initializer => type == TokenType.Comma ? DeclarationState.Keyword : DeclarationState.Initializer,
                DeclarationState.VariableType when type == TokenType.Eq => DeclarationState.Initializer,
                DeclarationState.VariableType or DeclarationState.OtherType when !afterDot && EndsTypeAtNewLine(previous) => DeclarationState.None,
                _ => state
            };
    }

    // A type continues on the next line only after or before an operator.
    private bool EndsTypeAtNewLine(TokenType previous)
    {
        var type = _tokenizer._type;
        return (StartsStatement(type) || type == TokenType.ParenLeft || type == TokenType.BracketLeft || type == TokenType.PlusMinus || type == TokenType.BackQuote)
            && type != TokenType.Extends && CanInsertSemicolon()
            && (!previous.BeforeExpression || previous == TokenType.Void || (previous != TokenType.Arrow && _tokenizer._input[_tokenizer._lastTokenEnd - 1] == '>'));
    }

    // Follows the binding grammar, so that an operand such as `(a ? b : c)` or `([1])` is not
    // taken for parameters. Returns true when the current token opens a nested pattern.
    private bool AdvanceBindings(ref OpenDelimiter delimiter)
    {
        var type = _tokenizer._type;
        var state = delimiter.Bindings;
        if (state == BindingState.NotBindings) return false;
        if (type == TokenType.Comma)
        {
            delimiter.Bindings = BindingState.Element;
            return false;
        }
        if (state == BindingState.Default || (IsClosingDelimiter(type) && state is BindingState.Element or BindingState.AfterKey or BindingState.AfterTarget)) return false;

        var opensPattern = false;
        delimiter.Bindings = state switch
        {
            BindingState.Element when type == TokenType.Ellipsis => BindingState.Target,
            BindingState.Element when delimiter.Type == TokenType.BraceLeft =>
                type == TokenType.Name ? BindingState.AfterKey
                : type == TokenType.BracketLeft || type == TokenType.String || type == TokenType.Number || type == TokenType.BigInt || type.Keyword is not null
                    ? BindingState.AfterLiteralKey
                : BindingState.NotBindings,
            BindingState.Element or BindingState.Target => type == TokenType.Name || type == TokenType.This || (opensPattern = type == TokenType.BraceLeft || type == TokenType.BracketLeft)
                ? BindingState.AfterTarget : BindingState.NotBindings,
            BindingState.AfterKey or BindingState.AfterLiteralKey when type == TokenType.Colon => BindingState.Target,
            BindingState.AfterKey or BindingState.AfterTarget when type == TokenType.Eq => BindingState.Default,
            // The annotation itself marks the parameters as typed.
            BindingState.AfterTarget when type == TokenType.Colon || IsOptionalParameterQuestion() => BindingState.Default,
            _ => BindingState.NotBindings
        };
        return opensPattern;
    }

    // The same check for parentheses that the parser has read as expressions.
    private bool CanBeBinding(Node? node)
    {
        switch (node)
        {
            case null: return true;
            case Identifier: return _assertedExpressions?.Contains(node) != true;
            case SpreadElement spread: return CanBeBinding(spread.Argument);
            case RestElement rest: return CanBeBinding(rest.Argument);
            case AssignmentExpression { Operator: Operator.Assignment } assignment: return CanBeBinding(assignment.Left);
            case AssignmentPattern pattern: return CanBeBinding(pattern.Left);
            case Property property: return property is { Kind: PropertyKind.Init } and not ObjectProperty { Method: true } && CanBeBinding(property.Value);
            case ObjectExpression or ObjectPattern or ArrayExpression or ArrayPattern:
                if (_assertedExpressions?.Contains(node) == true) return false;
                foreach (var child in node.ChildNodes)
                    if (!CanBeBinding(child)) return false;
                return true;
            default: return false;
        }
    }

    // Ends the bodies that a colon outside their own conditionals follows.
    // Returns true when that includes the first one.
    private bool EndArrowsAtColon(ref int conditionals)
    {
        var arrows = _openArrows!;
        while (arrows.Count > 0 && arrows[^1].Conditionals == conditionals)
        {
            var arrow = arrows[^1];
            arrows.RemoveAt(arrows.Count - 1);
            _colonAfterArrowBody![arrow.Position] = true;
            // The arrow's own colon was its return type, so this one separates the branches.
            if (arrow.Pending == PendingColon.Separator) return false;
        }
        conditionals--;
        return arrows.Count == 0;
    }

    private void EndArrows()
    {
        var arrows = _openArrows!;
        while (arrows.Count > 0)
        {
            var arrow = arrows[^1];
            arrows.RemoveAt(arrows.Count - 1);
            _colonAfterArrowBody![arrow.Position] = false;
            var conditionals = arrow.Conditionals;
            if (arrow.Pending == PendingColon.Enclosing) EndArrowsAtColon(ref conditionals);
        }
    }

    // Correct the tokenizer's regex tracking where TypeScript or `async` misleads it.
    private void UpdateArrowBodyContext(TokenType beforePrevious, TokenType previous, TokenContext tokenContext, bool followsOperand, bool afterAsync)
    {
        var type = _tokenizer._type;
        // `x!` and `x++` end an operand, but on a new line the operator is a prefix.
        if (followsOperand && (type == TokenType.PrefixOp || type == TokenType.IncDec))
            _tokenizer._expressionAllowed = CanInsertSemicolon();
        // JavaScript has no colon between a function's parameters and its body.
        else if (type == TokenType.Colon && previous == TokenType.ParenRight && tokenContext.Kind == TokenContextKind.Function)
            _tokenizer._contextStack.Push(tokenContext);
        // After that return type, a generator's body looks like an object literal.
        else if (type == TokenType.BraceLeft && tokenContext.Generator)
            _tokenizer._contextStack.PeekRef() = TokenContext.BracketsInStatement;
        // Whether `async function` is an expression depends on what precedes `async`.
        else if (type == TokenType.Function && afterAsync)
        {
            _tokenizer._contextStack.Pop();
            Tokenizer.UpdateContext_FunctionOrClass(_tokenizer, beforePrevious);
        }
    }

    // The real parse validates escapes; tagged templates such as String.raw allow any.
    private void NextInArrowBody() => Next(ignoreEscapeSequenceInKeyword: true, requireValidEscapeSequenceInTemplate: false);

    // Tells `x as T` from a binding, member or type that is named `as`.
    private bool IsAssertionInArrowBody(TokenType previous, bool canBeDeclaration)
    {
        if (!IsAssertionOperator(minPrecedence: -1) || previous == TokenType.Const || previous == TokenType.Var
            || previous == TokenType.Function || previous == TokenType.Class) return false;
        var next = _tokenizer.NextTokenPosition(out _, out _);
        return _tokenizer.CharCodeAt(next) switch
        {
            '=' or ':' or ';' or ',' or '.' or '?' or '!' or ')' or ']' or '}' => false,
            '(' or '<' or '{' when canBeDeclaration => _tokenizer._input.AsSpan(0, _tokenizer._lastTokenEnd)[_tokenizer._lastTokenStart..]
                is not ("get" or "set" or "static" or "async" or "accessor" or "interface")
                && (_tokenizer.CharCodeAt(next) != '<' || _tokenizer._input.AsSpan(0, _tokenizer._lastTokenEnd)[_tokenizer._lastTokenStart..] is not "type"),
            _ => true
        };
    }

    // Reads the token after the type again, because a type can end in `>` or `}`,
    // after which a slash still divides.
    private void SkipAssertionInArrowBody()
    {
        var contexts = _tokenizer._contextStack.Count;
        var context = _tokenizer.CurrentContext;
        _tokenizer._trackRegExpContext = false;
        ParseAssertionType();
        _tokenizer._trackRegExpContext = true;
        while (_tokenizer._contextStack.Count > contexts) _tokenizer._contextStack.Pop();
        if (_tokenizer._contextStack.Count < contexts) _tokenizer._contextStack.Push(context);
        _tokenizer.RewindToken();
        _tokenizer._expressionAllowed = false;
        NextInArrowBody();
    }

    // Skips type parameters or arguments, whose commas do not end the arrow body.
    // Returns false for a comparison or shift.
    private bool SkipTypeListInArrowBody(TokenType beforePrevious, TokenType previous, ref bool afterOperand, bool followsOperand, bool inHead, bool afterAsync)
    {
        static bool StartsHead(TokenType type) => type == TokenType.Function || type == TokenType.Class || type == TokenType.Star;
        if ((!followsOperand && previous != TokenType.QuestionDot)
            || (inHead && (StartsHead(previous) || (previous == TokenType.Name && StartsHead(beforePrevious))))
            || (afterAsync && IsAsyncTypeParameterHead()))
        {
            ParseRuntimeTypeParameters(allowVariance: inHead);
            return true;
        }
        if (!inHead && previous != TokenType.QuestionDot && !HasExpressionTypeArguments(maybeTypeParameters: false))
            return false;
        ParseRuntimeTypeArguments();
        afterOperand = true;
        return true;
    }

    // To the tokenizer the closing `>` is an operator, after which a slash starts a regex.
    private void AllowDivisionAfterTypeArguments()
    {
        if (IsBeforeSlash()) _tokenizer._expressionAllowed = false;
    }

    private bool IsBeforeSlash() => _tokenizer.CharCodeAt(_tokenizer.NextTokenPosition(out _, out _)) == '/';

    private static bool StartsStatement(TokenType type) =>
        type == TokenType.Name || type == TokenType.Number || type == TokenType.String || type == TokenType.BigInt || type == TokenType.RegExp
        || type == TokenType.BraceLeft || type == TokenType.PrefixOp || type == TokenType.IncDec
        || (type.Keyword is not null && type != TokenType.In && type != TokenType.InstanceOf);

    private static bool IsOpeningDelimiter(TokenType type) =>
        type == TokenType.ParenLeft || type == TokenType.BracketLeft || type == TokenType.BraceLeft || type == TokenType.DollarBraceLeft;

    private static bool IsClosingDelimiter(TokenType type) =>
        type == TokenType.ParenRight || type == TokenType.BracketRight || type == TokenType.BraceRight;

    private static Span<OpenDelimiter> AsSpan(List<OpenDelimiter> delimiters) =>
        System.Runtime.InteropServices.CollectionsMarshal.AsSpan(delimiters);
}
