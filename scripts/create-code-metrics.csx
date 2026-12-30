#nullable enable

// scripts/create-code-metrics.csx
//
// Отдельный скрипт для dotnet-script.
// Генерирует docs/METRICS.md и docs/Metrics/METRICS-*.md через codemetrics,
// нормализует абсолютные пути к корню репозитория.
//
// Запуск (из корня или из папки scripts):
//   dotnet script scripts/create-code-metrics.csx
//
// Требования:
//   - .NET SDK / dotnet-script
//   - codemetrics в PATH
//   - запуск внутри git-репозитория

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Xml.Linq;

const string SolutionFileName = "Nantuc.slnx";
const string SummaryReportPath = "docs/METRICS.md";
const string ProjectReportsDirectory = "docs/Metrics";
const string ReportFormat = "markdown";

return GenerateCodeMetrics();

static int GenerateCodeMetrics()
{
    if (!TryEnterRepository(out string repositoryRoot))
        return 1;

    if (!File.Exists(SolutionFileName))
    {
        Console.Error.WriteLine($"error: {SolutionFileName} не найден в корне репозитория");
        return 1;
    }

    string[] projects = GetProjectsFromSolution(SolutionFileName);

    if (!IsCodemetricsAvailable())
    {
        Console.Error.WriteLine("error: codemetrics не найден в PATH. Установите его или укажите полный путь.");
        return 1;
    }

    Directory.CreateDirectory(ProjectReportsDirectory);

    var pathNormalizer = new RepositoryPathNormalizer(repositoryRoot);

    int summaryExitCode = GenerateReport(SolutionFileName, SummaryReportPath, pathNormalizer);
    if (summaryExitCode != 0)
    {
        Console.Error.WriteLine($"error: codemetrics failed for {SolutionFileName}");
        return summaryExitCode;
    }

    foreach (string project in projects)
    {
        string projectName = Path.GetFileNameWithoutExtension(project);
        string reportPath = $"{ProjectReportsDirectory}/METRICS-{projectName}.md";

        if (GenerateReport(project, reportPath, pathNormalizer) != 0)
            Console.Error.WriteLine($"warning: не удалось сгенерировать метрики для {project}");
    }

    return 0;
}

static bool TryEnterRepository(out string repositoryRoot)
{
    (int exitCode, string topLevel, _) = Capture("git", "rev-parse", "--show-toplevel");
    if (exitCode != 0 || string.IsNullOrWhiteSpace(topLevel))
    {
        Console.Error.WriteLine("error: не внутри git-репозитория");
        repositoryRoot = string.Empty;
        return false;
    }

    Directory.SetCurrentDirectory(topLevel.Trim());
    repositoryRoot = Path.GetFullPath(Directory.GetCurrentDirectory());
    return true;
}

static string[] GetProjectsFromSolution(string solutionPath)
{
    XDocument solution = XDocument.Load(solutionPath);

    // Задаем приоритет директорий для красивого порядка в сводной таблице.
    string[] directoryOrder = ["src/", "tests/", "samples/", "benchmarks/"];

    return solution.Descendants("Project")
        .Select(project => project.Attribute("Path")?.Value)
        .Where(path => !string.IsNullOrWhiteSpace(path))
        .Select(path => path!.Replace('\\', '/'))
        .OrderBy(path => GetDirectoryPriority(path, directoryOrder))
        .ThenBy(path => path, StringComparer.OrdinalIgnoreCase)
        .ToArray();
}

static int GetDirectoryPriority(string path, string[] directoryOrder)
{
    int index = Array.FindIndex(
        directoryOrder,
        prefix => path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));

    return index == -1 ? int.MaxValue : index;
}

// codemetrics не поддерживает --version и завершается на этом аргументе с кодом 2
// (ошибка аргументов). Именно этот код и используется как признак доступности команды.
static bool IsCodemetricsAvailable() => Capture("codemetrics", "--version").ExitCode == 2;

static int GenerateReport(string targetPath, string reportPath, RepositoryPathNormalizer pathNormalizer)
{
    int exitCode = RunVisible(
        "codemetrics",
        targetPath,
        "--format", ReportFormat,
        "--output", reportPath);

    if (exitCode == 0)
        pathNormalizer.Normalize(reportPath);

    return exitCode;
}

static (int ExitCode, string StdOut, string StdErr) Capture(string executable, params string[] arguments)
{
    var startInfo = new ProcessStartInfo(executable)
    {
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false,
    };

    foreach (string argument in arguments)
        startInfo.ArgumentList.Add(argument);

    try
    {
        using var process = Process.Start(startInfo)!;

        string stdout = process.StandardOutput.ReadToEnd();
        string stderr = process.StandardError.ReadToEnd();
        process.WaitForExit();

        return (process.ExitCode, stdout, stderr);
    }
    catch (Win32Exception)
    {
        return (127, string.Empty, $"{executable}: command not found");
    }
}

static int RunVisible(string executable, params string[] arguments)
{
    (int exitCode, string stdout, string stderr) = Capture(executable, arguments);

    if (stdout.Length > 0)
        Console.Write(stdout);
    if (stderr.Length > 0)
        Console.Error.Write(stderr);

    return exitCode;
}

/// <summary>
/// Убирает из сгенерированного Markdown абсолютный путь к корню репозитория
/// (в обычном и URI-виде) и приводит разделители пути к прямым слешам.
/// </summary>
sealed class RepositoryPathNormalizer
{
    private readonly string _rootDirectory;
    private readonly string _rootUri;

    public RepositoryPathNormalizer(string repositoryRoot)
    {
        // Полный путь к корню репозитория с завершающим слешем.
        _rootDirectory = repositoryRoot
                             .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                         + Path.DirectorySeparatorChar;

        // URI-вариант на случай ссылок вида file:///C:/...
        _rootUri = new Uri(_rootDirectory).AbsoluteUri;
    }

    public void Normalize(string markdownPath)
    {
        if (!File.Exists(markdownPath))
            return;

        string content = File.ReadAllText(markdownPath);

        // 1. URI-пути
        content = content.Replace(_rootUri, string.Empty, StringComparison.OrdinalIgnoreCase);

        // 2. Обычные абсолютные пути к корню решения
        content = content.Replace(_rootDirectory, string.Empty, StringComparison.OrdinalIgnoreCase);

        // 3. Обратные слеши Windows -> прямые
        content = content.Replace('\\', '/');

        File.WriteAllText(markdownPath, content);
    }
}
