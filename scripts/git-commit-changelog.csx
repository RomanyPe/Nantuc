#nullable enable
// scripts/git-commit-changelog.csx
//
// Скрипт для dotnet-script.
//
// Берёт последнюю задокументированную (не [Unreleased]) секцию из CHANGELOG.md,
// использует её как текст коммита, делает `git add .`, коммитит, пушит и ставит тег.
// Текст коммита (и `-m MSG`, если задан) также используется как аннотация тега.
//
// Запуск (из корня или из папки scripts):
//   dotnet script scripts/git-commit-changelog.csx
//   dotnet script scripts/git-commit-changelog.csx -- -m "extra" -t -S
//
// Требования:
//   - .NET SDK (для dotnet-script)
//   - codemetrics в PATH
//   - git-репозиторий с remote по умолчанию origin

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

static class Program
{
    // ---------- настройки ----------
    static string Changelog = "CHANGELOG.md";
    static bool IncludeUnreleased = false;
    static string Remote = "origin";
    static string Branch = "";
    static string ExtraMsg = "";
    static bool DryRun = false;
    static bool NoPush = false;
    static bool ForceTag = false;
    static bool SignTag = false;

    // Сколько ждать EOF на stdout/stderr после выхода дочернего процесса.
    // MSBuild node reuse, VBCSCompiler и restore-демоны могут держать
    // унаследованные пайпы открытыми уже после выхода прямого ребёнка.
    static readonly TimeSpan PipeDrainTimeout = TimeSpan.FromSeconds(10);

    static readonly List<string> CleanupPaths = [];

    // ---------- очистка временных файлов ----------
    private static void Cleanup()
    {
        foreach (var p in CleanupPaths)
        {
            try
            {
                if (File.Exists(p)) File.Delete(p);
                else if (Directory.Exists(p)) Directory.Delete(p, true);
            }
            catch { /* ignore */ }
        }
    }

    // ---------- основной сценарий ----------
    public static int Execute(string[] args)
    {
        var (gitRc, topLevel, _) = Capture("git", "rev-parse", "--show-toplevel");
        if (gitRc != 0 || string.IsNullOrWhiteSpace(topLevel))
        {
            Console.Error.WriteLine("error: не внутри git-репозитория");
            return 1;
        }
        Directory.SetCurrentDirectory(topLevel.Trim());

        Changelog = Environment.GetEnvironmentVariable("CHANGELOG") ?? "CHANGELOG.md";

        var iu = Environment.GetEnvironmentVariable("INCLUDE_UNRELEASED");
        IncludeUnreleased = !string.IsNullOrEmpty(iu) && iu != "0";

        Remote = Environment.GetEnvironmentVariable("REMOTE") ?? "origin";
        Branch = Environment.GetEnvironmentVariable("BRANCH") ?? "";

        try
        {
            var parseResult = ParseArgs(args);
            if (parseResult.HasValue) return parseResult.Value;
            return Run();
        }
        finally
        {
            Cleanup();
        }
    }

    private static string? ResolveScript(string envVar, params string[] candidates)
    {
        string? fromEnv = Environment.GetEnvironmentVariable(envVar);
        if (!string.IsNullOrWhiteSpace(fromEnv))
        {
            if (File.Exists(fromEnv))
                return fromEnv;

            Console.Error.WriteLine($"warning: {envVar}='{fromEnv}' не найден, ищем по стандартным путям...");
        }

        return candidates.FirstOrDefault(File.Exists);
    }

    private static int RunCreateCodeMetrics()
    {
        string? script = ResolveScript(
            "CODEMETRICS_SCRIPT",
            "scripts/create-code-metrics.csx",
            "create-code-metrics.csx"
        );

        if (script is null)
        {
            Console.Error.WriteLine("error: не найден скрипт метрик (scripts/create-code-metrics.csx)");
            return 1;
        }

        Console.WriteLine($"code-metrics: {script}");
        return RunVisible("dotnet", "script", script);
    }

