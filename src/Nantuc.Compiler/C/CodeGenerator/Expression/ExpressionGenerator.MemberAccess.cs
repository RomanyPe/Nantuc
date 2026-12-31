using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

public partial class ExpressionGenerator
{
    // ============================================================
    // Доступ к полям структур: obj.f, ptr->f, arr[i].f, a.b.c
    // ============================================================

    public void GenerateMemberAddress(MemberAccessNode node, RegType targetReg)
    {
        // 1) база
        switch (node.Object)
        {
            case IdentifierNode identifier:
                if (node.IsArrow) _varAccessor.LoadToRegister(identifier.Name, targetReg);
                else _varAccessor.LoadAddressToRegister(identifier.Name, targetReg);
                break;

            case MemberAccessNode inner:
                if (node.IsArrow) GenerateMemberAccess(inner, targetReg);  // value: сам указатель
                else GenerateMemberAddress(inner, targetReg); // address
                break;
            case ArrayAccessNode arrAcc:
                ComputeArrayAccessAddress(arrAcc, targetReg);
                // arr[i]->f: элемент массива - указатель, загружаем его значение
                if (node.IsArrow)
                    _asm.EmitLoadInd(targetReg, targetReg, OpCodeSize.S64);
                break;
            case DereferenceNode deref:
                // (*p).f  -> базовый адрес = p
                // (*pp)->f -> *pp уже указатель, его значение и есть адрес
                if (node.IsArrow) GenerateExpression(node.Object, targetReg);
                else GenerateExpression(deref.Operand, targetReg);
                break;
            default: GenerateExpression(node.Object, targetReg); break;
        }

        // 2) + offset поля
        var (_, field, _) = ResolveMemberAccessType(node);
        if (field.Offset > 0)
        {
            _asm.EmitLdi(Regs.AddrScratch, (ulong)field.Offset);
            _asm.EmitAdd(targetReg, Regs.AddrScratch);
        }
    }

    private void GenerateMemberAccess(MemberAccessNode node, RegType targetReg)
    {
        var (_, field, _) = ResolveMemberAccessType(node);
        GenerateMemberAddress(node, targetReg);

        // Поле-массив в выражении распадается в указатель на первый элемент.
        if (field.IsArray) return;

        OpCodeSize fieldSize = CodeGenUtils.GetSizeForType(field.ValueType, _asm.ErrorReporter);
        _asm.EmitLoadInd(targetReg, targetReg, fieldSize);
        _asm.EmitCastToType(targetReg, fieldSize, CodeGenUtils.IsSignedType(field.ValueType));
    }

    private string? ResolveIdentifierStructType(string name)
    {
        if (_funcCtx.VarMap.TryGetValue(name, out var loc))
        {
            if (loc.StructTypeName != null) return loc.StructTypeName;
            if (loc.IsPointer && loc.PointedType != null && _structTable.ContainsKey(loc.PointedType))
                return loc.PointedType;
        }
        else if (_globalMem.Contains(name))
        {
            var g = _globalMem.GetInfo(name)!.Value;
            if (_structTable.ContainsKey(g.Type)) return g.Type;
            if (g.IsPointer && g.PointedType != null && _structTable.ContainsKey(g.PointedType))
                return g.PointedType;
        }
        _asm.ErrorReporter.Throw(ErrorCode.CodeGen_NonStructAccess, DiagnosticData.Of(name));
        return null;
    }

    private (StructLayout layout, FieldInfo field, string fieldType) ResolveMemberAccessType(MemberAccessNode node)
    {
        string? structType = node.Object switch
        {
            IdentifierNode id => ResolveIdentifierStructType(id.Name),
            MemberAccessNode inner => PeelForArrow(ResolveMemberAccessType(inner).fieldType, node.IsArrow),
            ArrayAccessNode arrAcc => TryInferStructTypeFromPointerExpr(arrAcc),
            DereferenceNode => TryInferStructTypeFromPointerExpr(node.Object),
            BinaryOpNode bin when bin.Operator == "+" || bin.Operator == "-" =>
                TryInferStructTypeFromPointerExpr(bin) ?? _asm.ErrorReporter.Throw<string>(
                    ErrorCode.CodeGen_UnknownStructType, DiagnosticData.Of("Cannot determine struct type from pointer arithmetic")),
            TernaryNode ternary => TryInferStructTypeFromPointerExpr(ternary),
            _ => null,
        };

        if (structType == null)
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UnknownStructType,
                DiagnosticData.Of("Cannot determine struct type for member access"));

        if (!_structTable.TryGetValue(structType, out var layout))
            _asm.ErrorReporter.Throw(ErrorCode.NotImplemented, DiagnosticData.Of(structType));

        var field = layout.GetField(node.FieldName)
            ?? _asm.ErrorReporter.Throw<FieldInfo>(ErrorCode.CodeGen_UnknownField, 
            DiagnosticData.Of(node.FieldName), 
            DiagnosticData.Of(structType));

        // Значение поля-массива в выражении - указатель на его элемент.
        string valueType = field.IsArray
            ? CodeGenUtils.MakePointer(field.ValueType, 1)
            : field.ValueType;
        return (layout, field, valueType);
    }

    /// <summary>
    /// Определяет имя структуры по выражению-указателю (или значению структуры):
    /// p, *p, arr + i, &amp;s, (**pp) - снимаем все уровни указателя.
    /// </summary>
    public string? TryInferStructTypeFromPointerExpr(ASTNode expr)
    {
        if (!TryResolveExprType(expr, out string typeName)) return null;

        while (CodeGenUtils.IsPointerTypeName(typeName))
            typeName = CodeGenUtils.PeelPointer(typeName);

        return _structTable.ContainsKey(typeName) ? typeName : null;
    }

    public string? ResolveArrayStructType(string arrayName)
    {
        if (_funcCtx.VarMap.TryGetValue(arrayName, out var loc))
        {
            if (loc.IsPointer && loc.PointedType != null && _structTable.ContainsKey(loc.PointedType))
                return loc.PointedType;
            if (loc.StructTypeName != null) return loc.StructTypeName;
        }
        else if (_globalMem.Contains(arrayName))
        {
            var g = _globalMem.GetInfo(arrayName)!.Value;
            if (g.IsPointer && g.PointedType != null && _structTable.ContainsKey(g.PointedType))
                return g.PointedType;
            if (_structTable.ContainsKey(g.Type)) return g.Type;
        }
        _asm.ErrorReporter.Throw(ErrorCode.CodeGen_NonIndexableType, DiagnosticData.Of(arrayName));
        return null;
    }

    private long GetMemberTypeSize(MemberAccessNode mem)
    {
        var (_, field, _) = ResolveMemberAccessType(mem);
        if (field.IsArray) return field.Size;
        return GetTypeSizeBytes(field.ValueType);
    }
}
