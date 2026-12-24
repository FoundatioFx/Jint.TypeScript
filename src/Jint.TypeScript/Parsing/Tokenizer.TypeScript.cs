namespace Jint.TypeScript.Parsing;

internal sealed partial class Tokenizer
{
    // Keep the same-parse lookahead pool without changing upstream reset logic.
    // Detach it before ResetInternal clears the active pool; restoring a copied
    // struct after Clear would be too late because its arrays are shared.
    internal void ResetForTypeScriptLookahead(string input, SourceType sourceType, string? sourceFile)
    {
        var strings = _stringPool;
        _stringPool = default;
        try { ResetInternal(input, 0, input.Length, sourceType, sourceFile); }
        finally { _stringPool = strings; }
    }

    internal bool InType;

    // Lookahead never uses literal values. Converting a long BigInt is quadratic, and
    // each nested probe would convert the same literal again.
    internal bool DiscardBigIntValues;

    // Makes Next() read the current token again.
    internal void RewindToken()
    {
        _position = _start;
        _currentLine = _startLocation.Line;
        _lineStart = _start - _startLocation.Column;
        _start = _lastTokenStart;
        _startLocation = _lastTokenStartLocation;
        _end = _lastTokenEnd;
        _endLocation = _lastTokenEndLocation;
    }

    internal void RescanTypeBoundary()
    {
        if (_type != TokenType.Relational && !(InType && _type == TokenType.BitShift)) return;
        _position = _start;
        ReadToken_Lt_Gt(CharCodeAtPosition());
    }
}
