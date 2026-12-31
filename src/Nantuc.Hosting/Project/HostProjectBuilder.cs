using Nantuc.Diagnostics;

namespace Nantuc.Hosting.Project;

/// <summary> 
/// Билдер для <see cref="HostProject"/>
/// </summary>
public class HostProjectBuilder
{
    private IProjectFilesConfig? _projectPaths;
    private IFileService? _fileService;
    private CompilerOptimizer? _CompilerOptimizer;
    private IErrorMessageProvider? _throwCompiler;

    /// <summary>
    /// Создать с определенным <see cref="IProjectFilesConfig"/>
    /// </summary>
    public HostProjectBuilder WithPaths(IProjectFilesConfig paths)
    {
        _projectPaths = paths;
        return this;
    }
    /// <summary>
    /// Создать с определенным <see cref="IFileService"/>
    /// </summary>
    public HostProjectBuilder WithFileService(IFileService proj)
    {
        _fileService = proj;
        return this;
    }
    /// <summary>
    /// Создать с готовыми оптимизаторами
    /// </summary>
    /// <param name="optimizator"></param>
    public HostProjectBuilder WithOptimizator(CompilerOptimizer? optimizator)
    {
        _CompilerOptimizer = optimizator;
        return this;
    }
    /// <summary>
    /// Создать с определенной политикой исключений
    /// </summary>
    /// <param name="policy"></param>
    public HostProjectBuilder WithThrowProvider(IErrorMessageProvider? policy)
    {
        _throwCompiler = policy;
        return this;
    }
    /// <summary>
    /// Собрать <see cref="HostProject"/> из имеющихся данных
    /// </summary
    public HostProject Build()
    {
        return _projectPaths == null || _fileService == null
            ? throw new InvalidOperationException("IProjectFilesConfig (WithPaths) и IFileService (WithFileService) обязательны для сборки HostProject")
            : new HostProject(new CompilerContext(_CompilerOptimizer ?? new(), _projectPaths, _fileService, new(_throwCompiler)));
    }
}