    private static int RunGenerateSyntax()
    {
        string? script = ResolveScript(
            "GENERATE_SYNTAX_SCRIPT",
            "scripts/generate-syntax.csx",
            "generate-syntax.csx"
        );

        if (script is null)
        {
            Console.WriteLine("generate-syntax: скрипт не найден, пропускаем");
            return 0;
        }

        string compilerProj = Environment.GetEnvironmentVariable("COMPILER_PROJECT")
                              ?? "src/Nantuc.Compiler/Nantuc.Compiler.csproj";
        bool skipBuild = Environment.GetEnvironmentVariable("SKIP_COMPILER_BUILD") == "1";

        if (!skipBuild && File.Exists(compilerProj))
        {
            Console.WriteLine($"build: {compilerProj} (Release)");
            // -nodeReuse:false и -p:UseSharedCompilation=false не дают
            // MSBuild-нодам и VBCSCompiler пережить дочерний процесс:
            // иначе они наследуют пайпы и держат их открытыми, из-за чего
            // ReadToEnd/чтение stderr может блокироваться навсегда.
            int brc = RunVisible("dotnet", "build", compilerProj,
                "-c", "Release", "--nologo", "-v", "minimal",
                "-nodeReuse:false",
                "-p:UseSharedCompilation=false");
            if (brc != 0)
            {
                Console.Error.WriteLine("error: не удалось собрать Nantuc.Compiler для генерации синтаксиса");
                return brc;
            }
        }
        else if (!File.Exists(compilerProj))
        {
            Console.Error.WriteLine($"warning: проект компилятора не найден: {compilerProj}");
            Console.Error.WriteLine("         используется существующий DLL (может быть устаревшим)");
        }

        Console.WriteLine($"generate-syntax: {script}");
        return RunVisible("dotnet", "script", script);
    }

