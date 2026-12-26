namespace Nantuc.VmApplication.Project;

/// <summary>
/// Конфигурация путей
/// </summary>
public interface IProjectFilesConfig
{
    /// <summary>
    /// Базовая директория
    /// </summary>
    string BaseDirectory { get; }
    /// <summary>
    /// Путь до проекта
    /// </summary>
    string ProjectPath { get; }
    /// <summary>
    /// Путь до include
    /// </summary>
    string IncludePath { get; }
    /// <summary>
    /// Поддерживаемые расширения для Nanasm
    /// </summary>
    IReadOnlyList<string> ExtensionsNanasm { get; }
    /// <summary>
    /// Поддерживаемые расширения для Nantuc C
    /// </summary>
    IReadOnlyList<string> ExtensionsNantucC { get; }

    /// <summary>
    /// Стандартная конфигурация
    /// </summary>
    public static IProjectFilesConfig Default { get; } = new DefaultProjectFilesConfig();

    private sealed class DefaultProjectFilesConfig : IProjectFilesConfig
    {
        public string BaseDirectory { get; } = AppContext.BaseDirectory;
        public string ProjectPath { get; } = Path.Combine(AppContext.BaseDirectory, "project");
        public string IncludePath { get; } = Path.Combine(AppContext.BaseDirectory, "include");
        public IReadOnlyList<string> ExtensionsNanasm { get; } = Array.AsReadOnly([".asm", ".nanasm"]);
        public IReadOnlyList<string> ExtensionsNantucC { get; } = Array.AsReadOnly([".c", ".nc"]);
    }
}

