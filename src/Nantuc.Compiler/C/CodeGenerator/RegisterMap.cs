using Nantuc.Common;

namespace Nantuc.Compiler.C.CodeGenerator;

/// <summary>
/// Символические роли регистров, которые использует кодогенератор.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="Scratch0"/>..<see cref="Scratch4"/> и <see cref="AddrScratch"/> -
/// временные регистры кодогенерации. По умолчанию они отображаются на
/// <c>r22..r27</c>, оставляя <c>r0..r21</c> домашними регистрами переменных.
/// Кодогенератор должен обращаться к ним только через этот маппинг: физический
/// пул можно менять, например, чтобы не пересекаться с asm-залоченными регистрами.
/// </para>
/// <para>
/// <see cref="ReturnReg"/> и <see cref="Arg"/> - фиксированные ABI-регистры
/// вызова/возврата, они не являются scratch-ролями и не переназначаются.
/// </para>
/// </remarks>
public sealed class RegisterMap
{
    private static readonly RegType[] DefaultScratchPool =
    [
        RegType.r22, RegType.r23, RegType.r24, RegType.r25, RegType.r26, RegType.r27,
    ];

    internal static IReadOnlyList<RegType> ScratchRegisters => DefaultScratchPool;

    /// <summary>Маппинг по умолчанию: scratch-регистры r22..r27.</summary>
    public static RegisterMap Default { get; } = new();

    public RegType Scratch0 { get; init; } = RegType.r22;
    public RegType Scratch1 { get; init; } = RegType.r23;
    public RegType Scratch2 { get; init; } = RegType.r24;
    public RegType Scratch3 { get; init; } = RegType.r25;
    public RegType Scratch4 { get; init; } = RegType.r26;
    public RegType AddrScratch { get; init; } = CodeGenUtils.ADDR_SCRATCH_REG_EN;

    /// <summary>Регистр результата функции (ABI, фиксирован в r0).</summary>
    public static RegType ReturnReg => RegType.r0;

    /// <summary>Регистр i-го аргумента вызова (ABI, фиксирован в r0..r3).</summary>
    public static RegType Arg(int index) => index is >= 0 and <= 3
        ? (RegType)index
        : throw new ArgumentOutOfRangeException(nameof(index), index, "ABI supports arguments 0..3 in registers.");

    /// <summary>
    /// Строит маппинг scratch-ролей с учётом залоченных регистров (например, из asm).
    /// Если залочен регистр из стандартного scratch-пула, роль получает физический
    /// регистр из домашнего диапазона <c>r4..r21</c> (или <c>r0..r3</c>, если
    /// они свободны); такие регистры возвращаются в
    /// <paramref name="extraReservedForAllocator"/>, чтобы RA не отдал их переменным.
    /// </summary>
    public static RegisterMap Create(
        IReadOnlySet<RegType>? lockedRegisters,
        out IReadOnlySet<RegType> extraReservedForAllocator)
    {
        var locked = lockedRegisters ?? new HashSet<RegType>();
        var extraReserved = new HashSet<RegType>(locked);
        extraReservedForAllocator = extraReserved;

        if (!DefaultScratchPool.Any(locked.Contains))
            return Default;

        var used = new HashSet<RegType>();
        var replacementPool = new List<RegType>();
        for (int i = (int)RegType.r21; i >= (int)RegType.r4; i--)
        {
            var reg = (RegType)i;
            if (!locked.Contains(reg)) replacementPool.Add(reg);
        }
        for (int i = (int)RegType.r3; i >= (int)RegType.r0; i--)
        {
            var reg = (RegType)i;
            if (!locked.Contains(reg)) replacementPool.Add(reg);
        }

        RegType Pick(RegType preferred)
        {
            if (!locked.Contains(preferred) && used.Add(preferred)) return preferred;

            foreach (var candidate in replacementPool)
            {
                if (used.Contains(candidate) || locked.Contains(candidate)) continue;
                used.Add(candidate);
                extraReserved.Add(candidate);
                return candidate;
            }

            throw new InvalidOperationException(
                "Not enough registers to map scratch roles around locked registers.");
        }

        return new RegisterMap
        {
            Scratch0 = Pick(RegType.r22),
            Scratch1 = Pick(RegType.r23),
            Scratch2 = Pick(RegType.r24),
            Scratch3 = Pick(RegType.r25),
            Scratch4 = Pick(RegType.r26),
            AddrScratch = Pick(CodeGenUtils.ADDR_SCRATCH_REG_EN),
        };
    }
}
