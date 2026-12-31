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


    private Token Current => _tokens[_position];
    public Token CurrentToken => Current;

    public ProgramNode Parse()
    {
        var program = new ProgramNode();
        Preprocess(program);
        while (Current.Type != TokenType.EOF)
            ParseTopLevelItem(program);
        return program;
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
