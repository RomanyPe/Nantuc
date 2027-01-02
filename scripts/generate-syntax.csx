#nullable enable

using System.Diagnostics;
using System.Reflection;
using System.Runtime.Loader;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Runtime.CompilerServices;
using System.Threading;

const string Schema = "https://github.com/martinring/tmlanguage";

var jsonOptions = new JsonSerializerOptions
{
    WriteIndented = true,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
};

// ---------- helpers ----------

static string WordGroup(IEnumerable<string> words, bool ignoreCase = false)
{
    var prefix = ignoreCase ? "(?i)" : "";
    // Сортируем по убыванию длины, чтобы длинные токены (например, ".section .text")
    // матчились раньше коротких, и экранируем спецсимволы регулярных выражений.
    // FrozenSet не гарантирует порядок перечисления, поэтому для одинаковой длины
    // задаём собственный стабильный порядок: иначе вывод зависит от запуска.
    var escaped = words
        .OrderByDescending(w => w.Length)
        .ThenBy(w => w, StringComparer.Ordinal)
        .Select(Regex.Escape);
    return prefix + "\\b(" + string.Join("|", escaped) + ")\\b";
}

// Для директив вроде ".text" или ".byte" стандартный \b перед точкой не сработает,
// так как точка не является словесным символом. Используем lookbehind/lookahead.
static string DirectiveGroup(IEnumerable<string> directives, bool ignoreCase = false)
{
    var prefix = ignoreCase ? "(?i)" : "";
    var escaped = directives
        .OrderByDescending(w => w.Length)
        .ThenBy(w => w, StringComparer.Ordinal)
        .Select(Regex.Escape);
    return prefix + "(?<![\\w.])(" + string.Join("|", escaped) + ")(?!\\w)";
}

/// <summary>
/// Строит регулярное выражение — символьный класс — из множества символов
/// (операторов, пунктуации), корректно экранируя спецсимволы.
/// </summary>
static string CharClass(IEnumerable<char> chars)
{
    var parts = chars
        .OrderBy(c => c)
        .Select(c => (c is '\\' or '[' or ']' or '^' or '-') ? "\\" + c : c.ToString());
    return "[" + string.Join(string.Empty, parts) + "]";
}

/// <summary>
/// Многосимвольные операторы, составленные из пар символов из <paramref name="chars"/>.
/// </summary>
static string MultiCharOperators(IEnumerable<char> chars)
{
    var set = chars.ToHashSet();
    var candidates = new[]
    {
        "==", "!=", "<=", ">=", "&&", "||", "<<", ">>",
        "->", "++", "--",
        "+=", "-=", "*=", "/=", "%=", "&=", "|=", "^="
    };
    var ops = candidates
        .Where(op => op.All(c => set.Contains(c)))
        .Select(Regex.Escape);
    return string.Join("|", ops);
}

static string ToTextMateJson(object obj, JsonSerializerOptions opts)
{
    var q = ((char)34).ToString();   // "
    var d = ((char)36).ToString();   // $
    var json = JsonSerializer.Serialize(obj, opts);
    return json.Replace(q + "schema" + q + ":", q + d + "schema" + q + ":");
}

static string GetRepoRoot([CallerFilePath] string scriptPath = "")
{
    var dir = Path.GetDirectoryName(scriptPath);
    if (!string.IsNullOrEmpty(dir))
        return Path.GetFullPath(Path.Combine(dir, ".."));
    return Path.GetFullPath(Path.Combine(Environment.CurrentDirectory, ".."));
}

// ---------- загрузка актуальных определений ----------

// Скрипт раньше ссылался на уже собранные bin/Release/net10.0/*.dll через #r.
// Если локально сборка Release была старой (или собранной с другими свойствами),
// генератор молча использовал старые определения, а CI собирал свежие и падал.
// Поэтому собираем компилятор в отдельный временный каталог с теми же свойствами,
// что и безопасная конфигурация CI, и читаем определения из этой сборки.

sealed class GeneratorLoadContext : AssemblyLoadContext
{
    private readonly string _directory;

    public GeneratorLoadContext(string directory) : base(isCollectible: true)
    {
        _directory = directory;
    }

    protected override Assembly? Load(AssemblyName assemblyName)
    {
        if (string.IsNullOrEmpty(assemblyName.Name))
            return null;

        var candidate = Path.Combine(_directory, assemblyName.Name + ".dll");
        return File.Exists(candidate) ? LoadFromAssemblyPath(candidate) : null;
    }
}

sealed record LanguageData(
    string[] CControlFlowKeywords,
    string[] CBuiltinTypes,
    string[] CTypeQualifiers,
    string[] CMiscKeywords,
    string[] CDirectives,
    char[] COperators,
    char[] CPunctuation,
    string[] AsmDirectives,
    string[] AsmMnemonics,
    string[] AsmOpCodeSizes,
    string[] AsmRegisters,
    string[] AsmBiosStatusConstValues);

