using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

public partial class ExpressionGenerator
{
    // ============================================================
    // Caller-saved сохранение для вызовов leaf-функций и косвенных вызовов.
    // Кладём на стек только регистры, которые вызывающий реально использует
    // и которые callee может затереть. Стек сбалансирован до/после CALL,
    // поэтому rSP-относительные слоты save-area не задействованы, пока
    // сохранённые регистры лежат на стеке.
    // ============================================================
    private List<RegType> EmitCallerSaves(IReadOnlySet<RegType>? clobbered)
    {
        if (clobbered is null || clobbered.Count == 0 || _funcCtx.UsedRegisters.Count == 0)
            return [];

        var saved = new List<RegType>();
        foreach (var reg in _funcCtx.UsedRegisters)
        {
            // r0..r3 - caller-saved ABI-регистры. RA не размещает в них
            // переменные, живые на входе в вызов, поэтому сохранять их
            // вокруг CALL не нужно; восстановление r0 затрёт результат вызова.
            if ((int)reg >= (int)RegType.r4 && clobbered.Contains(reg))
                saved.Add(reg);
        }
        saved.Sort((a, b) => ((int)a).CompareTo((int)b));

        foreach (var reg in saved) _asm.EmitPush(reg);
        return saved;
    }

    private void EmitCallerRestores(List<RegType> saved)
    {
        for (int i = saved.Count - 1; i >= 0; i--)
            _asm.EmitPop(saved[i]);
    }

    // ============================================================
    // Вызовы функций: прямые и косвенные (через указатель).
    // Соглашение: args 0..3 -> r0..r3, args 4+ - через pseudo-globals
    // (только для прямых вызовов).
    // ============================================================

    private void GenerateFunctionCall(FunctionCallNode call, RegType targetReg)
    {
        if (!TryResolveFunctionTarget(call, targetReg, out var targetFunc))
            return;

        ValidateArgumentCount(call, targetFunc);
        EmitStackArguments(call, targetFunc);
        EmitRegisterArguments(call, targetFunc);
        EmitDirectCall(call, targetReg);
    }

