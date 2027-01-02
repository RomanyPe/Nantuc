using Nantuc.Compiler.C.AST;
using System.Text;
using Nantuc.Compiler.C.Lexer;
using Nantuc.Compiler.Asm;
using Nantuc.Common;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.Parser;

public partial class Parser
{
    // ============================================================
    // Statement-парсеры: блоки, if/while/for/do, return/break/continue,
    // метки, goto/computed goto, inline asm.
    // ============================================================
    private BlockNode ParseBlock()
    {
        int start = _position;
        var block = new BlockNode();
        while (Current.Value != "}")
        {
            if (IsLabelDefinition())
            {
                block.Statements.Add(ParseLabel());
                continue;
            }

            // Пустой оператор: в частности, позволяет писать "label: ;".
            if (Current.Type == TokenType.Punctuation && Current.Value == ";")
            {
                Advance();
                continue;
            }

            if (IsTypeSpecifier())
            {
                int declarationStart = _position;
                var (type, level, prefixConst, ptrConst) = ParseDeclSpec();
                var (isPointer, pointedType) = DeclaratorShape(type, level);
                string name = Expect(TokenType.Identifier).Value;
                var varNodes = ParseDeclarators(type, name, isPointer, pointedType, prefixConst, ptrConst, declarationStart);
                block.Statements.AddRange(varNodes);
                Expect(TokenType.Punctuation, ";");
            }
            else
            {
                block.Statements.Add(ParseBlockType(Current.Value));
            }
        }
        Expect(TokenType.Punctuation, "}");
        block.SourceSpan = SpanFromPositions(start, _position);
        return block;
    }

    private BlockNode ParseBody()
    {
        EnterRecursion();
        try
        {
            int start = _position;
            if (Current.Value == "{")
            {
                Expect(TokenType.Punctuation, "{");
                var braced = ParseBlock();
                braced.SourceSpan = SpanFromPositions(start, _position);
                return braced;
            }

            var block = new BlockNode();
            // В C метка - это начало оператора. Для тела без фигурных скобок
            // собираем ведущие метки и сам оператор в один BlockNode.
            while (IsLabelDefinition())
                block.Statements.Add(ParseLabel());

            if (Current.Value == "{")
            {
                Expect(TokenType.Punctuation, "{");
                var inner = ParseBlock();
                block.Statements.AddRange(inner.Statements);
                block.SourceSpan = SpanFromPositions(start, _position);
                return block;
            }

            if (Current.Type == TokenType.Punctuation && Current.Value == ";")
            {
                Advance();
                block.SourceSpan = SpanFromPositions(start, _position);
                return block;
            }

            block.Statements.Add(ParseBlockType(Current.Value));
            block.SourceSpan = SpanFromPositions(start, _position);
            return block;
        }
        finally { ExitRecursion(); }
    }
    private ASTNode ParseBlockType(string text) => text switch
    {
        "if" => ParseIf(),
        "while" => ParseWhile(),
        "for" => ParseFor(),
        "do" => ParseDoWhile(),
        "return" => ParseReturn(),
        "break" => ParseBreak(),
        "continue" => ParseContinue(),
        "goto" => ParseGoto(),
        "asm" => ParseInlineAsm(),
        _ => ParseStatement(),
    };

    private bool IsLabelDefinition()
        => Current.Type == TokenType.Identifier
           && _position + 1 < _tokens.Count
           && _tokens[_position + 1].Type == TokenType.Punctuation
           && _tokens[_position + 1].Value == ":";

    private LabelNode ParseLabel()
    {
        int start = _position;
        Token label = Expect(TokenType.Identifier);
        Expect(TokenType.Punctuation, ":");
        return WithSpan(new LabelNode(label.Value), start);
    }

    private ASTNode ParseGoto()
    {
        int start = _position;
        Expect(TokenType.Keyword, "goto");

        // GNU C: goto *expr; - переход по адресу, вычисленному в выражении.
        if (Current.Type == TokenType.Operator && Current.Value == "*")
        {
            Advance();
            ASTNode target = ParseExpression();
            Expect(TokenType.Punctuation, ";");
            return WithSpan(new ComputedGotoNode(target), start);
        }

        string label = Expect(TokenType.Identifier).Value;
        Expect(TokenType.Punctuation, ";");
        return WithSpan(new GotoNode(label), start);
    }

