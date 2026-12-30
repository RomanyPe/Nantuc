using Nantuc.Common;
using Nantuc.Compiler.C.AST;

namespace Nantuc.Compiler.C.CodeGenerator.FunctionCtx;

// ============================================================
// ABI-информация по функциям одной программы.
//
// Соглашение:
//   • r22..r27 - scratch-регистры кодогенерации (caller-saved);
//   • r0..r3 - ABI-регистры аргументов/возврата (caller-saved);
//   • r4..r21 - callee-saved домашние регистры переменных.
//     Обычная (не-leaf) функция сохраняет и восстанавливает в
//     прологе/эпилоге всё множество Clobbers - свои UsedRegisters
//     плюс транзитивно затираемые регистры вызываемых leaf-функций
//     и косвенных вызовов. Поэтому с точки зрения вызывающего она
//     сохраняет все r4..r21 (callee-saved поведение).
//   • leaf-функция (в теле нет вызовов и inline asm) не сохраняет
//     регистры: она затирает ровно свои UsedRegisters, а вызывающий
//     сохраняет пересечение их со своими UsedRegisters вокруг CALL.
//
// main не возвращается через RET (эпилог - END) и регистры не
// сохраняет - его Clobbers тоже считаются затираемыми вызывающим.
// Внешние (extern/Nanasm) функции не анализируем: как и раньше,
// считаем, что они не затирают r5..r26.
// ============================================================
internal sealed class FunctionAbiTable
{
    private static readonly IReadOnlySet<RegType> Empty = new HashSet<RegType>();
    private static readonly RegType[] HomeRegisters = BuildHomeRegisters();
    private static readonly IReadOnlySet<RegType> AllHomeRegisters = HomeRegisters.ToHashSet();
    private static readonly RegType[] CallerSavedRegisters =
        [RegType.r0, RegType.r1, RegType.r2, RegType.r3];

    private readonly Dictionary<string, IReadOnlySet<RegType>> _directClobbers =
        new(StringComparer.Ordinal);
    private readonly Dictionary<string, IReadOnlySet<RegType>> _savedRegisters =
        new(StringComparer.Ordinal);
    private readonly HashSet<string> _leafFunctions = new(StringComparer.Ordinal);
    private readonly HashSet<RegType> _indirectClobbers = [];

    /// <summary>Объединение регистров, которые может затереть косвенный вызов.</summary>
    public IReadOnlySet<RegType> IndirectClobbers => _indirectClobbers;

    public bool IsLeaf(string name) => _leafFunctions.Contains(name);

    /// <summary>
    /// Регистры r5..r26, которые вызывающий обязан сохранить до прямого вызова.
    /// Пустое множество - callee сохраняет их сам (обычная функция) либо
    /// внешняя функция (для extern действует прежняя callee-saved конвенция).
    /// </summary>
    public IReadOnlySet<RegType> GetClobbersForDirect(string name)
        => _directClobbers.TryGetValue(name, out var regs) ? regs : Empty;

    /// <summary>
    /// Регистры, которые функция сохраняет в прологе и восстанавливает в эпилоге.
    /// Для leaf-функций и main - пусто (они ничего не сохраняют).
    /// </summary>
    public IReadOnlySet<RegType> GetSavedRegisters(string name)
        => _savedRegisters.TryGetValue(name, out var regs) ? regs : Empty;

