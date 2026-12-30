using Nantuc.Common;
using Nantuc.Compiler.C.AST;

namespace Nantuc.Compiler.C.CodeGenerator.RegistersAlloc;

public static partial class RegisterAllocator
{
    private const int TotalRegisters = 32;

    private static readonly HashSet<RegType> ReservedRegs = BuildDefaultReservedRegisters();
    private static readonly HashSet<RegType> CallClobberedColors =
    [
        RegType.r0, RegType.r1, RegType.r2, RegType.r3,
    ];

    private static HashSet<RegType> BuildDefaultReservedRegisters()
    {
        var reserved = new HashSet<RegType>(RegisterMap.ScratchRegisters)
        {
            RegType.rFL,
            RegType.rSP,
            RegType.rHP,
            RegType.rIP
        };
        return reserved;
    }

    internal static HashSet<RegType> BuildReservedRegisters(IReadOnlySet<RegType>? extraReserved = null)
    {
        var reserved = new HashSet<RegType>(ReservedRegs);
        if (extraReserved is not null) reserved.UnionWith(extraReserved);
        return reserved;
    }

    private static List<RegType> GetAvailableRegisters(HashSet<RegType> reserved)
    {
        var regs = new List<RegType>(TotalRegisters);
        for (int i = 0; i < TotalRegisters; i++)
        {
            var reg = (RegType)i;
            if (!reserved.Contains(reg)) regs.Add(reg);
        }
        return regs;
    }

    private static string TypeKey(VariableNode v)
        => v.IsPointer ? "\0ptr" : v.Type;

    public static RegisterAllocationResult AllocateRegisters(
        FunctionNode func,
        Dictionary<string, VariableNode> localVars,
        Dictionary<string, StructLayout> structTable,
        IReadOnlySet<RegType>? extraReserved = null)
    {
        var candidates = CollectCandidates(func, localVars, structTable);
        var result = new RegisterAllocationResult();
        if (candidates.Count == 0) return result;

        var typeKeys = candidates.ToDictionary(kv => kv.Key, kv => TypeKey(kv.Value), StringComparer.Ordinal);
        var regs = GetAvailableRegisters(BuildReservedRegisters(extraReserved));
        var cfg = CfgBuilder.Build(func);
        var preferredColors = BuildPreferredColors(func);

        var live = new HashSet<string>(candidates.Keys, StringComparer.Ordinal);
        var spilled = new HashSet<string>(StringComparer.Ordinal);

        ColorVariables(cfg, typeKeys, regs, preferredColors, live, spilled, result);

        foreach (var s in spilled) result.VarToRegister[s] = null;
        result.SpillCount = spilled.Count;

#if DEBUG
        VerifyAllocation(cfg, result.VarToRegister);
#endif
        return result;
    }

    private static Dictionary<string, VariableNode> CollectCandidates(
        FunctionNode func,
        Dictionary<string, VariableNode> localVars,
        Dictionary<string, StructLayout> structTable)
    {
        var candidates = new Dictionary<string, VariableNode>(StringComparer.Ordinal);
        foreach (var (name, v) in localVars)
        {
            if (v.IsArray || v.IsPointer || structTable.ContainsKey(v.Type))
                continue;
            candidates[name] = v;
        }

        foreach (var a in VariableAccessAnalyzer.CollectAddressTakenVars(func.Body))
            candidates.Remove(a);
        return candidates;
    }

    private static Dictionary<string, RegType> BuildPreferredColors(FunctionNode func)
    {
        var preferredColors = new Dictionary<string, RegType>(StringComparer.Ordinal);
        for (int i = 0; i < Math.Min(4, func.Parameters.Count); i++)
            preferredColors[func.Parameters[i].Name] = (RegType)i;
        return preferredColors;
    }

    private static void ColorVariables(
        CfgResult cfg,
        Dictionary<string, string> typeKeys,
        List<RegType> regs,
        Dictionary<string, RegType> preferredColors,
        HashSet<string> live,
        HashSet<string> spilled,
        RegisterAllocationResult result)
    {
        while (true)
        {
            Liveness.Run(cfg.Rpo, live);
            var graph = InterferenceGraph.Build(cfg.Rpo, live, typeKeys);
            var forbiddenColors = BuildForbiddenColors(cfg, live);
            var colorer = new CoalescingColorer(graph, regs, preferredColors, forbiddenColors);
            colorer.Run();

            if (colorer.Spills.Count == 0)
            {
                ApplyColoring(cfg, live, colorer, result);
                break;
            }

            foreach (var s in colorer.Spills) { live.Remove(s); spilled.Add(s); }
            if (live.Count == 0) break;
        }
    }