    private IfNode ParseIf()
    {
        int start = _position;
        Expect(TokenType.Keyword, "if");
        Expect(TokenType.Punctuation, "(");
        ASTNode condition = ParseExpression();
        Expect(TokenType.Punctuation, ")");

        var thenBlock = ParseBody();

        BlockNode? elseBlock = null;
        if (Current.Value == "else")
        {
            Expect(TokenType.Keyword, "else");
            elseBlock = ParseBody();
        }

        return WithSpan(new IfNode(condition, thenBlock, elseBlock), start);
    }

    private WhileNode ParseWhile()
    {
        int start = _position;
        Expect(TokenType.Keyword, "while");
        Expect(TokenType.Punctuation, "(");
        ASTNode condition = ParseExpression();
        Expect(TokenType.Punctuation, ")");

        var body = ParseBody();
        return WithSpan(new WhileNode(condition, body), start);
    }

    private ForNode ParseFor()
    {
        int start = _position;
        Expect(TokenType.Keyword, "for");
        Expect(TokenType.Punctuation, "(");

        ASTNode? init = null;
        if (Current.Value != ";")
        {
            if (IsTypeSpecifier())
            {
                int initStart = _position;
                var (type, level, prefixConst, ptrConst) = ParseDeclSpec();
                var (isPointer, pointedType) = DeclaratorShape(type, level);
                string name = Expect(TokenType.Identifier).Value;
                var varNodes = ParseDeclarators(type, name, isPointer, pointedType, prefixConst, ptrConst, initStart);

                if (varNodes.Count == 1)
                {
                    init = varNodes[0];
                }
                else
                {
                    var initBlock = new BlockNode();
                    initBlock.Statements.AddRange(varNodes);
                    initBlock.SourceSpan = SpanFromPositions(initStart, _position);
                    init = initBlock;
                }
            }
            else
            {
                init = ParseExpression();
            }
        }
        Expect(TokenType.Punctuation, ";");

        ASTNode? condition = null;
        if (Current.Value != ";") condition = ParseExpression();
        Expect(TokenType.Punctuation, ";");

        ASTNode? increment = null;
        if (Current.Value != ")") increment = ParseExpression();
        Expect(TokenType.Punctuation, ")");

        var body = ParseBody();
        return WithSpan(new ForNode(init, condition, increment, body), start);
    }

    private DoWhileNode ParseDoWhile()
    {
        int start = _position;
        Expect(TokenType.Keyword, "do");
        var body = ParseBody();

        Expect(TokenType.Keyword, "while");
        Expect(TokenType.Punctuation, "(");
        ASTNode cond = ParseExpression();
        Expect(TokenType.Punctuation, ")");
        Expect(TokenType.Punctuation, ";");

        return WithSpan(new DoWhileNode(body, cond), start);
    }

    private ReturnNode ParseReturn()
    {
        int start = _position;
        Expect(TokenType.Keyword, "return");
        ASTNode? value = null;
        if (Current.Value != ";") value = ParseExpression();
        Expect(TokenType.Punctuation, ";");
        return WithSpan(new ReturnNode(value), start);
    }

    private BreakNode ParseBreak()
    {
        int start = _position;
        Expect(TokenType.Keyword, "break");
        Expect(TokenType.Punctuation, ";");
        return WithSpan(new BreakNode(), start);
    }

    private ContinueNode ParseContinue()
    {
        int start = _position;
        Expect(TokenType.Keyword, "continue");
        Expect(TokenType.Punctuation, ";");
        return WithSpan(new ContinueNode(), start);
    }

    private ASTNode ParseStatement()
    {
        ASTNode expr = ParseExpression();
        Expect(TokenType.Punctuation, ";");
        return expr;
    }

    private InlineAsmNode ParseInlineAsm()
    {
        int start = _position;
        Expect(TokenType.Keyword, "asm");

        var operands = ParseInlineAsmOperands();

        Expect(TokenType.Punctuation, "{");
        string asmCode = ParseInlineAsmBody();
        Expect(TokenType.Punctuation, "}");
        if (Current.Type == TokenType.Punctuation && Current.Value == ";")
            Advance();

        return WithSpan(new InlineAsmNode(asmCode) { Operands = operands }, start);
    }

    private List<InlineAsmOperand> ParseInlineAsmOperands()
    {
        var operands = new List<InlineAsmOperand>();
        if (!IsPunctuation("("))
            return operands;

        Advance();
        if (IsPunctuation(")"))
        {
            Expect(TokenType.Punctuation, ")");
            return operands;
        }

        while (true)
        {
            operands.Add(ParseInlineAsmOperand());
            if (!IsPunctuation(","))
                break;
            Advance();
        }

        ValidateInlineAsmRegisters(operands);
        Expect(TokenType.Punctuation, ")");
        return operands;
    }

