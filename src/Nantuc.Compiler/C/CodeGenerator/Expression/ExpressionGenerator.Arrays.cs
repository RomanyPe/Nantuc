using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

public partial class ExpressionGenerator
{
    // ============================================================
    // Индексация массивов и указателей: arr[i] / p[i]
    // ============================================================

    // ---------- Чтение ----------
    public void LoadArrayElementToR0(string arrayName, ASTNode indexExpr, RegType targetReg)
    {
        if (_funcCtx.VarMap.TryGetValue(arrayName, out var loc))
        {
            if (loc.IsArray) LoadArrayElementFromLocal(loc, indexExpr, targetReg);
            else if (loc.IsPointer) LoadPointerElementToR0(arrayName, loc, indexExpr, targetReg);
            else _asm.ErrorReporter.Throw(ErrorCode.CodeGen_NonIndexableType, DiagnosticData.Of(arrayName));
        }
        else if (_globalMem.Contains(arrayName))
        {
            var g = _globalMem.GetInfo(arrayName)!.Value;
            if (g.IsArray) LoadArrayElementFromGlobal(g, arrayName, indexExpr, targetReg);
            else if (g.IsPointer) LoadPointerElementToR0(arrayName, null, indexExpr, targetReg);
            else _asm.ErrorReporter.Throw(ErrorCode.CodeGen_NonIndexableType, DiagnosticData.Of(arrayName));
        }
        else _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable, DiagnosticData.Of(arrayName));
    }

    private void LoadArrayElementFromLocal(VarLocation loc, ASTNode indexExpr, RegType targetReg)
    {
        if (loc.IsArray && loc.StructTypeName != null)
            _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                DiagnosticData.Of("Cannot load struct value from array element (use member access)"));

        OpCodeSize typeSize = loc.TypeSize;
        GenerateExpression(indexExpr, targetReg);
        if (typeSize != OpCodeSize.S8)
            _asm.EmitMultiplyByConstant(targetReg, CodeGenUtils.GetSizeInBytes(typeSize, _asm.ErrorReporter), Regs.AddrScratch);

        _asm.EmitLdi(Regs.AddrScratch, (ulong)loc.StackOffset);
        _asm.EmitAdd(Regs.AddrScratch, RegType.rSP);
        _asm.EmitAdd(Regs.AddrScratch, targetReg);
        _asm.EmitLoadInd(targetReg, Regs.AddrScratch, typeSize);
        _asm.EmitCastToType(targetReg, typeSize, loc.IsSigned);
    }

    private void LoadArrayElementFromGlobal(GlobalInfo gInfo, string arrayName, ASTNode indexExpr, RegType targetReg)
    {
        OpCodeSize typeSize = gInfo.IsPointer ? OpCodeSize.S64
                            : CodeGenUtils.GetSizeForType(gInfo.Type, _asm.ErrorReporter);
        bool signed = !gInfo.IsPointer && gInfo.IsSigned;

        GenerateExpression(indexExpr, targetReg);
        if (typeSize != OpCodeSize.S8)
            _asm.EmitMultiplyByConstant(targetReg, CodeGenUtils.GetSizeInBytes(typeSize, _asm.ErrorReporter), Regs.AddrScratch);

        _asm.EmitLdi(Regs.AddrScratch, GlobalMemoryManager.GetLabel(arrayName));
        _asm.EmitAdd(Regs.AddrScratch, targetReg);
        _asm.EmitLoadInd(targetReg, Regs.AddrScratch, typeSize);
        _asm.EmitCastToType(targetReg, typeSize, signed);
    }

    private void LoadPointerElementToR0(string pointerName, VarLocation? loc, ASTNode indexExpr, RegType targetReg)
    {
        OpCodeSize pointedSize;
        bool signed;
        if (loc != null)
        {
            pointedSize = CodeGenUtils.GetSizeForType(loc.PointedType!, _asm.ErrorReporter);
            signed = CodeGenUtils.IsSignedType(loc.PointedType!);
        }
        else if (_globalMem.Contains(pointerName))
        {
            var g = _globalMem.GetInfo(pointerName)!.Value;
            pointedSize = CodeGenUtils.GetSizeForType(g.PointedType!, _asm.ErrorReporter);
            signed = CodeGenUtils.IsSignedType(g.PointedType!);
        }
        else
        {
            pointedSize = CodeGenUtils.GetSizeForType("int", _asm.ErrorReporter);
            signed = false;
        }

        RegType idxReg = (targetReg != Regs.Scratch2) ? Regs.Scratch2 : Regs.Scratch3;
        GenerateExpression(indexExpr, idxReg);
        _varAccessor.LoadToRegister(pointerName, targetReg);
        if (pointedSize != OpCodeSize.S8)
            _asm.EmitMultiplyByConstant(idxReg, CodeGenUtils.GetSizeInBytes(pointedSize, _asm.ErrorReporter), Regs.AddrScratch);
        _asm.EmitAdd(targetReg, idxReg);
        _asm.EmitLoadInd(targetReg, targetReg, pointedSize);
        _asm.EmitCastToType(targetReg, pointedSize, signed);
    }

    // ---------- Запись ----------
    public void StoreR0ToArrayElement(string arrayName, ASTNode indexExpr)
    {
        int slot = SaveRegToStack(Regs.Scratch0);

        if (_funcCtx.VarMap.TryGetValue(arrayName, out var loc))
        {
            if (loc.IsArray) StoreArrayElementToLocal(loc, indexExpr, slot);
            else if (loc.IsPointer) StorePointerElement(arrayName, loc, indexExpr, slot);
            else _asm.ErrorReporter.Throw(ErrorCode.CodeGen_NonIndexableType, DiagnosticData.Of(arrayName));
        }
        else if (_globalMem.Contains(arrayName))
        {
            var g = _globalMem.GetInfo(arrayName)!.Value;
            if (g.IsArray) StoreArrayElementToGlobal(g, arrayName, indexExpr, slot);
            else if (g.IsPointer) StorePointerElement(arrayName, null, indexExpr, slot);
            else _asm.ErrorReporter.Throw(ErrorCode.CodeGen_NonIndexableType, DiagnosticData.Of(arrayName));
        }
        else _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable, DiagnosticData.Of(arrayName));

        ReleaseSaveSlot();
    }

    private void StoreArrayElementToLocal(VarLocation loc, ASTNode indexExpr, int slot)
    {
        OpCodeSize typeSize = loc.TypeSize;

        GenerateExpression(indexExpr, Regs.Scratch0);
        if (typeSize != OpCodeSize.S8)
            _asm.EmitMultiplyByConstant(Regs.Scratch0, CodeGenUtils.GetSizeInBytes(typeSize, _asm.ErrorReporter), Regs.AddrScratch);

        _asm.EmitLdi(Regs.AddrScratch, (ulong)loc.StackOffset);
        _asm.EmitAdd(Regs.AddrScratch, RegType.rSP);
        _asm.EmitAdd(Regs.AddrScratch, Regs.Scratch0);

        _asm.EmitLdi(Regs.Scratch3, (ulong)slot);
        _asm.EmitAdd(Regs.Scratch3, RegType.rSP);
        _asm.EmitLoadInd(Regs.Scratch1, Regs.Scratch3, OpCodeSize.S64);

        _asm.EmitStoreInd(Regs.Scratch1, Regs.AddrScratch, typeSize);
    }

    private void StoreArrayElementToGlobal(GlobalInfo gInfo, string arrayName, ASTNode indexExpr, int slot)
    {
        OpCodeSize typeSize = gInfo.IsPointer ? OpCodeSize.S64
                            : CodeGenUtils.GetSizeForType(gInfo.Type, _asm.ErrorReporter);

        GenerateExpression(indexExpr, Regs.Scratch0);
        if (typeSize != OpCodeSize.S8)
            _asm.EmitMultiplyByConstant(Regs.Scratch0, CodeGenUtils.GetSizeInBytes(typeSize, _asm.ErrorReporter), Regs.AddrScratch);

        _asm.EmitLdi(Regs.AddrScratch, GlobalMemoryManager.GetLabel(arrayName));
        _asm.EmitAdd(Regs.AddrScratch, Regs.Scratch0);

        _asm.EmitLdi(Regs.Scratch3, (ulong)slot);
        _asm.EmitAdd(Regs.Scratch3, RegType.rSP);
        _asm.EmitLoadInd(Regs.Scratch1, Regs.Scratch3, OpCodeSize.S64);

        _asm.EmitStoreInd(Regs.Scratch1, Regs.AddrScratch, typeSize);
    }

    private void StorePointerElement(string pointerName, VarLocation? loc, ASTNode indexExpr, int slot)
    {
        OpCodeSize pointedSize;
        if (loc != null)
            pointedSize = CodeGenUtils.GetSizeForType(loc.PointedType!, _asm.ErrorReporter);
        else if (_globalMem.Contains(pointerName))
            pointedSize = CodeGenUtils.GetSizeForType(_globalMem.GetInfo(pointerName)!.Value.PointedType!, _asm.ErrorReporter);
        else
            pointedSize = CodeGenUtils.GetSizeForType("int", _asm.ErrorReporter);

        GenerateExpression(indexExpr, Regs.Scratch2);
        _varAccessor.LoadToRegister(pointerName, Regs.Scratch0);
        if (pointedSize != OpCodeSize.S8)
            _asm.EmitMultiplyByConstant(Regs.Scratch2, CodeGenUtils.GetSizeInBytes(pointedSize, _asm.ErrorReporter), Regs.AddrScratch);
        _asm.EmitAdd(Regs.Scratch0, Regs.Scratch2);

        _asm.EmitLdi(Regs.Scratch3, (ulong)slot);
        _asm.EmitAdd(Regs.Scratch3, RegType.rSP);
        _asm.EmitLoadInd(Regs.Scratch1, Regs.Scratch3, OpCodeSize.S64);

        _asm.EmitStoreInd(Regs.Scratch1, Regs.Scratch0, pointedSize);
    }

    // ---------- Адрес ----------
    /// <summary>
    /// Вычисляет адрес arr[index] (или p[index] для указателя) и кладёт в addrReg.
    /// addrReg не должен быть Scratch0 - Scratch0 используется как scratch для индекса.
    /// </summary>
    internal void ComputeArrayElementAddress(string arrayName, ASTNode indexExpr, RegType addrReg)
    {
        RegType indexReg = PickIndexReg(addrReg);

        if (_funcCtx.VarMap.TryGetValue(arrayName, out var loc))
        {
            int elemBytes = GetArrayElemBytes(loc);
            GenerateExpression(indexExpr, indexReg);
            if (elemBytes > 1) _asm.EmitMultiplyByConstant(indexReg, elemBytes, Regs.AddrScratch);
            int slot = SaveRegToStack(indexReg);

            if (loc.IsArray)
            {
                _asm.EmitLdi(addrReg, (ulong)loc.StackOffset);
                _asm.EmitAdd(addrReg, RegType.rSP);
            }
            else _varAccessor.LoadToRegister(arrayName, addrReg);

            RestoreRegFromStack(slot, indexReg);
            _asm.EmitAdd(addrReg, indexReg);
            return;
        }

        if (_globalMem.Contains(arrayName))
        {
            var g = _globalMem.GetInfo(arrayName)!.Value;
            int elemBytes = GetArrayElemBytes(g);
            GenerateExpression(indexExpr, indexReg);
            if (elemBytes > 1) _asm.EmitMultiplyByConstant(indexReg, elemBytes, Regs.AddrScratch);
            int slot = SaveRegToStack(indexReg);

            if (g.IsArray) _asm.EmitLdi(addrReg, GlobalMemoryManager.GetLabel(arrayName));
            else _varAccessor.LoadToRegister(arrayName, addrReg);

            RestoreRegFromStack(slot, indexReg);
            _asm.EmitAdd(addrReg, indexReg);
            return;
        }

        _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable, DiagnosticData.Of(arrayName));
    }

    private RegType PickIndexReg(RegType addrReg)
    {
        if (addrReg != Regs.Scratch0) return Regs.Scratch0;
        if (addrReg != Regs.Scratch1) return Regs.Scratch1;
        return Regs.Scratch2;
    }

    // ---------- Обобщённая индексация выражений ----------
    /// <summary>
    /// Чтение элемента массива/указателя. Для простого <c>arr[i]</c>
    /// используется старая быстрая ветка, для <c>obj.field[i]</c> и
    /// цепочек индексации - обобщённая.
    /// </summary>
    internal void LoadArrayElement(ArrayAccessNode arr, RegType targetReg)
    {
        if (arr.Target == null)
        {
            LoadArrayElementToR0(arr.ArrayName!, arr.Index, targetReg);
            return;
        }

        string elemType = ResolveArrayElementType(arr);
        if (_structTable.ContainsKey(elemType))
            _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                DiagnosticData.Of("Cannot load struct value from array element (use member access)"));

        OpCodeSize typeSize = CodeGenUtils.GetSizeForType(elemType, _asm.ErrorReporter);
        bool signed = CodeGenUtils.IsSignedType(elemType);

        ComputeArrayAccessAddress(arr, targetReg);
        _asm.EmitLoadInd(targetReg, targetReg, typeSize);
        _asm.EmitCastToType(targetReg, typeSize, signed);
    }

    /// <summary>Запись значения из Scratch0 в элемент массива/указателя.</summary>
    internal void StoreR0ToArrayAccess(ArrayAccessNode arr)
    {
        if (arr.Target == null)
        {
            StoreR0ToArrayElement(arr.ArrayName!, arr.Index);
            return;
        }

        string elemType = ResolveArrayElementType(arr);
        if (_structTable.ContainsKey(elemType))
            _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                DiagnosticData.Of("Cannot store struct value to array element"));

        OpCodeSize size = CodeGenUtils.GetSizeForType(elemType, _asm.ErrorReporter);

        int valueSlot = SaveRegToStack(Regs.Scratch0);
        ComputeArrayAccessAddress(arr, Regs.Scratch1);
        int addrSlot = SaveRegToStack(Regs.Scratch1);
        RestoreRegFromStack(addrSlot, Regs.Scratch2);
        RestoreRegFromStack(valueSlot, Regs.Scratch0);
        _asm.EmitStoreInd(Regs.Scratch0, Regs.Scratch2, size);
    }

    /// <summary>
    /// Адрес элемента arr[index] для любой формы ArrayAccessNode:
    /// именованной arr[i] или индексации выражения obj.field[i] / a[i][j].
    /// </summary>
    internal void ComputeArrayAccessAddress(ArrayAccessNode arr, RegType addrReg)
    {
        if (arr.Target == null)
        {
            ComputeArrayElementAddress(arr.ArrayName!, arr.Index, addrReg);
            return;
        }

        if (!TryResolveExprType(arr.Target, out string containerType)
            || !CodeGenUtils.IsPointerTypeName(containerType))
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_NonIndexableType,
                DiagnosticData.Of(arr.Target.NameNode));

        string elemType = CodeGenUtils.PeelPointer(containerType);
        int elemBytes = (int)GetTypeSizeBytes(elemType);

        RegType indexReg = PickIndexReg(addrReg);
        GenerateExpression(arr.Index, indexReg);
        if (elemBytes > 1) _asm.EmitMultiplyByConstant(indexReg, elemBytes, Regs.AddrScratch);
        int slot = SaveRegToStack(indexReg);

        GenerateExpression(arr.Target, addrReg);

        RestoreRegFromStack(slot, indexReg);
        _asm.EmitAdd(addrReg, indexReg);
    }

    internal OpCodeSize GetArrayAccessElemSize(ArrayAccessNode arr)
        => CodeGenUtils.GetSizeForType(ResolveArrayElementType(arr), _asm.ErrorReporter);

    internal bool IsArrayAccessElemSigned(ArrayAccessNode arr)
        => CodeGenUtils.IsSignedType(ResolveArrayElementType(arr));

    internal long GetArrayAccessElemSizeBytes(ArrayAccessNode arr)
        => GetTypeSizeBytes(ResolveArrayElementType(arr));

    internal long GetArrayAccessElemStepBytes(ArrayAccessNode arr)
        => StepForType(ResolveArrayElementType(arr));

    internal bool IsArrayAccessElementConst(ArrayAccessNode arr)
    {
        if (arr.Target == null)
            return _varAccessor.IsPointedConst(arr.ArrayName ?? "");

        if (arr.Target is MemberAccessNode member)
        {
            var (_, field, _) = ResolveMemberAccessType(member);
            return field.IsConst || field.IsPointedConst;
        }

        if (arr.Target is ArrayAccessNode inner)
            return IsArrayAccessElementConst(inner);

        return false;
    }

    private string ResolveArrayElementType(ArrayAccessNode arr)
    {
        if (!TryResolveExprType(arr, out string elementType))
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_NonIndexableType,
                DiagnosticData.Of(arr.ArrayName ?? arr.Target?.NameNode ?? arr.NameNode));

        return elementType;
    }

    // ---------- Вспомогательное для массивов ----------
    private OpCodeSize GetIndexedElemSize(string name)
    {
        if (_funcCtx.VarMap.TryGetValue(name, out var loc))
        {
            if (loc.IsArray) return loc.TypeSize;
            if (loc.IsPointer) return CodeGenUtils.GetSizeForType(loc.PointedType!, _asm.ErrorReporter);
        }
        else if (_globalMem.Contains(name))
        {
            var g = _globalMem.GetInfo(name)!.Value;
            if (g.IsArray) return CodeGenUtils.GetSizeForType(g.Type, _asm.ErrorReporter);
            if (g.IsPointer) return CodeGenUtils.GetSizeForType(g.PointedType!, _asm.ErrorReporter);
        }
        _asm.ErrorReporter.Throw(ErrorCode.CodeGen_NonIndexableType, DiagnosticData.Of(name));
        return default;
    }

    private bool IsArrayElemSigned(string arrayName)
    {
        if (_funcCtx.VarMap.TryGetValue(arrayName, out var loc))
        {
            if (loc.IsArray) return loc.IsSigned;
            if (loc.IsPointer && loc.PointedType != null) return CodeGenUtils.IsSignedType(loc.PointedType);
        }
        else if (_globalMem.Contains(arrayName))
        {
            var g = _globalMem.GetInfo(arrayName)!.Value;
            if (g.IsArray) return !g.IsPointer && CodeGenUtils.IsSignedType(g.Type);
            if (g.IsPointer && g.PointedType != null) return CodeGenUtils.IsSignedType(g.PointedType);
        }
        return false;
    }

    private int GetArrayElemBytes(VarLocation loc)
    {
        if (!loc.IsArray)
        {
            if (loc.PointedType == null) _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UnknownPointedType);
            return (int)GetTypeSizeBytes(loc.PointedType);
        }
        if (loc.StructTypeName != null && _structTable.TryGetValue(loc.StructTypeName, out var l))
            return l.Size;
        return CodeGenUtils.GetSizeInBytes(loc.TypeSize, _asm.ErrorReporter);
    }

    private int GetArrayElemBytes(GlobalInfo gInfo)
    {
        if (!gInfo.IsArray)
        {
            if (gInfo.PointedType == null) _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UnknownPointedType);
            return (int)GetTypeSizeBytes(gInfo.PointedType);
        }
        if (_structTable.TryGetValue(gInfo.Type, out var l)) return l.Size;

        var typeSize = gInfo.IsPointer
            ? OpCodeSize.S64
            : CodeGenUtils.GetSizeForType(gInfo.Type, _asm.ErrorReporter);
        return CodeGenUtils.GetSizeInBytes(typeSize, _asm.ErrorReporter);
    }
}
