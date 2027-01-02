using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.AST;

// ============================================================
// ASTNode - базовый класс узла AST (свойство NameNode).
//
// Реализации узлов по отдельным файлам (в этом же namespace):
//   - ASTNode.cs                - базовый класс (этот файл)
//   - ProgramNode.cs            - корень дерева, список топ-левел конструкций
//   - StructDeclNode.cs         - объявление структуры и её полей
//   - FunctionNode.cs           - объявление/определение функции
//   - ParameterNode.cs          - параметр в сигнатуре функции
//   - VariableNode.cs           - объявление локальной или глобальной переменной
//   - BlockNode.cs              - составной оператор { ... }
//   - IfNode.cs                 - условное ветвление if / else
//   - TernaryNode.cs            - тернарный оператор condition ? a : b
//   - WhileNode.cs              - цикл с предусловием while
//   - DoWhileNode.cs            - цикл с постусловием do-while
//   - ForNode.cs                - цикл со счётчиком for
//   - BreakNode.cs              - прерывание цикла break
//   - ContinueNode.cs           - переход к следующей итерации continue
//   - LabelNode.cs              - именованная метка внутри функции
//   - GotoNode.cs               - прямой переход goto name
//   - ComputedGotoNode.cs       - вычисляемый переход goto *expr
//   - LabelAddressNode.cs       - адрес метки &&name в выражении
//   - ReturnNode.cs             - возврат из функции return
//   - InlineAsmNode.cs          - inline-ассемблерная вставка
//   - AssignmentNode.cs         - присваивание (=, +=, -= и др.)
//   - BinaryOpNode.cs           - бинарные операции (+, -, *, ==, && и др.)
//   - UnaryOpNode.cs            - унарные операции (-, !, ~ и др.)
//   - IncrementNode.cs          - префиксный и постфиксный инкремент/декремент (++, --)
//   - CastNode.cs               - явное приведение типов (type)expr
//   - SizeofExprNode.cs         - оператор sizeof(выражение)
//   - SizeofTypeNode.cs         - оператор sizeof(тип)
//   - AddressOfNode.cs          - взятие адреса (&)
//   - DereferenceNode.cs        - разыменование указателя (*)
//   - ArrayAccessNode.cs        - индексация массива []
//   - MemberAccessNode.cs       - доступ к полю структуры (. и ->)
//   - FunctionCallNode.cs       - прямой вызов функции по имени
//   - IndirectCallNode.cs       - косвенный вызов через указатель на функцию
//   - IdentifierNode.cs         - идентификатор (имя переменной или функции)
//   - NumberNode.cs             - числовой литерал
//   - PragmaDirective.cs        - запись директивы #pragma (не AST-узел, метаданные ProgramNode)
// ============================================================

public abstract class ASTNode
{
    public abstract string NameNode { get; }

    /// <summary>
    /// Участок исходного кода, из которого построен узел. Заполняется парсером
    /// и используется генератором кода как отладочная информация.
    /// </summary>
    public SourceSpan SourceSpan { get; set; }

    /// <summary>
    /// Непосредственные дочерние узлы в порядке их появления в исходном коде.
    /// Используется общими обходами AST, чтобы не дублировать switch по всем типам узлов.
    /// </summary>
    public virtual IEnumerable<ASTNode> Children => [];

    protected static IEnumerable<ASTNode> NonNull(params ReadOnlySpan<ASTNode?> nodes)
    {
        int count = 0;
        for (int i = 0; i < nodes.Length; i++)
            if (nodes[i] is not null) count++;

        if (count == 0) return [];

        var result = new ASTNode[count];
        int j = 0;
        for (int i = 0; i < nodes.Length; i++)
            if (nodes[i] is { } n) result[j++] = n;

        return result;
    }
}
