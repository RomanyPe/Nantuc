using Nantuc.Common;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Extensions.Emulator.IO;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Extensions.StdLibraries;
using Nantuc.VmApplication.Project;
using Xunit.Abstractions;

namespace Nantuc.Tests.Compiler;

// ============================================================
// Строковые литералы как выражения: "..." - адрес статической
// NUL-терминированной строки в секции данных.
// ============================================================
public class StringLiteralTests(ITestOutputHelper outPut) : CompileTestBase(outPut)
{
    [Fact]
    public void LiteralPassedToFunction_AsCharPointer()
        => RunCompile("""
        int len(char *s) {
            int i = 0;
            while (s[i] != 0) i = i + 1;
            return i;
        }
        int main() { return len("hello"); }
        """, 5);

    [Fact]
    public void LiteralInLocalPointer_ReadsChars()
        => RunCompile("""
        int main() {
            char *p = "hi";
            return p[0];            // 'h' == 104
        }
        """, 104);

    [Fact]
    public void LiteralInGlobalPointer()
        => RunCompile("""
        char *msg = "hi";
        int main() { return msg[1]; }   // 'i' == 105
        """, 105);

    [Fact]
    public void LiteralIsNulTerminated()
        => RunCompile("""
        int main() {
            char *p = "hi";
            return p[0] + p[1] + p[2];   // 104 + 105 + 0
        }
        """, 209);

    [Fact]
    public void EmptyLiteral_IsJustNul()
        => RunCompile("""
        int main() {
            char *p = "";
            return p[0];                 // 0
        }
        """, 0);

    [Fact]
    public void EscapeSequences()
        => RunCompile("""
        int main() {
            char *p = "a\tb";
            return p[1];                 // '\t' == 9
        }
        """, 9);

    [Fact]
    public void ReturnedFromFunction_SurvivesFrameTeardown()
        => RunCompile("""
        char *greet() { return "hi"; }
        int main() {
            char *p = greet();
            return p[1];                 // 'i' == 105
        }
        """, 105);

    [Fact]
    public void IdenticalLiterals_AreInterned()
        => RunCompile("""
        int main() {
            char *a = "same";
            char *b = "same";
            return a == b;               // 1 - один и тот же адрес
        }
        """, 1);

    [Fact]
    public void SizeofLiteral_IncludesNul()
        => RunCompile("""
        int main() { return sizeof("abc"); }   // (3 + 1) * sizeof(char) == 8
        """, 8);

    [Fact]
    public void CharIs16Bit_LiteralHoldsCodeUnit()
        => RunCompile("""
        int main() {
            char *p = "Я";               // U+042F
            return p[0];                 // 1071
        }
        """, 1071);

    [Fact]
    public void HexEscape()
        => RunCompile("""
        int main() {
            char *p = "\x41";
            return p[0];                 // 'A' == 65
        }
        """, 65);

    [Fact]
    public void LiteralData_IsWritableInThisVm()
        => RunCompile("""
        int main() {
            char *p = "hi";
            p[0] = 'H';                  // секция данных не read-only
            return p[0];                 // 'H' == 72
        }
        """, 72);

    [Fact]
    public void CharArrayInitializer_StillWorks()
        => RunCompile("""
        int main() {
            char s[] = "hi";
            return s[1];                 // 'i' == 105
        }
        """, 105);

    [Fact]
    public void GlobalCharArrayInitializer()
        => RunCompile("""
        char s[] = "hi";
        int main() { return s[0]; }      // 'h' == 104
        """, 104);

    // ============================================================
    // Интеграционный тест: исходный кейс "print("hi")" через
    // стандартную библиотеку print.nc (порт работает в UTF-16LE).
    // ============================================================
    [Theory]
    [InlineData("hi")]
    [InlineData("Привет")]
    public void Print_LiteralViaStdlib(string text)
    {
        using var host = VmHostFactory.CreateDefault();
        host.Project.SaveFileInclude("io.nanasm", Libraries.io_nanasm);
        host.Project.SaveFileInclude("print.nc", Libraries.print_nc);

        var output = new StringWriter();
        var outcome = host.RunAndKeep(
            source: $$"""
            #include "print.nc"

            int main() {
                print("{{text}}");
                return 0;
            }
            """,
            lang: SourceLanguage.NantucC,
            ram: RamSize.MB16,
            deviceName: "strlit",
            sector: 0,
            output: output,
            encoding: PortCharEncoding.Utf16);

        Assert.True(outcome.Compilation.Success, string.Join("\n", outcome.Diagnostics));
        Assert.True(outcome.Success, string.Join("\n", outcome.Diagnostics));
        Assert.Equal(text, output.ToString());
    }
}
