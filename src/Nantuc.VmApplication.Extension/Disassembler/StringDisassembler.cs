using Nantuc.Common;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.VmApplication.Project;
using System.Text;

namespace Nantuc.VmApplication.Extensions.Disassembler;

public static class StringDisassembler
{
    extension(CompilationResult res)
    {
        /// <summary>
        /// Метод - extension
        /// Нужен для дизассемблирования готовой программы 1 методом без параметров
        /// </summary>
        /// <returns> Возвращает готовую строку дизассемблера </returns>
        public string DisassembleToString() => res.Success 
            ? Disassemble(res.Program, res.CodeSize, res.StartAdress)
            : "(no program)";
    }

    /// <summary>
    /// Дизассемблирование программы в готовую строку
    /// </summary>
    /// <param name="program"> ReadOnySpan программы </param>
    /// <param name="codeSize"> Размер блока кода </param>
    /// <param name="baseAddress"> Стартовый адрес с которого будет дизассемблирование</param>
    /// <returns></returns>
    public static string Disassemble(ReadOnlySpan<byte> program, int codeSize, ulong baseAddress = 0)
    {
        StringBuilder sb = new();
        int pos = 0;
        int size = program.Length;
        int length = 0;

        // Имитируем программный счетчик (IP) как в CPU
        ulong currentIp = baseAddress;

        while (pos < size)
        {
            // ==========================================
            // ДОСТИГЛИ СЕКЦИИ ДАННЫХ
            // ==========================================
            if (pos >= codeSize)
            {
                sb.AppendLine($"--- data section ({size - codeSize} bytes) ---");

                // Выводим данные по 8 байт (как 64-битные слова)
                WriteSectionData(program, sb, ref pos, size, ref length, ref currentIp);
                break;
            }

            // Проверяем, хватает ли байт на саму инструкцию в массиве
            if (pos + 4 > size)
            {
                sb.AppendLine($"{currentIp:X8}: incomplete instruction, {size - pos} bytes missing>");
                break;
            }

            uint instruction = BitConverter.ToUInt32(program.Slice(pos, 4));
            var opcode = InstructionDecoder.GetOpCode(instruction);


            string decoded = InstructionEncoder.Decode(instruction);
            sb.Append($"{currentIp:X8}: {instruction:X8}   {decoded}");

            // Симулируем шаг процессора: прочитали инструкцию, продвинули IP и POS
            ulong nextIp = currentIp + 4;
            int nextPos = pos + 4;

            if (InstructionDecoder.HasNeed64IntData(opcode))
            {
                // Выравнивание строго по абсолютному адресу IP, как в CPU
                ulong alignedIp = (nextIp + 7) & ~7UL;
                long pad = (long)(alignedIp - nextIp);

                // Сдвигаем позицию в массиве на величину паддинга
                nextPos += (int)pad;
                nextIp = alignedIp;

                if (nextPos + 8 <= size)
                {
                    ulong data = BitConverter.ToUInt64(program.Slice(nextPos, 8));
                    sb.Append($"  data = 0x{data:X16} ({data})");
                    nextPos += 8;
                    nextIp += 8;
                }
                else
                {
                    sb.Append($"  <insufficient bytes for data>");
                    sb.AppendLine();
                    break;
                }
            }

            currentIp = nextIp;
            pos = nextPos;
            length++;
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static void WriteSectionData(ReadOnlySpan<byte> program, StringBuilder sb, ref int pos, int size, ref int length, ref ulong currentIp)
    {
        while (pos < size)
        {
            int chunkSize = Math.Min(8, size - pos);
            ulong chunkVal = ReadChunkValue(program, pos, chunkSize);
            string hexBytes = FormatChunkBytes(program, pos, chunkSize);
            string decodedStr = FormatDecodedString(program, pos, chunkSize);

            // Выводим: Адрес | Hex байты | Значение | Строка
            sb.AppendLine($"{currentIp:X8}: {hexBytes} .data 0x{chunkVal:X16}{decodedStr}");

            pos += chunkSize;
            currentIp += (ulong)chunkSize;
            length++;
        }
    }

    // Собираем 8 байт в 64-битное число (Little-Endian)
    private static ulong ReadChunkValue(ReadOnlySpan<byte> program, int pos, int chunkSize)
    {
        ulong chunkVal = 0;
        for (int i = 0; i < chunkSize; i++)
            chunkVal |= (ulong)program[pos + i] << (i * 8);
        return chunkVal;
    }

    // Формируем hex-строку байт (с выравниванием для последнего чанка)
    private static string FormatChunkBytes(ReadOnlySpan<byte> program, int pos, int chunkSize)
    {
        string hexBytes = "";
        for (int i = 0; i < 8; i++)
        {
            if (i < chunkSize) hexBytes += $"{program[pos + i]:X2} ";
            else hexBytes += "   ";
        }
        return hexBytes;
    }

    // Пытаемся декодировать как строку (char = S16, 2 байта на символ)
    private static string FormatDecodedString(ReadOnlySpan<byte> program, int pos, int chunkSize)
    {
        string str = "";
        for (int i = 0; i < chunkSize; i += 2)
        {
            if (i + 1 >= chunkSize) continue;

            ushort c = (ushort)(program[pos + i] | (program[pos + i + 1] << 8));
            if (c == 0) break; // Конец строки
            // Если символ печатный (ASCII), добавляем, иначе точку
            if (c >= 32 && c < 127) str += (char)c;
            else str += ".";
        }
        return string.IsNullOrEmpty(str) ? "" : $"  \"{str}\"";
    }
}
