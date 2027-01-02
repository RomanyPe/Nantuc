// ============================================================
// Parser - разбор исходника C-подобного языка.
//
// Partial-файлы по зонам ответственности:
//   - Parser.cs               - поля, Parse(), Advance(), Expect() (этот файл)
//   - Parser.TopLevel.cs      - struct / #include / extern / global / function
//   - Parser.Declarations.cs  - типы, деклараторы, переменные
//   - Parser.Statements.cs    - if/while/for/do/return/break/continue/asm
//   - Parser.Expressions.cs   - приоритетная цепочка выражений
//   - Parser.Literals.cs      - строковые и символьные литералы
//   - Parser.Preprocessor.cs  - препроцессор: #define/#undef, условные директивы, #include/#pragma
//   - Parser.DirectiveExpression.cs - вычисление выражений #if/#elif
// ============================================================
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.Lexer;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.Parser;

public partial class Parser(List<Token> tokens, ErrorReporter erRep, string fileName)
{
    private const int MaxRecursionDepth = 256;
    private readonly string _fileName = fileName;

    private List<Token> _tokens = tokens;
    private readonly ErrorReporter _erRep = erRep;
    private readonly HashSet<string> _structNames = new(StringComparer.Ordinal);
    private int _position;
    private int _recursionDepth;


    private Token Current
    {
        get
        {
            Token token = _tokens[_position];
            _erRep.CurrentSourceSpan = token.SourceSpan;
            return token;
        }
    }
    public Token CurrentToken => Current;

    public ProgramNode Parse()
    {
        int start = _position;
        var program = new ProgramNode();
        Preprocess(program);
        while (Current.Type != TokenType.EOF)
            ParseTopLevelItem(program);
        int end = _tokens.Count > 0 && _tokens[^1].Type == TokenType.EOF ? _tokens.Count - 1 : _tokens.Count;
        program.SourceSpan = SpanFromPositions(start, Math.Max(start + 1, end));
        return program;
    }

    /// <summary>
    /// Строит участок исходного кода по индексам токенов:
    /// от <paramref name="start"/> включительно до <paramref name="endExclusive"/>.
    /// </summary>
    private SourceSpan SpanFromPositions(int start, int endExclusive)
    {
        if (_tokens.Count == 0) return SourceSpan.Empty;

        int first = Math.Clamp(start, 0, _tokens.Count - 1);
        int last = Math.Clamp(endExclusive - 1, first, _tokens.Count - 1);
        return SourceSpan.Combine(_tokens[first].SourceSpan, _tokens[last].SourceSpan);
    }

    private T WithSpan<T>(T node, int start) where T : ASTNode
    {
        node.SourceSpan = SpanFromPositions(start, _position);
        return node;
    }

    private void Advance() => _position++;

    private Token Expect(TokenType type, string? value = null)
    {
        if (Current.Type != type)
            _erRep.Throw(ErrorCode.Parser_ExpectedToken, 
                DiagnosticData.Of(_fileName),
                DiagnosticData.Of(type.AsText), 
                DiagnosticData.Of(Current.Value), 
                DiagnosticData.Of(Current.Line), 
                DiagnosticData.Of(Current.Column));

        if (value != null && Current.Value != value)
            _erRep.Throw(ErrorCode.Parser_ExpectedToken,
                DiagnosticData.Of(_fileName),
                DiagnosticData.Of(type.AsText),
                DiagnosticData.Of(value),
                DiagnosticData.Of(Current.Line),
                DiagnosticData.Of(Current.Column));

        Token token = Current;
        Advance();
        return token;
    }
    private void EnterRecursion()
    {
        if (++_recursionDepth > MaxRecursionDepth)
            _erRep.Throw(ErrorCode.Parser_NestingTooDeep,
                DiagnosticData.Of(_fileName),
                DiagnosticData.Of(MaxRecursionDepth));
    }

    private void ExitRecursion() => _recursionDepth--;
}
