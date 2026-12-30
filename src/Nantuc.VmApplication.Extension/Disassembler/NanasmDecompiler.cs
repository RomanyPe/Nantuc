using Nantuc.Common;
using Nantuc.VmApplication.Project;
using System.Text;

namespace Nantuc.VmApplication.Extensions.Disassembler;

/// <summary>
/// Преобразует результат дизассемблирования обратно в исходник Nanasm,
/// который можно скомпилировать ассемблером Nantuc.
/// </summary>
/// <remarks>
/// <para>
/// Адреса переходов, вызовов и абсолютных обращений к памяти заменяются
/// синтетическими метками <c>label_1</c>, <c>label_2</c>, ... (по возрастанию адреса).
/// Секция данных выводится одной последовательностью директив <c>.byte</c> без
/// разделения на типы, по 8 байт на директиву (последняя может быть короче).
/// </para>
/// <para>
/// Для побайтового совпадения при повторной сборке начало секции данных должно
/// быть выровнено на 8 байт: так её и размещает <c>DirectAssembler</c>. Для
/// <c>CompilationResult</c> это означает <c>codeSize = compilation.CodeSize</c>.
/// </para>
/// </remarks>
public static class NanasmDecompiler
{
    extension(CompilationResult res)
    {
        /// <summary>
        /// Возвращает компилируемый исходник Nanasm для результата компиляции.
        /// </summary>
        /// <param name="codeSize">
        /// Размер секции кода. Если не задан, весь образ считается кодом.
        /// </param>
        public string DecompileToNanasm(int? codeSize = null)
            => res.Success
                ? Decompile(res.Disassemble(codeSize))
                : "(no program)";
    }

    /// <summary>
    /// Возвращает компилируемый исходник Nanasm для результата дизассемблирования.
    /// </summary>
    /// <exception cref="NotSupportedException">
    /// Образ содержит неразобранные байты, неполную инструкцию или секцию данных,
    /// которую ассемблер не сможет разместить по тому же адресу.
    /// </exception>
    public static string Decompile(DisassemblyResult result)
    {
        ArgumentNullException.ThrowIfNull(result);

        var sb = new StringBuilder();
        Decompile(sb, result);
        return sb.ToString();
    }

    /// <summary>
    /// Записывает компилируемый исходник Nanasm в <paramref name="sb"/>.
    /// </summary>
    public static void Decompile(StringBuilder sb, DisassemblyResult result)
    {
        ArgumentNullException.ThrowIfNull(sb);
        ArgumentNullException.ThrowIfNull(result);

        ValidateResult(result);
        var labels = AssignLabels(CollectLabelAddresses(result));
        AppendTextSection(sb, result.Instructions, labels);
        AppendDataSection(sb, result.DataChunks, labels);
    }

    private static void ValidateResult(DisassemblyResult result)
    {
        if (result.BytesConsumed < result.TotalSize)
            throw new NotSupportedException(
                $"The image has {result.TotalSize - result.BytesConsumed} undecoded trailing byte(s). " +
                "The code size must end on an instruction boundary.");

        foreach (var inst in result.Instructions)
        {
            if (RequiresData64(inst.OpCode) && !inst.HasData64)
                throw new NotSupportedException(
                    $"Instruction {inst.OpCode.AsText} at 0x{inst.Address:X} is truncated: " +
                    "its 64-bit operand is missing.");
        }

        if (result.DataChunks.Length > 0)
        {
            ulong dataOffset = result.DataChunks[0].Address - result.BaseAddress;
            if (dataOffset % 8 != 0)
                throw new NotSupportedException(
                    "The .data section starts at offset 0x" + dataOffset.ToString("X") +
                    ", which is not 8-byte aligned. The assembler aligns data on an 8-byte boundary, " +
                    "so byte-for-byte reconstruction is impossible. " +
                    "Pass the code section size including alignment padding as the code size.");
        }
    }

    private static SortedSet<ulong> CollectLabelAddresses(DisassemblyResult result)
    {
        var instructionAddresses = new HashSet<ulong>();
        foreach (var inst in result.Instructions)
            instructionAddresses.Add(inst.Address);

        var dataAddresses = new HashSet<ulong>();
        foreach (var chunk in result.DataChunks)
            dataAddresses.Add(chunk.Address);

        var labelAddresses = new SortedSet<ulong>();
        foreach (var inst in result.Instructions)
        {
            if (inst.Data64 is not ulong operand)
                continue;

            if (IsLabelOperand(inst.OpCode, operand, instructionAddresses, dataAddresses))
                labelAddresses.Add(operand);
        }
        return labelAddresses;
    }

    private static bool IsLabelOperand(
        OpCode opCode,
        ulong operand,
        HashSet<ulong> instructionAddresses,
        HashSet<ulong> dataAddresses)
    {
        switch (opCode)
        {
            case OpCode.JMP:
            case OpCode.JZ:
            case OpCode.JNZ:
            case OpCode.JG:
            case OpCode.JL:
            case OpCode.JA:
            case OpCode.JB:
            case OpCode.CALL:
                return instructionAddresses.Contains(operand);

            case OpCode.LDI:
                return dataAddresses.Contains(operand);

            case OpCode.LOAD:
            case OpCode.STORE:
#if ENABLE_UNSAFE_OPCODES
            case OpCode.LOAD_UNSAFE:
            case OpCode.STORE_UNSAFE:
#endif
                return instructionAddresses.Contains(operand) || dataAddresses.Contains(operand);

            default:
                return false;
        }
    }

