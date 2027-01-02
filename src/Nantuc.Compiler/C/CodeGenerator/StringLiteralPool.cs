using Nantuc.Compiler.Asm.Base;
using Nantuc.Compiler.C.AST;

namespace Nantuc.Compiler.C.CodeGenerator;

// ============================================================
// StringLiteralPool - статическая таблица строковых литералов.
//
// Каждый литерал "..." становится NUL-терминированным char[] в секции
// данных под меткой __str_N. Одинаковые литералы интернируются
// (один адрес на все вхождения), как в C.
//
// char в Nantuc C - 2 байта (S16, UTF-16 code unit), поэтому данные
// пишутся как UTF-16LE: "hi" -> 68 00 69 00 00 00.
//
// В .data нет read-only сегмента, поэтому литералы технически
// мутабельны (p[0] = 'H' соберётся и выполнится). const в Nantuc C -
// compile-time гарантия, а не защита памяти.
// ============================================================
public sealed class StringLiteralPool
{
    private const int Alignment = 8;
    private const int CharSize = 2;          // sizeof(char) в Nantuc C

    private readonly Dictionary<string, string> _labelsByContent = new(StringComparer.Ordinal);
    private readonly List<(string Label, byte[] Data, Nantuc.Diagnostics.SourceSpan SourceSpan)> _literals = [];

    /// <summary>Метка литерала в секции данных; литерал регистрируется при первом обращении.</summary>
    public string GetLabel(StringLiteralNode literal)
    {
        string key = literal.Text;
        if (_labelsByContent.TryGetValue(key, out var existing))
            return existing;

        string label = $"__str_{_literals.Count}";
        _labelsByContent[key] = label;
        _literals.Add((label, BuildData(literal.Text), literal.SourceSpan));
        return label;
    }

    /// <summary>Эмиссия всех зарегистрированных строк (вызывается после кодогенерации тел функций).</summary>
    public void EmitData(AssemblerBase asm)
    {
        foreach (var (label, data, sourceSpan) in _literals)
        {
            using var spanScope = asm.PushSourceSpan(sourceSpan);
            asm.EmitData(label, data);
        }
    }

    /// <summary>
    /// char-ы + NUL, дополненные до 8 байт: одинаковая раскладка в
    /// DirectAssembler и IRAssembler (см. тесты сравнения байткода).
    /// </summary>
    private static byte[] BuildData(string text)
    {
        int size = (text.Length + 1) * CharSize;              // + завершающий '\0'
        int padded = (size + Alignment - 1) & ~(Alignment - 1);
        byte[] data = new byte[padded];                       // хвост уже нулевой

        for (int i = 0; i < text.Length; i++)
        {
            char c = text[i];
            data[i * CharSize] = (byte)(c & 0xFF);
            data[i * CharSize + 1] = (byte)(c >> 8);
        }
        return data;
    }
}
