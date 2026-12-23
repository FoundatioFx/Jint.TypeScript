using Acornima.Ast;
using Jint.TypeScript.Parsing.Helpers;
using static System.Runtime.CompilerServices.Unsafe;

namespace Jint.TypeScript.Parsing;

internal sealed partial class Parser
{
    internal TypeScriptOptions Limits { private get; init; } = null!;
    internal CancellationToken Cancellation { private get; init; }
    private int _tokenCount, _nodeCount, _typeDepth;
    private Parser? _lookahead;
    private int _typeArgumentScanEnd;
    private HashSet<int>? _expressionTypeCandidates;
    private List<(int Depth, int Index)>? _angleCandidates;
    private List<TokenType>? _lookaheadDelimiters;
    private int _arrowFreeScanEnd;

    private bool HasExpressionTypeArguments(bool maybeTypeParameters)
    {
        if (!IsExpressionTypeArgumentStart()) return false;
        if (_tokenizer._start < _typeArgumentScanEnd)
            return _expressionTypeCandidates?.Contains(_tokenizer._start) == true;
        _expressionTypeCandidates?.Clear();

        // First identify a type-argument-shaped suffix without throwing on ordinary
        // comparisons. Then commit to the type grammar: unsupported types must not
        // silently execute as JavaScript comparisons. Examine nested candidates too
        // and cache the scanned interval to keep long comparison chains linear.
        var probe = StartLookahead();
        var angles = _angleCandidates ??= new();
        angles.Clear();
        var delimiters = _lookaheadDelimiters ??= new();
        delimiters.Clear();
        var depth = 0;
        var found = false;
        var afterOperand = true;
        var opensTypeParameters = false;
        var pendingConditionals = 0;
        TokenType? previous = null;
        probe._tokenizer.InType = true;
        try
        {
            probe.Next();
            while (probe._tokenizer._type != TokenType.EOF)
            {
                var type = probe._tokenizer._type;
                if (probe.IsNeverInType(afterOperand, inBraces: delimiters.Count > 0 && delimiters[^1] == TokenType.BraceLeft)) break;
                // The same scan finds the type parameters of an async generic arrow,
                // whose names, constraints and defaults follow different rules.
                if (depth == 0 && !maybeTypeParameters
                    && probe.EndsTypeArgumentScan(previous, afterOperand, angles.Count, ref pendingConditionals)) break;
                // '<' without a type name before it opens a function type's parameters.
                // Anything else after it, as in `a << 24 >> (b)`, belongs to a shift.
                if (opensTypeParameters && type != TokenType.Name && type != TokenType.Const) break;
                opensTypeParameters = !afterOperand && probe.IsTypeOperator("<");
                // After a dot, words such as `infer` in `z.infer<T>` are ordinary names.
                afterOperand = probe.IsTypeOperand() || (previous == TokenType.Dot && type == TokenType.Name);
                previous = type;
                if (probe.IsTypeOperator("<"))
                    angles.Add((depth, probe._tokenizer._start));
                else if (probe.IsTypeOperator(">") && angles.Count > 0 && angles[^1].Depth == depth)
                {
                    // '>=' remains a comparison; it is not a closing type argument
                    // followed by assignment. The type lexer splits it deliberately.
                    if (probe._tokenizer._end < probe._tokenizer._input.Length && probe._tokenizer._input[probe._tokenizer._end] == '=') break;
                    var candidate = angles[^1];
                    angles.RemoveAt(angles.Count - 1);
                    probe._tokenizer.InType = angles.Count > 0;
                    probe.Next();
                    type = probe._tokenizer._type;
                    // Group bare instantiations before <, >, >= or right shifts.
                    // Babel and tsc disagree on some ungrouped continuations. A sign
                    // is always a comparison operand, even on the following line.
                    if (type == TokenType.ParenLeft || type == TokenType.BackQuote
                        || ((type != TokenType.Relational || probe.IsTypeOperator("<="))
                            && (type != TokenType.BitShift || Equals(probe._tokenizer._value.Value, "<<"))
                            && type != TokenType.PlusMinus
                            && (!type.StartsExpression || probe.CanInsertSemicolon() || probe.IsContextual("as") || probe.IsContextual("satisfies"))))
                    {
                        if (candidate.Index == _tokenizer._start) found = true;
                        else (_expressionTypeCandidates ??= new()).Add(candidate.Index);
                    }
                    if (angles.Count == 0) break;
                    continue;
                }
                else if (type == TokenType.ParenLeft || type == TokenType.BracketLeft || type == TokenType.BraceLeft || type == TokenType.DollarBraceLeft)
                {
                    if (++depth > Limits.MaxSyntaxDepth) probe.TypeScriptError("SyntaxDepthLimit", "Syntax nesting limit exceeded");
                    delimiters.Add(type);
                }
                else if (type == TokenType.ParenRight || type == TokenType.BracketRight || type == TokenType.BraceRight)
                {
                    if (depth == 0) break;
                    var open = delimiters[^1];
                    if (type == TokenType.ParenRight ? open != TokenType.ParenLeft
                        : type == TokenType.BracketRight ? open != TokenType.BracketLeft
                        : open != TokenType.BraceLeft && open != TokenType.DollarBraceLeft) break;
                    depth--;
                    delimiters.RemoveAt(delimiters.Count - 1);
                    while (angles.Count > 0 && angles[^1].Depth > depth) angles.RemoveAt(angles.Count - 1);
                }
                else if (depth == 0 && type == TokenType.Semicolon) break;
                probe.Next();
            }
        }
        catch (ParseErrorException) { /* Let the real expression parser report lexical errors in context. */ }
        finally
        {
            // All nested candidates in this interval were examined too. Do not scan
            // the suffix again for each '<' in a long comparison chain (quadratic).
            _typeArgumentScanEnd = probe._tokenizer._start;
            _tokenCount = probe._tokenCount;
            angles.Clear();
            delimiters.Clear();
        }
        return found;
    }

