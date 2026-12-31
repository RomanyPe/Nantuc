using Nantuc.Diagnostics;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Project;
using Xunit.Abstractions;

namespace Nantuc.Tests.Compiler;

public class TernaryTests(ITestOutputHelper outPut) : CompileTestBase(outPut)
{
    [Theory]
    // Базовые ветви и условие-выражение
    [InlineData("int main() { return 1 ? 42 : 7; }", 42)]
    [InlineData("int main() { return 0 ? 42 : 7; }", 7)]
    [InlineData("int main() { int x = 3; return x > 2 ? 10 : 20; }", 10)]
    [InlineData("int main() { int x = 3; return x < 2 ? 10 : 20; }", 20)]
    // Вложенность: false-ветвь правоассоциативна, true-ветвь - полное выражение
    [InlineData("int main() { int x = 2; return x == 1 ? 10 : x == 2 ? 20 : 30; }", 20)]
    [InlineData("int main() { int x = 3; return x == 1 ? 10 : x == 2 ? 20 : 30; }", 30)]
    [InlineData("int main() { return 1 ? 0 ? 1 : 2 : 3; }", 2)]
    [InlineData("int main() { return 1 ? (0 ? 1 : 2) : 3; }", 2)]
    // Приоритеты: ?: ниже || и выше присваивания/запятой
    [InlineData("int main() { return 1 + (0 ? 10 : 20); }", 21)]
    [InlineData("int main() { return 1 ? 2 : 3 + 4; }", 2)]
    [InlineData("int main() { return 0 ? 2 : 3 + 4; }", 7)]
    [InlineData("int main() { int x = 0; 1 ? (x = 5) : (x = 9); return x; }", 5)]
    [InlineData("int main() { int x = 0; 0 ? (x = 5) : (x = 9); return x; }", 9)]
    // Короткое замыкание: исполняется только выбранная ветвь
    [InlineData("""
        int main() {
            int x = 0;
            int r = 1 ? (x = 5) : (x = 9);
            return x * 10 + r;
        }
        """, 55)]
    [InlineData("""
        int main() {
            int x = 0;
            int r = 0 ? (x = 5) : (x = 9);
            return x * 10 + r;
        }
        """, 99)]
    [InlineData("""
        int boom(int x) { return 1 / x; }
        int main() { return 1 ? 5 : boom(0); }
        """, 5)]
    // Условие вычисляется ровно один раз
    [InlineData("""
        int calls = 0;
        int inc() { calls++; return calls; }
        int main() {
            int r = inc() == 1 ? 10 : 20;
            return calls * 100 + r;
        }
        """, 110)]
    // Ветви с вызовами функций
    [InlineData("""
        int f(int x) { return x * 2; }
        int g(int x) { return x + 10; }
        int main() { return 1 ? f(5) : g(5); }
        """, 10)]
    [InlineData("""
        int f(int x) { return x * 2; }
        int g(int x) { return x + 10; }
        int main() { return 0 ? f(5) : g(5); }
        """, 15)]
    // Тернарный оператор как аргумент, индекс массива и часть большего выражения
    [InlineData("""
        int id(int x) { return x; }
        int main() { return id(1 ? 33 : 44); }
        """, 33)]
    [InlineData("""
        int main() {
            int a[3] = { 10, 20, 30 };
            return a[1 ? 2 : 0];
        }
        """, 30)]
    [InlineData("int main() { return (1 ? 2 : 3) + (0 ? 4 : 5); }", 7)]
    // Тернарный оператор в условии цикла
    [InlineData("""
        int main() {
            int i = 0;
            while (i < 3 ? 1 : 0) i++;
            return i;
        }
        """, 3)]
    // Логическое условие и сравнение с результатом тернарного оператора
    [InlineData("int main() { int a = 1; int b = 0; return a && b ? 10 : 20; }", 20)]
    [InlineData("int main() { return (1 ? 2 : 3) == 2; }", 1)]
    [InlineData("int main() { return (0 ? 2 : 3) != 3; }", 0)]
    // Тернарный оператор в аргументе функции (в т.ч. во втором ABI-регистре)
    [InlineData("""
        int sub(int a, int b) { return a - b; }
        int main() { return sub(100, 0 ? 1 : 42); }
        """, 58)]
    // Косвенный вызов: тернарный оператор выбирает указатель на функцию
    [InlineData("""
        int plus(int x) { return x + 1; }
        int minus(int x) { return x - 1; }
        int main() { return (1 ? plus : minus)(5); }
        """, 6)]
    [InlineData("""
        int plus(int x) { return x + 1; }
        int minus(int x) { return x - 1; }
        int main() { return (0 ? plus : minus)(5); }
        """, 4)]
    // Локальный массив, инициализируемый тернарными выражениями
    [InlineData("""
        int main() {
            int a[2] = { 1 ? 10 : 20, 0 ? 10 : 20 };
            return a[0] + a[1];
        }
        """, 30)]
    // Указатели: результат-указатель, нулевая ветвь, разыменование и -> поля
    [InlineData("""
        int main() {
            int a = 7;
            int b = 9;
            int *p = 1 ? &a : &b;
            return *p;
        }
        """, 7)]
    [InlineData("""
        int main() {
            int a = 7;
            int b = 9;
            int *p = 0 ? &a : &b;
            return *p;
        }
        """, 9)]
    [InlineData("""
        int main() {
            int a = 7;
            int b = 9;
            int *p = &a;
            int *q = &b;
            return *(0 ? p : q);
        }
        """, 9)]
    [InlineData("""
        int main() {
            int a = 7;
            int *p = 1 ? &a : 0;
            return *p;
        }
        """, 7)]
    [InlineData("""
        int main() {
            int a[3] = { 10, 20, 30 };
            int *p = a;
            p = p + (1 ? 1 : 2);
            return *p;
        }
        """, 20)]
    [InlineData("""
        struct S { int x; int y; };
        int main() {
            struct S a;
            a.x = 3; a.y = 4;
            struct S b;
            b.x = 5; b.y = 6;
            struct S *p = &a;
            struct S *q = &b;
            return (0 ? p : q)->y;
        }
        """, 6)]
    // Сужение типа результата: CAST должен применяться к выбранной ветви
    [InlineData("int main() { byte b = 1 ? 300 : 0; return b; }", 44)]
    [InlineData("int main() { byte b = 0 ? 300 : 5; return b; }", 5)]
    [InlineData("""
        byte f() { return 1 ? 300 : 0; }
        int main() { return f(); }
        """, 44)]
    // Присваивание в ветвях и совпадение targetReg с home-регистром
    [InlineData("""
        int main() {
            int x = 1;
            int y = (x = x + 1) > 1 ? (x = x * 10) : (x = 0);
            return x + y;
        }
        """, 40)]
    [InlineData("""
        int main() {
            int x = 5;
            x = x > 0 ? x + 1 : x - 1;
            return x;
        }
        """, 6)]
    [InlineData("""
        int main() {
            int x = 5;
            int y = 2;
            x = y + (1 ? x : 0);
            return x;
        }
        """, 7)]
    // Сложные операнды условия и ветвей (save-area / глубина выражений)
    [InlineData("""
        int f(int x) { return x; }
        int main() {
            int a = 1;
            int b = 2;
            int c = 3;
            int r = f(f(1) + f(2)) ? f(a) + f(b) + f(c) : 0;
            return r;
        }
        """, 6)]
    // Константная свёртка в инициализаторе массива
    [InlineData("""
        int a[3] = { 1 ? 10 : 20, 0 ? 10 : 20, 2 > 1 ? 30 : 40 };
        int main() { return a[0] + a[1] + a[2]; }
        """, 60)]
    // Глобальный инициализатор
    [InlineData("""
        int g = 1 ? 5 : 6;
        int main() { return g; }
        """, 5)]
    // sizeof(тернарное выражение)
    [InlineData("int main() { return sizeof(1 ? 1 : 2); }", 4)]
    public void Ternary_Positive(string program, ulong expected) => RunCompile(program, expected);

    [Theory]
    [InlineData("int main() { int a = 1; (1 ? a : a) = 2; return a; }", ErrorCode.Parser_InvalidAssignment)]
    [InlineData("int main() { return 1 ? 2; }", ErrorCode.Parser_ExpectedToken)]
    [InlineData("int main() { return 1 ? : 3; }", ErrorCode.Parser_UnexpectedToken)]
    [InlineData("int main() { return ? 1 : 2; }", ErrorCode.Parser_UnexpectedToken)]
    [InlineData("int main() { return 1 ? 2 : ; }", ErrorCode.Parser_UnexpectedToken)]
    public void Ternary_Errors(string program, ErrorCode expected)
    {
        using var host = VmHostFactory.CreateDefault();
        var result = host.Project.Compile(program, 0, false, SourceLanguage.NantucC);

        Assert.False(result.Success);
        Assert.NotNull(result.Errors);
        Assert.Contains(result.Errors, error => error.ErrorCode == expected);
    }
}
