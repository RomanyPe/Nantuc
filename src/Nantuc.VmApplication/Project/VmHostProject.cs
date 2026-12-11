using Nantuc.Compiler.Asm;
using Nantuc.Compiler.Asm.Base;
using Nantuc.Compiler.Asm.IR;
using Nantuc.Compiler.Asm.IR.Emitеer;
using Nantuc.Compiler.C;
using Nantuc.Diagnostics;
using System.Text.RegularExpressions;

namespace Nantuc.VmApplication.Project;

/// <summary>
/// Дочерний хост - менеджер проекта компилятора.
/// </summary>
/// <remarks>
/// Инкапсулирует доступ к <see cref="IProjectFilesConfig"/>,
/// <see cref="IFileService"/>, <see cref="VmCompilerOptimizator"/>
/// и <see cref="ErrorReporter"/> из переданного <see cref="CompilerContext"/>,
/// а также предоставляет высокоуровневые операции компиляции.
/// </remarks>
/// <param name="ctx">Контекст компилятора.</param>
public sealed class VmHostProject(CompilerContext ctx)
{
    private readonly CompilerContext _ctx = ctx;

    /// <summary>
    /// Регулярное выражение мнемоник Nanasm.
    /// </summary>
    public static Regex NanasmMnemonics => NanasmLanguageDefinition.MnemonicRegex;

    /// <summary>
    /// Регулярное выражение регистров Nanasm.
    /// </summary>
    public static Regex AsmRegisters => NanasmLanguageDefinition.RegisterRegex;

    /// <summary>
    /// Регулярное выражение модификаторов размера операндов Nanasm.
    /// </summary>
    public static Regex NanasmOpCodeSizes => NanasmLanguageDefinition.OpCodeSizeRegex;

    /// <summary>
    /// Регулярное выражение директив Nanasm.
    /// </summary>
    public static Regex NanasmDirectives => NanasmLanguageDefinition.DirectiveRegex;

    /// <summary>
    /// Регулярное выражение ключевых слов (не мнемоник) Nantuc C.
    /// </summary>
    /// <remarks>
    /// Метод <see cref="NantucCLanguageDefinition.GetKeywordRegex"/>
    /// возвращает регулярное выражение ключевых слов языка, а не мнемоник.
    /// </remarks>
    public static Regex NantucCKeyword => NantucCLanguageDefinition.KeywordRegex;
    /// <summary>
    /// Регулярное выражение управляющих конструкций (Control Flow) Nantuc C.
    /// </summary>
    /// <remarks>
    /// Возвращает <see cref="NantucCLanguageDefinition.ControlFlowRegex"/> 
    /// для подсветки ветвлений, циклов и операторов перехода.
    /// </remarks>
    public static Regex NantucCControlFlow => NantucCLanguageDefinition.ControlFlowRegex;

    /// <summary>
    /// Регулярное выражение типов данных и модификаторов Nantuc C.
    /// </summary>
    /// <remarks>
    /// Возвращает <see cref="NantucCLanguageDefinition.TypeAndStorageRegex"/> 
    /// для подсветки встроенных типов, структур и спецификаторов.
    /// </remarks>
    public static Regex NantucCTypeAndStorage => NantucCLanguageDefinition.TypeAndStorageRegex;
    /// <summary>
    /// Оптимизатор, связанный с текущим контекстом компилятора.
    /// </summary>
    public VmCompilerOptimizator Optimizator => _ctx.Optimizator;

    /// <summary>
    /// Файловая конфигурация проекта, связанная с менеджером.
    /// </summary>
    public IProjectFilesConfig Paths => _ctx.Paths;

    /// <summary>
    /// Файловый сервис проекта, связанный с менеджером.
    /// </summary>
    public IFileService FileService => _ctx.FileService;

    /// <summary>
    /// Политика исключений компилятора.
    /// </summary>
    public ErrorReporter ThrowCompilerPolicy => _ctx.ErrorReporter;