    private bool TryResolveFunctionTarget(
        FunctionCallNode call, RegType targetReg, out FunctionNode targetFunc)
    {
        targetFunc = null!;
        if (_functionTable.TryGetValue(call.Name, out var found))
        {
            targetFunc = found;
            return true;
        }

        // Может, это указатель на функцию?
        if (_funcCtx.VarMap.TryGetValue(call.Name, out _) || _globalMem.Contains(call.Name))
        {
            GenerateIndirectCall(call, targetReg);
            return false;
        }

        _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UnknownFunction, DiagnosticData.Of(call.Name));
        return false;
    }

    private void ValidateArgumentCount(FunctionCallNode call, FunctionNode targetFunc)
    {
        if (call.Arguments.Count != targetFunc.Parameters.Count)
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_ArgumentCountMismatch, DiagnosticData.Of(call.Name));
    }

    // 1) args 4+ -> pseudo-globals
    private void EmitStackArguments(FunctionCallNode call, FunctionNode targetFunc)
    {
        for (int i = 4; i < call.Arguments.Count; i++)
        {
            GenerateExpression(call.Arguments[i], Regs.Scratch0);
            var param = targetFunc.Parameters[i];
            string globalName = $"__param_{targetFunc.Name}_{param.Name}";
            OpCodeSize opSize = param.IsPointer ? OpCodeSize.S64
                              : CodeGenUtils.GetSizeForType(param.Type, _asm.ErrorReporter);
            _asm.EmitStore(Regs.Scratch0, opSize, GlobalMemoryManager.GetLabel(globalName));
        }
    }

    // 2) args 0..3 - генерируем в r0..r3.
    // Если все аргументы простые (имя/константа/sizeof), генерация в rN не трогает
    // ранее заполненные r0..rN-1 - save-area не нужна вовсе.
    private void EmitRegisterArguments(FunctionCallNode call, FunctionNode targetFunc)
    {
        int regCount = Math.Min(call.Arguments.Count, 4);
        bool needsSave = NeedsArgumentSave(call, regCount);
        int[]? slots = needsSave ? new int[regCount] : null;

        for (int i = 0; i < regCount; i++)
        {
            var param = targetFunc.Parameters[i];
            if (_structTable.ContainsKey(param.Type))
                _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                    DiagnosticData.Of("Struct parameters via registers not yet supported"));

            GenerateExpression(call.Arguments[i], RegisterMap.Arg(i, _asm.ErrorReporter));

            if (!param.IsPointer)
            {
                OpCodeSize pSize = CodeGenUtils.GetSizeForType(param.Type, _asm.ErrorReporter);
                if (!IsCanonicalValue(call.Arguments[i], pSize, CodeGenUtils.IsSignedType(param.Type), false))
                    _asm.EmitCastToType(RegisterMap.Arg(i, _asm.ErrorReporter), pSize, CodeGenUtils.IsSignedType(param.Type));
            }

            if (needsSave) slots![i] = SaveRegToStack(RegisterMap.Arg(i, _asm.ErrorReporter));
        }

        // 3) восстанавливаем
        if (needsSave)
            for (int i = 0; i < regCount; i++)
                RestoreRegFromStack(slots![i], RegisterMap.Arg(i, _asm.ErrorReporter));
    }

    private static bool NeedsArgumentSave(FunctionCallNode call, int regCount)
    {
        for (int i = 0; i < regCount; i++)
            if (!IsSimpleOperand(call.Arguments[i])) return true;
        return false;
    }

    private void EmitDirectCall(FunctionCallNode call, RegType targetReg)
    {
        var saved = EmitCallerSaves(_funcCtx.Abi?.GetClobbersForDirect(call.Name));
        _asm.EmitCall($"func_{call.Name}");
        EmitCallerRestores(saved);
        if (targetReg != RegisterMap.ReturnReg)
            _asm.EmitMov(targetReg, RegisterMap.ReturnReg);
    }

    /// <summary>
    /// Косвенный вызов, где callee - произвольное выражение (arr[i], p->fp и т.п.).
    /// </summary>
    private void GenerateIndirectCall(IndirectCallNode ic, RegType targetReg)
    {
        if (ic.Arguments.Count > 4)
            _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                DiagnosticData.Of($"Indirect call with >4 args (calling convention limitation): {ic.Callee.NameNode}"));

        int regCount = ic.Arguments.Count;
        var argSlots = new int[regCount];

        // 1) Аргументы -> r0..r3, каждый сразу сохраняем на стек
        for (int i = 0; i < regCount; i++)
        {
            GenerateExpression(ic.Arguments[i], RegisterMap.Arg(i, _asm.ErrorReporter));
            argSlots[i] = SaveRegToStack(RegisterMap.Arg(i, _asm.ErrorReporter));
        }

        // 2) Callee -> r0 (r0..r3 сейчас свободны - args на стеке)
        GenerateExpression(ic.Callee, Regs.Scratch0);
        int calleeSlot = SaveRegToStack(Regs.Scratch0);

        // 3) LIFO: callee сохранялся последним -> восстанавливаем первым в r4
        RestoreRegFromStack(calleeSlot, Regs.Scratch4);

        // 4) Аргументы обратно в r0..r3
        for (int i = 0; i < regCount; i++)
            RestoreRegFromStack(argSlots[i], RegisterMap.Arg(i, _asm.ErrorReporter));

        // 5) CALL_IND r4 (цель неизвестна -> сохраняем пересечение с объединением
        //    затираемых регистров всех несохраняющих функций)
        var saved = EmitCallerSaves(_funcCtx.Abi?.IndirectClobbers);
        _asm.EmitInstU(OpCode.CALL_IND, Regs.Scratch4);
        EmitCallerRestores(saved);

        if (targetReg != RegisterMap.ReturnReg) _asm.EmitMov(targetReg, RegisterMap.ReturnReg);
    }

    /// <summary>
    /// Косвенный вызов через именованную переменную-указатель на функцию.
    /// </summary>
    private void GenerateIndirectCall(FunctionCallNode call, RegType targetReg)
    {
        if (call.Arguments.Count > 4)
            _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                DiagnosticData.Of($"Indirect call with >4 args (calling convention limitation): {call.Name}"));

        int regCount = call.Arguments.Count;
        var slots = new int[regCount];

        for (int i = 0; i < regCount; i++)
        {
            GenerateExpression(call.Arguments[i], RegisterMap.Arg(i, _asm.ErrorReporter));
            slots[i] = SaveRegToStack(RegisterMap.Arg(i, _asm.ErrorReporter));
        }

        _varAccessor.LoadToRegister(call.Name, Regs.Scratch4);

        for (int i = 0; i < regCount; i++)
            RestoreRegFromStack(slots[i], RegisterMap.Arg(i, _asm.ErrorReporter));

        var saved = EmitCallerSaves(_funcCtx.Abi?.IndirectClobbers);
        _asm.EmitInstU(OpCode.CALL_IND, Regs.Scratch4);
        EmitCallerRestores(saved);
        if (targetReg != RegisterMap.ReturnReg)
            _asm.EmitMov(targetReg, RegisterMap.ReturnReg);
    }
}
