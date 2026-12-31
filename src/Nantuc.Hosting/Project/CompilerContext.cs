using Nantuc.Diagnostics;

namespace Nantuc.Hosting.Project;

/// <summary>
/// Контекст компилятора, 1 на компилятор
/// </summary>
/// <param name="Optimizator">оптимизаторы</param>
/// <param name="Paths">файловая конфигурация</param>
/// <param name="FileService">файловый сервис</param>
/// <param name="ErrorReporter">политика исключений</param>
public sealed record class CompilerContext(CompilerOptimizer Optimizator, IProjectFilesConfig Paths, IFileService FileService, ErrorReporter ErrorReporter);