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
                var (type, level, prefixConst, ptrConst) = ParseDeclSpec();
                var (isPointer, pointedType) = DeclaratorShape(type, level);
                string name = Expect(TokenType.Identifier).Value;
                var varNodes = ParseDeclarators(type, name, isPointer, pointedType, prefixConst, ptrConst);
                block.Statements.AddRange(varNodes);
                Expect(TokenType.Punctuation, ";");
            }
            else
            {
                block.Statements.Add(ParseBlockType(Current.Value));
            }
        }
        Expect(TokenType.Punctuation, "}");
        return block;
    }

    private BlockNode ParseBody()
    {
        EnterRecursion();
        try
        {
            if (Current.Value == "{")
            {
                Expect(TokenType.Punctuation, "{");
                return ParseBlock();
            }

            var block = new BlockNode();
            // В C метка - это начало оператора. Для тела без фигурных скобок
            // собираем ведущие метки и сам оператор в один BlockNode.
            while (IsLabelDefinition())
                block.Statements.Add(ParseLabel());

            if (Current.Value == "{")
            {
                Expect(TokenType.Punctuation, "{");
                block.Statements.AddRange(ParseBlock().Statements);
                return block;
            }

            if (Current.Type == TokenType.Punctuation && Current.Value == ";")
            {
                Advance();
                return block;
            }

            block.Statements.Add(ParseBlockType(Current.Value));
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
        Token label = Expect(TokenType.Identifier);
        Expect(TokenType.Punctuation, ":");
        return new LabelNode(label.Value);
    }

    private ASTNode ParseGoto()
    {
        Expect(TokenType.Keyword, "goto");

        // GNU C: goto *expr; - переход по адресу, вычисленному в выражении.
        if (Current.Type == TokenType.Operator && Current.Value == "*")
        {
            Advance();
            ASTNode target = ParseExpression();
            Expect(TokenType.Punctuation, ";");
            return new ComputedGotoNode(target);
        }

        string label = Expect(TokenType.Identifier).Value;
        Expect(TokenType.Punctuation, ";");
        return new GotoNode(label);
    }

    private IfNode ParseIf()
    {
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

        return new IfNode(condition, thenBlock, elseBlock);
    }

    private WhileNode ParseWhile()
    {
        Expect(TokenType.Keyword, "while");
        Expect(TokenType.Punctuation, "(");
        ASTNode condition = ParseExpression();
        Expect(TokenType.Punctuation, ")");

        var body = ParseBody();
        return new WhileNode(condition, body);
    }

    private ForNode ParseFor()
    {
        Expect(TokenType.Keyword, "for");
        Expect(TokenType.Punctuation, "(");

        ASTNode? init = null;
        if (Current.Value != ";")
        {
            if (IsTypeSpecifier())
            {
                var (type, level, prefixConst, ptrConst) = ParseDeclSpec();
                var (isPointer, pointedType) = DeclaratorShape(type, level);
                string name = Expect(TokenType.Identifier).Value;
                var varNodes = ParseDeclarators(type, name, isPointer, pointedType, prefixConst, ptrConst);

                if (varNodes.Count == 1)
                {
                    init = varNodes[0];
                }
                else
                {
                    var initBlock = new BlockNode();
                    initBlock.Statements.AddRange(varNodes);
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
        return new ForNode(init, condition, increment, body);
    }

    private DoWhileNode ParseDoWhile()
    {
        Expect(TokenType.Keyword, "do");
        var body = ParseBody();

        Expect(TokenType.Keyword, "while");
        Expect(TokenType.Punctuation, "(");
        ASTNode cond = ParseExpression();
        Expect(TokenType.Punctuation, ")");
        Expect(TokenType.Punctuation, ";");

        return new DoWhileNode(body, cond);
    }

    private ReturnNode ParseReturn()
    {
        Expect(TokenType.Keyword, "return");
        ASTNode? value = null;
        if (Current.Value != ";") value = ParseExpression();
        Expect(TokenType.Punctuation, ";");
        return new ReturnNode(value);
    }

    private BreakNode ParseBreak()
    {
        Expect(TokenType.Keyword, "break");
        Expect(TokenType.Punctuation, ";");
        return new BreakNode();
    }

    private ContinueNode ParseContinue()
    {
        Expect(TokenType.Keyword, "continue");
        Expect(TokenType.Punctuation, ";");
        return new ContinueNode();
    }

    private ASTNode ParseStatement()
    {
        ASTNode expr = ParseExpression();
        Expect(TokenType.Punctuation, ";");
        return expr;
    }

    private InlineAsmNode ParseInlineAsm()
    {
        Expect(TokenType.Keyword, "asm");

        var operands = ParseInlineAsmOperands();

        Expect(TokenType.Punctuation, "{");
        string asmCode = ParseInlineAsmBody();
        Expect(TokenType.Punctuation, "}");
        if (Current.Type == TokenType.Punctuation && Current.Value == ";")
            Advance();

        return new InlineAsmNode(asmCode) { Operands = operands };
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
        Token first = Expect(TokenType.Identifier);
        if (!NanasmLanguageDefinition.RegisterMap.TryGetValue(first.Value, out var register))
            return ParseInlineAsmOutputOperand(first);

        ValidateInlineAsmRegister(first, register);
        if (!IsOperator("="))
            return new InlineAsmOperand(register);

        Advance();
        return new InlineAsmOperand(register, ParseAssignment());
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
        => _erRep.Throw(ErrorCode.Parser_UnexpectedToken,
            DiagnosticData.Of(_fileName),
            DiagnosticData.Of(token.Type.AsText),
            DiagnosticData.Of(token.Value),
            DiagnosticData.Of(token.Line),
            DiagnosticData.Of(token.Column));

    private void ValidateInlineAsmRegister(Token token, RegType reg)
    {
        if ((int)reg > (int)RegType.r27)
            _erRep.Throw(ErrorCode.NotSupported,
                DiagnosticData.Of($"inline asm register '{token.Value}'"));
    }
}
