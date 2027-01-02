using Nantuc.Common;
using Nantuc.Compiler.Asm.Parser;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.Statement;

public partial class StatementGenerator
{
    // ============================================================
    // Inline Asm
    //
    // Операнды:
    //   reg = variable   - входной bridge (C -> Nanasm)
    //   reg = constant   - LDI перед asm
    //   variable = reg   - выходной bridge (Nanasm -> C) после asm
    //   reg              - bare-lock (регистр исключается из RA)
    // ============================================================
    private void GenerateInlineAsm(InlineAsmNode asmNode)
    {
        var stores = new List<(string Name, RegType Register)>();
        var outputVariables = new HashSet<string>(StringComparer.Ordinal);

        // Сначала валидируем все операнды, затем эмитим код.
        foreach (var operand in asmNode.Operands)
        {
            if (operand.IsInput)
            {
                if (operand.Value is IdentifierNode id)
                {
                    ValidateBridgeVariable(id.Name, forWrite: false);
                }
                else if (!TryGetInlineAsmConstant(operand.Value!, out _))
                {
                    _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                        DiagnosticData.Of(
                            $"inline asm operand for {operand.Register}: expected C variable or integer constant"));
                }
            }
            else if (operand.IsOutput)
            {
                string name = operand.OutputVariable!;
                ValidateBridgeVariable(name, forWrite: true);
                if (!outputVariables.Add(name))
                    _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                        DiagnosticData.Of($"inline asm: variable '{name}' has more than one output bridge"));
                stores.Add((name, operand.Register));
            }
        }

        // Входные bridge: C -> Nanasm registers.
        foreach (var operand in asmNode.Operands)
        {
            if (!operand.IsInput) continue;

            if (operand.Value is IdentifierNode id)
            {
                _varAccessor.LoadToRegister(id.Name, operand.Register);
            }
            else
            {
                TryGetInlineAsmConstant(operand.Value!, out long constant);
                _asm.EmitLdi(operand.Register, (ulong)constant);
            }
        }

        new AssemblerParser().Assemble(
            asmNode.AsmCode,
            _asm,
            allowDataSection: false,
            fileName: asmNode.SourceSpan.FileName,
            startLine: Math.Max(1, asmNode.SourceSpan.StartLine),
            startColumn: Math.Max(1, asmNode.SourceSpan.StartColumn),
            startOffset: asmNode.SourceSpan.StartOffset);

        // Выходные bridge: Nanasm registers -> C variables.
        for (int i = stores.Count - 1; i >= 0; i--)
            _varAccessor.StoreFromRegister(stores[i].Name, stores[i].Register);
    }

    private void ValidateBridgeVariable(string name, bool forWrite)
    {
        if (_funcCtx.VarMap.TryGetValue(name, out var loc))
        {
            if (loc.IsArray || (!loc.IsPointer && loc.StructTypeName != null))
                _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                    DiagnosticData.Of($"inline asm bridge for aggregate variable '{name}'"));
            if (forWrite && _varAccessor.IsConst(name))
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_AssignmentToConst, DiagnosticData.Of(name));
            return;
        }

        if (_globalMem.Contains(name))
        {
            var g = _globalMem.GetInfo(name)!.Value;
            if (g.IsArray || (!g.IsPointer && _structTable.ContainsKey(g.Type)))
                _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                    DiagnosticData.Of($"inline asm bridge for aggregate variable '{name}'"));
            if (forWrite && _varAccessor.IsConst(name))
                _asm.ErrorReporter.Throw(ErrorCode.CodeGen_AssignmentToConst, DiagnosticData.Of(name));
            return;
        }

        _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedVariable, DiagnosticData.Of(name));
    }

    private static bool TryGetInlineAsmConstant(ASTNode node, out long value)
    {
        switch (node)
        {
            case NumberNode number:
                value = number.Value;
                return true;
            case UnaryOpNode { Operator: "-", Operand: NumberNode number }:
                value = unchecked(-number.Value);
                return true;
            case UnaryOpNode { Operator: "+", Operand: NumberNode number }:
                value = number.Value;
                return true;
            default:
                value = 0;
                return false;
        }
    }
}
