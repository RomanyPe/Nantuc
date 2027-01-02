using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator;
using Nantuc.Compiler.C.Lexer;
using Nantuc.Diagnostics;
using System.Collections.Frozen;

namespace Nantuc.Compiler.C.Parser;

public partial class Parser
{
    // ============================================================
    // Типы, деклараторы, объявления переменных.
    // ============================================================

    private bool IsTypeSpecifier()
    {
        if (Current.Type == TokenType.Keyword && Current.Value == "const") return true;
        if (Current.Type == TokenType.Keyword && NantucCLanguageDefinition.BuiltinTypes.Contains(Current.Value)) return true;
        if (Current.Type == TokenType.Identifier && _structNames.Contains(Current.Value)) return true;
        if (Current.Type == TokenType.Keyword && Current.Value == "struct") return true;
        return false;
    }

    /// <summary>
    /// Полная спецификация: [const] type [const] [* [const]]...
    /// Уровень указателя - количество звёзд: int p / int *p / int **p.
    /// </summary>
    private (string type, int pointerLevel, bool prefixConst, bool ptrConst) ParseDeclSpec()
    {
        bool prefixConst = false;
        if (IsConstKeyword())
        {
            prefixConst = true;
            Advance();
        }

        string type = ParseType();

        // int const x  ≡  const int x
        if (IsConstKeyword())
        {
            prefixConst = true;
            Advance();
        }

        int level = 0;
        bool ptrConst = false;

        while (IsStar())
        {
            Advance();
            level++;
            if (IsConstKeyword())
            {
                ptrConst = true;
                Advance();
            }
        }

        return (type, level, prefixConst, ptrConst);
    }

    private bool IsConstKeyword()
        => Current.Type == TokenType.Keyword && Current.Value == "const";

    private bool IsStar()
        => Current.Type == TokenType.Operator && Current.Value == "*";

    /// <summary>Съедает последовательность '*' (с необязательными const) и возвращает уровень.</summary>
    private int ParsePointerStars()
    {
        int level = 0;
        while (IsStar())
        {
            level++;
            Advance();
            if (IsConstKeyword()) Advance();
        }
        return level;
    }

    /// <summary>
    /// Форма декларатора по уровню указателя:
    /// int *p  -> (true, "int");  int **p -> (true, "int*").
    /// </summary>
    private static (bool isPointer, string? pointedType) DeclaratorShape(string type, int level)
        => level <= 0 ? (false, null) : (true, CodeGenUtils.MakePointer(type, level - 1));

    private string ParseType()
    {
        if (Current.Type == TokenType.Keyword && Current.Value == "struct")
        {
            Advance();
            string name = Expect(TokenType.Identifier).Value;
            if (!_structNames.Contains(name))
                _erRep.Throw(ErrorCode.Parser_UnknownType,
                    DiagnosticData.Of(_fileName), 
                    DiagnosticData.Of(name));

            return name;
        }
        if (Current.Type == TokenType.Identifier && _structNames.Contains(Current.Value))
            return Expect(TokenType.Identifier).Value;
        return Expect(TokenType.Keyword).Value;
    }

    private FunctionNode ParseFunction(string returnType, string name, bool isReturnPointer)
    {
        Expect(TokenType.Punctuation, "(");
        var parameters = new List<ParameterNode>();

        if (Current.Value != ")")
        {
            while (true)
            {
                int parameterStart = _position;
                var (paramType, paramLevel, paramPrefixConst, paramPtrConst) = ParseDeclSpec();
                var (paramIsPtr, paramPointed) = DeclaratorShape(paramType, paramLevel);
                string paramName = Expect(TokenType.Identifier).Value;

                parameters.Add(WithSpan(new ParameterNode(paramType, paramName)
                {
                    IsPointer = paramIsPtr,
                    PointedType = paramPointed,
                    IsConst = paramIsPtr ? paramPtrConst : paramPrefixConst,
                    IsPointedConst = paramIsPtr && paramPrefixConst,
                }, parameterStart));

                if (Current.Value != ",") break;
                Expect(TokenType.Punctuation, ",");
            }
        }

        Expect(TokenType.Punctuation, ")");
        int bodyStart = _position;
        Expect(TokenType.Punctuation, "{");
        var body = ParseBlock();
        body.SourceSpan = SpanFromPositions(bodyStart, _position);

        return new FunctionNode(name, returnType, body)
        {
            Parameters = parameters,
            ReturnIsPointer = isReturnPointer,
        };
    }