    private static Dictionary<ulong, string> AssignLabels(SortedSet<ulong> labelAddresses)
    {
        var labels = new Dictionary<ulong, string>();
        int labelNumber = 1;
        foreach (ulong address in labelAddresses)
            labels[address] = $"label_{labelNumber++}";
        return labels;
    }

    private static void AppendTextSection(
        StringBuilder sb,
        IReadOnlyList<DecodedInstruction> instructions,
        IReadOnlyDictionary<ulong, string> labels)
    {
        sb.AppendLine(".text");
        foreach (var inst in instructions)
        {
            if (labels.TryGetValue(inst.Address, out string? label))
                sb.Append(label).Append(':').AppendLine();

            sb.Append("    ").AppendLine(FormatInstruction(inst, labels));
        }
    }

    private static void AppendDataSection(
        StringBuilder sb,
        IReadOnlyList<DecodedDataChunk> dataChunks,
        IReadOnlyDictionary<ulong, string> labels)
    {
        if (dataChunks.Count == 0)
            return;

        sb.AppendLine();
        sb.AppendLine(".data");

        foreach (var chunk in dataChunks)
        {
            if (labels.TryGetValue(chunk.Address, out string? label))
                sb.Append(label).Append(':').AppendLine();

            sb.Append("    .byte ");
            int length = Math.Min(chunk.ByteLength, chunk.Bytes.Length);
            for (int i = 0; i < length; i++)
            {
                if (i > 0)
                    sb.Append(", ");
                sb.Append("0x").Append(chunk.Bytes[i].ToString("X2"));
            }
            sb.AppendLine();
        }
    }

    private static string FormatInstruction(
        DecodedInstruction inst, IReadOnlyDictionary<ulong, string> labels)
    {
        OpCode op = inst.OpCode;
        string mnemonic = op.AsText;
        string reg1 = inst.Reg1.AsText;
        string reg2 = inst.Reg2.AsText;

        return op switch
        {
            OpCode.NOP or OpCode.END or OpCode.RET or OpCode.HALT or OpCode.WAKE
                => mnemonic,

            OpCode.MOV or OpCode.MOD or OpCode.ADD or OpCode.SUB or OpCode.AND or OpCode.OR or
            OpCode.XOR or OpCode.IN or OpCode.OUT or OpCode.SHR or OpCode.SHL or OpCode.DIV or
            OpCode.MULT_INT or OpCode.CMP or OpCode.TEST
                => $"{mnemonic} {reg1}, {reg2}",

            OpCode.JMP_IND or OpCode.CALL_IND or OpCode.WAKE_INT or OpCode.INC or OpCode.DEC or
            OpCode.NOT or OpCode.PUSH or OpCode.POP
                => $"{mnemonic} {reg1}",

            OpCode.LDI
                => $"{mnemonic} {reg1}, {FormatOperand(inst, labels)}",

            OpCode.LOAD or OpCode.STORE
                => $"{mnemonic}.{inst.DataSize.AsText} {reg1}, {FormatOperand(inst, labels)}",

            OpCode.LOAD_IND or OpCode.STORE_IND
                => $"{mnemonic}.{inst.DataSize.AsText} {reg1}, {reg2}",

            OpCode.JMP or OpCode.JZ or OpCode.JNZ or OpCode.JG or OpCode.JL or OpCode.JA or
            OpCode.JB or OpCode.CALL
                => $"{mnemonic} {FormatOperand(inst, labels)}",

            OpCode.CASTZ or OpCode.CASTS
                => $"{mnemonic}.{inst.DataSize.AsText} {reg1}",

#if ENABLE_UNSAFE_OPCODES
            OpCode.LOAD_UNSAFE or OpCode.STORE_UNSAFE
                => $"{mnemonic}.{inst.DataSize.AsText} {reg1}, {FormatOperand(inst, labels)}",

            OpCode.LOAD_IND_UNSAFE or OpCode.STORE_IND_UNSAFE
                => $"{mnemonic}.{inst.DataSize.AsText} {reg1}, {reg2}",
#endif

            _ => throw new NotSupportedException(
                $"Opcode 0x{(byte)op:X2} at 0x{inst.Address:X} is not supported by Nanasm.")
        };
    }

    private static string FormatOperand(
        DecodedInstruction inst, IReadOnlyDictionary<ulong, string> labels)
    {
        ulong value = inst.Data64!.Value;
        return labels.TryGetValue(value, out string? label)
            ? label
            : $"0x{value:X}";
    }

    private static bool RequiresData64(OpCode op) => op is
        OpCode.LDI or OpCode.LOAD or OpCode.STORE or
        OpCode.CALL or OpCode.JMP or OpCode.JZ or OpCode.JNZ or OpCode.JG or OpCode.JL or
        OpCode.JA or OpCode.JB
#if ENABLE_UNSAFE_OPCODES
        or OpCode.LOAD_UNSAFE or OpCode.STORE_UNSAFE
#endif
        ;
}
