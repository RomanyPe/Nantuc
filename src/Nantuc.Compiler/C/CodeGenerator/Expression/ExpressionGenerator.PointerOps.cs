using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

public partial class ExpressionGenerator
{
    // ============================================================
    // Адрес-оператор (&) и разыменование (*), а также метаданные
    // о pointed-типах.
    //
    // Указатели поддерживаются на любой глубине (*p, **p, ***p...).
    // Тип хранится строкой в C-нотации: "int", "char*", "int**", "S*".
    // Уровень - это число хвостовых '*', поэтому:
    //   * int **p  -> PointedType = "int*", значение p имеет тип "int**"
    //   * *(*p)    -> "int*" = Peel("int**"), *(*p) грузит 8 байт
    //   * **p      -> "int"  = Peel("int*") = 4 байта
    // ============================================================
    private void GenerateAddressOf(AddressOfNode addrOf, RegType targetReg)
    {
        switch (addrOf.Operand)
        {
            case IdentifierNode fid when _functionTable.ContainsKey(fid.Name):
                _asm.EmitLdi(targetReg, $"func_{fid.Name}");
                return;

            case IdentifierNode id:
                string varName = id.Name;
                if (_funcCtx.VarMap.TryGetValue(varName, out var loc))
                {
                    if (loc.IsRegister)
                        _asm.ErrorReporter.Throw(ErrorCode.CodeGen_CannotGetRegisterAddress, DiagnosticData.Of(varName));
                    _asm.EmitLdi(Regs.AddrScratch, (ulong)loc.StackOffset);
                    _asm.EmitAdd(Regs.AddrScratch, RegType.rSP);
                    _asm.EmitMov(targetReg, Regs.AddrScratch);
                    return;
                }
                if (_globalMem.Contains(varName))
                {
                    _asm.EmitLdi(targetReg, GlobalMemoryManager.GetLabel(varName));
                    return;
                }
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable, DiagnosticData.Of(varName));
                return;

            case DereferenceNode deref:
                // &*e == e: адрес объекта, на который указывает e
                GenerateExpression(deref.Operand, targetReg);
                return;

            case ArrayAccessNode arr:
                // &arr[i] / &p[i]
                ComputeArrayAccessAddress(arr, targetReg);
                return;

            case MemberAccessNode member:
                // &obj.f / &p->f
                GenerateMemberAddress(member, targetReg);
                return;
        }

