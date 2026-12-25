using Nantuc.Diagnostics;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Project;
using Xunit.Abstractions;

namespace Nantuc.Tests.Compiler;

public class GotoTests(ITestOutputHelper outPut) : CompileTestBase(outPut)
{
    [Theory]
    // Прямой переход вперёд пропускает код до метки.
    [InlineData("""
        int main() {
            int x = 1;
            goto skip;
            x = 2;
        skip:
            return x;
        }
        """, 1)]
    // Переход назад образует цикл.
    [InlineData("""
        int main() {
            int i = 0;
            int sum = 0;
        again:
            i = i + 1;
            sum = sum + i;
            if (i < 5) goto again;
            return sum;
        }
        """, 15)]
    // Выход из вложенных циклов по метке.
    [InlineData("""
        int main() {
            int i = 0;
            int j = 0;
            int result = 0;
            while (i < 10) {
                j = 0;
                while (j < 10) {
                    if (i + j == 7) goto done;
                    j = j + 1;
                }
                i = i + 1;
            }
        done:
            result = i * 10 + j;
            return result;
        }
        """, 7)]
    // Метка имеет область видимости функции: в неё можно войти извне блока.
    [InlineData("""
        int main() {
            int x = 1;
            goto inside;
            while (0) {
            inside:
                x = 42;
            }
            return x;
        }
        """, 42)]
    [InlineData("""
        int main() {
            int x = 1;
            goto inside;
            if (0) {
            inside:
                x = 7;
            }
            return x;
        }
        """, 7)]
    // Тело без фигурных скобок тоже может начинаться с метки.
    [InlineData("""
        int main() {
            int x = 0;
            if (1) L: x = 5;
            return x;
        }
        """, 5)]
    // Одинаковые имена меток в разных функциях независимы.
    [InlineData("""
        int f() { goto L; L: return 1; }
        int g() { goto L; L: return 2; }
        int main() { return f() * 10 + g(); }
        """, 12)]
    // Пространство имён меток отделено от переменных.
    [InlineData("""
        int main() {
            int x = 3;
            goto x;
        x:
            return x;
        }
        """, 3)]
    public void Goto_Direct(string program, ulong expected) => RunCompile(program, expected);

    [Theory]
    // Адрес метки в переменной и computed goto через неё.
    [InlineData("""
        int main() {
            void *p = &&target;
            goto *p;
            return 0;
        target:
            return 42;
        }
        """, 42)]
    // Непосредственный адрес метки в computed goto.
    [InlineData("""
        int main() {
            goto *&&target;
            return 0;
        target:
            return 9;
        }
        """, 9)]
    // Адрес метки - указатель (void*), его размер 8 байт.
    [InlineData("""
        int main() {
            int size = sizeof(&&target);
            goto *&&target;
            return 0;
        target:
            return size;
        }
        """, 8)]
    // Указатель на переменную с адресом метки.
    [InlineData("""
        int main() {
            void *p = &&target;
            void **pp = &p;
            goto **pp;
            return 0;
        target:
            return 5;
        }
        """, 5)]
    // Таблица меток: computed goto, цикл и несколько возможных целей.
    [InlineData("""
        int main() {
            int acc = 1;
            int state = 0;
            void *table[3];
            table[0] = &&load;
            table[1] = &&twice;
            table[2] = &&done;
        dispatch:
            goto *table[state];
        load:
            acc = acc + 2;
            state = 1;
            goto dispatch;
        twice:
            acc = acc * 2;
            state = 2;
            goto dispatch;
        done:
            return acc;
        }
        """, 6)]
    // Цель вычисляемого перехода может быть результатом вызова функции.
    [InlineData("""
        void *identity(void *p) { return p; }
        int f() {
            goto *identity(&&target);
            return 0;
        target:
            return 7;
        }
        int main() { return f(); }
        """, 7)]
    // Переменные, живые через вызов в выражении цели, не должны попасть в r0..r3.
    [InlineData("""
        void *identity(void *p) { return p; }
        int main() {
            int x = 10;
            int y = 20;
            goto *identity(&&target);
            x = 0;
        target:
            return x + y;
        }
        """, 30)]
    // Non-leaf ABI: цель computed goto вызывает функцию, затирающую домашние регистры.
    [InlineData("""
        void *clobber_identity(void *p) {
            int a = 11;
            int b = 22;
            int c = 33;
            int d = 44;
            int e = 55;
            int f = 66;
            int g = 77;
            int h = 88;
            int sum = a + b + c + d + e + f + g + h;
            if (sum == 0) return 0;
            return p;
        }
        int compute() {
            int x = 100;
            int y = 200;
            goto *clobber_identity(&&target);
            x = 0;
        target:
            return x + y;
        }
        int main() { return compute(); }
        """, 300)]
    // Логическое И не ломается рядом с синтаксисом &&label.
    [InlineData("""
        int main() {
            int a = 1;
            int b = 0;
            if (a && b) return 1;
            if (a && !b) return 2;
            return 3;
        }
        """, 2)]
    public void Goto_Computed(string program, ulong expected) => RunCompile(program, expected);

    [Theory]
    [InlineData("int main() { goto missing; return 0; }", ErrorCode.CodeGen_UndefinedLabel)]
    [InlineData("int main() { void *p = &&missing; return 0; }", ErrorCode.CodeGen_UndefinedLabel)]
    [InlineData("int main() { goto target; return 0; } int target() { target: return 1; }", ErrorCode.CodeGen_UndefinedLabel)]
    [InlineData("void *p = &&target; int main() { target: return 0; }", ErrorCode.CodeGen_UndefinedLabel)]
    [InlineData("int main() { L: ; L: return 0; }", ErrorCode.CodeGen_DuplicateLabel)]
    [InlineData("int main() { L: ; if (1) { L: ; } return 0; }", ErrorCode.CodeGen_DuplicateLabel)]
    public void Goto_LabelErrors(string program, ErrorCode expected)
    {
        using var host = VmHostFactory.CreateDefault();
        var result = host.Project.Compile(program, 0, false, SourceLanguage.NantucC);

        Assert.False(result.Success);
        Assert.NotNull(result.Errors);
        Assert.Contains(result.Errors, error => error.ErrorCode == expected);
    }
}
