using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.Lexer;

public class Token
{
    public Token(TokenType type, string value, int line, int column)
        : this(type, value, line, column, null, 0, 0, line, column + value.Length)
    {
    }

    public Token(
        TokenType type,
        string value,
        int line,
        int column,
        string? fileName,
        int offset,
        int length,
        int endLine,
        int endColumn)
    {
        Type = type;
        Value = value;
        Line = line;
        Column = column;
        FileName = fileName;
        Offset = offset;
        Length = length;
        EndLine = endLine;
        EndColumn = endColumn;
    }

    public TokenType Type { get; }
    public string Value { get; }
    public int Line { get; }
    public int Column { get; }
    public string? FileName { get; }
    public int Offset { get; }
    public int Length { get; }
    public int EndLine { get; }
    public int EndColumn { get; }

    /// <summary>Участок исходного кода, который занимает токен.</summary>
    public SourceSpan SourceSpan =>
        new(FileName, Line, Column, EndLine, EndColumn, Offset, Length);

    public override string ToString() => $"{Type.AsText}: '{Value}' at {Line}:{Column}";
}
