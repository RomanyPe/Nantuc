namespace Nantuc.Compiler.C.Lexer;

public partial class Lexer
{
    // ============================================================
    // Разбор операторов.
    //
    // Таблица упорядочена по приоритету: сначала 3-символьные,
    // затем 2-символьные в порядке оригинальной логики
    // (same-char -> assign -> compare -> arrow), потом 1-символьные.
    //
    // "**" и "!!" здесь НЕ перечислены: хотя оригинальный лексер считал
    // их единым токеном, в C это не операторы, а две подряд идущие
    // операции. Без этого нельзя ни объявить int **p, ни написать **p / !!x.
    // "//" и "/*" сюда не доходят - они перехвачены в Tokenize().
    // ============================================================
    private static readonly (string Text, TokenType Type)[] Operators =
    [
        // ----- 3-символьные -----
        ("<<=", TokenType.Operator),
        (">>=", TokenType.Operator),

        // ----- 2-символьные: одинаковые -----
        ("++",  TokenType.Operator),
        ("--",  TokenType.Operator),
        ("==",  TokenType.Operator),
        ("<<",  TokenType.Operator),
        (">>",  TokenType.Operator),
        ("&&",  TokenType.Operator),
        ("||",  TokenType.Operator),

        // ----- 2-символьные: compound assignment -----
        ("+=",  TokenType.Operator),
        ("-=",  TokenType.Operator),
        ("*=",  TokenType.Operator),
        ("/=",  TokenType.Operator),
        ("%=",  TokenType.Operator),
        ("&=",  TokenType.Operator),
        ("|=",  TokenType.Operator),
        ("^=",  TokenType.Operator),

        // ----- 2-символьные: сравнение -----
        ("<=",  TokenType.Operator),
        (">=",  TokenType.Operator),
        ("!=",  TokenType.Operator),

        // ----- 2-символьный: arrow -----
        ("->",  TokenType.Arrow),
    ];

    private void ReadOperator()
    {
        int start = _position;
        int startLine = _line;
        int startCol = _column;

        foreach (var (text, type) in Operators)
        {
            if (_source.AsSpan(_position).StartsWith(text))
            {
                Advance(text.Length);
                AddToken(type, text, start, startLine, startCol);
                return;
            }
        }

        // Односимвольный оператор
        char c = _source[_position];
        Advance();
        AddToken(TokenType.Operator, c.ToString(), start, startLine, startCol);
    }
}