    private InlineAsmOperand ParseInlineAsmOperand()
    {
        int start = _position;
        Token first = Expect(TokenType.Identifier);
        if (!NanasmLanguageDefinition.RegisterMap.TryGetValue(first.Value, out var register))
        {
            var output = ParseInlineAsmOutputOperand(first);
            output.SourceSpan = SpanFromPositions(start, _position);
            return output;
        }

        ValidateInlineAsmRegister(first, register);
        if (!IsOperator("="))
            return new InlineAsmOperand(register) { SourceSpan = SpanFromPositions(start, _position) };

        Advance();
        return new InlineAsmOperand(register, ParseAssignment())
        {
            SourceSpan = SpanFromPositions(start, _position),
        };
    }

    /// <summary>Разбирает output bridge вида <c>C-переменная = nanasm_register</c>.</summary>
    private InlineAsmOperand ParseInlineAsmOutputOperand(Token variableToken)
    {
        if (!IsOperator("="))
            FailInlineAsmToken(variableToken);

        Advance();
        Token registerToken = Expect(TokenType.Identifier);
        if (!NanasmLanguageDefinition.RegisterMap.TryGetValue(registerToken.Value, out var register))
            FailInlineAsmToken(registerToken);

        ValidateInlineAsmRegister(registerToken, register);
        return InlineAsmOperand.Output(variableToken.Value, register);
    }

    private void ValidateInlineAsmRegisters(List<InlineAsmOperand> operands)
    {
        var inputs = new HashSet<RegType>();
        var outputs = new HashSet<RegType>();
        var locks = new HashSet<RegType>();
        foreach (var operand in operands)
        {
            if (!RegisterInlineAsmOperand(operand, inputs, outputs, locks))
                continue;

            _erRep.Throw(ErrorCode.NotSupported,
                DiagnosticData.Of($"duplicate inline asm register '{operand.Register.AsText}'"));
        }
    }

    /// <summary>
    /// Учитывает регистр операнда и возвращает <c>true</c>, если нарушена уникальность
    /// (регистр повторён в том же роде операнда или конфликтует с другим родом).
    /// </summary>
    private static bool RegisterInlineAsmOperand(
        InlineAsmOperand operand,
        HashSet<RegType> inputs,
        HashSet<RegType> outputs,
        HashSet<RegType> locks)
    {
        if (operand.IsLock)
            return !locks.Add(operand.Register)
                   || inputs.Contains(operand.Register)
                   || outputs.Contains(operand.Register);

        if (operand.IsInput)
            return !inputs.Add(operand.Register) || locks.Contains(operand.Register);

        return !outputs.Add(operand.Register) || locks.Contains(operand.Register);
    }

    private string ParseInlineAsmBody()
    {
        var sb = new StringBuilder();
        int braceDepth = 1;
        while (braceDepth > 0)
        {
            if (Current.Type == TokenType.Punctuation && Current.Value == "{")
                braceDepth++;
            else if (Current.Type == TokenType.Punctuation && Current.Value == "}")
            {
                braceDepth--;
                if (braceDepth == 0) break;
            }

            sb.Append(Current.Value);
            sb.Append(Current.Value == ";" ? '\n' : ' ');
            Advance();
        }

        return sb.ToString().Trim();
    }

    private bool IsPunctuation(string value)
        => Current.Type == TokenType.Punctuation && Current.Value == value;

    private bool IsOperator(string value)
        => Current.Type == TokenType.Operator && Current.Value == value;

    private void FailInlineAsmToken(Token token)
    {
        _erRep.CurrentSourceSpan = token.SourceSpan;
        _erRep.Throw(ErrorCode.Parser_UnexpectedToken,
            DiagnosticData.Of(_fileName),
            DiagnosticData.Of(token.Type.AsText),
            DiagnosticData.Of(token.Value),
            DiagnosticData.Of(token.Line),
            DiagnosticData.Of(token.Column));
    }

    private void ValidateInlineAsmRegister(Token token, RegType reg)
    {
        if ((int)reg > (int)RegType.r27)
        {
            _erRep.CurrentSourceSpan = token.SourceSpan;
            _erRep.Throw(ErrorCode.NotSupported,
                DiagnosticData.Of($"inline asm register '{token.Value}'"));
        }
    }
}