        _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
            DiagnosticData.Of("Address-of supports variables, *expr, array elements and struct fields"));
    }

    private void GenerateDereference(DereferenceNode deref, RegType targetReg)
    {
        GenerateExpression(deref.Operand, targetReg);
        OpCodeSize size = GetPointedSize(deref.Operand);
        _asm.EmitLoadInd(targetReg, targetReg, size);
        _asm.EmitCastToType(targetReg, size, IsPointedSigned(deref.Operand));
    }

    // ------------------------------------------------------------
    // Резолвер pointed-типа (sizeof(*expr) и знаковость *expr).
    // Публичный - чтобы StatementTypeResolver мог делегировать.
    // ------------------------------------------------------------
    public (OpCodeSize size, bool isSigned) ResolvePointedType(ASTNode expr)
    {
        if (!TryResolvePointedType(expr, out string pointedName))
        {
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UnknownPointedType,
                DiagnosticData.Of($"Cannot determine pointed type for dereference of '{expr.NameNode}'"));
            return default;
        }

        // void* разрешаем разыменовывать только для выражений с приведением:
        // *(void*)e - GNU-расширение (байт). `void *v; *v` - ошибка, как раньше:
        // иначе (*f)() для указателя на функцию молча загрузил бы 1 байт кода.
        bool allowVoid = expr is not (IdentifierNode or MemberAccessNode or ArrayAccessNode);
        return ResolveLoadableType(pointedName, allowVoid);
    }

    internal OpCodeSize GetPointedSize(ASTNode expr) => ResolvePointedType(expr).size;
    internal bool IsPointedSigned(ASTNode expr) => ResolvePointedType(expr).isSigned;

    /// <summary>Размер и знаковость значения типа <paramref name="typeName"/> (может быть "int*").</summary>
    private (OpCodeSize size, bool isSigned) ResolveLoadableType(string typeName, bool allowVoid)
    {
        // *(void*)e - GNU extension: работает как byte
        if (typeName == "void")
        {
            if (!allowVoid)
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UnknownPointedType,
                    DiagnosticData.Of("Cannot dereference void pointer"));

            return (OpCodeSize.S8, false);
        }

        // *struct_ptr - не значение: структуру нельзя загрузить одним LOAD
        if (!CodeGenUtils.IsPointerTypeName(typeName) && _structTable.ContainsKey(typeName))
        {
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_DirectStructLoadStore, DiagnosticData.Of(typeName));
            return default;
        }

        return (CodeGenUtils.GetSizeForType(typeName, _asm.ErrorReporter),
                CodeGenUtils.IsSignedType(typeName));
    }

    /// <summary>
    /// Pointed-тип выражения, т.е. тип <c>*expr</c>: "int", "int*", "S".
    /// Именно это значение нужно для выбора размера LOAD/STORE.
    /// </summary>
    internal bool TryResolvePointedType(ASTNode expr, out string pointedName)
    {
        if (!TryResolveExprType(expr, out string valueType) || !CodeGenUtils.IsPointerTypeName(valueType))
        {
            pointedName = "";
            return false;
        }
        pointedName = CodeGenUtils.PeelPointer(valueType);
        return true;
    }

    /// <summary>тип значения выражения: "int", "char*", "int**", "S".</summary>
    internal bool TryResolveExprType(ASTNode expr, out string typeName)
    {
        switch (expr)
        {
            case IdentifierNode id:
                return TryResolveIdentifierType(id.Name, out typeName);

            case DereferenceNode deref:
                // тип(*d) = pointed-тип(d)
                return TryResolvePointedType(deref.Operand, out typeName);

            case AddressOfNode addrOf:
                return TryResolveAddressOfType(addrOf, out typeName);

            case LabelAddressNode:
                // Адрес метки ведёт себя как void* (GNU C: labels as values).
                typeName = "void*";
                return true;

            case CastNode cast:
                typeName = CodeGenUtils.MakePointer(cast.TypeName, cast.PointerLevel);
                return true;

            case NumberNode:
            case StringLiteralNode:
            case UnaryOpNode:
            case SizeofTypeNode:
            case SizeofExprNode:
                return TryResolveSimpleExprType(expr, out typeName);

            case TernaryNode ternary:
                return TryResolveTernaryType(ternary, out typeName);

            default:
                return TryResolveCompositeExprType(expr, out typeName);
        }
    }

    private bool TryResolveSimpleExprType(ASTNode expr, out string typeName)
    {
        switch (expr)
        {
            case NumberNode:
                typeName = "int";
                return true;

            case StringLiteralNode:
                typeName = "char*";              // "..." - адрес char[N]
                return true;

            case SizeofTypeNode or SizeofExprNode:
                typeName = "ulong";
                return true;

            case UnaryOpNode unop when unop.Operator is "-" or "~":
                return TryResolveExprType(unop.Operand, out typeName);

            case UnaryOpNode:
                typeName = "int";
                return true;
        }

        typeName = "";
        return false;
    }

    /// <summary>
    /// Тип результата тернарного оператора: берём тип ветви-ветви,
    /// отдавая предпочтение указателю (как при смешении указателя и 0).
    /// </summary>
    private bool TryResolveTernaryType(TernaryNode ternary, out string typeName)
    {
        bool trueKnown = TryResolveExprType(ternary.WhenTrue, out string trueType);
        bool falseKnown = TryResolveExprType(ternary.WhenFalse, out string falseType);

        if (trueKnown && falseKnown)
        {
            if (CodeGenUtils.IsPointerTypeName(trueType))
            {
                typeName = trueType;
                return true;
            }
            if (CodeGenUtils.IsPointerTypeName(falseType))
            {
                typeName = falseType;
                return true;
            }

            typeName = trueType;
            return true;
        }

        if (trueKnown)
        {
            typeName = trueType;
            return true;
        }
        if (falseKnown)
        {
            typeName = falseType;
            return true;
        }

        typeName = "";
        return false;
    }

    private bool TryResolveCompositeExprType(ASTNode expr, out string typeName)
    {
        switch (expr)
        {
            case BinaryOpNode bin when bin.Operator is "+" or "-":
                return TryResolvePointerArithmeticType(bin, out typeName);

            case ArrayAccessNode arr:
                return TryResolveArrayElementType(arr, out typeName);

            case MemberAccessNode member:
                var (_, _, fieldType) = ResolveMemberAccessType(member);
                typeName = fieldType;
                return true;

            case FunctionCallNode call when _functionTable.TryGetValue(call.Name, out var func):
                typeName = CodeGenUtils.MakePointer(func.ReturnType, func.ReturnIsPointer ? 1 : 0);
                return true;
        }

        typeName = "";
        return false;
    }

    private bool TryResolveAddressOfType(AddressOfNode addrOf, out string typeName)
    {
        // тип(&x) = тип(x) + один уровень
        if (!TryResolveExprType(addrOf.Operand, out string addrTargetType))
        {
            typeName = "";
            return false;
        }
        typeName = CodeGenUtils.MakePointer(addrTargetType, 1);
        return true;
    }

    private bool TryResolvePointerArithmeticType(BinaryOpNode bin, out string typeName)
    {
        // p + i / i + p -> тип p
        if (TryResolveExprType(bin.Left, out typeName) && CodeGenUtils.IsPointerTypeName(typeName))
            return true;
        if (bin.Operator == "+"
            && TryResolveExprType(bin.Right, out typeName)
            && CodeGenUtils.IsPointerTypeName(typeName))
            return true;
        typeName = "";
        return false;
    }

    private bool TryResolveArrayElementType(ArrayAccessNode arr, out string typeName)
    {
        // arr[i] == *(arr + i): тип элемента
        if (!TryResolveArrayContainerType(arr, out string containerType)
            || !CodeGenUtils.IsPointerTypeName(containerType))
        {
            typeName = "";
            return false;
        }
        typeName = CodeGenUtils.PeelPointer(containerType);
        return true;
    }

    private bool TryResolveArrayContainerType(ArrayAccessNode arr, out string containerType)
        => arr.Target != null
            ? TryResolveExprType(arr.Target, out containerType)
            : TryResolveIdentifierType(arr.ArrayName ?? "", out containerType);


    // ------------------------------------------------------------
    // Шаг ++/-- и +=/-= для lvalue.
    // Если значение lvalue само является указателем (например *pp или
    // pp[i] для int **pp), шаг равен sizeof(элемента), а не 1 байту.
    // ------------------------------------------------------------
    internal long GetLValueStepBytes(ASTNode lvalue)
        => TryResolveExprType(lvalue, out string typeName) ? StepForType(typeName) : 1;

    internal long GetIndexedElemStepBytes(string arrayName)
    {
        if (!TryResolveIdentifierType(arrayName, out string containerType)
            || !CodeGenUtils.IsPointerTypeName(containerType))
            return 1;

        return StepForType(CodeGenUtils.PeelPointer(containerType));
    }

    private long StepForType(string typeName)
    {
        if (!CodeGenUtils.IsPointerTypeName(typeName)) return 1;

        string pointee = CodeGenUtils.PeelPointer(typeName);
        if (pointee == "void") return 1;              // void*: шаг 1 байт (GNU)
        return GetTypeSizeBytes(pointee);             // struct-указатель -> размер структуры
    }

    private bool TryResolveIdentifierType(string name, out string typeName)
    {        if (_funcCtx.VarMap.TryGetValue(name, out var loc))
        {
            typeName = BuildValueTypeName(loc.Type, loc.IsPointer, loc.PointedType, loc.IsArray);
            return true;
        }

        if (_globalMem.Contains(name))
        {
            var g = _globalMem.GetInfo(name)!.Value;
            typeName = BuildValueTypeName(g.Type, g.IsPointer, g.PointedType, g.IsArray);
            return true;
        }

        typeName = "";
        return false;
    }

    /// <summary>
    /// Тип значения переменной. У массива значение - указатель на элемент
    /// (array-to-pointer decay), у указателя - базовый тип + (1 + уровень pointed-типа).
    /// </summary>
    private static string BuildValueTypeName(string baseType, bool isPointer, string? pointedType, bool isArray)
    {
        int level = isPointer ? 1 + CodeGenUtils.PointerLevel(pointedType) : 0;
        return CodeGenUtils.MakePointer(baseType, isArray ? level + 1 : level);
    }
}
