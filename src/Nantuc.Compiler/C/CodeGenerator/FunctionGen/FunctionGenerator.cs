using Nantuc.Common;
using Nantuc.Compiler.Asm.Base;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.Expression;
using Nantuc.Compiler.C.CodeGenerator.FunctionCtx;
using Nantuc.Compiler.C.CodeGenerator.Statement;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.CodeGenerator.FunctionGen;

// ============================================================
// FunctionGenerator - генерация программы и функций.
//
// Partial-файлы:
//   - FunctionGenerator.cs            - оркестратор (этот файл)
//   - FunctionGenerator.DataSection.cs - эмиссия секции данных
//   - FunctionGenerator.Prologue.cs    - пролог + маршалинг параметров
//   - FunctionGenerator.Epilogue.cs    - эпилог
//
// Вынесены отдельные классы:
//   - LocalVarCollector    - обход AST для сбора локальных переменных
//   - ConstantEvaluator    - свёртка констант в инициализаторах
// ============================================================
public partial class FunctionGenerator(
	AssemblerBase Asm,
	Dictionary<string, StructLayout> structTable,
	ErrorReporter errorReporter)
{
	private readonly AssemblerBase _asm = Asm;
	private readonly Dictionary<string, StructLayout> _structTable = structTable;
	private readonly ErrorReporter _erRep = errorReporter;
	private readonly Dictionary<string, FunctionNode> _functionTable = [];
	private readonly Dictionary<string, FunctionContext> _contexts = new(StringComparer.Ordinal);

	private GlobalMemoryManager _globalMem = null!;
	private StringLiteralPool _stringLiterals = null!;
	private FunctionAbiTable _abi = null!;
	private int _labelCounter;

	public void Generate(ProgramNode program)
	{
		using var programScope = _asm.PushSourceSpan(program.SourceSpan);
		_globalMem = new GlobalMemoryManager();
		_stringLiterals = new StringLiteralPool();

		// 1) Секция глобальных переменных
		foreach (var g in program.GlobalVarNodes)
			_globalMem.Allocate(g.Name, g.Type, g.IsArray, g.IsPointer, g.PointedType,
								g.ArraySize, g.IsConst, g.IsPointedConst);

		// 2) Таблица функций
		_functionTable.Clear();
		foreach (var f in program.FunctionNodes)
			_functionTable[f.Name] = f;

		// 2.5) Контексты всех функций и ABI-классификация (leaf / callee-saved).
		// Нужны до генерации: вызов может ссылаться на функцию, которая будет
		// сгенерирована позже.
		_contexts.Clear();
		foreach (var f in program.FunctionNodes)
		{
			if (f.IsExternal) continue;
			using var functionScope = _asm.PushSourceSpan(f.SourceSpan);
			var localVarNodes = LocalVarCollector.Collect(f.Body);
			_contexts[f.Name] = FunctionContext.Create(f, localVarNodes, _structTable, _erRep, _functionTable);
		}
		_abi = FunctionAbiTable.Build(program.FunctionNodes, _contexts);
		foreach (var ctx in _contexts.Values) ctx.Abi = _abi;

		// 3) Генерация кода
		_asm.MarkLabel("__global_init");
		GenerateGlobalInit(program);

		if (program.FunctionNodes.Any(f => f.Name == "main"))
			_asm.EmitJmp("func_main");

		foreach (var f in program.FunctionNodes)
			if (!f.IsExternal) GenerateFunction(f);

		// 4) Секция данных
		EmitDataSection(program);
	}

	private void GenerateFunction(FunctionNode func)
	{
		using var functionScope = _asm.PushSourceSpan(func.SourceSpan);
		_asm.MarkLabel($"func_{func.Name}");

		// Контекст
		var funcCtx = _contexts[func.Name];
		funcCtx.UserLabels = FunctionLabelCollector.Collect(func, GetLabel, _erRep);

		// Генераторы
		var varAccessor = new VariableAccessor(_asm, funcCtx, _globalMem);
		var exprGen = new ExpressionGenerator(_asm, _globalMem, funcCtx, _functionTable,
											  GetLabel, _structTable, varAccessor, _stringLiterals);
		var stmtGen = new StatementGenerator(_asm, exprGen, funcCtx, GetLabel,
											 _globalMem, _structTable, varAccessor);

		// Пролог / тело / эпилог
		EmitPrologue(funcCtx, func);
		stmtGen.GenerateBlock(func.Body, isFunctionBody: true);
		EmitEpilogue(funcCtx, func);
	}

	private void GenerateGlobalInit(ProgramNode program)
	{
		// Временный контекст: global initializers не должны обращаться к локальным.
		var dummyCtx = new FunctionContext
		{
			Abi = _abi
		};
		var varAccessor = new VariableAccessor(_asm, dummyCtx, _globalMem);
		var exprGen = new ExpressionGenerator(_asm, _globalMem, dummyCtx, _functionTable,
											  GetLabel, _structTable, varAccessor, _stringLiterals);

		foreach (var g in program.GlobalVarNodes)
		{
			using var globalScope = _asm.PushSourceSpan(g.SourceSpan);
			if (g.ArrayInitializer != null && g.IsPointer)
				EmitPointerArrayGlobalInit(g, exprGen, dummyCtx.Registers);

			if (g.Initializer != null)
				EmitScalarGlobalInit(g, exprGen, dummyCtx.Registers);
		}
	}

	private void EmitPointerArrayGlobalInit(VariableNode g, ExpressionGenerator exprGen, RegisterMap regs)
	{
		const OpCodeSize elemSize = OpCodeSize.S64;
		const int elemBytes = 8;

		for (int i = 0; i < g.ArrayInitializer!.Count; i++)
		{
			exprGen.GenerateExpression(g.ArrayInitializer[i], regs.Scratch0);
			_asm.EmitLdi(regs.AddrScratch, GlobalMemoryManager.GetLabel(g.Name));
			_asm.EmitLdi(regs.Scratch1, (ulong)(i * elemBytes));
			_asm.EmitAdd(regs.AddrScratch, regs.Scratch1);
			_asm.EmitStoreInd(regs.Scratch0, regs.AddrScratch, elemSize);
		}
	}

	private void EmitScalarGlobalInit(VariableNode g, ExpressionGenerator exprGen, RegisterMap regs)
	{
		if (CodeGenUtils.IsStructType(g.Type, _structTable))
			_erRep.Throw(ErrorCode.NotSupported,
				DiagnosticData.Of(
					$"Struct initializer for global variable '{g.Name}' is not supported"));

		exprGen.GenerateExpression(g.Initializer!, regs.Scratch0);
		OpCodeSize opSize = g.IsPointer ? OpCodeSize.S64
										: CodeGenUtils.GetSizeForType(g.Type, _erRep);
		_asm.EmitStore(regs.Scratch0, opSize, GlobalMemoryManager.GetLabel(g.Name));
	}

	private string GetLabel() => $"L{_labelCounter++}";
}
