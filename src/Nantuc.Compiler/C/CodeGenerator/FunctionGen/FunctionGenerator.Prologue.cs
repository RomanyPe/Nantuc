using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.FunctionCtx;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.FunctionGen;

public partial class FunctionGenerator
{
    // ============================================================
    // Пролог функции: сохранение регистров, выделение стека,
    // маршалинг входящих параметров.
    // ============================================================
    private void EmitPrologue(FunctionContext funcCtx, FunctionNode func)
    {
        bool isMain = func.Name == "main";
        int stackAlloc = funcCtx.TotalLocalSize + funcCtx.SaveAreaSize;
        bool isLeaf = _abi.IsLeaf(func.Name);
        var savedRegs = _abi.GetSavedRegisters(func.Name).OrderBy(r => (int)r).ToList();
        var regs = funcCtx.Registers;

        // 1) Сохраняем callee-saved регистры (кроме main и leaf-функций:
        //    для leaf вызывающий сам сохраняет пересечение со своими UsedRegisters).
        if (!isMain && !isLeaf)
            foreach (var reg in savedRegs)
                _asm.EmitPush(reg);

        // 2) Выделяем стек
        if (stackAlloc > 0)
        {
            _asm.EmitLdi(regs.AddrScratch, (ulong)stackAlloc);
            _asm.EmitSub(RegType.rSP, regs.AddrScratch);
        }

        // 3) Маршалинг параметров (кроме main)
        if (!isMain)
            EmitParameterMarshalling(funcCtx, func);
    }

    private void EmitParameterMarshalling(FunctionContext funcCtx, FunctionNode func)
    {
        var regs = funcCtx.Registers;
        var abiMoves = new List<(RegType Dst, RegType Src)>();
        int registerParamCount = Math.Min(4, func.Parameters.Count);

        // Сначала параметры 0..3, чьи домашние регистры не пересекаются с r0..r3
        // (и стековые параметры). Они читают входящие r0..r3 и не портят их.
        for (int i = 0; i < registerParamCount; i++)
        {
            var param = func.Parameters[i];
            using var paramScope = _asm.PushSourceSpan(param.SourceSpan);

            if (!funcCtx.VarMap.TryGetValue(param.Name, out var loc))
                _erRep.Throw(ErrorCode.CodeGen_ParameterNotInRegister, DiagnosticData.Of(param.Name));

            RegType incomingReg = RegisterMap.Arg(i, _erRep);
            if (loc.IsRegister)
            {
                if ((int)loc.Register <= (int)RegType.r3)
                {
                    if (loc.Register != incomingReg)
                        abiMoves.Add((loc.Register, incomingReg));
                }
                else if (loc.Register != incomingReg)
                {
                    _asm.EmitMov(loc.Register, incomingReg);
                }
            }
            else
            {
                _asm.EmitLdi(regs.AddrScratch, (ulong)loc.StackOffset);
                _asm.EmitAdd(regs.AddrScratch, RegType.rSP);
                _asm.EmitStoreInd(incomingReg, regs.AddrScratch, loc.TypeSize);
            }
        }

        EmitAbiParameterMoves(abiMoves, regs);

        // Параметры 4+ приходят через pseudo-globals; грузим их после ABI-перестановок,
        // т.к. их домашний регистр тоже может быть r0..r3.
        for (int i = 4; i < func.Parameters.Count; i++)
        {
            var param = func.Parameters[i];
            using var paramScope = _asm.PushSourceSpan(param.SourceSpan);
            if (!funcCtx.VarMap.TryGetValue(param.Name, out var loc))
                _erRep.Throw(ErrorCode.CodeGen_ParameterNotInRegister, DiagnosticData.Of(param.Name));
            EmitStackParam(param, loc, func.Name);
        }
    }

    // Параллельная перестановка параметров 0..3 между ABI-регистрами r0..r3
    // (с учётом циклов через временный scratch-регистр).
    private void EmitAbiParameterMoves(List<(RegType Dst, RegType Src)> moves, RegisterMap regs)
    {
        if (moves.Count == 0) return;
        RegType temp = regs.Scratch0;

        while (moves.Count > 0)
        {
            int ready = -1;
            for (int i = 0; i < moves.Count; i++)
            {
                bool dstUsedAsSource = false;
                for (int j = 0; j < moves.Count; j++)
                {
                    if (moves[j].Src == moves[i].Dst) { dstUsedAsSource = true; break; }
                }
                if (!dstUsedAsSource) { ready = i; break; }
            }

            if (ready >= 0)
            {
                var move = moves[ready];
                moves.RemoveAt(ready);
                _asm.EmitMov(move.Dst, move.Src);
                continue;
            }

            // Цикл: сохраняем Dst во временный и подменяем его как источник.
            var first = moves[0];
            _asm.EmitMov(temp, first.Dst);
            for (int j = 0; j < moves.Count; j++)
            {
                if (moves[j].Src == first.Dst)
                    moves[j] = (moves[j].Dst, temp);
            }
            moves.RemoveAt(0);
            _asm.EmitMov(first.Dst, first.Src);
        }
    }

    // Параметры 4+ приходят через pseudo-globals __param_<func>_<name>.
    private void EmitStackParam(ParameterNode param, VarLocation loc, string funcName)
    {
        using var paramScope = _asm.PushSourceSpan(param.SourceSpan);
        if (!loc.IsRegister)
            _erRep.Throw(ErrorCode.CodeGen_ParameterNotInRegister, DiagnosticData.Of(param.Name));

        string label = GlobalMemoryManager.GetLabel($"__param_{funcName}_{param.Name}");
        OpCodeSize size = param.IsPointer
            ? OpCodeSize.S64
            : CodeGenUtils.GetSizeForType(param.Type, _erRep);

        _asm.EmitLoad(loc.Register, size, label);

        if (!param.IsPointer)
            _asm.EmitCastToType(loc.Register, size, CodeGenUtils.IsSignedType(param.Type));
    }

    // код улучшения регистрового аллокатора
    /*
    private void EmitStackParam(ParameterNode param, VarLocation loc, string funcName)
    {
        string label = GlobalMemoryManager.GetLabel($"__param_{funcName}_{param.Name}");
        OpCodeSize size = param.IsPointer
            ? OpCodeSize.S64
            : CodeGenUtils.GetSizeForType(param.Type, _erRep);

        _asm.EmitLoad(RegType.r0, size, label);
        if (!param.IsPointer)
            _asm.EmitCastToType(RegType.r0, size, CodeGenUtils.IsSignedType(param.Type));

        if (loc.IsRegister)
        {
            if (loc.Register != RegType.r0) _asm.EmitMov(loc.Register, RegType.r0);
        }
        else
        {
            _asm.EmitLdi(CodeGenUtils.ADDR_SCRATCH_REG_EN, (ulong)loc.StackOffset);
            _asm.EmitAdd(CodeGenUtils.ADDR_SCRATCH_REG_EN, RegType.rSP);
            _asm.EmitStoreInd(RegType.r0, CodeGenUtils.ADDR_SCRATCH_REG_EN, loc.TypeSize);
        }
    }

     */
}