    // Operators that no type contains, at any nesting depth. In particular, stop at
    // '/' so a regex pattern or division operand is never scanned as potential type
    // syntax by a tokenizer running in parser mode. '-' can start a literal type, and
    // both signs occur in mapped types; a sum in a computed key keeps its diagnostic.
    private bool IsNeverInType(bool afterOperand, bool inBraces)
    {
        var type = _tokenizer._type;
        return type == TokenType.Slash || type == TokenType.Star || type == TokenType.StarStar || type == TokenType.Modulo
            || type == TokenType.LogicalOr || type == TokenType.LogicalAnd || type == TokenType.Coalesce || type == TokenType.BitwiseXor
            || type == TokenType.Equality || type == TokenType.IncDec || type == TokenType.PrefixOp || type == TokenType.Assign
            || type == TokenType.QuestionDot || type == TokenType.InstanceOf
            || (type == TokenType.PlusMinus && !inBraces && (afterOperand || !Equals(_tokenizer._value.Value, "-")));
    }

    // Outside nested brackets, tokens that belong to a statement, conditional or
    // assignment show that '<' and a later '>' are two ordinary comparisons.
    private bool EndsTypeArgumentScan(TokenType? previous, bool afterOperand, int openAngles, ref int pendingConditionals)
    {
        var type = _tokenizer._type;
        if (type == TokenType.Extends) { pendingConditionals++; return false; }
        if (type == TokenType.Question) return pendingConditionals == 0;
        if (type == TokenType.Colon) return pendingConditionals-- <= 0;
        // Only the type parameters of a nested function type have defaults or modifiers.
        if (type == TokenType.Eq || type == TokenType.Const) return openAngles < 2;
        if (previous != TokenType.Dot && type.Keyword is not null && type != TokenType.TypeOf && type != TokenType.This
            && type != TokenType.Void && type != TokenType.Null && type != TokenType.True && type != TokenType.False
            && type != TokenType.New && type != TokenType.Import) return true;
        // Two operands in a row, usually across a line break, start a new statement.
        return afterOperand && ((type == TokenType.Name && !IsContextual("is")) || type == TokenType.Number
            || type == TokenType.String || type == TokenType.BigInt || type == TokenType.ParenLeft);
    }

