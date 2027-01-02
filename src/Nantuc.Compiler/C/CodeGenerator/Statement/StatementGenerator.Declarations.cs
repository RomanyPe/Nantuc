using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.Statement;

public partial class StatementGenerator
{
    // ============================================================
    // Объявления переменных и локальная инициализация массивов.
    // ============================================================

    private void GenerateVariableDeclaration(VariableNode var)
    {
        if (var.Initializer != null)
        {
            GenerateVariableInitializer(var);
            return;
        }
        if (var.ArrayInitializer != null && var.IsArray)
            GenerateLocalArrayInit(var);
    }

    private void GenerateVariableInitializer(VariableNode var)
    {
        if (_funcCtx.VarMap.TryGetValue(var.Name, out var varLoc) && varLoc.IsRegister)
        {
            _exprGen.GenerateExpression(var.Initializer!, varLoc.Register);
            if (!_exprGen.IsCanonicalValue(var.Initializer!, varLoc))
                _asm.EmitCastToType(varLoc.Register, varLoc.TypeSize, varLoc.IsSigned);
            return;
        }

        _exprGen.GenerateExpression(var.Initializer!, Regs.Scratch0);
        _varAccessor.StoreFromRegister(var.Name, Regs.Scratch0);
    }

    private void GenerateLocalArrayInit(VariableNode var)
    {
        if (!_funcCtx.VarMap.TryGetValue(var.Name, out var loc) || loc.IsRegister)
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_CannotGetRegisterAddress, DiagnosticData.Of(var.Name));

        OpCodeSize elemSize = loc.TypeSize;
        int elemBytes = CodeGenUtils.GetSizeInBytes(elemSize, _asm.ErrorReporter);
        int providedCount = Math.Min(var.ArrayInitializer!.Count, var.ArraySize);

        // 1) Явно заданные значения
        for (int i = 0; i < providedCount; i++)
        {
            _exprGen.GenerateExpression(var.ArrayInitializer[i], Regs.Scratch0);
            EmitStoreToLocalArrayElement(loc.StackOffset + i * elemBytes, elemSize);
        }

        // 2) Хвост - нули (C-семантика: int y[10] = {5} ⇒ y[1..9] == 0)
        if (var.ArraySize > providedCount)
        {
            _asm.EmitLdi(Regs.Scratch0, 0);
            for (int i = providedCount; i < var.ArraySize; i++)
                EmitStoreToLocalArrayElement(loc.StackOffset + i * elemBytes, elemSize);
        }
    }

    private void EmitStoreToLocalArrayElement(int offset, OpCodeSize elemSize)
    {
        _asm.EmitLdi(Regs.AddrScratch, (ulong)offset);
        _asm.EmitAdd(Regs.AddrScratch, RegType.rSP);
        _asm.EmitStoreInd(Regs.Scratch0, Regs.AddrScratch, elemSize);
    }

    // ---------- Инициализация в for-init ----------
    private void GenerateSingleInit(ASTNode init)
    {
        using var spanScope = _asm.PushSourceSpan(init.SourceSpan);
        switch (init)
        {
            case VariableNode varInit:
                GenerateVariableDeclaration(varInit);
                break;
            case AssignmentNode assignInit:
                GenerateAssignment(assignInit);
                break;
            case BlockNode block:
                foreach (var stmt in block.Statements) GenerateSingleInit(stmt);
                break;
            default:
                _exprGen.GenerateExpression(init, Regs.Scratch0);
                break;
        }
    }
}
