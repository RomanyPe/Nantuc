using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Extensions.Disassembler;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Project;
using Xunit.Abstractions;

namespace Nantuc.Tests.Compiler;

/// <summary>
/// ABI leaf-функций: leaf-функция не сохраняет регистры в прологе/эпилоге,
/// а вызывающий сохраняет пересечение своих используемых регистров с
/// затираемыми регистрами callee.
/// </summary>
public class AbiTests(ITestOutputHelper outPut) : CompileTestBase(outPut)
{
    private sealed record Instruction(ulong Address, string Mnemonic, string Text, ulong? Target);

    [SuppressMessage("Performance", "SYSLIB1045:Преобразовать в \"GeneratedRegexAttribute\".", Justification = "<Ожидание>")]
    private static readonly Regex InstructionLine = new(
        @"^(?<addr>[0-9A-F]{8}):\s+[0-9A-F]{8}\s+(?<text>.+?)\s*$",
        RegexOptions.Multiline);

    [SuppressMessage("Performance", "SYSLIB1045:Преобразовать в \"GeneratedRegexAttribute\".", Justification = "<Ожидание>")]
    private static List<Instruction> ParseDisassembly(string disassembly)
    {
        var result = new List<Instruction>();
        foreach (Match match in InstructionLine.Matches(disassembly))
        {
            string text = match.Groups["text"].Value;
            int space = text.IndexOf(' ');
            string mnemonic = space < 0 ? text : text[..space];

            ulong? target = null;
            var targetMatch = Regex.Match(text, @"data = 0x([0-9A-F]+)");
            if (targetMatch.Success)
                target = Convert.ToUInt64(targetMatch.Groups[1].Value, 16);

            result.Add(new Instruction(
                Convert.ToUInt64(match.Groups["addr"].Value, 16),
                mnemonic,
                text,
                target));
        }
        return result;
    }

    private static CompilationResult Compile(string program)
    {
        using var host = VmHostFactory.CreateDefault();
        var result = host.Project.Compile(program, 0, false, SourceLanguage.NantucC);
        Assert.True(result.Success,
            string.Join("\n", (result.Errors ?? []).Select(e => e.Message)));
        return result;
    }

    private static List<Instruction> FunctionAt(List<Instruction> instructions, ulong address)
    {
        int start = instructions.FindIndex(i => i.Address == address);
        Assert.True(start >= 0, $"Инструкция по адресу 0x{address:X} не найдена в дизассемблере.");

        var body = new List<Instruction>();
        for (int i = start; i < instructions.Count; i++)
        {
            body.Add(instructions[i]);
            if (instructions[i].Mnemonic is "RET" or "END") break;
        }
        return body;
    }

    [Fact]
    public void LeafFunction_DoesNotSaveRestoreRegisters()
    {
        var result = Compile("""
            int sum(int a, int b) { return a + b; }
            int main() { return sum(20, 22); }
            """);

        var instructions = ParseDisassembly(result.DisassembleToString());
        var call = instructions.First(i => i.Mnemonic == "CALL");
        var leafBody = FunctionAt(instructions, call.Target!.Value);

        Assert.DoesNotContain(leafBody, i => i.Mnemonic is "PUSH" or "POP");
        // Раньше callee-saved ABI давал 10 инструкций:
        // PUSH r5, PUSH r6, 2 MOV параметров, 3 инструкции тела, 2 POP, RET.
        Assert.True(leafBody.Count <= 6,
            $"Leaf-функция должна быть не длиннее 6 инструкций, а получилось {leafBody.Count}:\n" +
            string.Join("\n", leafBody.Select(i => i.Text)));
    }

    [Fact]
    public void LeafFunction_ParametersStayInAbiRegisters()
    {
        var result = Compile("""
            int sum(int a, int b) { return a + b; }
            int main() { return sum(20, 22); }
            """);

        var instructions = ParseDisassembly(result.DisassembleToString());
        var call = instructions.First(i => i.Mnemonic == "CALL");
        var leafBody = FunctionAt(instructions, call.Target!.Value);

        Assert.Equal(3, leafBody.Count);
        Assert.Equal("ADD", leafBody[0].Mnemonic);
        Assert.StartsWith("CASTS", leafBody[1].Mnemonic);
        Assert.Equal("RET", leafBody[2].Mnemonic);
    }

    [Fact]
    public void NonLeafFunction_UsesAbiRegistersWithoutSavingThem()
    {
        const string program = """
            int leaf(int x) { return x + 1; }
            int f(int x) {
                int a = x + 1;
                int b = leaf(a);
                return b + a;
            }
            int main() { return f(5); }
            """;

        RunCompile(program, 13);

        var disassembly = Compile(program).DisassembleToString();
        Assert.DoesNotContain("PUSH r0", disassembly);
        Assert.DoesNotContain("PUSH r1", disassembly);
        Assert.DoesNotContain("PUSH r2", disassembly);
        Assert.DoesNotContain("PUSH r3", disassembly);
        Assert.DoesNotContain("POP r0", disassembly);
        Assert.DoesNotContain("POP r1", disassembly);
        Assert.DoesNotContain("POP r2", disassembly);
        Assert.DoesNotContain("POP r3", disassembly);
    }