    private bool IsTypeOperand()
    {
        var type = _tokenizer._type;
        if (type == TokenType.Name)
            return _tokenizer._value.Value is not ("keyof" or "readonly" or "infer" or "unique" or "asserts" or "is" or "abstract" or "out");
        return IsOperandEnd(type) || type == TokenType.Void;
    }

    private static bool IsOperandEnd(TokenType type) =>
        type == TokenType.Name || type == TokenType.Number || type == TokenType.String || type == TokenType.BigInt
        || type == TokenType.ParenRight || type == TokenType.BracketRight || type == TokenType.BraceRight || type == TokenType.BackQuote
        || type == TokenType.This || type == TokenType.Super || type == TokenType.Null || type == TokenType.True || type == TokenType.False;

    private Parser StartLookahead()
    {
        var probe = _lookahead ??= new Parser(_options) { Limits = Limits, Cancellation = Cancellation };
        probe._tokenizer.DiscardBigIntValues = true;
        probe._tokenCount = _tokenCount;
        probe._typeDepth = 0;
        // The probe belongs to this parse only. Keep its string deduplication table
        // between token lookaheads so repeated type names do not allocate again.
        probe._tokenizer.ResetForTypeScriptLookahead(_tokenizer._input,
            _inModule ? SourceType.Module : SourceType.Script, _tokenizer._sourceFile);
        probe._tokenizer._position = _tokenizer._start;
        probe._tokenizer._currentLine = _tokenizer._startLocation.Line;
        probe._tokenizer._lineStart = _tokenizer._start - _tokenizer._startLocation.Column;
        probe._tokenizer.InType = false;
        probe._tokenizer._contextStack.Clear();
        probe._tokenizer._contextStack.AddRange(_tokenizer._contextStack.AsReadOnlySpan());
        probe._tokenizer._expressionAllowed = false;
        probe._strict = _strict;
        probe._isReservedWord = _isReservedWord;
        return probe;
    }

    private void CheckTokenBudget()
    {
        if (++_tokenCount > Limits.MaxTokenCount) TypeScriptError("TokenLimit", "Token limit exceeded");
        if ((_tokenCount & 255) == 0) Cancellation.ThrowIfCancellationRequested();
    }

    private void CheckNodeBudget()
    {
        if (++_nodeCount > Limits.MaxNodeCount) TypeScriptError("NodeLimit", "AST node limit exceeded");
    }

    private void TypeScriptError(string code, string message) =>
        throw new TypeScriptParseException(code, message, _tokenizer._start, _tokenizer._startLocation, _tokenizer._sourceFile);

    private bool ParseTypeAnnotation(bool returnType = false)
    {
        if (_tokenizer._type != TokenType.Colon) return false;
        // Like acorn-typescript's tsInType/tsParseTypeAnnotation: only enter type
        // grammar after a binding or return-type delimiter. Build no type AST.
        var wasInType = _tokenizer.InType;
        _tokenizer.InType = true;
        try
        {
            Next();
            if (returnType) ParseReturnType();
            else ParseType();
            return true;
        }
        finally { _tokenizer.InType = wasInType; }
    }

    private enum TypeShape { Other, Array, Tuple }

    private TypeShape ParseType(bool allowConditional = true)
    {
        EnterTypeNesting();
        try
        {
            // Function types bind less tightly than unions/intersections. A function
            // used as a constituent must be parenthesized, just as in TypeScript.
            TypeShape shape;
            if (IsFunctionTypeStart())
            {
                ParseTypeSignature(TokenType.Arrow, requireReturnType: true);
                shape = TypeShape.Other;
            }
            else if (_tokenizer._type == TokenType.New || IsAbstractConstructorType())
            {
                if (IsContextual("abstract")) Next();
                Expect(TokenType.New);
                ParseTypeSignature(TokenType.Arrow, requireReturnType: true);
                shape = TypeShape.Other;
            }
            else
            {
                var leadingUnion = Eat(TokenType.BitwiseOr);
                shape = ParseIntersectionType(allowConditional);
                if (leadingUnion) shape = TypeShape.Other;
                while (Eat(TokenType.BitwiseOr))
                {
                    ParseIntersectionType(allowConditional);
                    shape = TypeShape.Other;
                }
            }
            if (allowConditional && _tokenizer._type == TokenType.Extends && !CanInsertSemicolon())
            {
                Next();
                ParseType(allowConditional: false);
                ParseConditionalTypeBranches();
                return TypeShape.Other;
            }
            return shape;
        }
        finally { _typeDepth--; }
    }

