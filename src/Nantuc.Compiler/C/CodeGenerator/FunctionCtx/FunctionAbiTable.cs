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

        // 1) Leaf-функции (кроме main): их Clobbers = UsedRegisters.
        //    Внешние функции в metas отсутствуют и считаются сохраняющими.
        var leafClobbers = new HashSet<RegType>();
        foreach (var meta in metas.Values)
        {
            if (meta.IsMain || !meta.IsLeaf) continue;
            table._leafFunctions.Add(meta.Name);
            leafClobbers.UnionWith(meta.UsedRegisters);
            table._directClobbers[meta.Name] = meta.UsedRegisters.ToHashSet();
            table._savedRegisters[meta.Name] = Empty;
        }

        // 2) Clobbers main (он не сохраняет регистры, т.к. эпилог - END).
        //    main тоже может вызывать leaf-функции / косвенно / иметь asm.
        HashSet<RegType>? mainClobbers = null;
        if (metas.TryGetValue("main", out var mainMeta))
        {
            mainClobbers = new HashSet<RegType>(mainMeta.UsedRegisters);
            if (mainMeta.HasInlineAsm) mainClobbers.UnionWith(AllHomeRegisters);
            if (mainMeta.HasIndirectCall) mainClobbers.UnionWith(leafClobbers);
            foreach (var callee in mainMeta.DirectCallees)
            {
                if (callee == "main") continue;
                if (!metas.TryGetValue(callee, out var calleeMeta)) continue; // extern
                if (calleeMeta.IsLeaf) mainClobbers.UnionWith(calleeMeta.UsedRegisters);
            }

            mainMeta.Clobbers = mainClobbers;
            table._savedRegisters["main"] = Empty;
            table._directClobbers["main"] = mainClobbers;
        }

        // 3) Косвенный вызов может попасть в leaf-функцию или main
        //    (не-leaf функции сохраняют все свои Clobbers).
        var indirectClobbers = new HashSet<RegType>(leafClobbers);
        if (mainClobbers is not null) indirectClobbers.UnionWith(mainClobbers);
        table._indirectClobbers.UnionWith(indirectClobbers);

        // 4) Не-leaf функции сохраняют всё, что могут затереть: свои
        //    UsedRegisters + прямой вызов leaf-функций + косвенные вызовы.
        foreach (var meta in metas.Values)
        {
            if (meta.IsMain || meta.IsLeaf) continue;

            var clobbers = new HashSet<RegType>(meta.UsedRegisters);
            if (meta.HasInlineAsm) clobbers.UnionWith(AllHomeRegisters);
            if (meta.HasIndirectCall) clobbers.UnionWith(indirectClobbers);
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

            meta.Clobbers = clobbers;
            // r0..r3 - caller-saved ABI-регистры (аргументы/возврат): callee их не сохраняет.
            var saved = new HashSet<RegType>(clobbers);
            saved.Remove(RegType.r0);
            saved.Remove(RegType.r1);
            saved.Remove(RegType.r2);
            saved.Remove(RegType.r3);
            table._savedRegisters[meta.Name] = saved;
            // Не-leaf функция сохраняет все Clobbers => для вызывающего она
            // callee-saved: он ничего не сохраняет вокруг прямого вызова.
            table._directClobbers[meta.Name] = Empty;
        }

        // 5) Внешние функции - как и раньше, считаем сохраняющими r5..r26.
        foreach (var func in functions)
        {
            if (!func.IsExternal) continue;
            table._directClobbers[func.Name] = Empty;
            table._savedRegisters[func.Name] = Empty;
        }

        return table;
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
        switch (node)
        {
            case null:
            case NumberNode:
            case StringLiteralNode:
            case IdentifierNode:
            case SizeofTypeNode:
            case BreakNode:
            case ContinueNode:
            case LabelNode:
            case GotoNode:
            case LabelAddressNode:
                return;

            case FunctionCallNode call:
                if (functionNames.Contains(call.Name))
                    meta.DirectCallees.Add(call.Name);
                else
                    meta.HasIndirectCall = true;
                foreach (var arg in call.Arguments) Visit(arg, functionNames, meta);
                return;

            case IndirectCallNode indirect:
                meta.HasIndirectCall = true;
                Visit(indirect.Callee, functionNames, meta);
                foreach (var arg in indirect.Arguments) Visit(arg, functionNames, meta);
                return;

            case InlineAsmNode asmNode:
                meta.HasInlineAsm = true;
                foreach (var operand in asmNode.Operands)
                    Visit(operand.Value, functionNames, meta);
                return;

            case BlockNode block:
                foreach (var stmt in block.Statements) Visit(stmt, functionNames, meta);
                return;

            case IfNode ifNode:
                Visit(ifNode.Condition, functionNames, meta);
                Visit(ifNode.ThenBlock, functionNames, meta);
                Visit(ifNode.ElseBlock, functionNames, meta);
                return;

            case WhileNode whileNode:
                Visit(whileNode.Condition, functionNames, meta);
                Visit(whileNode.Body, functionNames, meta);
                return;

            case DoWhileNode doWhile:
                Visit(doWhile.Body, functionNames, meta);
                Visit(doWhile.Condition, functionNames, meta);
                return;

            case ForNode forNode:
                Visit(forNode.Init, functionNames, meta);
                Visit(forNode.Condition, functionNames, meta);
                Visit(forNode.Increment, functionNames, meta);
                Visit(forNode.Body, functionNames, meta);
                return;

            case ReturnNode returnNode:
                Visit(returnNode.Value, functionNames, meta);
                return;

            case ComputedGotoNode computed:
                Visit(computed.Target, functionNames, meta);
                return;

            case VariableNode variable:
                Visit(variable.Initializer, functionNames, meta);
                if (variable.ArrayInitializer is not null)
                    foreach (var item in variable.ArrayInitializer) Visit(item, functionNames, meta);
                return;

            case AssignmentNode assignment:
                Visit(assignment.Value, functionNames, meta);
                Visit(assignment.IndexExpr, functionNames, meta);
                Visit(assignment.LValue, functionNames, meta);
                return;

            case BinaryOpNode binary:
                Visit(binary.Left, functionNames, meta);
                Visit(binary.Right, functionNames, meta);
                return;

            case UnaryOpNode unary:
                Visit(unary.Operand, functionNames, meta);
                return;

            case CastNode cast:
                Visit(cast.Operand, functionNames, meta);
                return;

            case ArrayAccessNode arrayAccess:
                Visit(arrayAccess.Index, functionNames, meta);
                return;

            case AddressOfNode addressOf:
                Visit(addressOf.Operand, functionNames, meta);
                return;

            case DereferenceNode dereference:
                Visit(dereference.Operand, functionNames, meta);
                return;

            case MemberAccessNode member:
                Visit(member.Object, functionNames, meta);
                return;

            case IncrementNode increment:
                Visit(increment.Target, functionNames, meta);
                return;

            case SizeofExprNode sizeofExpr:
                Visit(sizeofExpr.Operand, functionNames, meta);
                return;
        }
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
