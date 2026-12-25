using Nantuc.Diagnostics;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Project;
using Xunit.Abstractions;

namespace Nantuc.Tests.Compiler;

public class InlineAsmTests(ITestOutputHelper outPut) : CompileTestBase(outPut)
{
    [Theory]
    // r1 = i: input bridge; i = r1: explicit output bridge.
    [InlineData("""
        int main() {
            int i = 5;
            asm (r1 = i, i = r1, r0 = 100, r9) {
                ADD r0, r1;
                MOV r1, r0;
            }
            return i;   // 100 + 5
        }
        """, 105)]
    // r0 = const is materialized by LDI; out = r1 is an explicit output bridge.
    [InlineData("""
        int main() {
            int out = 0;
            asm (r0 = 42, out = r1) {
                MOV r1, r0;
            }
            return out;
        }
        """, 42)]
    // Global variable bridge (LOAD/STORE by label).
    [InlineData("""
        int g = 10;
        int main() {
            int i = 5;
            asm (r1 = i, i = r1, r2 = g, r0 = 100, r9) {
                ADD r0, r1;
                ADD r0, r2;
                MOV r1, r0;
            }
            return i;   // 100 + 5 + 10
        }
        """, 115)]
    // Address-taken local variable lives on stack; bridge must use LOAD_IND/STORE_IND.
    [InlineData("""
        int main() {
            int i = 5;
            int *p = &i;
            asm (r1 = i, i = r1, r0 = 1) {
                ADD r0, r1;
                MOV r1, r0;
            }
            return i + *p;   // 6 + 6
        }
        """, 12)]
    // Multiple bridges; explicit output bridge stores x back.
    [InlineData("""
        int main() {
            int x = 3;
            int y = 4;
            asm (r0 = 10, r1 = x, x = r1, r2 = y, r9) {
                ADD r0, r1;
                ADD r0, r2;
                MOV r1, r0;
            }
            return x + y;   // x = 17, y = 4
        }
        """, 21)]
    // A const variable is read-only: it is loaded into the bridge but not stored back.
    [InlineData("""
        int main() {
            const int c = 7;
            asm (r1 = c) {
                ADD r1, r1;
            }
            return c;
        }
        """, 7)]
    // Narrow-type bridge canonicalizes the value when storing back.
    [InlineData("""
        int main() {
            byte b = 250;
            asm (r1 = b, b = r1, r0 = 10) {
                ADD r1, r0;
            }
            return b;   // 260 mod 256
        }
        """, 4)]
    // Bare r9 must be excluded from register allocation for this function.
    [InlineData("""
        int f() {
            int a = 1, b = 2, c = 3, d = 4, e = 5;
            asm (r9) {
                LDI r9, 100;
            }
            return a + b + c + d + e;
        }
        int main() { return f(); }
        """, 15)]
    // Locking every default scratch register remaps scratch roles to free registers.
    [InlineData("""
        int main() {
            int i = 5;
            asm (r0 = 100, r1 = i, i = r1, r2 = 0, r3 = 0, r4 = 0, r27) {
                ADD r0, r1;
                MOV r1, r0;
            }
            return i + 1;
        }
        """, 106)]
    // Old raw asm syntax keeps working.
    [InlineData("""
        int main() {
            asm {
                NOP;
            }
            return 7;
        }
        """, 7)]
    public void InlineAsm_BridgesAndLocks(string program, ulong expected)
        => RunCompile(program, expected);

    [Theory]
    [InlineData("int main() { asm (r1 = 1 + 2) { NOP; } return 0; }")]
    [InlineData("int main() { asm (rSP = 0) { NOP; } return 0; }")]
    [InlineData("int main() { asm (r1 = 1, r1 = 2) { NOP; } return 0; }")]
    [InlineData("int main() { int a[2] = { 1, 2 }; asm (r1 = a) { NOP; } return 0; }")]
    [InlineData("int main() { const int c = 1; asm (c = r1) { LDI r1, 2; } return 0; }")]
    [InlineData("int main() { asm (out = r1) { LDI r1, 2; } return 0; }")]
    [InlineData("int main() { int a = 1, b = 2; asm (a = r1, b = r1) { LDI r1, 3; } return 0; }")]
    [InlineData("int main() { int a = 1; asm (a = r1, a = r2) { LDI r1, 3; } return 0; }")]
    public void InlineAsm_InvalidOperands_ReportError(string program)
        => RunCompile_Error(program);

    [Fact]
    public void InlineAsm_AllReplacementRegistersLocked_ReportsNotEnoughRegisters()
    {
        const string program = """
            int main() {
                asm (r4, r5, r6, r7, r8, r9, r10, r11, r12, r13, r14, r15, r16, r17, r18, r19, r20, r21, r22) {
                    NOP;
                }
                return 0;
            }
            """;

        using var host = VmHostFactory.CreateDefault();
        var result = host.Project.Compile(program, 0, false, SourceLanguage.NantucC);

        Assert.False(result.Success);
        Assert.NotNull(result.Errors);
        var error = Assert.Single(result.Errors);
        Assert.Equal(ErrorCode.CodeGen_NotEnoughRegisters, error.ErrorCode);
        Assert.Contains("Not enough registers", error.Message);
    }
}
