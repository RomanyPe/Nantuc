using Nantuc.Common;
using System.Collections.Frozen;
using System.Text.RegularExpressions;

namespace Nantuc.Compiler.Asm;

/// <summary>
/// Централизованное описание ассемблерного языка (ISA Nantuc).
///
/// Единственный source of truth - карты и множества ниже.
/// Регексы и производные коллекции строятся из них, поэтому drift невозможен.
///
/// Reflection не используется намеренно: карты явные, чтобы работать
/// в NativeAOT/trimming и без аллокаций на горячем пути ассемблера.
/// </summary>
public static class NanasmLanguageDefinition
{
    private static FrozenDictionary<string, OpCode> BuildOpCodeMap()
    {
        int count = OpCodeExtension.LastValueInt + 1;
        var items = new KeyValuePair<string, OpCode>[count];
        for (int i = 0; i < count; i++)
        {
            var op = (OpCode)i;
            items[i] = new KeyValuePair<string, OpCode>(op.AsText, op);
        }

        return items.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    private static FrozenDictionary<string, RegType> BuildRegisterMap()
    {
        int count = RegTypeExtension.LastValueInt + 1;
        var items = new KeyValuePair<string, RegType>[count];
        for (int i = 0; i < count; i++)
        {
            var op = (RegType)i;
            items[i] = new KeyValuePair<string, RegType>(op.AsText, op);
        }

        return items.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    private static FrozenDictionary<string, OpCodeSize> BuildOpCodeSizeMap()
    {
        int count = OpCodeSizeExtension.LastValueInt + 1;
        var items = new KeyValuePair<string, OpCodeSize>[count];
        for (int i = 0; i < count; i++)
        {
            var op = (OpCodeSize)i;
            items[i] = new KeyValuePair<string, OpCodeSize>(op.AsText, op);
        }

        return items.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    private static FrozenDictionary<string, BiosStatus> BuildBiosStatusMap()
    {
        int count = BiosStatusExtension.LastValueInt + 1;
        var items = new KeyValuePair<string, BiosStatus>[count];
        for (int i = 0; i < count; i++)
        {
            var status = (BiosStatus)i;
            items[i] = new KeyValuePair<string, BiosStatus>(status.AsText, status);
        }

        return items.ToFrozenDictionary(StringComparer.OrdinalIgnoreCase);
    }

    // ------------------------------------------------------------------
    // Основные словари и множества (Source of Truth)
    // ------------------------------------------------------------------

    /// <summary>Мнемоника -> OpCode. Регистронезависимо.</summary>
    public static FrozenDictionary<string, OpCode> MnemonicMap { get; } = BuildOpCodeMap();

    /// <summary>Размер операнда (byte, word, dword и т.д.) -> OpCodeSize. Регистронезависимо.</summary>
    public static FrozenDictionary<string, OpCodeSize> OpCodeSizeMap { get; } = BuildOpCodeSizeMap();

    /// <summary>Имя регистра -> RegType. Регистронезависимо.</summary>
    public static FrozenDictionary<string, RegType> RegisterMap { get; } = BuildRegisterMap();

    /// <summary>Имя статуса BIOS -> BiosStatus. Регистронезависимо.</summary>
    public static FrozenDictionary<string, BiosStatus> BiosStatusMap { get; } = BuildBiosStatusMap();

    /// <summary>Директивы объявления секций (.text, .data и т.д.). Регистронезависимо.</summary>
    public static FrozenSet<string> SectionDirectives { get; } = FrozenSet.ToFrozenSet(
        [
            ".data", ".bss", ".section .data", ".section .bss",
            ".text", ".code", ".section .text", ".section .code"
        ],
        StringComparer.OrdinalIgnoreCase
    );

    /// <summary>Директивы определения и резервирования данных (.byte, db, .ascii и т.д.). Регистронезависимо.</summary>
    public static FrozenSet<string> DataDirectives { get; } = FrozenSet.ToFrozenSet(
        [
            ".byte", "db",
            ".word", "dw",
            ".dword", "dd",
            ".quad", "dq",
            ".ascii", ".asciz", ".string",
            ".zero", ".space"
        ],
        StringComparer.OrdinalIgnoreCase
    );

    // ------------------------------------------------------------------
    // Производные множества и регексы - из ключей карт (никакого drift'а).
    // ------------------------------------------------------------------

    /// <summary>Мнемоники инструкций (ключи <see cref="MnemonicMap"/>).</summary>
    public static FrozenSet<string> Mnemonics { get; } =
        MnemonicMap.Keys.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    public static FrozenSet<string> BiosStatusConstValues { get; } =
        BiosStatusMap.Keys.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Имена регистров (ключи <see cref="RegisterMap"/>).</summary>
    public static FrozenSet<string> Registers { get; } =
        RegisterMap.Keys.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Модификаторы размера операндов (ключи <see cref="OpCodeSizeMap"/>).</summary>
    public static FrozenSet<string> OpCodeSizes { get; } =
        OpCodeSizeMap.Keys.ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    /// <summary>Все директивы ассемблера (объединение секций и данных).</summary>
    public static FrozenSet<string> Directives { get; } =
        SectionDirectives.Union(DataDirectives).ToFrozenSet(StringComparer.OrdinalIgnoreCase);


    public static Regex BiosStatusConstRegex { get; } = WordRegexBuilder.Build(BiosStatusConstValues);

    /// <summary>Регекс для распознавания мнемоник (с word-boundary).</summary>
    public static Regex MnemonicRegex { get; } = WordRegexBuilder.Build(Mnemonics);

    /// <summary>Регекс для распознавания регистров (с word-boundary).</summary>
    public static Regex RegisterRegex { get; } = WordRegexBuilder.Build(Registers);

    /// <summary>Регекс для распознавания модификаторов размера.</summary>
    public static Regex OpCodeSizeRegex { get; } = WordRegexBuilder.Build(OpCodeSizes);

    /// <summary>Регекс для распознавания директив (с учётом ведущей точки).</summary>
    public static Regex DirectiveRegex { get; } = WordRegexBuilder.Build(Directives);
}
