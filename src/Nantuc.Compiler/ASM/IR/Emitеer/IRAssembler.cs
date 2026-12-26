using Nantuc.Common;
using Nantuc.Compiler.Asm.Base;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.Asm.IR.Emitеer;

public partial class IRAssembler(ulong baseAddress, ErrorReporter ErrorReporter) : AssemblerBase(baseAddress, ErrorReporter)
{
    private readonly List<AsmItem> _items = new(64);
    private readonly HashSet<string> _labelNames = new(StringComparer.Ordinal);
    // Добавляет метку в список. Проверяет уникальность имени.
    public override void MarkLabel(string name)
    {
        if (!_labelNames.Add(name))
        {
            // Найдём позицию существующей метки для сообщения об ошибке
            long existingPos = 0;
            long currentPos = 0;
            foreach (var item in _items)
            {
                if (item is AsmLabel lab && lab.Name == name)
                {
                    existingPos = currentPos;
                    break;
                }
                currentPos++;
            }
            ErrorReporter.Throw(ErrorCode.Asm_DuplicateLabel, 
                DiagnosticData.Of(name), 
                DiagnosticData.Of(existingPos));
            
            return;
        }
        _items.Add(new AsmLabel(name));
    }

    // Записывает 32-битную инструкцию без 64-битных данных
    public override void EmitInstruction(uint instruction)
    {
        if (InstructionDecoder.GetOpCode(instruction) == OpCode.END)
            HasEndInstruction = true;
        _items.Add(new AsmInstruction(instruction));
    }

    // Записывает инструкцию с последующим 64-битным операндом
    public override void EmitInstruction64(uint instruction, ulong data)
    {
        var op = InstructionDecoder.GetOpCode(instruction);
        if (op == OpCode.END)
            HasEndInstruction = true;
        if (!InstructionDecoder.HasNeed64IntData(op))
        {
            ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction, 
                DiagnosticData.Of(op.AsText));
        }
        _items.Add(new AsmInstruction(instruction, data));
    }

    public override void EmitJump(uint jmpOpcode, string label)
    {
        _items.Add(new AsmInstruction(jmpOpcode, label));
    }

    public override void EmitJumpToAbsolute(uint jmpOpcode, ulong absoluteTarget)
    {
        _items.Add(new AsmInstruction(jmpOpcode, absoluteTarget));
    }

    // Для поддержки LDI с меткой (если используется)
    public override void EmitInstruction64WithLabel(uint instruction, string label)
    {
        var op = InstructionDecoder.GetOpCode(instruction);
        if (InstructionDecoder.HasNeed64IntData(op))
            _items.Add(new AsmInstruction(instruction, targetLabel: label));
        else
            ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction, DiagnosticData.Of($"{op.AsText} does not support labels"));
    }
    public override void EmitData(string label, byte[] data, IReadOnlyList<DataRelocation> relocations)
    {
        _items.Add(new AsmData([], alignment: 8));
        if (!string.IsNullOrEmpty(label))
            MarkLabel(label);
        _items.Add(new AsmData(data, alignment: 1, relocations));
    }
    public List<AsmItem> GetItems() => _items;
    public override byte[] Build()
    {
        var labelAddresses = ComputeLabelAddresses();

        using var ms = new MemoryStream();
        using var writer = new BinaryWriter(ms);

        ulong offset = 0;
        foreach (var item in _items)
            offset = EmitItem(writer, item, offset, labelAddresses);

        return ms.ToArray();
    }
}
