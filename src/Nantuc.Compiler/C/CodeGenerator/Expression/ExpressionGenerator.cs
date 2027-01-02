using Nantuc.Common;
using Nantuc.Compiler.Asm.Base;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.FunctionCtx;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.Expression;

// ============================================================
// ExpressionGenerator - генерация выражений.
// Partial-класс разбит по зонам ответственности:
//   - ExpressionGenerator.cs             - диспетчеризация (этот файл)
//   - ExpressionGenerator.Binary.cs      - бинарные операторы, сравнения, &&/||
//   - ExpressionGenerator.Ternary.cs     - тернарный оператор ?: (короткое замыкание)
//   - ExpressionGenerator.Unary.cs       - унарные операторы
//   - ExpressionGenerator.Assignment.cs  - присваивания (в т.ч. compound)
//   - ExpressionGenerator.Increment.cs   - ++/--
//   - ExpressionGenerator.Arrays.cs      - индексация массивов / указателей
//   - ExpressionGenerator.MemberAccess.cs - доступ к полям структур
//   - ExpressionGenerator.Calls.cs       - вызовы функций (прямые и косвенные)
//   - ExpressionGenerator.Sizeof.cs      - sizeof(type) / sizeof(expr)
//   - ExpressionGenerator.Conditions.cs  - генерация условий переходов
//   - ExpressionGenerator.PointerOps.cs  - & и * , работа с указателями
//   - ExpressionGenerator.Helpers.cs     - общие утилиты (стек, размеры)
// ============================================================
public partial class ExpressionGenerator(AssemblerBase Asm,
                                         GlobalMemoryManager globalMem,
                                         FunctionContext funcCtx,
                                         Dictionary<string, FunctionNode> functionTable,
                                         Func<string> getLabel,
                                         Dictionary<string, StructLayout> structTable,
                                         VariableAccessor varAccessor,
                                         StringLiteralPool stringLiterals)
{
    private readonly AssemblerBase _asm = Asm;
    private readonly GlobalMemoryManager _globalMem = globalMem;
    private readonly FunctionContext _funcCtx = funcCtx;
    private readonly Dictionary<string, FunctionNode> _functionTable = functionTable;
    private readonly Dictionary<string, StructLayout> _structTable = structTable;
    private readonly Func<string> _getLabel = getLabel;
    private readonly VariableAccessor _varAccessor = varAccessor;
    private readonly StringLiteralPool _stringLiterals = stringLiterals;
    private RegisterMap Regs => _funcCtx.Registers;

    /// <summary>
    /// Совместимая обёртка: генерация в Scratch0 (по умолчанию <c>r0</c>).
    /// Внутренний кодогенератор должен явно передавать <c>targetReg</c>.
    /// </summary>
    public void GenerateExpression(ASTNode expr)
        => GenerateExpression(expr, RegisterMap.Default.Scratch0);

    public void GenerateExpression(ASTNode expr, RegType targetReg)
    {
        using (_asm.PushSourceSpan(expr.SourceSpan))
        {
        switch (expr)
        {
            case NumberNode num: _asm.EmitLdi(targetReg, (ulong)num.Value); break;
            case StringLiteralNode str: _asm.EmitLdi(targetReg, _stringLiterals.GetLabel(str)); break;
            case LabelAddressNode label: EmitLabelAddress(label, targetReg); break;
            case IdentifierNode id: EmitIdentifierToReg(id, targetReg); break;
            case FunctionCallNode call: GenerateFunctionCall(call, targetReg); break;
            case BinaryOpNode binop: GenerateBinaryOp(binop, targetReg); break;
            case UnaryOpNode unop: GenerateUnaryOp(unop, targetReg); break;
            case ArrayAccessNode arr: LoadArrayElement(arr, targetReg); break;
            case AssignmentNode assign: GenerateAssignmentExpr(assign, targetReg); break;
            case DereferenceNode deref: GenerateDereference(deref, targetReg); break;
            case AddressOfNode addrOf: GenerateAddressOf(addrOf, targetReg); break;
            case MemberAccessNode member: GenerateMemberAccess(member, targetReg); break;
            case IncrementNode inc: GenerateIncrement(inc, targetReg); break;
            case SizeofTypeNode st: GenerateSizeofType(st, targetReg); break;
            case SizeofExprNode se: GenerateSizeofExpr(se, targetReg); break;
            case IndirectCallNode ic: GenerateIndirectCall(ic, targetReg); break;
            case CastNode ca: GenerateCast(ca, targetReg); break;
            case TernaryNode ternary: GenerateTernary(ternary, targetReg); break;
            default:
                _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                    DiagnosticData.Of($"Unsupported expression: {expr.NameNode}"));
                break;
        }
        }
    }

    private void EmitLabelAddress(LabelAddressNode label, RegType targetReg)
    {
        if (!_funcCtx.UserLabels.TryGetValue(label.Label, out string? asmLabel))
            _asm.ErrorReporter.Throw(ErrorCode.CodeGen_UndefinedLabel,
                DiagnosticData.Of(label.Label),
                DiagnosticData.Of(_funcCtx.FunctionName ?? "<global>"));

        _asm.EmitLdi(targetReg, asmLabel);
    }

    private void EmitIdentifierToReg(IdentifierNode id, RegType reg)
    {
        if (_functionTable.ContainsKey(id.Name))
            _asm.EmitLdi(reg, $"func_{id.Name}");
        else if (IsArrayIdentifier(id.Name))
            _varAccessor.LoadAddressToRegister(id.Name, reg);
        else
            _varAccessor.LoadToRegister(id.Name, reg);
    }

    private bool IsArrayIdentifier(string name)
    {
        if (_funcCtx.VarMap.TryGetValue(name, out var loc)) return loc.IsArray;
        if (_globalMem.Contains(name)) return _globalMem.GetInfo(name)!.Value.IsArray;
        return false;
    }
}