    /// <summary>
    /// Перечисляет исходные файлы проекта.
    /// </summary>
    /// <returns>Последовательность <see cref="SourceFile"/> проекта.</returns>
    /// <remarks>
    /// Файлы определяются на основе <see cref="Paths"/> и читаются через
    /// <see cref="FileService"/>.
    /// </remarks>
    public IEnumerable<SourceFile> GetSourceFiles() => ProjectBuilder.GetSourceFiles(FileService, Paths);

    /// <summary>
    /// Общая реализация компиляции: создаёт ассемблер, строит проект
    /// и упаковывает результат через <paramref name="createResult"/>.
    /// </summary>
    /// <typeparam name="TAssembler">Тип ассемблера.</typeparam>
    /// <typeparam name="TResult">Тип результата компиляции.</typeparam>
    /// <param name="baseAddress">Стартовый адрес.</param>
    /// <param name="optimize">Нужны ли оптимизации AST.</param>
    /// <param name="files">Исходные файлы проекта.</param>
    /// <param name="createAssembler">Фабрика ассемблера по стартовому адресу.</param>
    /// <param name="createResult">
    /// Фабрика результата. Первый аргумент - ассемблер
    /// (<see langword="null"/> при ошибке), второй - лог оптимизаций,
    /// третий - массив текстов ошибок либо <see langword="null"/> при успехе.
    /// </param>
    /// <returns>Результат, созданный <paramref name="createResult"/>.</returns>
    /// <remarks>
    /// <para>
    /// Исключения на этапе компиляции перехватываются и передаются
    /// в <paramref name="createResult"/> в виде массива строк; ассемблер
    /// в этом случае равен <see langword="null"/>.
    /// </para>
    /// <para>
    /// Лог оптимизаций (<paramref name="optimize"/> = <see langword="true"/>)
    /// создаётся заново на каждый вызов и не переиспользуется.
    /// </para>
    /// </remarks>
    internal TResult CompileInternal<TAssembler, TResult>(
        ulong baseAddress,
        bool optimize,
        IEnumerable<SourceFile> files,
        Func<ulong, TAssembler> createAssembler,
        Func<TAssembler, OptimizationResultLog?, DiagnosticResult[]?, TResult> createResult)
        where TAssembler : AssemblerBase
    {
        OptimizationResultLog? res = null;

        try
        {
            TAssembler assembler = createAssembler(baseAddress);
            var resLog = ProjectBuilder.Build(FileService, Paths, files, optimize, assembler, Optimizator.AstOptimizer, ThrowCompilerPolicy);

            if (optimize)
            {
                res = new OptimizationResultLog();
                res.AddRange(resLog);
            }

            return createResult(assembler, res, null);
        }
        catch (Exception ex)
        {
            return ex is CodeException cex 
                ? createResult(null!, res, [new DiagnosticResult(cex.Message, cex.ErrorCode)])
                : createResult(null!, res, [new DiagnosticResult(ex.Message, ErrorCode.NotImplemented)]);
        }
    }

