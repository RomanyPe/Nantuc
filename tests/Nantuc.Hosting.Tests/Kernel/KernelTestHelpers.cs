using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.ProcessorSystem;

namespace Nantuc.Tests.Kernel;

/// <summary>
/// Кодировщик инструкций и сборщик программ для тестов ядра.
/// </summary>
/// <remarks>
/// Раскладка слова инструкции описана в <see cref="InstructionDecoder"/>:
/// опкод - биты 0..7, Reg1 - 8..12, Reg2 - 13..17, размер - 18..19.
/// 64-битный непосредственный операнд размещается после слова инструкции
/// с выравниванием вверх по 8 байт.
/// </remarks>
internal static class KernelTestHelpers
{
    public static uint Encode(
        OpCode op,
        RegType reg1 = RegType.r0,
        RegType reg2 = RegType.r0,
        OpCodeSize size = OpCodeSize.S8)
    {
        return (uint)op
             | ((uint)reg1 << 8)
             | ((uint)reg2 << 13)
             | ((uint)size << 18);
    }

    public static ulong GetRegister(Processor processor, RegType register)
    {
        Span<ulong> registers = stackalloc ulong[32];
        processor.CopyRegisters(registers);
        return registers[(int)register];
    }

    public static ProcessorFault RunToCompletion(Processor processor, int maxSteps = 10_000)
    {
        for (int i = 0; i < maxSteps; i++)
        {
            if (!processor.IsRunning || processor.IsSleeping)
                return processor.GetDiagnosticData();

            processor.Step();
        }

        return processor.GetDiagnosticData();
    }
}

/// <summary>
/// Последовательный сборщик байтов программы: слова инструкций и
/// 64-битные непосредственные операнды.
/// </summary>
internal sealed class ProgramBuilder
{
    private readonly List<byte> _bytes = [];

    public int Position => _bytes.Count;

    public ProgramBuilder Emit(
        OpCode op,
        RegType reg1 = RegType.r0,
        RegType reg2 = RegType.r0,
        OpCodeSize size = OpCodeSize.S8)
    {
        return EmitWord(KernelTestHelpers.Encode(op, reg1, reg2, size));
    }

    public ProgramBuilder EmitWord(uint word)
    {
        _bytes.Add((byte)word);
        _bytes.Add((byte)(word >> 8));
        _bytes.Add((byte)(word >> 16));
        _bytes.Add((byte)(word >> 24));
        return this;
    }

    /// <summary>
    /// Записывает слово инструкции и её 64-битный непосредственный операнд.
    /// </summary>
    public ProgramBuilder EmitImm(
        OpCode op,
        ulong value,
        RegType reg1 = RegType.r0,
        RegType reg2 = RegType.r0,
        OpCodeSize size = OpCodeSize.S64)
    {
        EmitImmOffset(op, value, reg1, reg2, size);
        return this;
    }

    /// <summary>
    /// Записывает слово инструкции и её 64-битный непосредственный операнд.
    /// </summary>
    /// <returns>Смещение записанного операнда (для <see cref="PatchUInt64"/>).</returns>
    public int EmitImmOffset(
        OpCode op,
        ulong value,
        RegType reg1 = RegType.r0,
        RegType reg2 = RegType.r0,
        OpCodeSize size = OpCodeSize.S64)
    {
        Emit(op, reg1, reg2, size);
        Align(8);
        int offset = Position;
        EmitUInt64(value);
        return offset;
    }

    public ProgramBuilder PatchUInt64(int offset, ulong value)
    {
        for (int i = 0; i < 8; i++)
            _bytes[offset + i] = (byte)(value >> (i * 8));
        return this;
    }

    public ProgramBuilder Align(int alignment)
    {
        while (Position % alignment != 0)
            _bytes.Add(0);
        return this;
    }

    public byte[] ToArray() => [.. _bytes];

    private void EmitUInt64(ulong value)
    {
        for (int i = 0; i < 8; i++)
            _bytes.Add((byte)(value >> (i * 8)));
    }
}

/// <summary>
/// Порт-контроллер-заглушка для тестов шины портов и реестра устройств.
/// </summary>
internal sealed class FakePortController : IPortController
{
    public byte ValueToRead { get; set; }
    public byte LastWrittenValue { get; private set; }
    public ulong LastWrittenOffset { get; private set; }
    public int WakeCount { get; private set; }
    public int DisposeCount { get; private set; }
    public int ReadCount { get; private set; }
    public int WriteCount { get; private set; }

    public byte ReadPort(ulong offset)
    {
        ReadCount++;
        return ValueToRead;
    }

    public void WritePort(ulong offset, byte value)
    {
        WriteCount++;
        LastWrittenOffset = offset;
        LastWrittenValue = value;
    }

    public void WakeProcessor() => WakeCount++;

    public void Dispose() => DisposeCount++;
}
