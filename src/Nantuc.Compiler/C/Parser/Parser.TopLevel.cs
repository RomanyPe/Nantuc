using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;
using Nantuc.Compiler.C.Lexer;

namespace Nantuc.Compiler.C.Parser;

public partial class Parser
{
    // ============================================================
    // Верхний уровень: struct, #include, extern, глобальные
    // переменные и определения функций.
    // ============================================================
    private void ParseTopLevelItem(ProgramNode program)
    {
        if (IsStructDeclaration())
        {
            program.StructNodes.Add(ParseStructDeclaration());
            return;
        }

        if (Current.Type == TokenType.Operator && Current.Value == "#")
        {
            ParseIncludeDirective(program);
            return;
        }

        if (Current.Type == TokenType.Keyword && Current.Value == "extern")
        {
            ParseExternDeclaration(program);
            return;
        }

        if (IsTypeSpecifier())
        {
            ParseGlobalOrFunctionDeclaration(program);
            return;
        }

        _erRep.Throw(ErrorCode.Parser_UnexpectedToken,
            DiagnosticData.Of(_fileName),
            DiagnosticData.Of(Current.Type.AsText),
            DiagnosticData.Of(Current.Value),
            DiagnosticData.Of(Current.Line),
            DiagnosticData.Of(Current.Column));
    }

    private bool IsStructDeclaration()
        => Current.Type == TokenType.Keyword && Current.Value == "struct"
           && _position + 2 < _tokens.Count
           && _tokens[_position + 2].Type == TokenType.Punctuation
           && _tokens[_position + 2].Value == "{";

    private StructDeclNode ParseStructDeclaration()
    {
        Advance();                                         // "struct"
        string name = Expect(TokenType.Identifier).Value;
        _structNames.Add(name);

        Expect(TokenType.Punctuation, "{");
        var fields = new List<StructField>();
        while (Current.Value != "}")
        {
            var (ftype, flevel, fprefixConst, fptrConst) = ParseDeclSpec();
            var (isPtr, pointedType) = DeclaratorShape(ftype, flevel);
            string fname = Expect(TokenType.Identifier).Value;

            int arraySize = 0;
            if (Current.Type == TokenType.Punctuation && Current.Value == "[")
            {
                Advance();
                if (Current.Type != TokenType.Number)
                    _erRep.Throw(ErrorCode.Parser_ArraySizeNotConstant,
                        DiagnosticData.Of(_fileName),
                        DiagnosticData.Of(fname));
                arraySize = int.Parse(Current.Value);
                Advance();
                Expect(TokenType.Punctuation, "]");

                if (arraySize <= 0)
                    _erRep.Throw(ErrorCode.Parser_ArraySizeNotConstant,
                        DiagnosticData.Of(_fileName),
                        DiagnosticData.Of(fname));
            }

            fields.Add(new StructField(
                Type: ftype,
                Name: fname,
                PointerLevel: flevel,
                IsConst: isPtr ? fptrConst : fprefixConst,
                IsPointedConst: isPtr && fprefixConst,
                PointedType: pointedType,
                ArraySize: arraySize));

            Expect(TokenType.Punctuation, ";");
        }
        Expect(TokenType.Punctuation, "}");
        if (Current.Value == ";") Advance();
        return new StructDeclNode(name, fields);
    }

    private void ParseIncludeDirective(ProgramNode program)
    {
        Expect(TokenType.Operator, "#");
        string directive = Expect(TokenType.Identifier).Value;
        if (directive != "include")
            _erRep.Throw(ErrorCode.Parser_UnknownDirective,
                DiagnosticData.Of(_fileName),
                DiagnosticData.Of(directive));

        string filePath = Expect(TokenType.String).Value.Trim('"');
        program.IncludesList.Add(filePath);
    }

    private void ParseExternDeclaration(ProgramNode program)
    {
        Advance();                                            // "extern"

        var (type, level, _, _) = ParseDeclSpec();

        string name = Expect(TokenType.Identifier).Value;

        if (Current.Value == "(")
        {
            program.FunctionNodes.Add(ParseExternFunction(name, type, level > 0));
            return;
        }

        // extern-переменная: пока пропускаем до ';'.
        // TODO: зарегистрировать как VariableNode с (prefixConst, ptrConst, isPointer),
        //       когда решим, что extern-переменные должны попадать в GlobalMemoryManager.
        while (Current.Value != ";") Advance();
        Advance();
    }

    private FunctionNode ParseExternFunction(string name, string returnType, bool returnIsPointer)
    {
        Expect(TokenType.Punctuation, "(");
        var parameters = new List<ParameterNode>();

        if (Current.Value != ")")
        {
            while (true)
            {
                var (paramType, paramLevel, paramPrefixConst, paramPtrConst) = ParseDeclSpec();
                var (paramIsPtr, paramPointed) = DeclaratorShape(paramType, paramLevel);
                string paramName = Expect(TokenType.Identifier).Value;

                parameters.Add(new ParameterNode(paramType, paramName)
                {
                    IsPointer = paramIsPtr,
                    PointedType = paramPointed,
                    IsConst = paramIsPtr ? paramPtrConst : paramPrefixConst,
                    IsPointedConst = paramIsPtr && paramPrefixConst,
                });

                if (Current.Value != ",") break;
                Expect(TokenType.Punctuation, ",");
            }
        }

        Expect(TokenType.Punctuation, ")");
        Expect(TokenType.Punctuation, ";");

        return new FunctionNode(name, returnType, null!)
        {
            IsExternal = true,
            Parameters = parameters,
            ReturnIsPointer = returnIsPointer,
        };
    }
    private void ParseGlobalOrFunctionDeclaration(ProgramNode program)
    {
        var (type, level, prefixConst, ptrConst) = ParseDeclSpec();
        var (isPointer, pointedType) = DeclaratorShape(type, level);
        string name = Expect(TokenType.Identifier).Value;

        if (Current.Type == TokenType.Punctuation && Current.Value == "(")
        {
            program.FunctionNodes.Add(ParseFunction(type, name, isPointer));
            return;
        }

        var varNodes = ParseDeclarators(type, name, isPointer, pointedType, prefixConst, ptrConst);
        program.GlobalVarNodes.AddRange(varNodes);
        Expect(TokenType.Punctuation, ";");
    }
}