    /// <summary>
    /// Применяет IR-оптимизации к результату компиляции в IR.
    /// </summary>
    /// <param name="res">Результат компиляции в IR.</param>
    /// <param name="IROptimizationCount">Количество циклов IR-оптимизаций.</param>
    /// <returns>
    /// Новый <see cref="CompilationToIRResult"/>, ссылающийся на исходный
    /// <paramref name="res"/>.
    /// </returns>
    /// <remarks>
    /// <para>
    /// Если в <paramref name="res"/> уже есть ошибки
    /// (<see cref="CompilationToIRResult.Errors"/> непуст) или ассемблер
    /// отсутствует, метод возвращает <paramref name="res"/> без изменений.
    /// </para>
    /// <para>
    /// Если <see cref="CompilationToIRResult.OptimizationResultLog"/> у
    /// <paramref name="res"/> уже задан, он <b>мутируется</b> (дополняется
    /// результатом IR-оптимизации), а не копируется. При необходимости
    /// сохранить исходный лог передавайте копию.
    /// </para>
    /// <para>
    /// Исключения при оптимизации не пробрасываются: возвращается новый
    /// <see cref="CompilationToIRResult"/> с <see langword="null"/> вместо
    /// ассемблера и текстом исключения в ошибках.
    /// </para>
    /// </remarks>
    public CompilationToIRResult OptimizationIR(CompilationToIRResult res, int IROptimizationCount)
    {
        if (res.Errors is { Count: > 0 })
            return res;

        var asm = res.DirectAssembler;
        if (asm is null)
            return res;

        OptimizationResultLog? resOpt = null;
        try
        {
            var log = Optimizator.IROptimizer.Optimize(asm.GetItems(), IROptimizationCount);
            resOpt = res.OptimizationResultLog ?? new OptimizationResultLog();
            resOpt.AddRange(log);

            return new CompilationToIRResult(asm, resOpt);
        }
        catch (Exception ex)
        {
            return ex is CodeException cex
                ? new CompilationToIRResult(null, resOpt, [new DiagnosticResult(cex.Message, cex.ErrorCode)])
                : new CompilationToIRResult(null!, resOpt, [new DiagnosticResult(ex.Message, ErrorCode.NotImplemented)]);
        }
    }

    /// <summary>
    /// Компилирует исходные файлы в IR-ассемблер.
    /// </summary>
    /// <param name="files">Исходные файлы проекта.</param>
    /// <param name="baseAddress">Стартовый адрес.</param>
    /// <param name="optimize">Нужны ли оптимизации AST.</param>
    /// <returns>
    /// <see cref="CompilationToIRResult"/>. При ошибке компиляции -
    /// с <see langword="null"/> вместо ассемблера и текстом исключения
    /// в <see cref="CompilationToIRResult.Errors"/>.
    /// </returns>
    /// <remarks>
    /// Исключения компиляции перехватываются внутри
    /// <see cref="CompileInternal{TAssembler,TResult}"/> и возвращаются
    /// в результате, а не пробрасываются наружу. Проверяйте
    /// <see cref="CompilationToIRResult.Errors"/>.
    /// </remarks>
    public CompilationToIRResult CompileToIR(IEnumerable<SourceFile> files, ulong baseAddress, bool optimize)
    {
        return CompileInternal(
            baseAddress,
            optimize,
            files,
            baseAddr => new IRAssembler(baseAddr, ThrowCompilerPolicy),
            (assembler, log, errors) => new CompilationToIRResult(assembler, log, errors));
    }

    /// <summary>
    /// Компилирует исходные файлы в бинарный ассемблер.
    /// </summary>
    /// <param name="files">Исходные файлы проекта.</param>
    /// <param name="baseAddress">Стартовый адрес.</param>
    /// <param name="optimize">Нужны ли оптимизации AST.</param>
    /// <returns>
    /// <see cref="CompilationResult"/>. При ошибке - содержит только ошибки
    /// (лог оптимизаций не передаётся).
    /// </returns>
    /// <remarks>
    /// <para>
    /// Исключения компиляции перехватываются внутри
    /// <see cref="CompileInternal{TAssembler,TResult}"/> и возвращаются
    /// в результате, а не пробрасываются наружу.
    /// </para>
    /// <para>
    /// В отличие от <see cref="CompileToIR"/>, при ошибке
    /// лог оптимизаций в результат не попадает: создаётся
    /// <see cref="CompilationResult"/> только с ошибками.
    /// </para>
    /// </remarks>
    public CompilationResult Compile(IEnumerable<SourceFile> files, ulong baseAddress, bool optimize)
    {
        return CompileInternal(
            baseAddress,
            optimize,
            files,
            baseAddr => new DirectAssembler(baseAddr, ThrowCompilerPolicy),
            static (assembler, log, errors) =>
                errors == null
                    ? new CompilationResult(assembler, log)
                    : new CompilationResult(errors));
    }
}