    private void ParseConditionalTypeBranches()
    {
        Expect(TokenType.Question);
        ParseType();
        Expect(TokenType.Colon);
        ParseType();
    }

    private TypeShape ParseIntersectionType(bool allowConditional)
    {
        var leadingIntersection = Eat(TokenType.BitwiseAnd);
        var shape = ParseArrayType(allowConditional);
        if (leadingIntersection) shape = TypeShape.Other;
        while (Eat(TokenType.BitwiseAnd)) { ParseArrayType(allowConditional); shape = TypeShape.Other; }
        return shape;
    }

    private TypeShape ParseArrayType(bool allowConditional)
    {
        var shape = TypeShape.Other;
        if (IsContextual("keyof") || IsContextual("readonly") || IsContextual("unique"))
        {
            var readOnly = IsContextual("readonly");
            var unique = IsContextual("unique");
            EnterTypeNesting();
            try
            {
                Next();
                if (unique)
                {
                    ExpectContextual("symbol");
                }
                else
                {
                    var operand = ParseArrayType(allowConditional);
                    if (readOnly && operand is not (TypeShape.Array or TypeShape.Tuple))
                        TypeScriptError("InvalidReadonlyType", "Readonly requires an array or tuple type");
                }
            }
            finally { _typeDepth--; }
            return TypeShape.Other;
        }
        if (IsContextual("infer"))
        {
            Next();
            ReadTypeName();
            var lineBreak = CanInsertSemicolon();
            if (Eat(TokenType.Extends))
            {
                ParseType(allowConditional: false);
                // With a type AST, `infer U extends X ? Y : Z` needs rollback to
                // distinguish an infer constraint from a conditional check. Erasure
                // can consume the shared prefix once, avoiding nested reparsing.
                if (allowConditional && _tokenizer._type == TokenType.Question)
                {
                    if (lineBreak) TypeScriptError("ConditionalTypeLineBreak", "A conditional type cannot break before 'extends'");
                    ParseConditionalTypeBranches();
                }
            }
            return TypeShape.Other;
        }
        if (_tokenizer._type == TokenType.ParenLeft)
        {
            Next();
            shape = ParseType();
            Expect(TokenType.ParenRight);
        }
        else if (_tokenizer._type == TokenType.BraceLeft) ParseObjectType();
        else if (_tokenizer._type == TokenType.BracketLeft) { ParseTupleType(); shape = TypeShape.Tuple; }
        else if (_tokenizer._type == TokenType.TypeOf) ParseTypeQuery();
        else if (_tokenizer._type == TokenType.Import) ParseImportType();
        else if (_tokenizer._type == TokenType.BackQuote) ParseTemplateType();
        else if (_tokenizer._type == TokenType.PlusMinus && Equals(_tokenizer._value.Value, "-"))
        {
            Next();
            if (_tokenizer._type != TokenType.Number && _tokenizer._type != TokenType.BigInt)
                TypeScriptError("ExpectedLiteralType", "Expected a numeric literal after '-'");
            Next();
        }
        else
        {
            if (_tokenizer._type == TokenType.Name)
            {
                var name = (string)_tokenizer._value.Value!;
                if (_isReservedWord(name.AsSpan(), _strict)) TypeScriptError("ReservedTypeName", "A reserved word cannot be a type name");
                if (_tokenizer._containsEscape || name is "keyof" or "typeof" or "readonly" or "unique" or "abstract")
                    TypeScriptError("UnsupportedType", "This type form is not supported");
                Next();
                var primitive = name is "any" or "unknown" or "number" or "object" or "boolean" or "bigint" or "string" or "symbol" or "undefined" or "never" or "intrinsic";
                if (!primitive)
                {
                    ParseQualifiedNameTail();
                    if (IsTypeOperator("<") && !CanInsertSemicolon())
                    {
                        ParseTypeArgumentList();
                        Next();
                    }
                }
            }
            else if (_tokenizer._type == TokenType.Void || _tokenizer._type == TokenType.Null || _tokenizer._type == TokenType.This
                || _tokenizer._type.Kind is TokenKind.StringLiteral or TokenKind.NumericLiteral or TokenKind.BooleanLiteral or TokenKind.BigIntLiteral)
            {
                Next();
            }
            else
            {
                TypeScriptError("UnsupportedType", "Expected a supported type");
            }
        }

        while (_tokenizer._type == TokenType.BracketLeft && !CanInsertSemicolon())
        {
            Next();
            shape = TypeShape.Array;
            if (_tokenizer._type != TokenType.BracketRight) { ParseType(); shape = TypeShape.Other; }
            Expect(TokenType.BracketRight);
        }
        return shape;
    }