    // ---------- основной сценарий ----------
    private static int Run()
    {
        if (Capture("codemetrics", "--version").Code != 2)
        {
            Console.Error.WriteLine("error: codemetrics не найден в PATH. Установите его или укажите полный путь.");
            return 1;
        }

        if (!File.Exists(Changelog))
        {
            Console.Error.WriteLine($"error: changelog не найден: {Changelog}");
            return 1;
        }

        if (string.IsNullOrEmpty(Branch))
        {
            var (code, stdout, _) = Capture("git", "rev-parse", "--abbrev-ref", "HEAD");
            if (code != 0) return 1;
            Branch = stdout.Trim();
            if (Branch == "HEAD")
            {
                Console.Error.WriteLine("error: detached HEAD, укажите ветку через -b BRANCH");
                return 1;
            }
        }

        if (SignTag)
        {
            if (Capture("git", "config", "user.signingKey").Code != 0)
            {
                Console.Error.WriteLine("warning: user.signingKey не настроен - git попытается использовать ключ по умолчанию");
                Console.Error.WriteLine("         для SSH-подписи: git config --global user.signingKey ~/.ssh/id_ed25519.pub");
                Console.Error.WriteLine("                         git config --global gpg.format ssh");
            }
        }

        // ---------- извлечение секции из changelog ----------
        string section = ExtractSection(Changelog, IncludeUnreleased);
        if (string.IsNullOrWhiteSpace(section))
        {
            Console.Error.WriteLine($"error: в {Changelog} не найдена секция версии");
            return 1;
        }

        // ---------- построение сообщения коммита ----------
        var sectionLines = section.Split('\n');
        string header = Regex.Replace(sectionLines[0], @"^##\s+", "");
        string body = sectionLines.Length > 1 ? string.Join("\n", sectionLines.Skip(1)) : "";

        var sb = new StringBuilder();
        sb.Append(header);
        if (body.Trim().Length > 0) sb.Append("\n\n").Append(body);
        if (ExtraMsg.Length > 0) sb.Append("\n\n").Append(ExtraMsg);
        string commitMsg = sb.ToString();

        // ---------- preview ----------
        Console.WriteLine($"=== changelog section ({Changelog}) ===");
        Console.WriteLine(section);
        Console.WriteLine();
        Console.WriteLine("=== commit message ===");
        Console.WriteLine(commitMsg);
        Console.WriteLine("======================");
        Console.WriteLine();

        if (DryRun)
        {
            Console.WriteLine("dry run: пропускаем git add/commit/push и тег");
            return 0;
        }

        // ---------- временный файл с сообщением ----------
        string tmpMsg = Path.GetTempFileName();
        CleanupPaths.Add(tmpMsg);
        File.WriteAllText(tmpMsg, commitMsg + "\n");

        // ---------- генерация метрик и синтаксиса ----------
        Directory.CreateDirectory("docs/Metrics");

        int metricsRc = RunCreateCodeMetrics();
        if (metricsRc != 0) return metricsRc;

        int syntaxRc = RunGenerateSyntax();
        if (syntaxRc != 0) return syntaxRc;

        // ---------- stage / commit ----------
        int addRc = RunVisible("git", "add", ".");
        if (addRc != 0) return addRc;

        if (Capture("git", "diff", "--cached", "--quiet").Code == 0)
        {
            Console.WriteLine("nothing to commit: нет изменений в индексе");
        }
        else
        {
            Console.WriteLine("=== staged changes ===");
            RunVisible("git", "status", "--short");
            Console.WriteLine("======================");

            int crc = RunVisible("git", "commit", "-F", tmpMsg);
            if (crc != 0) return crc;

            var (c, stdout, _) = Capture("git", "rev-parse", "--short", "HEAD");
            if (c == 0) Console.WriteLine($"commit: {stdout.Trim()}");
        }

        if (NoPush)
        {
            Console.WriteLine("push и тег пропущены (-p)");
            return 0;
        }

        Console.WriteLine($"push -> {Remote}/{Branch}");
        int prc = RunVisible("git", "push", Remote, Branch);
        if (prc != 0) return prc;
        Console.WriteLine("done");

        // ---------- версия и тег ----------
        var match = Regex.Match(header, @"[0-9]+\.[0-9]+\.[0-9]+([-+][0-9A-Za-z.-]+)?");
        if (!match.Success)
        {
            Console.Error.WriteLine($"warning: не удалось извлечь версию из '{header}' - тег не создан");
            return 0;
        }
        string tag = "v" + match.Value;

        // ---------- ветка "перезаписать тег" ----------
        if (ForceTag)
        {
            bool localExists = Capture("git", "rev-parse", tag).Code == 0;

            var (lrc, lso, _) = Capture("git", "ls-remote", "--tags", Remote, $"refs/tags/{tag}");
            bool remoteExists = lrc == 0 && !string.IsNullOrWhiteSpace(lso);

            if (localExists || remoteExists)
            {
                Console.WriteLine($"tag {tag} уже существует - перезаписываем (--tag)");
                if (localExists)
                {
                    int d = RunVisible("git", "tag", "-d", tag);
                    if (d != 0) return d;
                }
                if (remoteExists)
                {
                    int d = RunVisible("git", "push", Remote, $":refs/tags/{tag}");
                    if (d != 0) return d;
                }
            }

            Console.WriteLine($"tagging: {tag}{(SignTag ? " (signed)" : "")}");
            if (!CreateTag(tag, tmpMsg)) return 1;
            int trc = RunVisible("git", "push", Remote, tag);
            if (trc != 0) return trc;
            VerifyTag(tag);
            Console.WriteLine($"done: {tag} (перезаписан)");
            Console.WriteLine($"-> GitHub Actions workflow запущен по push тега {tag}");
            return 0;
        }

        // ---------- ветка "обычное поведение" ----------
        if (Capture("git", "rev-parse", tag).Code == 0)
        {
            Console.WriteLine($"tag {tag} уже существует - пропускаем создание (workflow не запустится)");
            Console.WriteLine("  чтобы перезаписать: запустите с --tag");
            Console.WriteLine($"  или вручную: git tag -d {tag} && git push {Remote} :{tag} \\");
            Console.WriteLine($"               && git tag -a {tag} -F <файл-с-сообщением> && git push {Remote} {tag}");
        }
        else
        {
            Console.WriteLine($"tagging: {tag}{(SignTag ? " (signed)" : "")}");
            if (!CreateTag(tag, tmpMsg)) return 1;
            int trc = RunVisible("git", "push", Remote, tag);
            if (trc != 0) return trc;
            VerifyTag(tag);
            Console.WriteLine($"done: {tag}");
            Console.WriteLine($"-> GitHub Actions workflow запущен по push тега {tag}");
        }

        return 0;
    }

