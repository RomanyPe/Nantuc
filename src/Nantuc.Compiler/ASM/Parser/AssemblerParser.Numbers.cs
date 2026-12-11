using System.Globalization;
using Nantuc.Common;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.Asm.Parser;

public partial class AssemblerParser
{
    // ============================================================
    // Числовые и регистровые хелперы.
    // ============================================================
    private RegType ParseReg(string s)
    {
        if (NanasmLanguageDefinition.RegisterMap.TryGetValue(s, out RegType reg)) return reg;
        return _asm.ErrorReporter.Throw<RegType>(ErrorCode.Asm_UnknownRegister, DiagnosticData.Of(_currentLine));
    }

    private static bool TryParseSize(string s, out OpCodeSize size)
    {
        switch (s.ToUpperInvariant())
        {
            case "S8": case "8": size = OpCodeSize.S8; return true;
            case "S16": case "16": size = OpCodeSize.S16; return true;
            case "S32": case "32": size = OpCodeSize.S32; return true;
            case "S64": case "64": size = OpCodeSize.S64; return true;
            default: size = default; return false;
        }
    }

    private static bool TryParseLong(string s, out long value)
    {
        var span = s.AsSpan().Trim();
        if (span.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return long.TryParse(span[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);

        return long.TryParse(span, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryParseNumber(string s, out ulong value)
    {
        var span = s.AsSpan().Trim();
        if (span.StartsWith("0x", StringComparison.OrdinalIgnoreCase))
            return ulong.TryParse(span[2..], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out value);

        return ulong.TryParse(span, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    private static bool IsNumber(string s) => TryParseNumber(s, out _);

    private ulong ParseNumber(string s)
    {
        if (TryParseNumber(s, out ulong value))
            return value;

        return _asm.ErrorReporter.Throw<ulong>(ErrorCode.Asm_InvalidInstruction, DiagnosticData.Of(_currentLine));
    }

    /// <summary>
    /// Пытается распарсить операнд как число. Если это не число, проверяет, что оно не начинается с цифры
    /// (чтобы отсечь кривые литералы и переполнения ulong до интерпретации их как меток).
    /// </summary>
    private bool TryParseNumberOperand(string operand, out ulong value)
    {
        if (TryParseNumber(operand, out value))
            return true;

        if (operand.Length > 0 && char.IsDigit(operand[0]))
            _asm.ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction, DiagnosticData.Of(_currentLine));

        return false;
    }
}