    // Names after a dot can be reserved words, as in `Module.default`.
    private void ParseQualifiedNameTail(string code = "ExpectedTypeName", string message = "Expected a qualified type name")
    {
        while (Eat(TokenType.Dot))
        {
            if (_tokenizer._containsEscape || (_tokenizer._type != TokenType.Name && _tokenizer._type.Keyword is null))
                TypeScriptError(code, message);
            Next(ignoreEscapeSequenceInKeyword: true);
        }
    }

    // Consumes '<' and the arguments. Stops at '>' so that each caller chooses how the
    // following token is read.
    private void ParseTypeArgumentList()
    {
        Next();
        ParseType();
        while (Eat(TokenType.Comma))
        {
            if (IsTypeOperator(">")) break;
            ParseType();
        }
        if (!IsTypeOperator(">")) TypeScriptError("ExpectedTypeClose", "Expected '>' after type arguments");
    }

    private bool IsTypeOperator(string value) =>
        _tokenizer._type == TokenType.Relational && Equals(_tokenizer._value.Value, value);

    private bool IsOptionalParameterQuestion()
    {
        if (_tokenizer._type != TokenType.Question) return false;
        var next = _tokenizer.NextTokenPosition(out _, out _);
        return _tokenizer.CharCodeAt(next) is ':' or ',' or ')' or '=';
    }

    private void ParseParameterAnnotation(Node parameter, bool allowOptional = true)
    {
        var optional = _tokenizer._type == TokenType.Question;
        if (optional)
        {
            if (!allowOptional || parameter is not Identifier)
                TypeScriptError("InvalidOptionalParameter", "Only ordinary identifier parameters can be optional");
            Next();
        }
        ParseTypeAnnotation();
        if (optional && _tokenizer._type == TokenType.Eq)
            TypeScriptError("InvalidOptionalDefault", "An optional parameter cannot also have a default value");
    }

    private Expression ParseArrowParameterAnnotation(Expression parameter, ref bool typed)
    {
        if (_tokenizer._type != TokenType.Colon && _tokenizer._type != TokenType.Question) return parameter;
        if (parameter is not (Identifier or ObjectExpression or ArrayExpression or SpreadElement))
            TypeScriptError("InvalidTypedParameter", "A type annotation must follow an arrow parameter binding");
        ParseParameterAnnotation(parameter);
        typed = true;
        if (!Eat(TokenType.Eq)) return parameter;
        if (parameter is SpreadElement) TypeScriptError("InvalidRestDefault", "A rest parameter cannot have a default value");
        var start = new Marker(parameter.Start, parameter.Location.Start);
        var value = ParseMaybeAssign(ref NullRef<DestructuringErrors>());
        return FinishNode(start, new AssignmentExpression(Operator.Assignment, parameter, value)
        {
            Range = NodeRange(start),
            Location = NodeLocation(start)
        });
    }