static T[] ReadValues<T>(Assembly assembly, string typeName, string propertyName)
{
    var type = assembly.GetType(typeName, throwOnError: true)
        ?? throw new InvalidOperationException("Не найден тип " + typeName);
    var property = type.GetProperty(propertyName, BindingFlags.Public | BindingFlags.Static)
        ?? throw new MissingMemberException(typeName, propertyName);
    return ((IEnumerable<T>)(property.GetValue(null)
        ?? throw new InvalidOperationException("Свойство " + typeName + "." + propertyName + " равно null"))).ToArray();
}

static LanguageData ReadDefinitions(string buildDirectory)
{
    var context = new GeneratorLoadContext(buildDirectory);
    try
    {
        var compiler = context.LoadFromAssemblyPath(
            Path.Combine(buildDirectory, "Nantuc.Compiler.dll"));
        const string cTypeName = "Nantuc.Compiler.C.NantucCLanguageDefinition";
        const string asmTypeName = "Nantuc.Compiler.Asm.NanasmLanguageDefinition";

        return new LanguageData(
            ReadValues<string>(compiler, cTypeName, "ControlFlowKeywords"),
            ReadValues<string>(compiler, cTypeName, "BuiltinTypes"),
            ReadValues<string>(compiler, cTypeName, "TypeQualifiers"),
            ReadValues<string>(compiler, cTypeName, "MiscKeywords"),
            ReadValues<string>(compiler, cTypeName, "Directives"),
            ReadValues<char>(compiler, cTypeName, "Operators"),
            ReadValues<char>(compiler, cTypeName, "Punctuation"),
            ReadValues<string>(compiler, asmTypeName, "Directives"),
            ReadValues<string>(compiler, asmTypeName, "Mnemonics"),
            ReadValues<string>(compiler, asmTypeName, "OpCodeSizes"),
            ReadValues<string>(compiler, asmTypeName, "Registers"),
            ReadValues<string>(compiler, asmTypeName, "BiosStatusConstValues"));
    }
    finally
    {
        context.Unload();
    }
}

static string BuildCompilerForSyntax(string repoRoot, string buildDirectory)
{
    var project = Path.Combine(repoRoot, "src", "Nantuc.Compiler", "Nantuc.Compiler.csproj");
    var startInfo = new ProcessStartInfo
    {
        FileName = "dotnet",
        WorkingDirectory = repoRoot,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
        UseShellExecute = false
    };
    startInfo.ArgumentList.Add("build");
    startInfo.ArgumentList.Add(project);
    startInfo.ArgumentList.Add("--configuration");
    startInfo.ArgumentList.Add("Release");
    startInfo.ArgumentList.Add("--output");
    startInfo.ArgumentList.Add(buildDirectory);
    startInfo.ArgumentList.Add("--nologo");
    startInfo.ArgumentList.Add("-p:RunAOTCompilation=false");

    using var process = new Process { StartInfo = startInfo };
    var output = new StringBuilder();
    process.OutputDataReceived += (_, e) => { if (e.Data is not null) output.AppendLine(e.Data); };
    process.ErrorDataReceived += (_, e) => { if (e.Data is not null) output.AppendLine(e.Data); };
    process.Start();
    process.BeginOutputReadLine();
    process.BeginErrorReadLine();
    process.WaitForExit();

    if (process.ExitCode != 0)
        throw new InvalidOperationException(
            "Не удалось собрать Nantuc.Compiler для генерации синтаксисов:" + Environment.NewLine + output);
    return output.ToString();
}

static void TryDeleteDirectory(string path)
{
    for (var attempt = 0; attempt < 3; attempt++)
    {
        try
        {
            if (Directory.Exists(path))
                Directory.Delete(path, recursive: true);
            return;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Thread.Sleep(100);
        }
    }
}

static LanguageData LoadCurrentLanguageDefinitions(string repoRoot)
{
    var buildDirectory = Path.Combine(
        Path.GetTempPath(), "nantuc-syntax-generator", Guid.NewGuid().ToString("N"));
    try
    {
        BuildCompilerForSyntax(repoRoot, buildDirectory);
        var data = ReadDefinitions(buildDirectory);
        // Разгружаем контекст до удаления временной сборки (важно для Windows).
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();
        return data;
    }
    finally
    {
        TryDeleteDirectory(buildDirectory);
    }
}

var definitions = LoadCurrentLanguageDefinitions(GetRepoRoot());

// ---------- 1. nantuc-c ----------

var cOperators = definitions.COperators;
var cMultiOps = MultiCharOperators(cOperators);
var cOperatorPattern = string.IsNullOrEmpty(cMultiOps)
    ? CharClass(cOperators)
    : cMultiOps + "|" + CharClass(cOperators);
var cDirectivePattern = "#\\s*" + WordGroup(definitions.CDirectives);