    private static Dictionary<string, HashSet<RegType>> BuildForbiddenColors(
        CfgResult cfg, HashSet<string> live)
    {
        var forbiddenColors = new Dictionary<string, HashSet<RegType>>(StringComparer.Ordinal);
        foreach (var name in CollectCallClobberedVariables(cfg, live))
            forbiddenColors[name] = CallClobberedColors;
        return forbiddenColors;
    }

    private static void ApplyColoring(
        CfgResult cfg,
        HashSet<string> live,
        CoalescingColorer colorer,
        RegisterAllocationResult result)
    {
        foreach (var n in live)
        {
            var r = colorer.Color[n];
            result.VarToRegister[n] = r;
            result.UsedRegisters.Add(r);
        }
        result.CoalescedCount = colorer.CoalescedCount;

        foreach (var ins in cfg.Instructions)
        {
            if (TryGetElidedCopySource(ins, colorer.Color, out var source))
                result.ElideCopies.Add(source);

            MarkDeadAfterUse(ins, live, result);
        }
    }

    private static bool TryGetElidedCopySource(
        IrInstruction ins, Dictionary<string, RegType> color, out ASTNode source)
    {
        source = null!;
        if (!ins.IsCopy || ins.Source is null) return false;
        if (!color.TryGetValue(ins.Defs[0], out var rd)) return false;
        if (!color.TryGetValue(ins.Uses[0], out var rs) || rd != rs) return false;

        source = ins.Source;
        return true;
    }

    private static void MarkDeadAfterUse(
        IrInstruction ins, HashSet<string> live, RegisterAllocationResult result)
    {
        foreach (var site in ins.UseSites)
        {
            if (!live.Contains(site.Name)) continue;
            if (ins.LiveOut.Contains(site.Name) || ins.Defs.Contains(site.Name)) continue;
            if (ins.Uses.Count(u => u == site.Name) != 1) continue;
            result.DeadAfterUse.Add(site);
        }
    }

    /// <summary>
    /// Переменные, которые нельзя размещать в caller-saved r0..r3: они живы
    /// на входе в инструкцию с вызовом (используются в аргументах/кале и/или
    /// переживают вызов). Переменные, только определяемые результатом вызова,
    /// сюда не попадают.
    /// </summary>
    private static HashSet<string> CollectCallClobberedVariables(CfgResult cfg, HashSet<string> live)
    {
        var result = new HashSet<string>(StringComparer.Ordinal);
        foreach (var ins in cfg.Instructions)
        {
            if (!ins.HasCall) continue;

            foreach (var u in ins.Uses)
                if (live.Contains(u)) result.Add(u);

            foreach (var v in ins.LiveOut)
                if (live.Contains(v) && !ins.Defs.Contains(v)) result.Add(v);
        }
        return result;
    }

#if DEBUG
    private static void VerifyAllocation(CfgResult cfg, Dictionary<string, RegType?> map)
    {
        foreach (var b in cfg.Rpo)
        foreach (var ins in b.Code)
        {
            var seen = new Dictionary<RegType, string>();
            foreach (var v in ins.LiveOut)
            {
                if (!map.TryGetValue(v, out var r) || r is not { } rr) continue;
                if (seen.TryGetValue(rr, out var other))
                    throw new InvalidOperationException(
                        $"RA verify: '{v}' и '{other}' живы одновременно в {rr} (instr #{ins.GetHashCode():x})");
                seen[rr] = v;
            }

            foreach (var d in ins.Defs)
            {
                if (!map.TryGetValue(d, out var rd) || rd is null) continue;
                foreach (var v in ins.LiveOut)
                {
                    if (v == d) continue;
                    if (ins.IsCopy && ins.Uses.Count == 1 && ins.Uses[0] == v) continue;
                    if (map.TryGetValue(v, out var rv) && rv == rd)
                        throw new InvalidOperationException(
                            $"RA verify: def '{d}' затирает живой '{v}' в {rd}");
                }
            }
        }
    }
#endif
}