    private bool TryParseArrowReturnType(bool hasTypedParameters, ExpressionContext context)
    {
        if (_tokenizer._type != TokenType.Colon) return false;
        // Typed parameters already commit this construct to arrow grammar.
        if (hasTypedParameters) return ParseTypeAnnotation(returnType: true);
        var inConsequent = (context & ExpressionContext.ConditionalConsequent) != 0;
        if (inConsequent && !AlternativeCanBeReturnType()) return false;

        // A colon after ')' can belong to `condition ? (expression) : value`.
        // Probe only the bounded type grammar on an independent tokenizer. No JS
        // AST or scope state is rolled back, and source-prefix scanning is avoided.
        var probe = StartLookahead();
        bool isReturnType;
        try
        {
            probe.Next();
            probe.ParseTypeAnnotation(returnType: true);
            // `c ? (x) : y => z` is a conditional. As in tsc, the colon starts a return
            // type only when the conditional's own colon still follows the arrow body.
            isReturnType = probe._tokenizer._type == TokenType.Arrow && !probe.CanInsertSemicolon()
                && (!inConsequent || probe.HasColonAfterArrowBody());
        }
        catch (ParseErrorException) { isReturnType = false; }
        catch (TypeScriptParseException exception) when (!exception.Code.EndsWith("Limit", StringComparison.Ordinal)
            || (inConsequent && exception.Code == "TypeDepthLimit"))
        {
            isReturnType = false;
        }
        finally
        {
            _tokenCount = probe._tokenCount;
        }
        if (isReturnType) ParseTypeAnnotation(returnType: true);
        return isReturnType;
    }

    // Most alternatives contain no arrow at all. Establish that without throwing from
    // the type grammar, and remember the scanned interval so nested conditionals do
    // not scan the same alternative again.
    private bool AlternativeCanBeReturnType()
    {
        if (_tokenizer._start < _arrowFreeScanEnd) return false;
        var probe = StartLookahead();
        var delimiters = _lookaheadDelimiters ??= new();
        delimiters.Clear();
        var openAngles = 0;
        var sawArrow = false;
        var afterOperand = false;
        probe._tokenizer.InType = true;
        try
        {
            probe.Next();
            for (probe.Next(); probe._tokenizer._type != TokenType.EOF; probe.Next())
            {
                var type = probe._tokenizer._type;
                if (probe.IsNeverInType(afterOperand, inBraces: delimiters.Count > 0 && delimiters[^1] == TokenType.BraceLeft)) break;
                if (type == TokenType.Arrow)
                {
                    if (delimiters.Count == 0) return true;
                    sawArrow = true;
                }
                else if (type == TokenType.ParenLeft || type == TokenType.BracketLeft || type == TokenType.BraceLeft || type == TokenType.DollarBraceLeft)
                    delimiters.Add(type);
                else if (type == TokenType.ParenRight || type == TokenType.BracketRight || type == TokenType.BraceRight)
                {
                    if (delimiters.Count == 0) break;
                    delimiters.RemoveAt(delimiters.Count - 1);
                }
                else if (delimiters.Count == 0)
                {
                    if (probe.IsTypeOperator("<")) openAngles++;
                    else if (probe.IsTypeOperator(">")) openAngles--;
                    else if (type == TokenType.Semicolon || (type == TokenType.Comma && openAngles <= 0)) break;
                }
                afterOperand = probe.IsTypeOperand();
            }
        }
        catch (ParseErrorException) { /* Let the expression parser report lexical errors in context. */ }
        finally
        {
            if (!sawArrow) _arrowFreeScanEnd = probe._tokenizer._start;
            _tokenCount = probe._tokenCount;
            delimiters.Clear();
        }
        return false;
    }

