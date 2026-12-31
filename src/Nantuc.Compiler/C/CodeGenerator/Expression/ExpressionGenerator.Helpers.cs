using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

public partial class ExpressionGenerator
{
    // ============================================================
    // Общие утилиты: сохранение/восстановление регистров на стеке,
    // размеры типов.
    // ============================================================

    internal int SaveRegToStack(RegType reg)
    {
        int slot = _funcCtx.TotalLocalSize + _funcCtx.ExpressionSaveDepth * 8;
        _funcCtx.ExpressionSaveDepth++;

        _asm.EmitLdi(Regs.AddrScratch, (ulong)slot);
        _asm.EmitAdd(Regs.AddrScratch, RegType.rSP);
        _asm.EmitStoreInd(reg, Regs.AddrScratch, OpCodeSize.S64);
        return slot;
    }

    internal void RestoreRegFromStack(int slot, RegType reg)
    {
        _funcCtx.ExpressionSaveDepth--;

        _asm.EmitLdi(Regs.AddrScratch, (ulong)slot);
        _asm.EmitAdd(Regs.AddrScratch, RegType.rSP);
        _asm.EmitLoadInd(reg, Regs.AddrScratch, OpCodeSize.S64);
    }

    internal void ReleaseSaveSlot() => _funcCtx.ExpressionSaveDepth--;

    /// <summary>
    /// Выражение вычисляется за одну-две инструкции в заданный регистр и не трогает
    /// r0..r4/r27 как временные (нет вызовов, вложенных бинарных операций и т.п.).
    /// Такие операнды можно генерировать в другой регистр без save/restore на стеке.
    /// </summary>
    internal static bool IsSimpleOperand(ASTNode? node) => node switch
    {
        null => true,
        NumberNode or StringLiteralNode or SizeofTypeNode or SizeofExprNode => true,
        LabelAddressNode => true,
        IdentifierNode => true,
        AddressOfNode { Operand: IdentifierNode } => true,
        CastNode cast => IsSimpleOperand(cast.Operand),
        _ => false,
    };

    // ------------------------------------------------------------
    // Каноничность значения: можно ли НЕ эмитить CAST в целевой тип.
    // Домашние регистры переменных всегда хранят каноническое (расширенное
    // до 64 бит) представление своего типа; MOV такого значения в регистр
    // не меняет представление, поэтому для совместимых типов CAST избыточен.
    // ------------------------------------------------------------
    internal bool IsCanonicalValue(ASTNode? expr, VarLocation loc)
        => IsCanonicalValue(expr, loc.TypeSize, loc.IsSigned, loc.IsPointer || loc.IsArray);

    internal bool IsCanonicalValue(ASTNode? expr, OpCodeSize size, bool isSigned, bool isPointer)
    {
        // Для указателя/64-битного типа EmitCastToType ничего не эмитит.
        if (isPointer || size == OpCodeSize.S64) return true;

        return expr switch
        {
            NumberNode n => FitsWidth(n.Value, size, isSigned),
            StringLiteralNode or AddressOfNode => false,   // адрес (64 бита) -> узкий тип
            SizeofTypeNode or SizeofExprNode => false,
            IdentifierNode id => IsIdentifierCanonical(id.Name, size, isSigned),
            CastNode cast => IsCastCanonical(cast, size, isSigned),
            FunctionCallNode call => IsCallCanonical(call, size, isSigned),
            BinaryOpNode b when CodeGenUtils.IsComparisonOperator(b.Operator)
                              || b.Operator is "&&" or "||" => true,   // результат 0/1
            BinaryOpNode b when b.Operator == "," => IsCanonicalValue(b.Right, size, isSigned, false),
            UnaryOpNode u when u.Operator == "!" => true,              // результат 0/1
            TernaryNode t => IsCanonicalValue(t.WhenTrue, size, isSigned, isPointer)
                             && IsCanonicalValue(t.WhenFalse, size, isSigned, isPointer),
            _ => false,
        };
    }

