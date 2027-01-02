using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using Nantuc.Compiler.C.Lexer;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.Parser;

// ============================================================
// Вычисление целочисленных выражений в #if / #elif.
//
// Порядок: сначала раскрывается оператор defined NAME / defined(NAME),
// затем выполняется подстановка макросов, затем оставшиеся идентификаторы
// считаются нулём (семантика C). Поддерживаются унарные + - ! ~,
// арифметика, сдвиги, сравнения, битовые и логические операторы, ?: .
// ============================================================
public partial class Parser
{
    private long EvaluateCondition(List<Token> tokens, Token hash, string directive)
    {
        List<Token> expression = ExpandDefinedOperators(tokens, hash, directive);
        expression = ExpandMacroTokens(expression);
        var evaluator = new DirectiveExpressionEvaluator(this, expression, hash, directive);
        return evaluator.Parse();
    }

    private List<Token> ExpandDefinedOperators(List<Token> tokens, Token hash, string directive)
    {
        var result = new List<Token>(tokens.Count);
        for (int i = 0; i < tokens.Count; i++)
        {
            Token token = tokens[i];
            if (token.Type is not (TokenType.Identifier or TokenType.Keyword) || token.Value != "defined")
            {
                result.Add(token);
                continue;
            }

            int j = i + 1;
            bool hasParentheses = false;
            if (j < tokens.Count && IsPunctuation(tokens[j], "("))
            {
                hasParentheses = true;
                j++;
            }

            if (j >= tokens.Count || tokens[j].Type != TokenType.Identifier)
                ThrowInvalidDirectiveExpression(hash, directive, "expected macro name after 'defined'");

            string macroName = tokens[j].Value;
            j++;
            if (hasParentheses)
            {
                if (j >= tokens.Count || !IsPunctuation(tokens[j], ")"))
                    ThrowInvalidDirectiveExpression(hash, directive, "expected ')' after 'defined' macro name");
                j++;
            }

            bool isDefined = _macros.ContainsKey(macroName);
            string value = isDefined ? "1" : "0";
            result.Add(new Token(
                TokenType.Number,
                value,
                token.Line,
                token.Column,
                token.FileName,
                token.Offset,
                value.Length,
                token.Line,
                token.Column + value.Length));
            i = j - 1;
        }

        return result;
    }

    private static bool IsPunctuation(Token token, string value)
        => token.Type == TokenType.Punctuation && token.Value == value;

    [DoesNotReturn]
    private void ThrowInvalidDirectiveExpression(Token hash, string directive, string detail)
    {
        _erRep.CurrentSourceSpan = hash.SourceSpan;
        _erRep.Throw(ErrorCode.Parser_InvalidDirectiveExpression,
            DiagnosticData.Of(_fileName),
            DiagnosticData.Of(directive),
            DiagnosticData.Of(hash.Line),
            DiagnosticData.Of(hash.Column),
            DiagnosticData.Of(detail));
    }