    private bool HasColonAfterArrowBody()
    {
        var depth = 0;
        var conditionals = 0;
        // A function or class head at depth zero can contain commas and a return type.
        var inHead = false;
        // `(x: T): U` can only be an arrow's parameters, so its colon starts a return type.
        // `(x): U` is ambiguous; as in tsc, that colon belongs to the conditional.
        var inParameters = false;
        var typedParameters = false;
        var innerConditionals = 0;
        // Probes do not advance monotonically, so an earlier scan's candidates do not apply.
        _typeArgumentScanEnd = 0;
        // No parser drives this scan, so let the tokenizer tell a regex from a division,
        // as it does when used on its own. The body starts inside an expression.
        _tokenizer._trackRegExpContext = _tokenizer._expressionAllowed = true;
        _tokenizer._contextStack.Push(TokenContext.ParensInExpression);
        try
        {
            var afterOperand = false;
            TokenType beforePrevious, previous = TokenType.Arrow;
            var type = previous;
            var tokenContext = _tokenizer.CurrentContext;
            var afterAsync = false;
            NextInArrowBody();
            while (_tokenizer._type != TokenType.EOF)
            {
                beforePrevious = previous;
                previous = type;
                type = _tokenizer._type;
                // `x!` and `x++` end an operand, but on a new line the operator is a prefix.
                if (afterOperand && (type == TokenType.PrefixOp || type == TokenType.IncDec))
                    _tokenizer._expressionAllowed = CanInsertSemicolon();
                // JavaScript has no colon between a function's parameters and its body.
                if (type == TokenType.Colon && previous == TokenType.ParenRight && tokenContext.Kind == TokenContextKind.Function)
                    _tokenizer._contextStack.Push(tokenContext);
                // After that return type, a generator's body looks like an object literal.
                else if (type == TokenType.BraceLeft && tokenContext.Generator)
                    _tokenizer.OverrideContext(TokenContext.BracketsInStatement);
                // Whether `async function` is an expression depends on what precedes `async`.
                else if (type == TokenType.Function && afterAsync)
                {
                    _tokenizer._contextStack.Pop();
                    Tokenizer.UpdateContext_FunctionOrClass(_tokenizer, beforePrevious);
                }
                var followsOperand = afterOperand;
                afterOperand = !_tokenizer._expressionAllowed;
                var skippedTypes = false;
                if (type == TokenType.ParenLeft || type == TokenType.BracketLeft || type == TokenType.BraceLeft || type == TokenType.DollarBraceLeft)
                {
                    if (depth++ == 0)
                    {
                        if (type == TokenType.BraceLeft) inHead = false;
                        inParameters = type == TokenType.ParenLeft && !inHead && (!followsOperand || afterAsync);
                        typedParameters = false;
                        innerConditionals = 0;
                    }
                }
                else if (type == TokenType.ParenRight || type == TokenType.BracketRight || type == TokenType.BraceRight)
                {
                    if (--depth < 0) return false;
                    if (depth == 0 && inParameters) typedParameters |= previous == TokenType.ParenLeft;
                }
                else if (depth == 1 && inParameters)
                {
                    // A colon after `)` is a nested function's return type, or belongs to a conditional.
                    if (type == TokenType.Question) innerConditionals++;
                    else if (type == TokenType.Ellipsis
                        || (type == TokenType.Colon && previous != TokenType.ParenRight && (previous == TokenType.Question || innerConditionals-- == 0)))
                        typedParameters = true;
                }
                else if (depth == 0)
                {
                    if (type == TokenType.Semicolon || (type == TokenType.Comma && !inHead)) return false;
                    if (type == TokenType.Question) conditionals++;
                    else if (type == TokenType.Colon && (inHead || (typedParameters && previous == TokenType.ParenRight))) skippedTypes = ParseTypeAnnotation(returnType: true);
                    else if (type == TokenType.Colon && conditionals-- == 0) return true;
                    else if ((type == TokenType.Function || type == TokenType.Class) && previous != TokenType.Dot && previous != TokenType.QuestionDot)
                        inHead = true;
                    else if (followsOperand && previous != TokenType.Dot && previous != TokenType.QuestionDot && IsAssertionOperator(minPrecedence: -1))
                    {
                        // A type can end in `>`, after which a slash still divides.
                        _tokenizer._trackRegExpContext = false;
                        ParseAssertionType();
                        _tokenizer._trackRegExpContext = true;
                        _tokenizer._expressionAllowed = _tokenizer._type.BeforeExpression;
                        skippedTypes = afterOperand = true;
                    }
                    else if (IsExpressionTypeArgumentStart())
                        skippedTypes = SkipTypeListInArrowBody(beforePrevious, previous, ref afterOperand, followsOperand, inHead, afterAsync);
                }
                afterAsync = previous != TokenType.Dot && previous != TokenType.QuestionDot && IsContextual("async");
                tokenContext = _tokenizer.CurrentContext;
                if (!skippedTypes) NextInArrowBody();
            }
            return false;
        }
        finally { _tokenizer._trackRegExpContext = false; }
    }

    // The real parse validates escapes; tagged templates such as String.raw allow any.
    private void NextInArrowBody() => Next(ignoreEscapeSequenceInKeyword: true, requireValidEscapeSequenceInTemplate: false);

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
}
