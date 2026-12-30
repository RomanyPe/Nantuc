namespace Nantuc.Compiler.C.CodeGenerator.RegistersAlloc;

internal sealed class InterferenceGraph
{
    public Dictionary<string, HashSet<string>> Adj { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, HashSet<IrInstruction>> Moves { get; } = new(StringComparer.Ordinal);
    public Dictionary<string, double> SpillCost { get; } = new(StringComparer.Ordinal);
    public List<IrInstruction> AllMoves { get; } = [];

    public static InterferenceGraph Build(
        List<BasicBlock> rpo, HashSet<string> live, Dictionary<string, string> typeKey)
    {
        var g = new InterferenceGraph();
        g.Initialize(live);

        foreach (var b in rpo)
        {
            foreach (var ins in b.Code)
                g.ProcessInstruction(ins, live, typeKey);
        }

        return g;
    }

    private void Initialize(HashSet<string> live)
    {
        foreach (var n in live)
        {
            Adj[n] = new(StringComparer.Ordinal);
            Moves[n] = [];
            SpillCost[n] = 0.01;
        }
    }

    private void ProcessInstruction(
        IrInstruction ins, HashSet<string> live, Dictionary<string, string> typeKey)
    {
        AddSpillCosts(ins, live);

        // CAST в StoreFromRegister канонизирует home-регистр:
        // объединять можно только одинаковые типы.
        if (IsCoalescableCopy(ins, live, typeKey))
            AddCopyInterference(ins, live);
        else
            AddDefinitionInterference(ins, live);
    }

    /// <summary>Цена спилла: чтение ~4 инструкции, запись ~3, в цикле ×10 за уровень.</summary>
    private void AddSpillCosts(IrInstruction ins, HashSet<string> live)
    {
        double w = Math.Pow(10, ins.LoopDepth);
        foreach (var u in ins.Uses)
            if (live.Contains(u)) SpillCost[u] += 4 * w;
        foreach (var d in ins.Defs)
            if (live.Contains(d)) SpillCost[d] += 3 * w;
    }

    private static bool IsCoalescableCopy(
        IrInstruction ins, HashSet<string> live, Dictionary<string, string> typeKey)
    {
        if (ins is not { IsCopy: true, Defs.Count: 1, Uses.Count: 1 })
            return false;

        string def = ins.Defs[0];
        string use = ins.Uses[0];
        return live.Contains(def)
               && live.Contains(use)
               && def != use
               && typeKey[def] == typeKey[use];
    }

    private void AddCopyInterference(IrInstruction ins, HashSet<string> live)
    {
        string d = ins.Defs[0];
        string s = ins.Uses[0];
        foreach (var v in ins.LiveOut)
            if (v != d && v != s) AddEdge(d, v);   // ребро d–s НЕ добавляем
        Moves[d].Add(ins);
        Moves[s].Add(ins);
        AllMoves.Add(ins);
    }

    private void AddDefinitionInterference(IrInstruction ins, HashSet<string> live)
    {
        foreach (var d in ins.Defs)
        {
            if (!live.Contains(d)) continue;
            foreach (var v in ins.LiveOut)
                if (v != d) AddEdge(d, v);
        }
    }

    private void AddEdge(string a, string b)
    {
        if (a == b) return;
        if (Adj[a].Add(b)) Adj[b].Add(a);
    }
}
