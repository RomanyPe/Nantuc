using Nantuc.Compiler.Asm.Base;
using System;
using System.Collections.Generic;
using System.Text;

namespace Nantuc.Compiler.Asm.Parser;

public partial class AssemblerParser
{
    // ============================================================
    // Директивы секции данных: .byte/.word/.dword/.quad/.ascii/.asciz/.zero.
    // ============================================================
    private bool TryProcessDataDirective(string line, out string? errorMsg)
    {
        errorMsg = null;

        int spaceIdx = line.IndexOfAny([' ', '\t']);
        string directive = spaceIdx < 0 ? line : line[..spaceIdx];
        string args = spaceIdx < 0 ? "" : line[(spaceIdx + 1)..].Trim();
        string dir = directive.ToLowerInvariant();

        switch (dir)
        {
            case ".byte":
            case "db":
                if (args.Length >= 2 && (args[0] == '"' || args[0] == '\''))
                    return TryAddStringData(args, nullTerminated: false, out errorMsg);
                return TryAddIntegerData(args, 1, out errorMsg);

            case ".word": case "dw": return TryAddIntegerData(args, 2, out errorMsg);
            case ".dword": case "dd": return TryAddIntegerData(args, 4, out errorMsg);
            case ".quad": case "dq": return TryAddIntegerData(args, 8, out errorMsg);

            case ".ascii": return TryAddStringData(args, nullTerminated: false, out errorMsg);
            case ".asciz":
            case ".string": return TryAddStringData(args, nullTerminated: true, out errorMsg);

            case ".zero":
            case ".space":
                if (string.IsNullOrWhiteSpace(args))
                { errorMsg = $"{directive} requires a count"; return true; }
                if (!long.TryParse(args, out long cnt) || cnt < 0)
                { errorMsg = $"{directive} count must be a non-negative integer"; return true; }
                AddPendingData(new byte[cnt]);
                return true;
        }
        return false;
    }

    private bool TryAddIntegerData(string args, int width, out string? errorMsg)
    {
        errorMsg = null;
        if (string.IsNullOrWhiteSpace(args))
        { errorMsg = "missing data values"; return true; }

        var parts = args.Split([',', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
        var bytes = new byte[parts.Length * width];
        var relocations = new List<DataRelocation>();

        for (int i = 0; i < parts.Length; i++)
        {
            if (TryParseLong(parts[i], out long value))
            {
                for (int b = 0; b < width; b++)
                    bytes[i * width + b] = (byte)((ulong)value >> (b * 8));
            }
            else if (width == 8)
            {
                // Не число - трактуем как метку. Абсолютный адрес
                // займёт ровно 8 байт и будет подставлен в Build().
                relocations.Add(new DataRelocation(i * width, parts[i]));
                // bytes[i*width ..] остаются нулями (placeholder)
            }
            else
            {
                errorMsg = $"invalid numeric value: {parts[i]} (labels allowed only for 8-byte values)";
                return true;
            }
        }

        AddPendingData(bytes, relocations);
        return true;
    }

    private bool TryAddStringData(string args, bool nullTerminated, out string? errorMsg)
    {
        errorMsg = null;
        args = args.Trim();
        if (args.Length < 2 || (args[0] != '"' && args[0] != '\'') || args[^1] != args[0])
        {
            errorMsg = "string literal expected";
            return true;
        }

        string inner = args[1..^1];
        var bytes = new List<byte>(inner.Length + 1);

        for (int i = 0; i < inner.Length; i++)
        {
            char c = inner[i];
            if (c == '\\')
            {
                if (i + 1 >= inner.Length)
                {
                    errorMsg = "incomplete escape sequence at end of string";
                    return true;
                }

                i++;
                char esc = inner[i];
                switch (esc)
                {
                    case 'n': bytes.Add((byte)'\n'); break;
                    case 't': bytes.Add((byte)'\t'); break;
                    case 'r': bytes.Add((byte)'\r'); break;
                    case '0': bytes.Add(0); break;
                    case '\\': bytes.Add((byte)'\\'); break;
                    case '"': bytes.Add((byte)'"'); break;
                    case '\'': bytes.Add((byte)'\''); break;
                    case 'a': bytes.Add((byte)'\a'); break; // опционально, для полной совместимости с C
                    case 'b': bytes.Add((byte)'\b'); break;
                    case 'f': bytes.Add((byte)'\f'); break;
                    case 'v': bytes.Add((byte)'\v'); break;
                    case 'x':
                        if (i + 2 >= inner.Length
                            || !TryParseHexByte(inner[i + 1], inner[i + 2], out byte hexVal))
                        {
                            errorMsg = "invalid hex escape sequence '\\x'";
                            return true;
                        }
                        bytes.Add(hexVal);
                        i += 2;
                        break;
                    default:
                        errorMsg = $"unknown escape sequence '\\{esc}'";
                        return true;
                }
            }
            else
            {
                bytes.Add((byte)c);
            }
        }

        if (nullTerminated) bytes.Add(0);
        AddPendingData([.. bytes]);
        return true;
    }

    private static bool TryParseHexByte(char high, char low, out byte result)
    {
        result = 0;
        if (!Uri.IsHexDigit(high) || !Uri.IsHexDigit(low))
            return false;

        int hi = high <= '9' ? high - '0' : (char.ToUpperInvariant(high) - 'A' + 10);
        int lo = low <= '9' ? low - '0' : (char.ToUpperInvariant(low) - 'A' + 10);
        result = (byte)((hi << 4) | lo);
        return true;
    }

    private void AddPendingData(byte[] bytes, IReadOnlyList<DataRelocation>? relocations = null)
    {
        _pendingData.Add(new PendingData(
            _pendingLabel,
            bytes,
            relocations ?? [],
            _currentSpan,
            _pendingLabelSpan));
        _pendingLabel = null;
        _pendingLabelSpan = default;
    }
}
