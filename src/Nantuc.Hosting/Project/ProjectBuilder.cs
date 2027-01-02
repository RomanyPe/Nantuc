using Nantuc.Compiler.Asm.Base;
using Nantuc.Compiler.Asm.Parser;
using Nantuc.Compiler.Asm.Utils;
using Nantuc.Compiler.C;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.FunctionGen;
using Nantuc.Compiler.C.Lexer;
using Nantuc.Compiler.C.Optimizations;
using Nantuc.Compiler.C.Parser;
using Nantuc.Contracts;
using Nantuc.Diagnostics;

namespace Nantuc.Hosting.Project;

/// <summary>
/// Билдер проекта, запускает парсинг, находит include, запускает оптимизациями, не хранит состояние
/// </summary>
public static class ProjectBuilder
{
    /// <summary>
    /// Значение 0x0, стартовый адрес для большинства программ
    /// </summary>
    public const int BaseAddressProgram = 0x00;

    internal static IEnumerable<IReadOnlyLogOptimization> Build(IFileService fileService, IProjectFilesConfig paths, IEnumerable<SourceFile> files, bool optimize, AssemblerBase assembler, AstOptimizer astOptimizer, ErrorReporter ErrorReporter)
    {
        var asmParser = new AssemblerParser();
        var cAsts = new List<ProgramNode>();
        var asmIncludes = new List<string>();

        var processedIncludes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in files.Where(file => file.Language == SourceLanguage.NantucC))
        {
            var ast = ParseCFile(file.Name, file.Content, ErrorReporter);
            cAsts.Add(ast);

            ResolveIncludesRecursive(ast.IncludesList, processedIncludes, cAsts, asmIncludes, fileService, paths, ErrorReporter);
        }

        var combinedAst = new ProgramNode
        {
            SourceSpan = cAsts.Count > 0 ? cAsts[0].SourceSpan : default
        };

        foreach (var ast in cAsts)
        {
            combinedAst.FunctionNodes.AddRange(ast.FunctionNodes);
            combinedAst.GlobalVarNodes.AddRange(ast.GlobalVarNodes);
            combinedAst.StructNodes.AddRange(ast.StructNodes);
            combinedAst.Pragmas.AddRange(ast.Pragmas);
        }

        IEnumerable<IReadOnlyLogOptimization> resLog = optimize
            ? astOptimizer.Optimize(combinedAst)
            : [];

        var structLayouts = StructLayout.Resolve(combinedAst.StructNodes, ErrorReporter);

        var mainFunc = combinedAst.FunctionNodes.FirstOrDefault(f => f.Name == "main");
        if (mainFunc != null)
        {
            combinedAst.FunctionNodes.Remove(mainFunc);
            combinedAst.FunctionNodes.Insert(0, mainFunc);
        }

        // Прыжок на __global_init нужен только если перед ним есть код из .nanasm
        // include'ов: иначе entry point и так указывает на __global_init.
        bool hasAsmBeforeInit = asmIncludes.Count > 0
            || files.Any(file => file.Language == SourceLanguage.Nanasm);

        if (mainFunc != null && hasAsmBeforeInit)
        {
            using var programScope = assembler.PushSourceSpan(combinedAst.SourceSpan);
            assembler.EmitJmp("__global_init");
        }

        foreach (string inc in asmIncludes.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            string asmCode = ReadInclude(fileService, inc, paths, ErrorReporter);
            asmParser.Assemble(asmCode, assembler, allowDataSection: true, fileName: inc);
        }

        foreach (SourceFile file in files.Where(file => file.Language == SourceLanguage.Nanasm))
        {
            asmParser.Assemble(file.Content, assembler, allowDataSection: true, fileName: file.Name);
        }

        var funcGen = new FunctionGenerator(assembler, structLayouts, ErrorReporter);
        funcGen.Generate(combinedAst);

        // Для сгенерированного main END уже есть в эпилоге; хвостовой END нужен
        // только программам без main (библиотеки/чистый Nanasm), в которых END
        // ещё не был задан явно (иначе повторный END после .data испортил бы образ).
        if (mainFunc is not { IsExternal: false } && !assembler.HasEndInstruction)
            assembler.EmitEnd();