var nantucC = new
{
    schema = Schema,
    name = "Nantuc C",
    scopeName = "source.nantuc-c",
    fileTypes = new[] { "nc" },
    patterns = new object[]
    {
        new { include = "#comments" },
        new { include = "#strings" },
        new { include = "#char_literals" },
        new { include = "#directives" },
        new { include = "#keywords" },
        new { include = "#operators" },
        new { include = "#punctuation" },
        new { include = "#numbers" },
        new { include = "#functions" }
    },
    repository = new
    {
        comments = new
        {
            patterns = new object[]
            {
                new { name = "comment.line.double-slash.nantuc-c", match = "//[^\\n]*" },
                new { name = "comment.block.nantuc-c", begin = "/\\*", end = "\\*/" }
            }
        },
        strings = new
        {
            name = "string.quoted.double.nantuc-c",
            begin = "\"",
            end = "\"",
            patterns = new object[]
            {
                new { name = "constant.character.escape.nantuc-c", match = "\\\\." }
            }
        },
        char_literals = new
        {
            name = "string.quoted.single.nantuc-c",
            begin = "'",
            end = "'",
            patterns = new object[]
            {
                new { name = "constant.character.escape.nantuc-c", match = "\\\\." }
            }
        },
        directives = new
        {
            name = "keyword.control.directive.nantuc-c",
            match = cDirectivePattern
        },
        keywords = new
        {
            patterns = new object[]
            {
                new { name = "keyword.control.nantuc-c", match = WordGroup(definitions.CControlFlowKeywords) },
                new { name = "storage.type.nantuc-c", match = WordGroup(definitions.CBuiltinTypes) },
                new { name = "storage.modifier.nantuc-c", match = WordGroup(definitions.CTypeQualifiers) },
                new { name = "keyword.other.nantuc-c", match = WordGroup(definitions.CMiscKeywords) }
            }
        },
        operators = new
        {
            name = "keyword.operator.nantuc-c",
            match = cOperatorPattern
        },
        punctuation = new
        {
            name = "punctuation.nantuc-c",
            match = CharClass(definitions.CPunctuation)
        },
        functions = new
        {
            name = "entity.name.function.nantuc-c",
            match = "\\b[A-Za-z_]\\w*(?=\\s*\\()"
        },
        numbers = new
        {
            name = "constant.numeric.nantuc-c",
            match = "\\b(?:0[xX][0-9a-fA-F]+|0[bB][01]+|\\d+)\\b"
        }
    }
};

// ---------- 2. nanasm ----------

var nanasm = new
{
    schema = Schema,
    name = "NaNasm",
    scopeName = "source.nanasm",
    fileTypes = new[] { "nasm", "nanasm" },
    patterns = new object[]
    {
        new { include = "#comments" },
        new { include = "#strings" },
        new { include = "#separators" },
        new { include = "#directives" },
        new { include = "#labels" },
        new { include = "#instructions" },
        new { include = "#sizes" },
        new { include = "#registers" },
        new { include = "#bios_status_constants" },
        new { include = "#numbers" }
    },
    repository = new
    {
        comments = new
        {
            patterns = new object[]
            {
                new { name = "comment.line.double-slash.nanasm", match = "//[^\\n]*" },
                new { name = "comment.block.nanasm", begin = "/\\*", end = "\\*/" }
            }
        },
        separators = new
        {
            name = "punctuation.terminator.statement.nanasm",
            match = ";"
        },
        strings = new
        {
            name = "string.quoted.double.nanasm",
            begin = "\"",
            end = "\"",
            patterns = new object[]
            {
                new { name = "constant.character.escape.nanasm", match = "\\\\." }
            }
        },
        directives = new
        {
            name = "keyword.control.directive.nanasm",
            match = DirectiveGroup(definitions.AsmDirectives, ignoreCase: true)
        },
        labels = new
        {
            name = "entity.name.label.nanasm",
            match = "(?:^|;)\\s*[A-Za-z_.][\\w.]*\\s*:"
        },
        instructions = new
        {
            name = "keyword.mnemonic.nanasm",
            match = WordGroup(definitions.AsmMnemonics, ignoreCase: true)
        },
        sizes = new
        {
            name = "storage.modifier.size.nanasm",
            match = WordGroup(definitions.AsmOpCodeSizes, ignoreCase: true)
        },
        registers = new
        {
            name = "variable.language.register.nanasm",
            match = WordGroup(definitions.AsmRegisters, ignoreCase: true)
        },
        bios_status_constants = new
        {
            name = "constant.language.bios-status.nanasm",
            match = WordGroup(definitions.AsmBiosStatusConstValues, ignoreCase: true)
        },
        numbers = new
        {
            name = "constant.numeric.nanasm",
            match = "\\b(?:0[xX][0-9a-fA-F]+|0[bB][01]+|\\d+)\\b"
        }
    }
};

// ---------- запись ----------

var syntaxesDir = Path.Combine(GetRepoRoot(), "syntaxes");
Directory.CreateDirectory(syntaxesDir);

static string NormalizeNewLines(string text) =>
    text.Replace("\r\n", "\n").Replace('\r', '\n');

var utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

File.WriteAllText(
    Path.Combine(syntaxesDir, "nantuc-c.tmLanguage.json"),
    NormalizeNewLines(ToTextMateJson(nantucC, jsonOptions)),
    utf8NoBom);

File.WriteAllText(
    Path.Combine(syntaxesDir, "nanasm.tmLanguage.json"),
    NormalizeNewLines(ToTextMateJson(nanasm, jsonOptions)),
    utf8NoBom);

Console.WriteLine("Готово: файлы в " + syntaxesDir + " обновлены.");
