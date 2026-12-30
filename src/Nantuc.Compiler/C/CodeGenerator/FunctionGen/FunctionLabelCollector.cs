using Nantuc.Compiler.C.AST;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.FunctionGen;

// ============================================================
// Сбор пользовательских меток функции и проверка ссылок на них.
//
// Метки в Nantuc C имеют область видимости функции (как в C):
// одна и та же метка может быть определена в разных функциях, но
// не дважды в одной. Имена меток не конфликтуют с переменными и
// функциями - это отдельное пространство имён.
//
// Каждой метке сразу выдаётся уникальное ассемблерное имя, чтобы
// одинаковые пользовательские имена из разных функций не слились
// в одной секции кода.
// ============================================================
internal static class FunctionLabelCollector
{
    public static Dictionary<string, string> Collect(
        FunctionNode func,
        Func<string> getAsmLabel,
        ErrorReporter er)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        var references = new HashSet<string>(StringComparer.Ordinal);

        Walk(func.Body);

        foreach (string name in references)
        {
            if (!labels.ContainsKey(name))
                er.Throw(ErrorCode.CodeGen_UndefinedLabel,
                    DiagnosticData.Of(name),
                    DiagnosticData.Of(func.Name));
        }

        return labels;

        void Walk(ASTNode? node)
        {
            if (node is null) return;

            switch (node)
            {
                case LabelNode label:
                    if (labels.ContainsKey(label.Name))
                        er.Throw(ErrorCode.CodeGen_DuplicateLabel,
                            DiagnosticData.Of(label.Name),
                            DiagnosticData.Of(func.Name));
                    labels[label.Name] = getAsmLabel();
                    return;

                case GotoNode goTo:
                    references.Add(goTo.Target);
                    return;

                case LabelAddressNode address:
                    references.Add(address.Label);
                    return;
            }

            foreach (var child in node.Children)
                Walk(child);
        }
    }
}