        return resLog;
    }

    private static void ResolveIncludesRecursive(IEnumerable<string> includes, HashSet<string> processed, List<ProgramNode> cAsts, List<string> asmIncludes, IFileService fileService, IProjectFilesConfig paths, ErrorReporter ErrorReporter)
    {
        foreach (var inc in includes)
        {
            if (!processed.Add(inc)) continue; // Уже обработали

            string code = ReadInclude(fileService, inc, paths, ErrorReporter);
            SourceLanguage lang = FindLang(paths, inc);

            switch (lang)
            {
                case SourceLanguage.NantucC:
                    var ast = ParseCFile(inc, code, ErrorReporter);
                    cAsts.Add(ast);
                    ResolveIncludesRecursive(ast.IncludesList, processed, cAsts, asmIncludes, fileService, paths, ErrorReporter);
                    break;
                    
                case SourceLanguage.Nanasm: 
                    asmIncludes.Add(inc); 
                    break;

                case SourceLanguage.None:
                default:
                    ErrorReporter.Throw(ErrorCode.NotSupported, DiagnosticData.Of($"extension for include \"{inc}\"")); 
                    break;
            }
        }
    }

    private static ProgramNode ParseCFile(string fileName, string content, ErrorReporter erRep)
    {
        var tokens = new Lexer(content, erRep, fileName).Tokenize();
        return new Parser(tokens, erRep, fileName).Parse();
    }
    /// <summary>
    /// Читает 1 include файл, сам находит его либо в <see cref="IProjectFilesConfig.ProjectPath"/>, либо в <see cref="IProjectFilesConfig.IncludePath"/>
    /// </summary>
    /// <param name="service">файловый сервис где происходит поиск</param>
    /// <param name="fileName">имя файла</param>
    /// <param name="pathConfig">файловая конфигурация</param>
    /// <returns>Контент файла если был найден</returns>
    /// <exception cref="InvalidOperationException"></exception>
    /// <exception cref="FileNotFoundException"></exception>
    public static string ReadInclude(IFileService service, string fileName, IProjectFilesConfig pathConfig, ErrorReporter ErrorReporter)
    {
        string projPath = pathConfig.ProjectPath;
        string includePath = pathConfig.IncludePath;

        string fullPath = service.Combine(projPath, fileName);
        string fullPathInc = service.Combine(includePath, fileName);

        bool projExist = service.Exist(fullPath);
        bool incExist = service.Exist(fullPathInc);

        if (projExist && incExist)
            ErrorReporter.Throw(ErrorCode.Parser_IncludeAmbiguous, DiagnosticData.Of(fileName), DiagnosticData.Of(projPath), DiagnosticData.Of(includePath));


        if (projExist)
        {
            return service.ReadFile(fullPath);
        }
        else if (incExist)
        {
            return service.ReadFile(fullPathInc);
        }

        return ErrorReporter.Throw<string>(ErrorCode.Parser_IncludeNotFound, DiagnosticData.Of(fileName), DiagnosticData.Of(projPath), DiagnosticData.Of(includePath));
    }

    /// <summary>
    /// Метод для получения из <see cref="IFileService"/> и <see cref="IProjectFilesConfig"/> файлов исходного кода для компиляции
    /// Сам определяет язык по расширению файла, пропускает файлы у которых язык не определен
    /// </summary>
    /// <param name="fileService">файловый сервис</param>
    /// <param name="path">файловая конфигурация</param>
    /// <returns><see cref="IEnumerable{T}"/> файлов ввиде: <see cref="SourceFile"/></returns>
    public static IEnumerable<SourceFile> GetSourceFiles(IFileService fileService, IProjectFilesConfig path)
    {
        var files = new List<SourceFile>();

        foreach (string fileName in fileService.GetNameFiles(path))
        {
            SourceLanguage lang = FindLang(path, fileName);
            if (lang == SourceLanguage.None) continue;

            string source = fileService.ReadFile(fileName);
            files.Add(new SourceFile(fileName, source, lang));
        }
        return files;
    }

    private static bool IsAsm(IProjectFilesConfig config, string name)
    {
        var extensions = config.ExtensionsNanasm;
        return HasExtension(extensions, Path.GetExtension(name));
    }

    private static bool IsNantucC(IProjectFilesConfig config, string name)
    {
        var extensions = config.ExtensionsNantucC;
        return HasExtension(extensions, Path.GetExtension(name));
    }

    private static bool HasExtension(IReadOnlyList<string> extensions, string fileExt)
    {
        foreach (var ext in extensions)
        {
            if (string.Equals(ext, fileExt, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }
    private static SourceLanguage FindLang(IProjectFilesConfig config, string name)
    {
        if (IsAsm(config, name)) return SourceLanguage.Nanasm;
        else if (IsNantucC(config, name)) return SourceLanguage.NantucC;
        else return SourceLanguage.None;
    }
}
