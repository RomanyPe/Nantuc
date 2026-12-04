using Nantuc.Common;

namespace Nantuc.Compiler.C.CodeGenerator;

// ============================================================
// 4. ГЕНЕРАТОР КОДА
// ============================================================

public class VarLocation
{
    public string Type = "";        // базовое имя типа без звёзд: "int", "S"
    public bool IsSigned;
    public bool IsRegister;
    public RegType Register;
    public int StackOffset;
    public OpCodeSize TypeSize;
    public bool IsArray;
    public int ArraySize;
    public bool IsPointer;
    public string? PointedType;     // pointed-тип; сам может заканчиваться на '*': int** -> "int*"
    public string? StructTypeName;
    public bool IsConst;
    public bool IsPointedConst;
}
