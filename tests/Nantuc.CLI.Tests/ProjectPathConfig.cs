using Nantuc.VmApplication.Project;

namespace Nantuc.CLI.Tests;

public class ProjectPathConfig(string baseDirectory, string includePath) : IProjectFilesConfig
{
    public string BaseDirectory { get; } = baseDirectory;
    public string ProjectPath { get; } = baseDirectory;
    public string IncludePath { get; } = includePath;

    public IReadOnlyList<string> ExtensionsNanasm { get; } = Array.AsReadOnly([".asm", ".nanasm"]);
    public IReadOnlyList<string> ExtensionsNantucC { get; } = Array.AsReadOnly([".c", ".nc"]);
}