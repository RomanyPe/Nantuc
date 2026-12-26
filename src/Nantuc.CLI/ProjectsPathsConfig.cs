using Nantuc.VmApplication.Project;

namespace Nantuc.CLI;

public class ProjectsPathsConfig(string includePath) : IProjectFilesConfig
{
    public string BaseDirectory => Directory.GetCurrentDirectory();
    public string ProjectPath => BaseDirectory;
    public string IncludePath => includePath;
    public IReadOnlyList<string> ExtensionsNanasm { get; } = Array.AsReadOnly([".asm", ".nanasm"]);
    public IReadOnlyList<string> ExtensionsNantucC { get; } = Array.AsReadOnly([".c", ".nc"]);
}
