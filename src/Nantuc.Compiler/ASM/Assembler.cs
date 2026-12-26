using Nantuc.Common;
using Nantuc.Compiler.Asm.Base;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.Asm;

/// <summary>
/// Сборщик машинного кода с поддержкой меток и выравнивания по 8 байт для 64-битных данных.
/// </summary>
public class DirectAssembler : AssemblerBase
{
    private readonly MemoryStream _stream;
    private readonly BinaryWriter _writer;
    private readonly Dictionary<string, long> _labels = [];
    private readonly List<(long pos, string label)> _patches = [];

    private int _dataStart = -1;

    public DirectAssembler(ulong baseAddress, ErrorReporter ErrorReporter) : base(baseAddress, ErrorReporter)
    {
        _stream = new MemoryStream();
        _writer = new BinaryWriter(_stream);
    }

    /// <summary>Пометить текущую позицию меткой.</summary>
    public override void MarkLabel(string name)
    {
        if (_labels.TryGetValue(name, out long existingPos))
            ErrorReporter.Throw(ErrorCode.Asm_DuplicateLabel, 
                DiagnosticData.Of(name), 
                DiagnosticData.Of(existingPos));
        
        _labels[name] = _stream.Position;
    }

    /// <summary>Записать 32-битную инструкцию (без дополнительных данных).</summary>
    public override void EmitInstruction(uint instruction)
    {
        if (InstructionDecoder.GetOpCode(instruction) == OpCode.END)
            HasEndInstruction = true;
        _writer.Write(instruction);
    }

    /// <summary>Записать инструкцию с последующим 64-битным операндом (выравнивание по 8).</summary>
    public override void EmitInstruction64(uint instruction, ulong data)
    {
        if (InstructionDecoder.GetOpCode(instruction) == OpCode.END)
            HasEndInstruction = true;
        _writer.Write(instruction);
        Align8();
        _writer.Write(data);
    }

    /// <summary>Записать инструкцию перехода с меткой (адрес будет подставлен при сборке).</summary>
    public override void EmitJump(uint jmpOpcode, string label)
    {
        _writer.Write(jmpOpcode);
        Align8();
        long pos = _stream.Position;
        _patches.Add((pos, label));
        _writer.Write(0UL); // placeholder
    }

    /// <summary>Записать инструкцию перехода на абсолютный адрес (без патча).</summary>
    public override void EmitJumpToAbsolute(uint jmpOpcode, ulong absoluteTarget)
    {
        _writer.Write(jmpOpcode);
        Align8();
        _writer.Write(absoluteTarget);
    }

    private void Align8()
    {
        long pos = _stream.Position;
        int pad = (int)(((pos + 7) & ~7) - pos);
        if (pad > 0)
        {
            Span<byte> buffer = stackalloc byte[pad];
            _writer.Write(buffer);
        }
    }

    public override void EmitData(string label, byte[] data, IReadOnlyList<DataRelocation> relocations)
    {
        Align8();
        if (_dataStart < 0)
            _dataStart = (int)_stream.Position;
        if (!string.IsNullOrEmpty(label))
            MarkLabel(label);

        long basePos = _stream.Position;
        _writer.Write(data);

        foreach (var rel in relocations)
            _patches.Add((basePos + rel.Offset, rel.Label));
    }

    /// <summary>Собрать байт-код, подставить адреса меток.</summary>
    public override byte[] Build()
    {
        int totalSize = (int)_stream.Position;
        if (_dataStart >= 0)
        {
            DataSectionStart = _dataStart;
            DataSectionSize = totalSize - _dataStart;
            CodeSectionSize = _dataStart;
        }
        else
        {
            DataSectionStart = totalSize;   // data пустая, "начало" = конец
            DataSectionSize = 0;
            CodeSectionSize = totalSize;
        }

        byte[] bytes = _stream.ToArray();
        foreach (var (pos, label) in _patches)
        {
            if (!_labels.TryGetValue(label, out long targetPos))
                ErrorReporter.Throw(ErrorCode.Asm_UndefinedLabel, 
                    DiagnosticData.Of(label), 
                    DiagnosticData.Of(pos));

            ulong absoluteAddr = BaseAddress + (ulong)targetPos;
            BitConverter.GetBytes(absoluteAddr).CopyTo(bytes, (int)pos);
        }
        _stream.Dispose();
        _writer.Dispose();
        return bytes;
    }

    /// <summary>Записать инструкцию с последующим 64-битным операндом-меткой (адрес будет подставлен при сборке).</summary>
    public override void EmitInstruction64WithLabel(uint instruction, string label)
    {
        var op = InstructionDecoder.GetOpCode(instruction);
        if (!InstructionDecoder.HasNeed64IntData(op))
            ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction, DiagnosticData.Of($"{op.AsText} does not support labels"));

        _writer.Write(instruction);
        Align8();
        long pos = _stream.Position;
        _patches.Add((pos, label));
        _writer.Write(0UL); // placeholder
    }
}
