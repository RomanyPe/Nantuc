using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.FunctionCtx;

namespace Nantuc.Compiler.C.CodeGenerator.FunctionGen;

public partial class FunctionGenerator
{
    // ============================================================
    // Эпилог функции: восстановление стека, callee-saved регистров, ret.
    // Для main - просто END.
    // ============================================================
    private void EmitEpilogue(FunctionContext funcCtx, FunctionNode func)
    {
        // Метка нужна и для main: return внутри if/цикла прыгает сюда.
        _asm.MarkLabel(funcCtx.EpilogueLabel);

        if (func.Name == "main")
        {
            _asm.EmitEnd();
            return;
        }

        int stackAlloc = funcCtx.TotalLocalSize + funcCtx.SaveAreaSize;
        bool isLeaf = _abi.IsLeaf(func.Name);
        var savedRegs = _abi.GetSavedRegisters(func.Name).OrderBy(r => (int)r).ToList();

        if (stackAlloc > 0)
        {
            _asm.EmitLdi(CodeGenUtils.ADDR_SCRATCH_REG_EN, (ulong)stackAlloc);
            _asm.EmitAdd(RegType.rSP, CodeGenUtils.ADDR_SCRATCH_REG_EN);
        }

        if (!isLeaf)
            for (int i = savedRegs.Count - 1; i >= 0; i--)
                _asm.EmitPop(savedRegs[i]);

        _asm.EmitRet();
    }
}