    // ---------- извлечение секции ----------
    private static string ExtractSection(string path, bool includeUnreleased)
    {
        var lines = File.ReadAllLines(path);
        var result = new List<string>();
        bool found = false;

        foreach (var line in lines)
        {
            if (line.StartsWith("## "))
            {
                if (found) break;
                if (line.Contains("Unreleased") && !includeUnreleased) continue;
                found = true;
                result.Add(line);
                continue;
            }
            if (found) result.Add(line);
        }

        for (int i = 0; i < result.Count; i++)
            result[i] = result[i].TrimEnd();

        while (result.Count > 0 && result[result.Count - 1].Length == 0)
            result.RemoveAt(result.Count - 1);

        return string.Join("\n", result);
    }

    // ---------- создание / верификация тега ----------
    private static bool CreateTag(string tag, string msgFile)
    {
        int rc = SignTag
            ? RunVisible("git", "tag", "-s", tag, "-F", msgFile, "--cleanup=verbatim")
            : RunVisible("git", "tag", "-a", tag, "-F", msgFile, "--cleanup=verbatim");
        return rc == 0;
    }

    private static void VerifyTag(string tag)
    {
        if (!SignTag) return;
        if (Capture("git", "verify-tag", tag).Code == 0)
        {
            Console.WriteLine("signature: verified locally");
        }
        else
        {
            Console.WriteLine("signature: could not verify locally");
            Console.WriteLine("  для SSH-подписи настройте gpg.ssh.allowedSignersFile");
        }
    }

    // ---------- парсинг аргументов ----------
    private static int? ParseArgs(string[] args)
    {
        int i = 0;
        while (i < args.Length)
        {
            string arg = args[i];

            if (arg == "--") { i++; break; }

            if (arg.StartsWith("--"))
            {
                switch (arg)
                {
                    case "--tag": ForceTag = true; i++; continue;
                    case "--sign": SignTag = true; i++; continue;
                    default:
                        Console.Error.WriteLine($"error: unknown option {arg}");
                        PrintUsage();
                        return 1;
                }
            }

            if (arg.Length >= 2 && arg[0] == '-' && arg[1] != '-')
            {
                int j = 1;
                while (j < arg.Length)
                {
                    char c = arg[j];

                    if (c == 'm' || c == 'r' || c == 'b')
                    {
                        string val;
                        if (j + 1 < arg.Length)
                        {
                            val = arg.Substring(j + 1);
                            j = arg.Length;
                        }
                        else if (i + 1 < args.Length)
                        {
                            val = args[++i];
                            j = arg.Length;
                        }
                        else
                        {
                            Console.Error.WriteLine($"error: option -{c} requires an argument");
                            return 1;
                        }

                        switch (c)
                        {
                            case 'm': ExtraMsg = val; break;
                            case 'r': Remote = val; break;
                            case 'b': Branch = val; break;
                        }
                    }
                    else
                    {
                        switch (c)
                        {
                            case 't': ForceTag = true; break;
                            case 'S': SignTag = true; break;
                            case 'n': DryRun = true; break;
                            case 'p': NoPush = true; break;
                            case 'h': PrintUsage(); return 0;
                            default:
                                Console.Error.WriteLine($"error: unknown option -{c}");
                                PrintUsage();
                                return 1;
                        }
                        j++;
                    }
                }
                i++;
                continue;
            }

            break;
        }

        return null;
    }

