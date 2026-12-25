#r "../src/Nantuc.Compiler/bin/Release/net10.0/Nantuc.Common.dll"
#r "../src/Nantuc.Compiler/bin/Release/net10.0/Nantuc.Compiler.dll"

using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using Nantuc.Compiler.Asm;
using Nantuc.Compiler.C;
using System.Runtime.CompilerServices;

const string Schema = "https://github.com";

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
    // матчились раньше коротких, и экранируем спецсимволы регулярных выражений
    var escaped = words
        .OrderByDescending(w => w.Length)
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

// ---------- 1. nantuc-c ----------

var cOperators = NantucCLanguageDefinition.Operators;
var cMultiOps = MultiCharOperators(cOperators);
var cOperatorPattern = string.IsNullOrEmpty(cMultiOps)
    ? CharClass(cOperators)
    : cMultiOps + "|" + CharClass(cOperators);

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
            name = "keyword.control.directive.include.nantuc-c",
            match = "#\\s*include\\b"
        },
        keywords = new
        {
            patterns = new object[]
            {
                new { name = "keyword.control.nantuc-c", match = WordGroup(NantucCLanguageDefinition.ControlFlowKeywords) },
                new { name = "storage.type.nantuc-c", match = WordGroup(NantucCLanguageDefinition.BuiltinTypes) },
                new { name = "storage.modifier.nantuc-c", match = WordGroup(NantucCLanguageDefinition.TypeQualifiers) },
                new { name = "keyword.other.nantuc-c", match = WordGroup(NantucCLanguageDefinition.MiscKeywords) }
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
            match = CharClass(NantucCLanguageDefinition.Punctuation)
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
            match = DirectiveGroup(NanasmLanguageDefinition.Directives, ignoreCase: true)
        },
        labels = new
        {
            name = "entity.name.label.nanasm",
            match = "(?:^|;)\\s*[A-Za-z_.][\\w.]*\\s*:"
        },
        instructions = new
        {
            name = "keyword.mnemonic.nanasm",
            match = WordGroup(NanasmLanguageDefinition.Mnemonics, ignoreCase: true)
        },
        sizes = new
        {
            name = "storage.modifier.size.nanasm",
            match = WordGroup(NanasmLanguageDefinition.OpCodeSizes, ignoreCase: true)
        },
        registers = new
        {
            name = "variable.language.register.nanasm",
            match = WordGroup(NanasmLanguageDefinition.Registers, ignoreCase: true)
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

File.WriteAllText(
    Path.Combine(syntaxesDir, "nantuc-c.tmLanguage.json"),
    ToTextMateJson(nantucC, jsonOptions));

File.WriteAllText(
    Path.Combine(syntaxesDir, "nanasm.tmLanguage.json"),
    ToTextMateJson(nanasm, jsonOptions));

Console.WriteLine("Готово: файлы в " + syntaxesDir + " обновлены.");