using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;
using Nantuc.Compiler.C.Lexer;

namespace Nantuc.Compiler.C.Parser;

public partial class Parser
{
    // ============================================================
    // Приоритетная цепочка выражений (C-приоритеты).
    //
    // ParseComma
    //   └ ParseAssignment
    //     └ ParseLogicalOr
    //       └ ParseLogicalAnd
    //         └ ParseBitwiseOr
    //           └ ParseBitwiseXor
    //             └ ParseBitwiseAnd
    //               └ ParseEquality
    //                 └ ParseRelational
    //                   └ ParseShift
    //                     └ ParseAdditive
    //                       └ ParseMultiplicative
    //                         └ ParseUnary
    //                           └ ParsePrimary
    // ============================================================
    private ASTNode ParseExpression() => ParseComma();

    private CastNode ParseCast()
    {
        Expect(TokenType.Punctuation, "(");
        if (Current.Type == TokenType.Keyword && Current.Value == "const") Advance();
        string typeName = ParseType();
        if (Current.Type == TokenType.Keyword && Current.Value == "const") Advance();
        int level = ParsePointerStars();
        Expect(TokenType.Punctuation, ")");
        return new CastNode(typeName, level, ParseUnary());
    }


    private ASTNode ParseComma()
    {
        ASTNode left = ParseAssignment();
        while (Current.Type == TokenType.Punctuation && Current.Value == ",")
        {
            Advance();
            left = new BinaryOpNode(",", left, ParseAssignment());
        }
        return left;
    }

    private ASTNode ParseAssignment()
    {
        EnterRecursion();
        try
        {
            ASTNode left = ParseConditional();
            if (Current.Type == TokenType.Operator &&
                Current.Value is "=" or "+=" or "-=" or "*=" or "/=" or "%=" or
                                "&=" or "|=" or "^=" or "<<=" or ">>=")
            {
                string op = Current.Value;
                Advance();
                ASTNode right = ParseAssignment();
                return left switch
                {
                    IdentifierNode id => new AssignmentNode(id.Name, right) { LValue = left, CompoundOp = op },
                    ArrayAccessNode arr => new AssignmentNode(arr.ArrayName ?? "", right, arr.Index) { LValue = left, CompoundOp = op },
                    MemberAccessNode => new AssignmentNode(null!, right) { LValue = left, CompoundOp = op },
                    DereferenceNode => new AssignmentNode(null!, right) { LValue = left, CompoundOp = op },
                    _ => _erRep.Throw<ASTNode>(ErrorCode.Parser_InvalidAssignment, 
                        DiagnosticData.Of(_fileName)),
                };
            }
            return left;
        }
        finally { ExitRecursion(); }
    }

    /// <summary>
    /// Тернарный оператор: <c>condition ? whenTrue : whenFalse</c>.
    /// Ветвь whenTrue - полноценное expression (как в C, допускает запятую),
    /// ветвь whenFalse - conditional-expression (правоассоциативно: a ? b : c ? d : e).
    /// </summary>
    private ASTNode ParseConditional()
    {
        ASTNode condition = ParseLogicalOr();
        if (!(Current.Type == TokenType.Operator && Current.Value == "?"))
            return condition;
        return ParseTernaryTail(condition);
    }

    private TernaryNode ParseTernaryTail(ASTNode condition)
    {
        EnterRecursion();
        try
        {
            Expect(TokenType.Operator, "?");
            ASTNode whenTrue = ParseExpression();
            Expect(TokenType.Punctuation, ":");
            ASTNode whenFalse = ParseConditional();
            return new TernaryNode(condition, whenTrue, whenFalse);
        }
        finally { ExitRecursion(); }
    }

    private ASTNode ParseLogicalOr()
    {
        ASTNode left = ParseLogicalAnd();
        while (Current.Type == TokenType.Operator && Current.Value == "||")
        {
            string op = Current.Value;
            Advance();
            left = new BinaryOpNode(op, left, ParseLogicalAnd());
        }
        return left;
    }

    private ASTNode ParseLogicalAnd()
    {
        ASTNode left = ParseBitwiseOr();
        while (Current.Type == TokenType.Operator && Current.Value == "&&")
        {
            string op = Current.Value;
            Advance();
            left = new BinaryOpNode(op, left, ParseBitwiseOr());
        }
        return left;
    }

    private ASTNode ParseBitwiseOr()
    {
        ASTNode left = ParseBitwiseXor();
        while (Current.Type == TokenType.Operator && Current.Value == "|")
        {
            string op = Current.Value;
            Advance();
            left = new BinaryOpNode(op, left, ParseBitwiseXor());
        }
        return left;
    }