    private static void PrintUsage()
    {
        string name = "scripts/git-commit-changelog.csx";
        Console.WriteLine($@"Usage: dotnet script {name} [-- options]

Options:
  -m ""MSG""      Дописать текст в конец сообщения коммита (и аннотации тега)
  -r REMOTE     Git-remote для push (по умолчанию: origin)
  -b BRANCH     Ветка для push (по умолчанию: текущая)
  -t, --tag     Перезаписать существующий тег (удалить локальный и удалённый)
  -S, --sign    Подписать тег (git tag -s) для верификации на GitHub
  -n            Dry-run: показать сообщение, не коммитить и не пушить
  -p            Только коммит, без push и без тега
  -h            Эта справка

Environment:
  CHANGELOG               Путь к changelog-файлу (по умолчанию: CHANGELOG.md)
  INCLUDE_UNRELEASED      Если 1 - предпочесть секцию [Unreleased] (по умолчанию: 0)
  REMOTE, BRANCH          То же, что -r и -b
  CODEMETRICS_SCRIPT      Путь к create-code-metrics.csx (по умолчанию: scripts/create-code-metrics.csx)
  GENERATE_SYNTAX_SCRIPT  Путь к generate-syntax.csx (по умолчанию: scripts/generate-syntax.csx)
  COMPILER_PROJECT        Путь к Nantuc.Compiler.csproj (по умолчанию: src/Nantuc.Compiler/Nantuc.Compiler.csproj)
  SKIP_COMPILER_BUILD     1 - не пересобирать компилятор перед генерацией");
    }

    // ---------- запуск процессов ----------
    //
    // ВАЖНО: stdout и stderr читаются ПАРАЛЛЕЛЬНО. Последовательное чтение
    // (сначала ReadToEnd(stdout), потом ReadToEnd(stderr)) — классический
    // deadlock: если ребёнок пишет много в stderr, буфер переполняется,
    // ребёнок блокируется на записи, а мы в это время ждём EOF на stdout.
    //
    // Кроме того, ждём закрытия пайпов с таймаутом: MSBuild node reuse,
    // VBCSCompiler и restore-демоны наследуют пайпы и могут держать их
    // открытыми уже после выхода прямого дочернего процесса. Без таймаута
    // ReadToEnd() зависает навсегда.
    static (int Code, string StdOut, string StdErr) Capture(string exe, params string[] args)
    {
        var psi = new ProcessStartInfo(exe)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        foreach (var a in args) psi.ArgumentList.Add(a);

        try
        {
            using var p = Process.Start(psi)!;

            // Параллельное чтение обоих потоков.
            var outTask = p.StandardOutput.ReadToEndAsync();
            var errTask = p.StandardError.ReadToEndAsync();

            p.WaitForExit();

            // Дожидаемся EOF на пайпах, но не вечно.
            string stdout = outTask.Wait(PipeDrainTimeout) ? outTask.Result : "";
            string stderr = errTask.Wait(PipeDrainTimeout) ? errTask.Result : "";

            return (p.ExitCode, stdout, stderr);
        }
        catch (Win32Exception)
        {
            return (127, "", $"{exe}: command not found");
        }
    }

    static int RunVisible(string exe, params string[] args)
    {
        var (code, stdout, stderr) = Capture(exe, args);
        if (stdout.Length > 0) Console.Write(stdout);
        if (stderr.Length > 0) Console.Error.Write(stderr);
        return code;
    }
}

// ---------- точка входа dotnet-script ----------
Environment.Exit(Program.Execute(Args.ToArray()));