using Nantuc.Common;
using Nantuc.Compiler.Asm.Base;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.CodeGenerator.FunctionCtx;
using Nantuc.Diagnostics;
using System.Xml.Linq;


namespace Nantuc.Compiler.C.CodeGenerator;

public class VariableAccessor(AssemblerBase asm, FunctionContext funcCtx, GlobalMemoryManager globalMem)
{
    private readonly AssemblerBase _asm = asm;
    private readonly FunctionContext _funcCtx = funcCtx;
    private readonly GlobalMemoryManager _globalMem = globalMem;

    public void LoadToRegister(string varName, RegType targetReg)
    {
        if (string.IsNullOrEmpty(varName))
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable,
                DiagnosticData.Of(varName));

        if (TryGetRegister(varName, out var locReg))
        {
            if (locReg != targetReg) _asm.EmitMov(targetReg, locReg);
            return;   // register уже канонический (см. 5.2)
        }

        if (_funcCtx.VarMap.TryGetValue(varName, out var loc))
        {
            _asm.EmitLdi(_funcCtx.Registers.AddrScratch, (ulong)loc.StackOffset);
            _asm.EmitAdd(_funcCtx.Registers.AddrScratch, RegType.rSP);
            _asm.EmitLoadInd(targetReg, _funcCtx.Registers.AddrScratch, loc.TypeSize);
            // NEW: LOAD.S8/S16/S32 zero-extends - для signed нужен CASTS
            _asm.EmitCastToType(targetReg, loc.TypeSize, loc.IsSigned);
            return;
        }

        if (_globalMem.Contains(varName))
        {
            var gInfo = _globalMem.GetInfo(varName)!.Value;
            var size = gInfo.IsPointer ? OpCodeSize.S64
                                       : CodeGenUtils.GetSizeForType(gInfo.Type, _asm.ErrorReporter);
            _asm.EmitLoad(targetReg, size, GlobalMemoryManager.GetLabel(varName));
            // NEW
            _asm.EmitCastToType(targetReg, size, gInfo.IsSigned);
            return;
        }

        _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable, DiagnosticData.Of(varName));
    }
    public bool IsConst(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (_funcCtx.VarMap != null && _funcCtx.VarMap.TryGetValue(name, out var loc))
            return loc.IsConst;
        if (_globalMem.Contains(name))
            return _globalMem.GetInfo(name)!.Value.IsConst;
        return false;
    }

    public bool IsPointedConst(string name)
    {
        if (string.IsNullOrEmpty(name)) return false;
        if (_funcCtx.VarMap != null && _funcCtx.VarMap.TryGetValue(name, out var loc))
            return loc.IsPointedConst;
        if (_globalMem.Contains(name))
            return _globalMem.GetInfo(name)!.Value.IsPointedConst;
        return false;
    }

    public void StoreFromRegister(string varName, RegType sourceReg, bool alreadyCanonical = false)
    {
        if (string.IsNullOrEmpty(varName))
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable,
                DiagnosticData.Of(varName));

        if (TryGetRegister(varName, out var locReg))
        {
            if (locReg != sourceReg) _asm.EmitMov(locReg, sourceReg);
            if (!alreadyCanonical && _funcCtx.VarMap.TryGetValue(varName, out var loch))
                _asm.EmitCastToType(locReg, loch.TypeSize, loch.IsSigned);
            return;
        }
        if (_funcCtx.VarMap.TryGetValue(varName, out var loc))
        {
            _asm.EmitLdi(_funcCtx.Registers.AddrScratch, (ulong)loc.StackOffset);
            _asm.EmitAdd(_funcCtx.Registers.AddrScratch, RegType.rSP);
            _asm.EmitStoreInd(sourceReg, _funcCtx.Registers.AddrScratch, loc.TypeSize);
            return;
        }
        if (_globalMem.Contains(varName))
        {
            var gInfo = _globalMem.GetInfo(varName)!.Value;
            var size = gInfo.IsPointer
                ? OpCodeSize.S64
                : CodeGenUtils.GetSizeForType(gInfo.Type, _asm.ErrorReporter);
            string label = GlobalMemoryManager.GetLabel(varName);
            _asm.EmitStore(sourceReg, size, label);
            return;
        }
        _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable, DiagnosticData.Of(varName));
    }


    public void LoadAddressToRegister(string varName, RegType targetReg)
    {
        if (string.IsNullOrEmpty(varName))
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable,
                DiagnosticData.Of(varName));

        if (_funcCtx.VarMap.TryGetValue(varName, out var loc))
        {
            if (loc.IsRegister)
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_CannotGetRegisterAddress, DiagnosticData.Of(varName));
            _asm.EmitLdi(_funcCtx.Registers.AddrScratch, (ulong)loc.StackOffset);
            _asm.EmitAdd(_funcCtx.Registers.AddrScratch, RegType.rSP);
            if (_funcCtx.Registers.AddrScratch != targetReg)
                _asm.EmitMov(targetReg, _funcCtx.Registers.AddrScratch);
            return;
        }

        if (_globalMem.Contains(varName))
        {
            string label = GlobalMemoryManager.GetLabel(varName);
            _asm.EmitLdi(targetReg, label);
            return;
        }

        _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable, DiagnosticData.Of(varName));
    }

    public bool TryGetRegister(string varName, out RegType reg)
    {
        if (string.IsNullOrEmpty(varName)) { reg = default; return false; }
        if (_funcCtx.VarMap.TryGetValue(varName, out var loc) && loc.IsRegister)
        {
            reg = loc.Register;
            return true;
        }
        reg = default;
        return false;
    }
}