    private ASTNode ParseBitwiseXor()
    {
        ASTNode left = ParseBitwiseAnd();
        while (Current.Type == TokenType.Operator && Current.Value == "^")
        {
            string op = Current.Value;
            Advance();
            left = new BinaryOpNode(op, left, ParseBitwiseAnd());
        }
        return left;
    }

    private ASTNode ParseBitwiseAnd()
    {
        ASTNode left = ParseEquality();
        while (Current.Type == TokenType.Operator && Current.Value == "&")
        {
            string op = Current.Value;
            Advance();
            left = new BinaryOpNode(op, left, ParseEquality());
        }
        return left;
    }

    private ASTNode ParseEquality()
    {
        ASTNode left = ParseRelational();
        while (Current.Type == TokenType.Operator && (Current.Value == "==" || Current.Value == "!="))
        {
            string op = Current.Value;
            Advance();
            left = new BinaryOpNode(op, left, ParseRelational());
        }
        return left;
    }

    private ASTNode ParseRelational()
    {
        ASTNode left = ParseShift();
        while (Current.Type == TokenType.Operator &&
               Current.Value is "<" or ">" or "<=" or ">=")
        {
            string op = Current.Value;
            Advance();
            left = new BinaryOpNode(op, left, ParseShift());
        }
        return left;
    }

    private ASTNode ParseShift()
    {
        ASTNode left = ParseAdditive();
        while (Current.Type == TokenType.Operator && (Current.Value == "<<" || Current.Value == ">>"))
        {
            string op = Current.Value;
            Advance();
            left = new BinaryOpNode(op, left, ParseAdditive());
        }
        return left;
    }

    private ASTNode ParseAdditive()
    {
        ASTNode left = ParseMultiplicative();
        while (Current.Type == TokenType.Operator && (Current.Value == "+" || Current.Value == "-"))
        {
            string op = Current.Value;
            Advance();
            left = new BinaryOpNode(op, left, ParseMultiplicative());
        }
        return left;
    }

    private ASTNode ParseMultiplicative()
    {
        ASTNode left = ParseUnary();
        while (Current.Type == TokenType.Operator &&
               (Current.Value == "*" || Current.Value == "/" || Current.Value == "%"))
        {
            string op = Current.Value;
            Advance();
            left = new BinaryOpNode(op, left, ParseUnary());
        }
        return left;
    }

    private ASTNode ParseUnary()
    {
        EnterRecursion();
        try
        {
            if (Current.Type == TokenType.Keyword && Current.Value == "sizeof")
            {
                Advance();
                if (Current.Type == TokenType.Punctuation && Current.Value == "(" && IsSizeofTypeParen())
                    return ParseSizeofTypeInParens();
                return new SizeofExprNode(ParseUnary());
            }

            if (Current.Type == TokenType.Punctuation && Current.Value == "(" && IsSizeofTypeParen())
                return ParseCast();

            if (Current.Type == TokenType.Operator && (Current.Value == "++" || Current.Value == "--"))
            {
                string op = Current.Value;
                Advance();
                ASTNode operand = ParseUnary();
                return new IncrementNode(operand, op == "++" ? 1 : -1, isPrefix: true);
            }

            // GNU C: &&label - адрес метки в выражении (labels as values).
            // В остальных позициях "&&" остаётся бинарным логическим И.
            if (Current.Type == TokenType.Operator && Current.Value == "&&")
            {
                Advance();
                Token label = Expect(TokenType.Identifier);
                return new LabelAddressNode(label.Value);
            }

            if (Current.Type == TokenType.Operator &&
                Current.Value is "+" or "-" or "!" or "~" or "*" or "&")
            {
                string op = Current.Value;
                Advance();
                ASTNode operand = ParseUnary();
                return op switch
                {
                    "*" => new DereferenceNode(operand),
                    "&" => new AddressOfNode(operand),
                    _ => new UnaryOpNode(op, operand),
                };
            }

            return ParsePrimary();
        }
        finally { ExitRecursion(); }
    }
    /// <summary>Разбор (тип) после '('. Поведение - как в исходной версии.</summary>
    private SizeofTypeNode ParseSizeofTypeInParens()
    {
        Expect(TokenType.Punctuation, "(");
        if (Current.Type == TokenType.Keyword && Current.Value == "const") Advance();
        string typeName = ParseType();
        if (Current.Type == TokenType.Keyword && Current.Value == "const") Advance();
        int level = ParsePointerStars();
        Expect(TokenType.Punctuation, ")");
        return new SizeofTypeNode(typeName, level);
    }

