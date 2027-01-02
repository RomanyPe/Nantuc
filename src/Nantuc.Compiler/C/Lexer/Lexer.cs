using Nantuc.Diagnostics;
using System.Collections.Frozen;

namespace Nantuc.Compiler.C.Lexer;

// ============================================================
// Lexer - разбор исходника на токены.
//
// Partial-файлы по зонам ответственности:
//   - Lexer.cs             - поля, Tokenize(), позиционирование (этот файл)
//   - Lexer.Trivia.cs      - пробелы и комментарии
//   - Lexer.Literals.cs    - идентификаторы, числа, строки, символы
//   - Lexer.Operators.cs   - операторы (табличный разбор)
// ============================================================
public partial class Lexer(string source, ErrorReporter errorReporter, string fileName)
{
    private readonly string _fileName = fileName;
    private readonly string _source = source;
    private readonly ErrorReporter _erRep = errorReporter;
    private readonly List<Token> _tokens = [];

    private int _position;
    private int _line = 1;
    private int _column = 1;

    public List<Token> Tokenize()
    {
        while (_position < _source.Length)
        {
            char c = _source[_position];

            if (TryReadTrivia(c)) continue;
            if (TryReadIdentifierOrLiteral(c)) continue;
            if (TryReadOperatorOrPunctuation(c)) continue;

            _erRep.CurrentSourceSpan = SourceSpan.FromStart(_fileName, _line, _column, _position, 1);
            _erRep.Throw(ErrorCode.Lexer_UnexpectedCharacter,
                DiagnosticData.Of(_fileName),
                DiagnosticData.Of(c),
                DiagnosticData.Of(_line),
                DiagnosticData.Of(_column));
        }

        AddToken(TokenType.EOF, "", _position, _line, _column, 0);
        return _tokens;
    }

    private void AddToken(
        TokenType type,
        string value,
        int startOffset,
        int startLine,
        int startColumn,
        int length = -1)
    {
        if (length < 0) length = value.Length;
        _tokens.Add(new Token(
            type,
            value,
            startLine,
            startColumn,
            _fileName,
            startOffset,
            length,
            _line,
            _column));
    }

    private bool TryReadTrivia(char c)
    {
        if (char.IsWhiteSpace(c)) { SkipWhitespace(); return true; }
        if (c == '/' && Peek() == '/') { SkipLineComment(); return true; }
        if (c == '/' && Peek() == '*') { SkipBlockComment(); return true; }
        return false;
    }

    private bool TryReadIdentifierOrLiteral(char c)
    {
        if (char.IsLetter(c) || c == '_') { ReadIdentifier(); return true; }
        if (char.IsDigit(c)) { ReadNumber(); return true; }
        if (c == '"') { ReadString(); return true; }
        if (c == '\'') { ReadChar(); return true; }
        return false;
    }

    private bool TryReadOperatorOrPunctuation(char c)
    {
        if (NantucCLanguageDefinition.Operators.Contains(c)) { ReadOperator(); return true; }

        if (NantucCLanguageDefinition.Punctuation.Contains(c))
        {
            int start = _position;
            int startLine = _line;
            int startColumn = _column;
            Advance();
            AddToken(TokenType.Punctuation, c.ToString(), start, startLine, startColumn);
            return true;
        }
        return false;
    }

    // ---------- Позиционирование ----------
    private char Peek(int offset = 1)
        => _position + offset < _source.Length ? _source[_position + offset] : '\0';

    /// <summary>Сдвиг на 1 символ без учёта переноса строки (для токенов без '\n').</summary>
    private void Advance()
    {
        _position++; 
        _column++;
    }

    /// <summary>Сдвиг на N символов без учёта переноса строки (для escape-последовательностей).</summary>
    private void Advance(int count)
    {
        _position += count; 
        _column += count;
    }
}