    [Theory]
    [InlineData("int f(int x) { return x; }", "f(21)", 3)]
    [InlineData("int f(int a, int b) { return a + b; }", "f(21, 21)", 6)]
    [InlineData("int f(int x) { return x + 1; }", "f(21)", 6)]
    [InlineData("int f(int x) { return x * 2; }", "f(21)", 6)]
    public void LeafFunction_PrologueShorterThanCalleeSaved(string function, string callExpr, int maxInstructions)
    {
        var result = Compile($"{function}\nint main() {{ return {callExpr}; }}");

        var instructions = ParseDisassembly(result.DisassembleToString());
        var call = instructions.First(i => i.Mnemonic == "CALL");
        var leafBody = FunctionAt(instructions, call.Target!.Value);

        Assert.DoesNotContain(leafBody, i => i.Mnemonic is "PUSH" or "POP");
        Assert.True(leafBody.Count <= maxInstructions,
            $"Ожидалось не больше {maxInstructions} инструкций, получено {leafBody.Count}:\n" +
            string.Join("\n", leafBody.Select(i => i.Text)));
    }

    [Theory]
    // Вызывающий держит много живых переменных (r5..r10) через вызов leaf-функции.
    [InlineData("""
        int leaf(int x) { int a = x * 3; int b = a + 7; return b; }
        int main() {
            int a = 1, b = 2, c = 3, d = 4, e = 5, f = 6;
            int r = leaf(a + b);
            return r + a * 100 + b * 10 + c + d + e + f;   // 16+100+20+3+4+5+6 = 154
        }
        """, 154)]
    // Leaf-функция сама затирает много регистров (a,b,c,d).
    [InlineData("""
        int leaf(int x) {
            int a = x + 1;
            int b = a + 2;
            int c = b + 3;
            int d = c + 4;
            return a + b + c + d;
        }
        int main() {
            int v1 = 1, v2 = 2, v3 = 3, v4 = 4, v5 = 5, v6 = 6, v7 = 7, v8 = 8;
            int r = leaf(v1);
            return r + v1 + v2 * 2 + v3 * 3 + v4 * 4 + v5 * 5 + v6 * 6 + v7 * 7 + v8 * 8; // 24+204=228
        }
        """, 228)]
    // Не-leaf функция вызывает leaf-функцию и обязана сохранить её транзитивные затирания.
    [InlineData("""
        int inner(int x) { int a = x + 1; int b = a + 2; int c = b + 3; return c; }
        int outer(int x) { return inner(x) + inner(x + 10); }
        int main() {
            int keep = 123;
            int r = outer(keep);
            return r + keep;   // (129 + 139) + 123 = 391
        }
        """, 391)]
    // Косвенный вызов через указатель на leaf-функцию.
    [InlineData("""
        int leaf(int x) { int a = x * 2; int b = a + 3; return b; }
        int main() {
            int keep1 = 10, keep2 = 20, keep3 = 30;
            void *fp = leaf;
            int r = fp(5);
            return r + keep1 + keep2 + keep3;   // 13+10+20+30 = 73
        }
        """, 73)]
    // Параметры 4+ (pseudo-globals) в leaf-функцию + живые переменные вызывающего.
    [InlineData("""
        int s5(int a, int b, int c, int d, int e) { return a + b + c + d + e; }
        int main() {
            int k1 = 100, k2 = 200, k3 = 300, k4 = 400;
            int r = s5(1, 2, 3, 4, 5);
            return r + k1 + k2 + k3 + k4;   // 15+1000 = 1015
        }
        """, 1015)]
    // Вложенные вызовы leaf-функций в аргументах.
    [InlineData("""
        int twice(int x) { return x * 2; }
        int sum(int a, int b) { return a + b; }
        int main() {
            int keep = 7;
            int r = sum(twice(keep), twice(keep + 1));
            return r + keep;   // (14+16)+7 = 37
        }
        """, 37)]
    // Косвенный вызов внутри не-leaf функции.
    [InlineData("""
        int add(int a, int b) { return a + b; }
        int apply(void *f, int a, int b) { return f(a, b); }
        int main() {
            int k1 = 100, k2 = 200, k3 = 300;
            int r = apply(add, k1, k2);
            return r + k1 + k2 + k3;   // 300+600 = 900
        }
        """, 900)]
    public void CallerPreservation_AcrossLeafAndIndirectCalls(string program, ulong expected)
        => RunCompile(program, expected);
}
