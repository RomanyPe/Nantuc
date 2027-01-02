using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Text;

namespace Nantuc.Compiler.C.Parser;

public partial class Parser
{
    // ============================================================
    // Литералы: строки и символы (с escape-последовательностями).
    //
    // Строковый литерал декодируется ОДИН раз в строку (ParseStringText),
    // а дальше используется двумя путями:
    //   - ParseStringToNodes - char s[] = "..." (инициализатор-массив);
    //   - ParseStringAtom     - "..." как выражение (StringLiteralNode).
    //
    // ВАЖНО: char в Nantuc C - 2 байта (S16, UTF-16 code unit), поэтому
    // литерал - это char[], а не byte[]: "hi" занимает 2*2 + 2 = 6 байт.
    // ============================================================

    /// <summary>
    /// Декодирует сырой литерал "..." (вместе с кавычками) в строку,
    /// раскрывая escape-последовательности. Один char - один элемент char[].
    /// </summary>
    private string ParseStringText(string raw)
    {
        string inner = raw[1..^1];
        var text = new StringBuilder(inner.Length);

        for (int i = 0; i < inner.Length; i++)
        {
            char c = inner[i];
            if (c != '\\')
            {
                text.Append(c);
                continue;
            }

            i++;
            if (i >= inner.Length)
                ThrowInvalidChar(raw);

            char esc = inner[i];
            switch (esc)
            {
                case 'n': text.Append('\n'); break;
                case 't': text.Append('\t'); break;
                case 'r': text.Append('\r'); break;
                case '0': text.Append('\0'); break;
                case '\\': text.Append('\\'); break;
                case '\'': text.Append('\''); break;
                case '"': text.Append('"'); break;
                case 'x':
                    if (i + 2 >= inner.Length)
                        ThrowInvalidChar(raw);
                    text.Append((char)Convert.ToInt32(inner.Substring(i + 1, 2), 16));
                    i += 2;
                    break;
                default:
                    ThrowInvalidChar(raw);
                    break;
            }
        }

        return text.ToString();
    }

    /// <summary>char s[] = "..." - литерал как список числовых инициализаторов + NUL.</summary>
    private List<ASTNode> ParseStringToNodes(string raw, SourceSpan span = default)
    {
        string text = ParseStringText(raw);
        var nodes = new List<ASTNode>(text.Length + 1);
        foreach (char c in text)
            nodes.Add(new NumberNode(c) { SourceSpan = span });

        nodes.Add(new NumberNode('\0') { SourceSpan = span });   // NUL-терминатор
        return nodes;
    }

    private int ParseCharLiteral(string text)
    {
        if (string.IsNullOrEmpty(text))
            ThrowInvalidChar(text);

        if (text[0] != '\\')
        {
            if (text.Length != 1)
                ThrowInvalidChar(text);
            return text[0];
        }

        if (text.Length < 2)
            ThrowInvalidChar(text);

        char escape = text[1];
        return escape switch
        {
            'n' => '\n',
            't' => '\t',
            'r' => '\r',
            '0' => '\0',
            '\\' => '\\',
            '\'' => '\'',
            '"' => '"',
            'x' => ParseHexChar(text),
            _ => ThrowInvalidChar<int>(text),
        };
    }

    private int ParseHexChar(string text)
    {
        if (text.Length != 4)
            ThrowInvalidChar(text);
        return Convert.ToInt32(text.Substring(2, 2), 16);
    }

    [DoesNotReturn]
    private void ThrowInvalidChar(string literal)
        => ThrowInvalidChar<bool>(literal);

    [DoesNotReturn]
    private T ThrowInvalidChar<T>(string literal)
        => _erRep.Throw<T>(ErrorCode.Parser_InvalidCharLiteral,
        DiagnosticData.Of(_fileName),
        DiagnosticData.Of(literal));

}
