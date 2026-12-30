using Nantuc.Contracts;

namespace Nantuc.Compiler.Asm.IR;


public class IROptimizer
{
    private readonly List<IOptimizerIRRule> _rules = [];
    public void Add(IOptimizerIRRule rule) => _rules.Add(rule);
    public void Insert(int index, IOptimizerIRRule item) => _rules.Insert(index, item);
    public void Remove(IOptimizerIRRule item) => _rules.Remove(item);
    public void RemoveAt(int index) => _rules.RemoveAt(index);
    public int Count => _rules.Count;

    public IEnumerable<IReadOnlyLogOptimization> Optimize(List<AsmItem> items, int maxPasses = 5)
    {
        _rules.ForEach(rule => rule.Clear());

        int passCount = 0;
        bool changed;
        do
        {
            changed = RunPass(items, passCount);
            passCount++;
        }
        while (changed && passCount < maxPasses);
        return _rules.Select(static rule => rule.GetLogs());
    }

    private bool RunPass(List<AsmItem> items, int passCount)
    {
        bool changed = false;
        int i = 0;
        while (i < items.Count)
        {
            if (items[i] is AsmLabel)
            {
                i++;
                continue;
            }

            if (TryApplyRule(items, i, passCount, out int nextIndex))
            {
                changed = true;
                i = nextIndex;
            }
            else
            {
                i++;
            }
        }
        return changed;
    }

    private bool TryApplyRule(
        List<AsmItem> items, int index, int passCount, out int nextIndex)
    {
        foreach (var rule in _rules)
        {
            if (!rule.TryOptimize(items, index, passCount, out nextIndex))
                continue;

            if (nextIndex < 0)
                nextIndex = 0;
            return true;
        }

        nextIndex = 0;
        return false;
    }
}
