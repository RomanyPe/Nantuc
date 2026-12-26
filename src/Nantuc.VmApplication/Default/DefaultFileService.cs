using System.IO.Enumeration;
using Nantuc.VmApplication.Project;

namespace Nantuc.VmApplication.Default;
/// 
/// Класс реализующий , работает с файловой системой, хранит файлы на диске
/// 
public sealed class DefaultFileService : IFileService
{
    private static readonly EnumerationOptions SafeEnumerationOptions = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        AttributesToSkip = FileAttributes.Hidden | FileAttributes.System
    };
    public IEnumerable<string> GetNameFiles(IProjectFilesConfig pathConfig)
    {
        if (!Directory.Exists(pathConfig.ProjectPath))
            return [];
        var extensions = new HashSet<string>(
            pathConfig.ExtensionsNantucC.Concat(pathConfig.ExtensionsNanasm),
            StringComparer.OrdinalIgnoreCase).GetAlternateLookup<ReadOnlySpan<char>>();

        var enumerator = new FileSystemEnumerable<string>(
            directory: pathConfig.ProjectPath,
            transform: static (ref entry) => entry.ToFullPath(),
            options: SafeEnumerationOptions)
        {
            ShouldRecursePredicate = static (ref entry) =>
                !entry.FileName.StartsWith('.'),

            ShouldIncludePredicate = (ref entry) =>
                !entry.IsDirectory &&
                extensions.Contains(Path.GetExtension(entry.FileName))
        };

        return enumerator.Order(StringComparer.Ordinal);
    }
    public string ReadFile(string filePath) => File.ReadAllText(filePath);
    public void SaveFile(string filePath, string content) => File.WriteAllText(filePath, content);
    public bool Exist(string filePath) => File.Exists(filePath);
    public string Combine(string path1, string path2) => Path.Combine(path1, path2);
}