    private bool IsIdentifierCanonical(string name, OpCodeSize size, bool isSigned)
    {
        if (_functionTable.ContainsKey(name)) return false;   // адрес функции -> узкий тип

        if (!TryGetVariableValueType(name, out var srcSize, out var srcSigned, out var srcPointer))
            return false;

        if (srcPointer) return size == OpCodeSize.S64;
        return CanRepresent(srcSize, srcSigned, size, isSigned);
    }

    private bool IsCastCanonical(CastNode cast, OpCodeSize size, bool isSigned)
    {
        if (cast.IsPointer || cast.TypeName == "void") return size == OpCodeSize.S64;
        if (_structTable.ContainsKey(cast.TypeName)) return false;

        var srcSize = CodeGenUtils.GetSizeForType(cast.TypeName, _asm.ErrorReporter);
        var srcSigned = CodeGenUtils.IsSignedType(cast.TypeName);
        return CanRepresent(srcSize, srcSigned, size, isSigned);
    }

    private bool IsCallCanonical(FunctionCallNode call, OpCodeSize size, bool isSigned)
    {
        if (!_functionTable.TryGetValue(call.Name, out var fn) || fn.IsExternal) return false;
        if (fn.ReturnIsPointer) return size == OpCodeSize.S64;
        if (fn.ReturnType == "void" || _structTable.ContainsKey(fn.ReturnType)) return false;

        var srcSize = CodeGenUtils.GetSizeForType(fn.ReturnType, _asm.ErrorReporter);
        var srcSigned = CodeGenUtils.IsSignedType(fn.ReturnType);
        return CanRepresent(srcSize, srcSigned, size, isSigned);
    }

    private bool TryGetVariableValueType(string name, out OpCodeSize size, out bool isSigned, out bool isPointer)
    {
        if (_funcCtx.VarMap.TryGetValue(name, out var loc))
        {
            // Массив в выражении - адрес элемента (array-to-pointer decay).
            if (loc.IsArray || loc.IsPointer)
            {
                size = OpCodeSize.S64; isSigned = false; isPointer = true;
                return true;
            }
            size = loc.TypeSize; isSigned = loc.IsSigned; isPointer = false;
            return true;
        }

        if (_globalMem.Contains(name))
        {
            var g = _globalMem.GetInfo(name)!.Value;
            if (g.IsArray || g.IsPointer)
            {
                size = OpCodeSize.S64; isSigned = false; isPointer = true;
                return true;
            }
            size = CodeGenUtils.GetSizeForType(g.Type, _asm.ErrorReporter);
            isSigned = g.IsSigned; isPointer = false;
            return true;
        }

        size = default; isSigned = false; isPointer = false;
        return false;
    }

    /// <summary>Представление source уже является каноническим представлением target.</summary>
    private static bool CanRepresent(OpCodeSize srcSize, bool srcSigned, OpCodeSize dstSize, bool dstSigned)
    {
        if (dstSize == OpCodeSize.S64) return true;
        if (srcSize == OpCodeSize.S64) return false;
        if (srcSize > dstSize) return false;

        if (srcSize < dstSize)
            return dstSigned || !srcSigned;   // signed->unsigned узкого типа требует CAST

        return srcSigned == dstSigned;
    }

    private static bool FitsWidth(long value, OpCodeSize size, bool isSigned)
    {
        if (size == OpCodeSize.S64) return true;

        int bits = size switch
        {
            OpCodeSize.S8 => 8,
            OpCodeSize.S16 => 16,
            _ => 32,
        };

        if (isSigned)
        {
            long min = -(1L << (bits - 1));
            long max = (1L << (bits - 1)) - 1;
            return value >= min && value <= max;
        }

        // Отрицательная константа в беззнаковом типе требует CAST.
        return (ulong)value <= (1UL << bits) - 1;
    }

    private long GetTypeSizeBytes(string type)
    {
        if (_structTable.TryGetValue(type, out var layout)) return layout.Size;
        return CodeGenUtils.GetSizeInBytes(
            CodeGenUtils.GetSizeForType(type, _asm.ErrorReporter), _asm.ErrorReporter);
    }

    private static string PeelForArrow(string type, bool isArrow)
    => isArrow && CodeGenUtils.IsPointerTypeName(type)
         ? CodeGenUtils.PeelPointer(type)
         : type;
}
