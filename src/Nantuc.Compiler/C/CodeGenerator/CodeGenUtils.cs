using Nantuc.Common;
using Nantuc.Compiler.Asm;
using Nantuc.Compiler.Asm.Base;
using Nantuc.Compiler.Asm.IR;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator;

// ============================================================
// CodeGenUtils – статические утилиты
// ============================================================

public static class CodeGenUtils
{
    public const RegType ADDR_SCRATCH_REG_EN = RegType.r27;

    public static bool IsSignedType(string type) => type switch
    {
        "char" or "short" or "int" or "long" => true,
        _ => false   // byte, ushort, uint, ulong, указатели, структуры
    };

    // ------------------------------------------------------------
    // Имена типов с указателями: "int", "int*", "int**".
    // Уровень указателя кодируется хвостовыми '*' (как в объявлении),
    // поэтому T* любого уровня всегда 8 байт и всегда unsigned.
    // ------------------------------------------------------------
    public static bool IsPointerTypeName(string? type)
        => !string.IsNullOrEmpty(type) && type[^1] == '*';

    /// <summary>"int**" -> "int*", "int*" -> "int".</summary>
    public static string PeelPointer(string type) => type[..^1];

    public static int PointerLevel(string? type)
    {
        if (string.IsNullOrEmpty(type)) return 0;
        int level = 0;
        for (int i = type.Length - 1; i >= 0 && type[i] == '*'; i--) level++;
        return level;
    }

    public static string MakePointer(string type, int level)
        => level <= 0 ? type : type + new string('*', level);

    extension(AssemblerBase asm)
    {
        public void EmitCastToType(RegType reg, OpCodeSize size, bool isSigned)
        {
            if (size == OpCodeSize.S64) return;
            if (isSigned)
                asm.EmitInstI(OpCode.CASTS, reg, size);
            else
                asm.EmitInstI(OpCode.CASTZ, reg, size);
        }

        public void EmitMultiplyByConstant(RegType reg, int multiplier)
        {
            if (multiplier <= 0 || multiplier == 1) return;
            if (multiplier == 2) { asm.EmitAdd(reg, reg); return; }

            bool isPow2 = (multiplier & (multiplier - 1)) == 0;
            if (isPow2)
            {
                for (int i = 1; i < multiplier; i *= 2)
                    asm.EmitAdd(reg, reg);
                return;
            }

            // Общий случай: scratch * multiplier через MULT_INT
            asm.EmitLdi(ADDR_SCRATCH_REG_EN, (ulong)multiplier);
            asm.EmitMultInt(reg, ADDR_SCRATCH_REG_EN);
        }
    }

    public static OpCodeSize GetSizeForType(string? type, ErrorReporter ErrorReporter)
    {
        // Указатель любого уровня - всегда 8 байт (size хранится в OpCodeSize).
        if (IsPointerTypeName(type)) return OpCodeSize.S64;

        return type switch
        {
            "byte" => OpCodeSize.S8,
            "ushort" or "char" or "short" => OpCodeSize.S16,
            "ulong" or "long" => OpCodeSize.S64,
            "int" or "uint" => OpCodeSize.S32,
            _ => ErrorReporter.Throw<OpCodeSize>(ErrorCode.CodeGen_UnknownTypeSize, DiagnosticData.Of(type!))
        };
    }

    public static int GetSizeInBytes(OpCodeSize size, ErrorReporter ErrorReporter) => size switch
    {
        OpCodeSize.S8 => 1,
        OpCodeSize.S16 => 2,
        OpCodeSize.S32 => 4,
        OpCodeSize.S64 => 8,
        _ => ErrorReporter.Throw<int>(ErrorCode.CodeGen_UnknownOpCodeSize, DiagnosticData.Of((int)size))
    };

    public static bool IsComparisonOperator(string op) => op is "==" or "!=" or "<" or ">" or "<=" or ">=";

    public static bool IsStructType(string type, Dictionary<string, StructLayout> structTable)
        => structTable.ContainsKey(type);

    public static bool IsPrimitiveType(string type) => type switch
    {
        "int" or "char" or "void" or "byte" or "ushort" or "ulong" 
        or "uint" or "long" or "short" => true,
        _ => false
    };

    public static int GetTypeSize(string type, Dictionary<string, StructLayout> structTable, ErrorReporter ErrorReporter)
    {
        if (structTable.TryGetValue(type, out var layout))
            return layout.Size;
        return GetSizeInBytes(GetSizeForType(type, ErrorReporter), ErrorReporter);
    }

    public static int GetAlignment(string type, Dictionary<string, StructLayout> structTable)
    {
        if (structTable.ContainsKey(type)) // структура
            return 8; // наибольшее выравнивание, можно брать максимальное из полей, но 8 ок
        return type switch
        {
            "byte" => 1,
            "ushort" or "char" or "short" => 2,
            "int" or "uint" => 4,
            "ulong" or "long" => 8,
            _ => 8
        };
    }
}