    private bool IsSizeofTypeParen()
    {
        int save = _position;
        Advance();
        bool isType = IsTypeSpecifier();
        _position = save;
        return isType;
    }

    private ASTNode ParsePrimary()
    {
        ASTNode expr = ParsePrimaryAtom();
        expr = ParsePostfixMemberAndIncrement(expr);
        expr = ParsePostfixIndirectCall(expr);
        return expr;
    }

    private ASTNode ParsePrimaryAtom()
    {
        if (Current.Type == TokenType.Number)
            return ParseNumberAtom();

        if (Current.Type == TokenType.Identifier)
            return ParseIdentifierAtom();

        if (Current.Value == "(")
        {
            Advance();
            ASTNode inner = ParseExpression();
            Expect(TokenType.Punctuation, ")");
            return inner;
        }

        if (Current.Type == TokenType.Char)
            return ParseCharAtom();

        // "..." в позиции выражения - адрес статической строки в секции данных.
        if (Current.Type == TokenType.String)
            return ParseStringAtom();

        _erRep.Throw(ErrorCode.Parser_UnexpectedToken,
            DiagnosticData.Of(_fileName),
            DiagnosticData.Of(Current.Type.AsText),
            DiagnosticData.Of(Current.Value),
            DiagnosticData.Of(Current.Line),
            DiagnosticData.Of(Current.Column));
        return null!;
    }

    private NumberNode ParseNumberAtom()
    {
        string numStr = Current.Value;
        long value = numStr.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? Convert.ToInt64(numStr, 16)
            : long.Parse(numStr);
        Advance();
        return new NumberNode(value);
    }

    private ASTNode ParseIdentifierAtom()
    {
        string name = Current.Value;
        Advance();

        if (Current.Type == TokenType.Punctuation && Current.Value == "(")
        {
            // f(args)
            var call = new FunctionCallNode(name);
            Expect(TokenType.Punctuation, "(");
            if (Current.Value != ")")
            {
                while (true)
                {
                    call.Arguments.Add(ParseAssignment());
                    if (Current.Value != ",") break;
                    Expect(TokenType.Punctuation, ",");
                }
            }
            Expect(TokenType.Punctuation, ")");
            return call;
        }

        return new IdentifierNode(name);
    }

    private NumberNode ParseCharAtom()
    {
        string tokenValue = Current.Value;      // 'a' или '\n'
        string inner = tokenValue[1..^1];
        int code = ParseCharLiteral(inner);
        Advance();
        return new NumberNode(code);
    }

    /// <summary>"..." -> StringLiteralNode (адрес NUL-терминированного char[] в .data).</summary>
    private StringLiteralNode ParseStringAtom()
    {
        string text = ParseStringText(Current.Value);
        Advance();
        return new StringLiteralNode(text);
    }

    private ASTNode ParsePostfixMemberAndIncrement(ASTNode expr)
    {
        while (true)
        {
            if (Current.Type == TokenType.Punctuation && Current.Value == "[")
            {
                Advance();
                ASTNode index = ParseExpression();
                Expect(TokenType.Punctuation, "]");
                // Для простого arr[i] сохраняем старую форму с именем,
                // для obj.field[i] / a[i][j] - индексируем выражение.
                expr = expr is IdentifierNode id
                    ? new ArrayAccessNode(id.Name, index)
                    : new ArrayAccessNode(expr, index);
                continue;
            }

            if ((Current.Type == TokenType.Punctuation && Current.Value == ".")
                || Current.Type == TokenType.Arrow)
            {
                bool isArrow = Current.Type == TokenType.Arrow;
                Advance();
                string fieldName = Expect(TokenType.Identifier).Value;
                expr = new MemberAccessNode(expr, fieldName, isArrow);
                continue;
            }

            if (Current.Type == TokenType.Operator && (Current.Value == "++" || Current.Value == "--"))
            {
                string op = Current.Value;
                Advance();
                expr = new IncrementNode(expr, op == "++" ? 1 : -1, isPrefix: false);
                continue;
            }

            return expr;
        }
    }

    private ASTNode ParsePostfixIndirectCall(ASTNode expr)
    {
        while (Current.Type == TokenType.Punctuation && Current.Value == "(")
        {
            Advance();
            var args = new List<ASTNode>();
            if (Current.Value != ")")
            {
                while (true)
                {
                    args.Add(ParseAssignment());
                    if (Current.Value != ",") break;
                    Advance();
                }
            }
            Expect(TokenType.Punctuation, ")");
            expr = new IndirectCallNode(expr, args);
        }
        return expr;
    }
}
