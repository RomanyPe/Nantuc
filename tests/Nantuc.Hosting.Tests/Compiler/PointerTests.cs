using Xunit.Abstractions;

namespace Nantuc.Tests.Compiler;

public class PointerTests(ITestOutputHelper outPut) : CompileTestBase(outPut)
{
    [Theory]
    [InlineData("""
    int main() {
        int a[3] = { 10, 20, 30 };
        int *p = a;
        return p[1];   // 20
    }
    """, 20)]
    [InlineData("""
    // Store через dereference с compound value
    int main() { int a[1] = { 0 }; int *q = a; *q = 7 * (1 + 1); return a[0]; }   // 14
    """, 14)]
    [InlineData("""
    int main() { int a[1] = { 7 }; int *q = a; *q += 3; return a[0]; }   // 10
    """, 10)]
    [InlineData("""
    int main() { int a[1] = { 7 }; int *q = a; ++(*q); return a[0]; }   // 8
    """, 8)]
    [InlineData("""
    int main() {
        int a[2] = { 10, 20 }; int *p = a;
        (*p)++;                          // a[0] = 11, p не двигается
        return a[0] + a[1];              // 11 + 20 = 31
    }
    """, 31)]
    [InlineData("""
    int main() { int a[1] = { 7 }; int *p = a; int x = *p + *p; return x; }   // 14
    """, 14)]
    [InlineData("""
    int main() { int a[1] = { 7 }; int *p = a; return *p * 3; }   // 21
    """, 21)]
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = a; p++; return *p; }   // 20
    """, 20)]
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = a; ++p; return *p; }   // 20
    """, 20)]
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = a; int *q = p++; return *q + *p; }   // 10+20 = 30
    """, 30)]
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = a + 2; p--; return *p; }   // 20 (требует pointer arithmetic)
    """, 20)]
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = a + 2; return *p; }   // 30
    """, 30)]
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = a + 1; int *q = p + 1; return *q; }   // 30
    """, 30)]
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = 1 + a; return *p; }   // 20 (commutative)
    """, 20)]
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = a + 2; int *q = p - 1; return *q; }   // 20
    """, 20)]
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = a; return (p[1] + 5) * (p[2] + 3); }   // 25 * 33 = 825
    """, 825)]
    [InlineData("""
    int g = 10;
    int main() { int *p, q; q = 5; p = &g; return *p + q; }   // 10 + 5 = 15
    """, 15)]
    [InlineData("""
    struct P { int x; int y; };
    int main() { struct P arr[2]; struct P *p = arr; p++; p->x = 42; return arr[1].x; }   // 42
    """, 42)]
    [InlineData("""
    struct P { int x; int y; };
    int main() { struct P arr[2]; struct P *p = arr; p->y = 7; return arr[0].y; }   // 7
    """, 7)]
    [InlineData("""
    struct P { int x; int y; };
    int main() { struct P arr[2]; struct P *p = arr + 1; p->x = 42; p->y = 43; return arr[1].x + arr[1].y; }   // 85
    """, 85)]
    [InlineData("""
    struct S { int a; int b; int c; };  // 24 байта (не степень 2)
    int main() { struct S arr[2]; struct S *p = arr; p++; p->a = 5; return arr[1].a; }   // 5
    """, 5)]
    [InlineData("""
    struct P { int x; };
    int main() {
        struct P arr[3];
        (arr + 0)->x = 10;
        (arr + 1)->x = 20;
        (arr + 2)->x = 30;
        return (arr + 1)->x;
    }
    """, 20)]
    [InlineData("""
    int main() {
        int a[1] = { 0 };
        int *p = a;
        int x = (*p = 9) + 1;
        return x + a[0];   // (9+1) + 9 = 19
    }
    """, 19)]

    [InlineData("""
    int main() {
        int a[1] = { 7 };
        int *p = a;
        return (*p = 3) * 2;   // 6; a[0] = 3
    }
    """, 6)]

    // ---- *p op= v как выражение ----
    [InlineData("""
    int main() {
        int a[1] = { 3 };
        int *p = a;
        int x = (*p += 4) * 2;
        return x + a[0];   // 14 + 7 = 21
    }
    """, 21)]

    [InlineData("""
    int main() {
        int a[1] = { 20 };
        int *p = a;
        int x = (*p >>= 1) + 1;
        return x + a[0];   // 11 + 10 = 21
    }
    """, 21)]

    // Проверка: фикс не пишет в *p целиком, а именно по адресу
    [InlineData("""
    int main() {
        int a[2] = { 100, 200 };
        int *p = a + 1;
        int x = (*p = 42) + 1;
        return a[0] + a[1] + x;   // 100 + 42 + 43 = 185
    }
    """, 185)]
    public void Pointer_Operations(string program, ulong res) => RunCompile(program, res);

    // ============================================================
    // Указатель на указатель: *p / **p / ***p
    // ============================================================
    [Theory]

    // ---- чтение и запись через два уровня ----
    [InlineData("""
    int main() { int a[1] = { 77 }; int *p = a; int **pp = &p; return **pp; }
    """, 77)]
    [InlineData("""
    int main() { int a[1] = { 0 }; int *p = a; int **pp = &p; **pp = 42; return a[0]; }
    """, 42)]
    [InlineData("""
    int main() { int a[1] = { 7 }; int *p = a; int **pp = &p; **pp += 3; return a[0]; }
    """, 10)]
    [InlineData("""
    int main() { int a[1] = { 7 }; int *p = a; int **pp = &p; (**pp)++; return a[0]; }
    """, 8)]
    [InlineData("""
    int main() { int a[1] = { 1 }; int *p = a; int **pp = &p; int ***ppp = &pp; return (***ppp) + 2; }
    """, 3)]

    // ---- запись по указателю: *pp = q (8 байт, не 4) ----
    [InlineData("""
    int main() {
        int a[1] = { 10 }; int b[1] = { 20 };
        int *p = a; int *q = b; int **pp = &p;
        *pp = q;
        return **pp;   // 20
    }
    """, 20)]

    // ---- арифметика: шаг для int** равен 8, а не 4 ----
    [InlineData("""
    int main() {
        int a[1] = { 5 }; int b[1] = { 9 };
        int *v[2]; v[0] = a; v[1] = b;
        int **pp = v;
        pp++;
        return **pp;   // 9
    }
    """, 9)]
    [InlineData("""
    int main() {
        int a[1] = { 5 }; int b[1] = { 9 };
        int *v[2]; v[0] = a; v[1] = b;
        int **pp = v;
        return *pp[1];   // 9
    }
    """, 9)]

    // ---- sizeof: ** = 8, *(*p) = 8, **(*p) = 4 ----
    [InlineData("""
    int main() { int *v[2]; int **pp = v; return sizeof(*pp); }
    """, 8)]
    [InlineData("""
    int main() { int a[1] = { 1 }; int *p = a; int **pp = &p; return sizeof(**pp); }
    """, 4)]
    [InlineData("""
    int main() { return sizeof(int**); }
    """, 8)]

    // ---- приведение и глобальный указатель на указатель ----
    [InlineData("""
    int main() { int a[1] = { 5 }; int *p = a; int **pp = (int**)&p; return **pp; }
    """, 5)]
    [InlineData("""
    int main() {
        int a[1] = { 0 }; int *p = a; int **pp = &p;
        char *cp = (char*)*pp;
        cp[0] = 65;
        return a[0];   // 65
    }
    """, 65)]
    [InlineData("""
    int main() { int a[1] = { 44 }; int *p = a; int **gpp; gpp = &p; return **gpp; }
    """, 44)]

    // ---- out-параметры: int** в функцию ----
    [InlineData("""
    void set(int **pp) { **pp = 42; }
    int main() { int a[1] = { 0 }; int *p = a; set(&p); return a[0]; }
    """, 42)]
    [InlineData("""
    void swap(int **a, int **b) { int *t = *a; *a = *b; *b = t; }
    int main() {
        int x[1] = { 10 }; int y[1] = { 20 };
        int *p = x; int *q = y;
        swap(&p, &q);
        return *p;   // 20
    }
    """, 20)]

    // ---- шаг для указателя, лежащего за указателем: sizeof(**pp) ----
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = a; int **pp = &p; (*pp)++; return **pp; }
    """, 20)]
    [InlineData("""
    int main() { int a[3] = { 10, 20, 30 }; int *p = a; int **pp = &p; *pp += 1; return **pp; }
    """, 20)]
    [InlineData("""
    int main() {
        int a[3] = { 10, 20, 30 };
        int *v[1]; v[0] = a;
        int **pp = v;
        pp[0]++;
        return *v[0];   // 20, а не 11 (шаг 4, не 1)
    }
    """, 20)]

    // ---- структуры через указатель на указатель ----
    [InlineData("""
    struct P { int x; int y; };
    int main() {
        struct P a[1];
        struct P *p = a; struct P **pp = &p;
        (*pp)->x = 33;
        return a[0].x;   // 33
    }
    """, 33)]
    [InlineData("""
    struct P { int x; int y; };
    int main() {
        struct P a[1];
        struct P *p = a;
        (*p).x = 7;
        return a[0].x;   // 7
    }
    """, 7)]
    public void Pointer_To_Pointer(string program, ulong res) => RunCompile(program, res);

    [Theory]
    [InlineData("""
    int main() { int *p; int x = **p; return x; }
    """)]
    [InlineData("""
    int main() { int a = 5; int *p = &a; return **p; }
    """)]
    public void Pointer_To_Pointer_Requires_Pointer(string program) => RunCompile_Error(program);
}