    private sealed class DirectiveExpressionEvaluator(
        Parser owner,
        List<Token> tokens,
        Token hash,
        string directive)
    {
        private int _position;
        private bool IsAtEnd => _position >= tokens.Count;
        private Token Current => tokens[_position];

        public long Parse()
        {
            if (tokens.Count == 0)
                Error("expected expression");

            long value = ParseConditional();
            if (!IsAtEnd)
                Error($"unexpected token '{Current.Value}'");
            return value;
        }

        private long ParseConditional()
        {
            long condition = ParseLogicalOr();
            if (!MatchOperator("?")) return condition;

            long whenTrue = ParseConditional();
            ExpectPunctuation(":");
            long whenFalse = ParseConditional();
            return condition != 0 ? whenTrue : whenFalse;
        }

        private long ParseLogicalOr()
        {
            long left = ParseLogicalAnd();
            while (MatchOperator("||"))
            {
                long right = ParseLogicalAnd();
                left = left != 0 || right != 0 ? 1 : 0;
            }
            return left;
        }

        private long ParseLogicalAnd()
        {
            long left = ParseBitwiseOr();
            while (MatchOperator("&&"))
            {
                long right = ParseBitwiseOr();
                left = left != 0 && right != 0 ? 1 : 0;
            }
            return left;
        }

        private long ParseBitwiseOr()
        {
            long left = ParseBitwiseXor();
            while (MatchOperator("|"))
                left |= ParseBitwiseXor();
            return left;
        }

        private long ParseBitwiseXor()
        {
            long left = ParseBitwiseAnd();
            while (MatchOperator("^"))
                left ^= ParseBitwiseAnd();
            return left;
        }

        private long ParseBitwiseAnd()
        {
            long left = ParseEquality();
            while (MatchOperator("&"))
                left &= ParseEquality();
            return left;
        }

        private long ParseEquality()
        {
            long left = ParseRelational();
            while (true)
            {
                if (MatchOperator("=="))
                    left = left == ParseRelational() ? 1 : 0;
                else if (MatchOperator("!="))
                    left = left != ParseRelational() ? 1 : 0;
                else
                    return left;
            }
        }

        private long ParseRelational()
        {
            long left = ParseShift();
            while (true)
            {
                if (MatchOperator("<="))
                    left = left <= ParseShift() ? 1 : 0;
                else if (MatchOperator(">="))
                    left = left >= ParseShift() ? 1 : 0;
                else if (MatchOperator("<"))
                    left = left < ParseShift() ? 1 : 0;
                else if (MatchOperator(">"))
                    left = left > ParseShift() ? 1 : 0;
                else
                    return left;
            }
        }

        private long ParseShift()
        {
            long left = ParseAdditive();
            while (true)
            {
                if (MatchOperator("<<"))
                    left = unchecked(left << (int)(ParseAdditive() & 63));
                else if (MatchOperator(">>"))
                    left = unchecked(left >> (int)(ParseAdditive() & 63));
                else
                    return left;
            }
        }

        private long ParseAdditive()
        {
            long left = ParseMultiplicative();
            while (true)
            {
                if (MatchOperator("+"))
                    left = unchecked(left + ParseMultiplicative());
                else if (MatchOperator("-"))
                    left = unchecked(left - ParseMultiplicative());
                else
                    return left;
            }
        }

        private long ParseMultiplicative()
        {
            long left = ParseUnary();
            while (true)
            {
                if (MatchOperator("*"))
                {
                    left = unchecked(left * ParseUnary());
                }
                else if (MatchOperator("/"))
                {
                    long right = ParseUnary();
                    if (right == 0)
                        Error("division by zero");
                    left = right == -1 ? unchecked(-left) : left / right;
                }
                else if (MatchOperator("%"))
                {
                    long right = ParseUnary();
                    if (right == 0)
                        Error("division by zero");
                    left = right == -1 ? 0 : left % right;
                }
                else
                {
                    return left;
                }
            }
        }

        private long ParseUnary()
        {
            if (MatchOperator("+")) return ParseUnary();
            if (MatchOperator("-")) return unchecked(-ParseUnary());
            if (MatchOperator("!")) return ParseUnary() == 0 ? 1 : 0;
            if (MatchOperator("~")) return ~ParseUnary();
            return ParsePrimary();
        }

        private long ParsePrimary()
        {
            if (IsAtEnd)
                Error("expected expression");

            Token token = Current;
            if (token.Type == TokenType.Number)
            {
                _position++;
                SkipNumericSuffix();
                return ParseNumber(token);
            }

            if (token.Type == TokenType.Char)
            {
                _position++;
                string inner = token.Value.Length >= 2 ? token.Value[1..^1] : "";
                return owner.ParseCharLiteral(inner);
            }

            if (IsPunctuation(token, "("))
            {
                _position++;
                long value = ParseConditional();
                ExpectPunctuation(")");
                return value;
            }

            if (token.Type is TokenType.Identifier or TokenType.Keyword)
            {
                // Неопределённый идентификатор в #if равен нулю, как в C.
                _position++;
                return 0;
            }

            Error($"unexpected token '{token.Value}'");
            return 0;
        }

        private long ParseNumber(Token token)
        {
            string text = token.Value;
            try
            {
                if (text.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
                    return Convert.ToInt64(text[2..], 16);
                return long.Parse(text, NumberStyles.Integer, CultureInfo.InvariantCulture);
            }
            catch (Exception ex) when (ex is FormatException or OverflowException or ArgumentException)
            {
                Error($"invalid integer literal '{text}'");
                return 0;
            }
        }

        private void SkipNumericSuffix()
        {
            while (!IsAtEnd && Current.Type == TokenType.Identifier && IsIntegerSuffix(Current.Value))
                _position++;
        }

        private static bool IsIntegerSuffix(string value)
        {
            foreach (char c in value)
            {
                if (c is not ('u' or 'U' or 'l' or 'L')) return false;
            }

            return value.Length > 0;
        }

        private bool IsOperator(string op)
            => !IsAtEnd && Current.Type == TokenType.Operator && Current.Value == op;

        private bool MatchOperator(string op)
        {
            if (!IsOperator(op)) return false;
            _position++;
            return true;
        }

        private void ExpectOperator(string op)
        {
            if (MatchOperator(op)) return;
            Error(IsAtEnd
                ? $"expected '{op}', got end of expression"
                : $"expected '{op}', got '{Current.Value}'");
        }

        private void ExpectPunctuation(string value)
        {
            if (!IsAtEnd && IsPunctuation(Current, value))
            {
                _position++;
                return;
            }

            Error(IsAtEnd
                ? $"expected '{value}', got end of expression"
                : $"expected '{value}', got '{Current.Value}'");
        }

        [DoesNotReturn]
        private void Error(string detail)
            => owner.ThrowInvalidDirectiveExpression(hash, directive, detail);
    }
}
