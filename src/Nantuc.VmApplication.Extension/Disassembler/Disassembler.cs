using Nantuc.Common;
using Nantuc.VmApplication.Project;
using System.Collections.Immutable;
using System.Text;

namespace Nantuc.VmApplication.Extensions.Disassembler;

public static class Disassembler
{
    extension(CompilationResult res)
    {
        public DisassemblyResult Disassemble(int? codeSize = null)
        {
            ThrowIfNotSucces(res);
            return Disassemble(res.Program!, codeSize, res.StartAdress);
        }
    }

    /// <summary>
    /// Разбирает сырой образ программы на инструкции и чанки секции данных.
    /// </summary>
    /// <param name="program">Байты образа программы.</param>
    /// <param name="codeSize">
    /// Размер секции кода в байтах. Если не задан, весь образ считается кодом.
    /// </param>
    /// <param name="baseAddress">Адрес, по которому загружен образ.</param>
    public static DisassemblyResult Disassemble(
        ReadOnlySpan<byte> program, int? codeSize = null, ulong baseAddress = 0)
    {
        int size = program.Length;
        int actualCodeSize = ValidateCodeSize(codeSize, size);

        var instrBuilder = ImmutableArray.CreateBuilder<DecodedInstruction>();
        var dataBuilder = ImmutableArray.CreateBuilder<DecodedDataChunk>();

        int pos = DecodeCode(program, actualCodeSize, baseAddress, instrBuilder, out ulong currentIp);

        // Входим в данные, только если реально дошли до codeSize (или прошли его из-за data64).
        // Если код оборвался на "неполной" инструкции - оставшиеся байты не трактуем как данные
        // (полное соответствие строковой версии).
        if (pos >= actualCodeSize)
            DecodeData(program, ref pos, ref currentIp, dataBuilder);

        return new DisassemblyResult(
            instrBuilder.ToImmutable(),
            dataBuilder.ToImmutable(),
            baseAddress,
            actualCodeSize,
            totalSize: size,
            bytesConsumed: pos);
    }

    private static int ValidateCodeSize(int? codeSize, int size)
    {
        // Если codeSize не задан - весь поток считается кодом (обратная совместимость)
        int actualCodeSize = codeSize ?? size;
        if (actualCodeSize < 0 || actualCodeSize > size)
            throw new ArgumentOutOfRangeException(nameof(codeSize),
                $"codeSize ({actualCodeSize}) must be in [0, {size}]");
        return actualCodeSize;
    }

    private static int DecodeCode(
        ReadOnlySpan<byte> program,
        int actualCodeSize,
        ulong baseAddress,
        ImmutableArray<DecodedInstruction>.Builder instrBuilder,
        out ulong currentIp)
    {
        int size = program.Length;
        int pos = 0;
        currentIp = baseAddress;

        while (pos < actualCodeSize && pos + 4 <= size)
        {
            uint raw = BitConverter.ToUInt32(program.Slice(pos, 4));
            var decoded = InstructionDecoder.DecodeRawInstToEnums(raw);

            ulong nextIp = currentIp + 4;
            int nextPos = pos + 4;
            int byteLength = 4;
            ulong? data64 = null;

            if (InstructionDecoder.HasNeed64IntData(decoded.OpCode))
            {
                // Выравнивание строго по абсолютному IP, как в CPU
                ulong alignedIp = nextIp.AlignUp(8UL);
                int pad = (int)(alignedIp - nextIp);
                nextPos += pad;
                nextIp = alignedIp;

                if (nextPos + 8 <= size)
                {
                    data64 = BitConverter.ToUInt64(program.Slice(nextPos, 8));
                    nextPos += 8;
                    nextIp += 8;
                    byteLength += pad + 8;
                }
                else
                {
                    // Данные обрезаны - фиксируем инструкцию как есть и выходим
                    instrBuilder.Add(new DecodedInstruction(
                        currentIp, raw,
                        decoded.OpCode, decoded.Reg1, decoded.Reg2, decoded.DataSizeCode,
                        Data64: null,
                        ByteLength: byteLength + pad));
                    pos = size;
                    break;
                }
            }

            instrBuilder.Add(new DecodedInstruction(
                currentIp, raw,
                decoded.OpCode, decoded.Reg1, decoded.Reg2, decoded.DataSizeCode,
                data64, byteLength));

            currentIp = nextIp;
            pos = nextPos;
        }
        return pos;
    }

    private static void DecodeData(
        ReadOnlySpan<byte> program,
        ref int pos,
        ref ulong currentIp,
        ImmutableArray<DecodedDataChunk>.Builder dataBuilder)
    {
        int size = program.Length;
        while (pos < size)
        {
            int chunkSize = Math.Min(8, size - pos);

            // Собираем 8 байт в 64-битное число (Little-Endian)
            ulong chunkVal = 0;
            byte[] bytes = new byte[chunkSize];
            for (int i = 0; i < chunkSize; i++)
            {
                bytes[i] = program[pos + i];
                chunkVal |= (ulong)program[pos + i] << (i * 8);
            }

            string? decodedStr = DecodeChunkString(program, pos, chunkSize);
            dataBuilder.Add(new DecodedDataChunk(
                currentIp, chunkVal, bytes, decodedStr, chunkSize));

            pos += chunkSize;
            currentIp += (ulong)chunkSize;
        }
    }

    // Пытаемся декодировать как строку (char = UTF-16LE, 2 байта на символ)
    private static string? DecodeChunkString(ReadOnlySpan<byte> program, int pos, int chunkSize)
    {
        var strBuf = new StringBuilder();
        for (int i = 0; i + 1 < chunkSize; i += 2)
        {
            ushort c = (ushort)(program[pos + i] | (program[pos + i + 1] << 8));
            if (c == 0) break; // Конец строки
            strBuf.Append(c >= 32 && c < 127 ? (char)c : '.');
        }
        return strBuf.Length > 0 ? strBuf.ToString() : null;
    }

    private static void ThrowIfNotSucces(CompilationResult res)
    {
        if (!res.Success)
            throw new InvalidOperationException();
    }
}
