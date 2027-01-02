using Nantuc.Compiler.Asm.Base;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.Expression;
using Nantuc.Compiler.C.CodeGenerator.FunctionCtx;

namespace Nantuc.Compiler.C.CodeGenerator.Statement;

// ============================================================
// StatementGenerator - генерация инструкций.
//
// Partial-файлы по зонам ответственности:
//   - StatementGenerator.cs               - диспетчеризация (этот файл)
//   - StatementGenerator.Declarations.cs  - объявления переменных, инициализация массивов
//   - StatementGenerator.Assignments.cs   - простые присваивания
//   - StatementGenerator.CompoundAssignments.cs - op= формы
//   - StatementGenerator.ControlFlow.cs   - if/while/for/do/return/break/continue
//   - StatementGenerator.InlineAsm.cs     - inline asm
//
// Type resolution вынесен в StatementTypeResolver (см. отдельный файл).
// ============================================================
public partial class StatementGenerator(
    AssemblerBase asm,
    ExpressionGenerator exprGen,
    FunctionContext funcCtx,
    Func<string> getLabel,
    GlobalMemoryManager globalMem,
    Dictionary<string, StructLayout> structTable,
    VariableAccessor varAccessor)
{
    private readonly AssemblerBase _asm = asm;
    private readonly ExpressionGenerator _exprGen = exprGen;
    private readonly FunctionContext _funcCtx = funcCtx;
    private readonly Func<string> _getLabel = getLabel;
    private readonly VariableAccessor _varAccessor = varAccessor;
    private readonly GlobalMemoryManager _globalMem = globalMem;
    private readonly Dictionary<string, StructLayout> _structTable = structTable;
    private RegisterMap Regs => _funcCtx.Registers;

    private readonly StatementTypeResolver _types =
        new(asm, funcCtx, globalMem, structTable, exprGen);

    private readonly Stack<(string BreakLabel, string ContinueLabel)> _loopStack = [];

    public void GenerateBlock(BlockNode block, bool isFunctionBody = false)
    {
        for (int i = 0; i < block.Statements.Count; i++)
        {
            var stmt = block.Statements[i];
            bool tail = isFunctionBody && i == block.Statements.Count - 1;

            using (_asm.PushSourceSpan(stmt.SourceSpan))
            {
                switch (stmt)
                {
                    case VariableNode v: GenerateVariableDeclaration(v); break;
                    case AssignmentNode a: GenerateAssignment(a); break;
                    case IfNode ii: GenerateIf(ii); break;
                    case WhileNode w: GenerateWhile(w); break;
                    case ForNode f: GenerateFor(f); break;
                    case DoWhileNode dw: GenerateDoWhile(dw); break;
                    case ReturnNode r: GenerateReturn(r, tail); break;
                    case BreakNode: GenerateBreak(); break;
                    case ContinueNode: GenerateContinue(); break;
                    case LabelNode label: _asm.MarkLabel(_funcCtx.UserLabels[label.Name]); break;
                    case GotoNode goTo: _asm.EmitJmp(_funcCtx.UserLabels[goTo.Target]); break;
                    case ComputedGotoNode computed:
                        _exprGen.GenerateExpression(computed.Target, Regs.Scratch0);
                        _asm.EmitJmpInd(Regs.Scratch0);
                        break;
                    case InlineAsmNode ia: GenerateInlineAsm(ia); break;
                    case FunctionCallNode c: _exprGen.GenerateExpression(c, Regs.Scratch0); break;
                    case IncrementNode inc: _exprGen.GenerateExpression(inc, Regs.Scratch0); break;
                    case BinaryOpNode b: _exprGen.GenerateExpression(b, Regs.Scratch0); break;
                    case UnaryOpNode u: _exprGen.GenerateExpression(u, Regs.Scratch0); break;
                    // Прочие выражения как инструкция (результат отбрасывается)
                    default: _exprGen.GenerateExpression(stmt, Regs.Scratch0); break;
                }
            }
        }
    }
}
