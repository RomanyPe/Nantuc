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
        int start = _position;
        Expect(TokenType.Punctuation, "(");
        if (Current.Type == TokenType.Keyword && Current.Value == "const") Advance();
        string typeName = ParseType();
        if (Current.Type == TokenType.Keyword && Current.Value == "const") Advance();
        int level = ParsePointerStars();
        Expect(TokenType.Punctuation, ")");
        return WithSpan(new CastNode(typeName, level, ParseUnary()), start);
    }


    private ASTNode ParseComma()
    {
        int start = _position;
        ASTNode left = ParseAssignment();
        while (Current.Type == TokenType.Punctuation && Current.Value == ",")
        {
            Advance();
            left = WithSpan(new BinaryOpNode(",", left, ParseAssignment()), start);
        }
        return left;
    }

    private ASTNode ParseAssignment()
    {
        int start = _position;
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
                    IdentifierNode id => WithSpan(new AssignmentNode(id.Name, right) { LValue = left, CompoundOp = op }, start),
                    ArrayAccessNode arr => WithSpan(new AssignmentNode(arr.ArrayName ?? "", right, arr.Index) { LValue = left, CompoundOp = op }, start),
                    MemberAccessNode => WithSpan(new AssignmentNode(null!, right) { LValue = left, CompoundOp = op }, start),
                    DereferenceNode => WithSpan(new AssignmentNode(null!, right) { LValue = left, CompoundOp = op }, start),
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
        int start = _position;
        ASTNode condition = ParseLogicalOr();
        if (!(Current.Type == TokenType.Operator && Current.Value == "?"))
            return condition;
        return ParseTernaryTail(condition, start);
    }

    private TernaryNode ParseTernaryTail(ASTNode condition, int start)
    {
        EnterRecursion();
        try
        {
            Expect(TokenType.Operator, "?");
            ASTNode whenTrue = ParseExpression();
            Expect(TokenType.Punctuation, ":");
            ASTNode whenFalse = ParseConditional();
            return WithSpan(new TernaryNode(condition, whenTrue, whenFalse), start);
        }
        finally { ExitRecursion(); }
    }

    private ASTNode ParseLogicalOr()
    {
        int start = _position;
        ASTNode left = ParseLogicalAnd();
        while (Current.Type == TokenType.Operator && Current.Value == "||")
        {
            string op = Current.Value;
            Advance();
            left = WithSpan(new BinaryOpNode(op, left, ParseLogicalAnd()), start);
        }
        return left;
    }

    private ASTNode ParseLogicalAnd()
    {
        int start = _position;
        ASTNode left = ParseBitwiseOr();
        while (Current.Type == TokenType.Operator && Current.Value == "&&")
        {
            string op = Current.Value;
            Advance();
            left = WithSpan(new BinaryOpNode(op, left, ParseBitwiseOr()), start);
        }
        return left;
    }

    private ASTNode ParseBitwiseOr()
    {
        int start = _position;
        ASTNode left = ParseBitwiseXor();
        while (Current.Type == TokenType.Operator && Current.Value == "|")
        {
            string op = Current.Value;
            Advance();
            left = WithSpan(new BinaryOpNode(op, left, ParseBitwiseXor()), start);
        }
        return left;
    }

    private ASTNode ParseBitwiseXor()
    {
        int start = _position;
        ASTNode left = ParseBitwiseAnd();
        while (Current.Type == TokenType.Operator && Current.Value == "^")
        {
            string op = Current.Value;
            Advance();
            left = WithSpan(new BinaryOpNode(op, left, ParseBitwiseAnd()), start);
        }
        return left;
    }

    private ASTNode ParseBitwiseAnd()
    {
        int start = _position;
        ASTNode left = ParseEquality();
        while (Current.Type == TokenType.Operator && Current.Value == "&")
        {
            string op = Current.Value;
            Advance();
            left = WithSpan(new BinaryOpNode(op, left, ParseEquality()), start);
        }
        return left;
    }

    private ASTNode ParseEquality()
    {
        int start = _position;
        ASTNode left = ParseRelational();
        while (Current.Type == TokenType.Operator && (Current.Value == "==" || Current.Value == "!="))
        {
            string op = Current.Value;
            Advance();
            left = WithSpan(new BinaryOpNode(op, left, ParseRelational()), start);
        }
        return left;
    }

    private ASTNode ParseRelational()
    {
        int start = _position;
        ASTNode left = ParseShift();
        while (Current.Type == TokenType.Operator &&
               Current.Value is "<" or ">" or "<=" or ">=")
        {
            string op = Current.Value;
            Advance();
            left = WithSpan(new BinaryOpNode(op, left, ParseShift()), start);
        }
        return left;
    }

    private ASTNode ParseShift()
    {
        int start = _position;
        ASTNode left = ParseAdditive();
        while (Current.Type == TokenType.Operator && (Current.Value == "<<" || Current.Value == ">>"))
        {
            string op = Current.Value;
            Advance();
            left = WithSpan(new BinaryOpNode(op, left, ParseAdditive()), start);
        }
        return left;
    }

    private ASTNode ParseAdditive()
    {
        int start = _position;
        ASTNode left = ParseMultiplicative();
        while (Current.Type == TokenType.Operator && (Current.Value == "+" || Current.Value == "-"))
        {
            string op = Current.Value;
            Advance();
            left = WithSpan(new BinaryOpNode(op, left, ParseMultiplicative()), start);
        }
        return left;
    }

    private ASTNode ParseMultiplicative()
    {
        int start = _position;
        ASTNode left = ParseUnary();
        while (Current.Type == TokenType.Operator &&
               (Current.Value == "*" || Current.Value == "/" || Current.Value == "%"))
        {
            string op = Current.Value;
            Advance();
            left = WithSpan(new BinaryOpNode(op, left, ParseUnary()), start);
        }
        return left;
    }

    private ASTNode ParseUnary()
    {
        int start = _position;
        EnterRecursion();
        try
        {
            if (Current.Type == TokenType.Keyword && Current.Value == "sizeof")
            {
                Advance();
                if (Current.Type == TokenType.Punctuation && Current.Value == "(" && IsSizeofTypeParen())
                {
                    SizeofTypeNode sizeofType = ParseSizeofTypeInParens();
                    sizeofType.SourceSpan = SpanFromPositions(start, _position);
                    return sizeofType;
                }
                return WithSpan(new SizeofExprNode(ParseUnary()), start);
            }

            if (Current.Type == TokenType.Punctuation && Current.Value == "(" && IsSizeofTypeParen())
                return ParseCast();

            if (Current.Type == TokenType.Operator && (Current.Value == "++" || Current.Value == "--"))
            {
                string op = Current.Value;
                Advance();
                ASTNode operand = ParseUnary();
                return WithSpan(new IncrementNode(operand, op == "++" ? 1 : -1, isPrefix: true), start);
            }

            // GNU C: &&label - адрес метки в выражении (labels as values).
            // В остальных позициях "&&" остаётся бинарным логическим И.
            if (Current.Type == TokenType.Operator && Current.Value == "&&")
            {
                Advance();
                Token label = Expect(TokenType.Identifier);
                return WithSpan(new LabelAddressNode(label.Value), start);
            }

            if (Current.Type == TokenType.Operator &&
                Current.Value is "+" or "-" or "!" or "~" or "*" or "&")
            {
                string op = Current.Value;
                Advance();
                ASTNode operand = ParseUnary();
                return op switch
                {
                    "*" => WithSpan(new DereferenceNode(operand), start),
                    "&" => WithSpan(new AddressOfNode(operand), start),
                    _ => WithSpan(new UnaryOpNode(op, operand), start),
                };
            }

            return ParsePrimary();
        }
        finally { ExitRecursion(); }
    }
    /// <summary>Разбор (тип) после '('. Поведение - как в исходной версии.</summary>
    private SizeofTypeNode ParseSizeofTypeInParens()
    {
        int start = _position;
        Expect(TokenType.Punctuation, "(");
        if (Current.Type == TokenType.Keyword && Current.Value == "const") Advance();
        string typeName = ParseType();
        if (Current.Type == TokenType.Keyword && Current.Value == "const") Advance();
        int level = ParsePointerStars();
        Expect(TokenType.Punctuation, ")");
        return WithSpan(new SizeofTypeNode(typeName, level), start);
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
        int start = _position;
        ASTNode expr = ParsePrimaryAtom();
        expr = ParsePostfixMemberAndIncrement(expr, start);
        expr = ParsePostfixIndirectCall(expr, start);
        expr.SourceSpan = SpanFromPositions(start, _position);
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
            int start = _position;
            Advance();
            ASTNode inner = ParseExpression();
            Expect(TokenType.Punctuation, ")");
            inner.SourceSpan = SpanFromPositions(start, _position);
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
        int start = _position;
        string numStr = Current.Value;
        long value = numStr.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
            ? Convert.ToInt64(numStr, 16)
            : long.Parse(numStr);
        Advance();
        return WithSpan(new NumberNode(value), start);
    }

    private ASTNode ParseIdentifierAtom()
    {
        int start = _position;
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
            return WithSpan(call, start);
        }

        return WithSpan(new IdentifierNode(name), start);
    }

    private NumberNode ParseCharAtom()
    {
        int start = _position;
        string tokenValue = Current.Value;      // 'a' или '\n'
        string inner = tokenValue[1..^1];
        int code = ParseCharLiteral(inner);
        Advance();
        return WithSpan(new NumberNode(code), start);
    }

    /// <summary>"..." -> StringLiteralNode (адрес NUL-терминированного char[] в .data).</summary>
    private StringLiteralNode ParseStringAtom()
    {
        int start = _position;
        string text = ParseStringText(Current.Value);
        Advance();
        return WithSpan(new StringLiteralNode(text), start);
    }

    private ASTNode ParsePostfixMemberAndIncrement(ASTNode expr, int start)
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
                    ? WithSpan(new ArrayAccessNode(id.Name, index), start)
                    : WithSpan(new ArrayAccessNode(expr, index), start);
                continue;
            }

            if ((Current.Type == TokenType.Punctuation && Current.Value == ".")
                || Current.Type == TokenType.Arrow)
            {
                bool isArrow = Current.Type == TokenType.Arrow;
                Advance();
                string fieldName = Expect(TokenType.Identifier).Value;
                expr = WithSpan(new MemberAccessNode(expr, fieldName, isArrow), start);
                continue;
            }

            if (Current.Type == TokenType.Operator && (Current.Value == "++" || Current.Value == "--"))
            {
                string op = Current.Value;
                Advance();
                expr = WithSpan(new IncrementNode(expr, op == "++" ? 1 : -1, isPrefix: false), start);
                continue;
            }

            return expr;
        }
    }

    private ASTNode ParsePostfixIndirectCall(ASTNode expr, int start)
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
            expr = WithSpan(new IndirectCallNode(expr, args), start);
        }
        return expr;
    }
}