    private List<VariableNode> ParseDeclarators(
        string type, string firstName,
        bool firstIsPointer, string? firstPointedType,
        bool firstPrefixConst, bool firstPtrConst, int declarationStart)
    {
        var result = new List<VariableNode>
        {
            ParseVariableTail(type, firstName, firstIsPointer, firstPointedType,
                              firstPrefixConst, firstPtrConst, declarationStart),
        };

        while (Current.Type == TokenType.Punctuation && Current.Value == ",")
        {
            Advance();
            int declaratorStart = _position;

            int level = 0;
            bool ptrConst = false;

            while (IsStar())
            {
                level++;
                Advance();
                if (IsConstKeyword())
                {
                    ptrConst = true;
                    Advance();
                }
            }

            string name = Expect(TokenType.Identifier).Value;
            var (isPtr, pointed) = DeclaratorShape(type, level);
            // prefixConst применяется к каждому декларатору: const int *a, b; -> b тоже const
            result.Add(ParseVariableTail(type, name, isPtr, pointed, firstPrefixConst, ptrConst, declaratorStart));
        }
        return result;
    }

    private VariableNode ParseVariableTail(
        string type, string name, bool isPointer, string? pointedType,
        bool prefixConst, bool ptrConst, int start)
    {
        if (Current.Type == TokenType.Punctuation && Current.Value == "[")
            return ParseArrayVariableTail(type, name, isPointer, pointedType, prefixConst, ptrConst, start);
        return ParseScalarVariableTail(type, name, isPointer, pointedType, prefixConst, ptrConst, start);
    }

    private VariableNode ParseArrayVariableTail(
        string type, string name, bool isPointer, string? pointedType,
        bool prefixConst, bool ptrConst, int start)
    {
        Expect(TokenType.Punctuation, "[");
        int size = -1;
        if (Current.Type == TokenType.Number)
        {
            size = int.Parse(Current.Value);
            Advance();
        }
        Expect(TokenType.Punctuation, "]");

        var varNode = new VariableNode(type, name)
        {
            IsArray = true,
            ArraySize = size < 0 ? 0 : size,
            IsPointer = isPointer,
            PointedType = pointedType,
            IsConst = ptrConst,             // int * const arr[] - экзотика
            IsPointedConst = prefixConst,   // const int arr[] -> элементы неизменяемы
        };

        if (Current.Type == TokenType.Operator && Current.Value == "=")
        {
            Expect(TokenType.Operator, "=");
            ParseArrayInitializer(varNode, type, name, size);
        }
        else if (size < 0)
        {
            // int arr[]; без инициализатора - размер неизвестен
            _erRep.Throw(ErrorCode.Parser_ArraySizeNotConstant,
                DiagnosticData.Of(_fileName),
                DiagnosticData.Of(name));
        }

        return WithSpan(varNode, start);
    }

    private void ParseArrayInitializer(VariableNode varNode, string type, string name, int size)
    {
        // char s[] = "..." - строковый литерал
        if (type == "char" && Current.Type == TokenType.String)
        {
            var initList = ParseStringToNodes(Current.Value, Current.SourceSpan);
            Advance();
            varNode.ArrayInitializer = initList;

            if (size < 0) varNode.ArraySize = initList.Count;
            else if (initList.Count > size)
                _erRep.Throw(ErrorCode.Parser_InvalidAssignment,
                    DiagnosticData.Of(_fileName),
                    DiagnosticData.Of(name)); return;
        }

        Expect(TokenType.Punctuation, "{");
        List<ASTNode> list = [];
        if (Current.Value != "}")
        {
            while (true)
            {
                list.Add(ParseAssignment());
                if (Current.Value != ",") break;
                Expect(TokenType.Punctuation, ",");
            }
        }
        Expect(TokenType.Punctuation, "}");

        varNode.ArrayInitializer = list;
        if (size < 0) varNode.ArraySize = list.Count;               // int arr[] = {...}
        else if (list.Count > size)
            _erRep.Throw(ErrorCode.Parser_InvalidAssignment,
                DiagnosticData.Of(_fileName),
                DiagnosticData.Of(name)); DiagnosticData.Of(name); // слишком много инициализаторов
    }

    private VariableNode ParseScalarVariableTail(
        string type, string name, bool isPointer, string? pointedType,
        bool prefixConst, bool ptrConst, int start)
    {
        ASTNode? initializer = null;
        if (Current.Type == TokenType.Operator && Current.Value == "=")
        {
            Expect(TokenType.Operator, "=");
            initializer = ParseAssignment();
        }

        return WithSpan(new VariableNode(type, name, initializer)
        {
            IsPointer = isPointer,
            PointedType = pointedType,
            IsConst = isPointer ? ptrConst : prefixConst,
            IsPointedConst = isPointer && prefixConst,
        }, start);
    }
}