    public static FunctionAbiTable Build(
        IReadOnlyList<FunctionNode> functions,
        IReadOnlyDictionary<string, FunctionContext> contexts)
    {
        var table = new FunctionAbiTable();
        var metas = BuildMetadata(functions, contexts);

        // 1) Leaf-функции (кроме main): их Clobbers = UsedRegisters.
        //    Внешние функции в metas отсутствуют и считаются сохраняющими.
        var leafClobbers = table.RegisterLeafFunctions(metas);

        // 2) Clobbers main (он не сохраняет регистры, т.к. эпилог - END).
        //    main тоже может вызывать leaf-функции / косвенно / иметь asm.
        var mainClobbers = table.RegisterMainClobbers(metas, leafClobbers);

        // 3) Косвенный вызов может попасть в leaf-функцию или main
        //    (не-leaf функции сохраняют все свои Clobbers).
        table.RegisterIndirectClobbers(leafClobbers, mainClobbers);

        // 4) Не-leaf функции сохраняют всё, что могут затереть: свои
        //    UsedRegisters + прямой вызов leaf-функций + косвенные вызовы.
        table.RegisterNonLeafFunctions(metas, mainClobbers);

        // 5) Внешние функции - как и раньше, считаем сохраняющими r5..r26.
        table.RegisterExternalFunctions(functions);
        return table;
    }

    private static Dictionary<string, FunctionMeta> BuildMetadata(
        IReadOnlyList<FunctionNode> functions,
        IReadOnlyDictionary<string, FunctionContext> contexts)
    {
        var functionNames = functions.Select(f => f.Name).ToHashSet(StringComparer.Ordinal);
        var metas = new Dictionary<string, FunctionMeta>(StringComparer.Ordinal);
        foreach (var func in functions)
        {
            if (func.IsExternal) continue;
            if (!contexts.TryGetValue(func.Name, out var ctx)) continue;

            var meta = new FunctionMeta(func.Name, ctx.UsedRegisters);
            Visit(func.Body, functionNames, meta);
            metas[func.Name] = meta;
        }
        return metas;
    }

    private HashSet<RegType> RegisterLeafFunctions(
        IReadOnlyDictionary<string, FunctionMeta> metas)
    {
        var leafClobbers = new HashSet<RegType>();
        foreach (var meta in metas.Values)
        {
            if (meta.IsMain || !meta.IsLeaf) continue;
            _leafFunctions.Add(meta.Name);
            leafClobbers.UnionWith(meta.UsedRegisters);
            _directClobbers[meta.Name] = meta.UsedRegisters.ToHashSet();
            _savedRegisters[meta.Name] = Empty;
        }
        return leafClobbers;
    }

    private HashSet<RegType>? RegisterMainClobbers(
        IReadOnlyDictionary<string, FunctionMeta> metas,
        HashSet<RegType> leafClobbers)
    {
        if (!metas.TryGetValue("main", out var mainMeta))
            return null;

        var mainClobbers = new HashSet<RegType>(mainMeta.UsedRegisters);
        if (mainMeta.HasInlineAsm) mainClobbers.UnionWith(AllHomeRegisters);
        if (mainMeta.HasIndirectCall) mainClobbers.UnionWith(leafClobbers);
        foreach (var callee in mainMeta.DirectCallees)
        {
            if (callee == "main") continue;
            if (!metas.TryGetValue(callee, out var calleeMeta)) continue; // extern
            if (calleeMeta.IsLeaf) mainClobbers.UnionWith(calleeMeta.UsedRegisters);
        }

        mainMeta.Clobbers = mainClobbers;
        _savedRegisters["main"] = Empty;
        _directClobbers["main"] = mainClobbers;
        return mainClobbers;
    }

    private void RegisterIndirectClobbers(
        HashSet<RegType> leafClobbers,
        HashSet<RegType>? mainClobbers)
    {
        _indirectClobbers.UnionWith(leafClobbers);
        if (mainClobbers is not null)
            _indirectClobbers.UnionWith(mainClobbers);
    }

    private void RegisterNonLeafFunctions(
        IReadOnlyDictionary<string, FunctionMeta> metas,
        HashSet<RegType>? mainClobbers)
    {
        foreach (var meta in metas.Values)
        {
            if (meta.IsMain || meta.IsLeaf) continue;

            var clobbers = ComputeClobbers(meta, metas, mainClobbers);
            meta.Clobbers = clobbers;
            // r0..r3 - caller-saved ABI-регистры (аргументы/возврат): callee их не сохраняет.
            var saved = new HashSet<RegType>(clobbers);
            saved.ExceptWith(CallerSavedRegisters);
            _savedRegisters[meta.Name] = saved;
            // Не-leaf функция сохраняет все Clobbers => для вызывающего она
            // callee-saved: он ничего не сохраняет вокруг прямого вызова.
            _directClobbers[meta.Name] = Empty;
        }
    }

    private HashSet<RegType> ComputeClobbers(
        FunctionMeta meta,
        IReadOnlyDictionary<string, FunctionMeta> metas,
        HashSet<RegType>? mainClobbers)
    {
        var clobbers = new HashSet<RegType>(meta.UsedRegisters);
        if (meta.HasInlineAsm) clobbers.UnionWith(AllHomeRegisters);
        if (meta.HasIndirectCall) clobbers.UnionWith(_indirectClobbers);
        foreach (var callee in meta.DirectCallees)
        {
            if (callee == meta.Name) continue;
            if (callee == "main")
            {
                if (mainClobbers is not null) clobbers.UnionWith(mainClobbers);
                continue;
            }
            if (!metas.TryGetValue(callee, out var calleeMeta)) continue; // extern
            if (calleeMeta.IsLeaf) clobbers.UnionWith(calleeMeta.UsedRegisters);
        }
        return clobbers;
    }

    private void RegisterExternalFunctions(IReadOnlyList<FunctionNode> functions)
    {
        foreach (var func in functions)
        {
            if (!func.IsExternal) continue;
            _directClobbers[func.Name] = Empty;
            _savedRegisters[func.Name] = Empty;
        }
    }

    private static RegType[] BuildHomeRegisters()
    {
        var result = new List<RegType>();
        for (int i = (int)RegType.r4; i <= (int)RegType.r21; i++)
            result.Add((RegType)i);
        return [.. result];
    }

    internal static bool IsLeafFunction(FunctionNode func)
    {
        var meta = new FunctionMeta(func.Name, []);
        Visit(func.Body, new HashSet<string>(StringComparer.Ordinal), meta);
        return meta.IsLeaf;
    }

    internal static bool HasInlineAsm(FunctionNode func)
    {
        var meta = new FunctionMeta(func.Name, []);
        Visit(func.Body, new HashSet<string>(StringComparer.Ordinal), meta);
        return meta.HasInlineAsm;
    }

    // ------------------------------------------------------------
    // Сбор метаданных функции: какие вызовы/asm есть в теле.
    // FunctionCallNode, имя которого не является функцией программы,
    // кодогенератор трактует как косвенный вызов через переменную.
    // ------------------------------------------------------------
    private static void Visit(ASTNode? node, HashSet<string> functionNames, FunctionMeta meta)
    {
        if (node is null) return;

        switch (node)
        {
            case FunctionCallNode call:
                if (functionNames.Contains(call.Name))
                    meta.DirectCallees.Add(call.Name);
                else
                    meta.HasIndirectCall = true;
                break;

            case IndirectCallNode:
                meta.HasIndirectCall = true;
                break;

            case InlineAsmNode:
                meta.HasInlineAsm = true;
                break;
        }

        foreach (var child in node.Children)
            Visit(child, functionNames, meta);
    }

    private sealed class FunctionMeta(string name, IEnumerable<RegType> usedRegisters)
    {
        public string Name { get; } = name;
        public bool IsMain => Name == "main";
        public HashSet<RegType> UsedRegisters { get; } = [.. usedRegisters];
        public HashSet<string> DirectCallees { get; } = new(StringComparer.Ordinal);
        public bool HasIndirectCall { get; set; }
        public bool HasInlineAsm { get; set; }
        public bool IsLeaf => !HasIndirectCall && !HasInlineAsm && DirectCallees.Count == 0;
        public HashSet<RegType> Clobbers { get; set; } = [];
    }
}
