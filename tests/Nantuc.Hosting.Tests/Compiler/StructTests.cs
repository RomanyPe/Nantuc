using Xunit.Abstractions;

namespace Nantuc.Tests.Compiler;

public class StructTests(ITestOutputHelper outPut) : CompileTestBase(outPut)
{
    [Theory]
    [InlineData(
        """
        struct Point { int x; int y; };

        struct Point pts[3];

        int main() {
            pts[0].x = 10;  pts[0].y = 1;
            pts[1].x = 20;  pts[1].y = 2;
            pts[2].x = 30;  pts[2].y = 3;
            return pts[0].x + pts[1].y + pts[2].x;   // 10 + 2 + 30 = 42
        }
        """, 42)]
    [InlineData(
        """
        struct Point { int x; int y; };
        struct Line { struct Point a; struct Point b; };

        struct Line lines[2];

        int main() {
            lines[0].a.x = 1;  lines[0].b.x = 2;
            lines[1].a.x = 3;  lines[1].b.x = 4;
            return lines[0].a.x + lines[1].b.x;   // 1 + 4 = 5
        }
        """, 5)]
    [InlineData(
        """
        // Store через member с compound value
        struct P { int x; };
        struct P p;
        int main() { p.x = 5 * (2 + 3); return p.x; }      // 25
        """, 25)]
    [InlineData("""
        struct P { int x; };
        int main() { struct P p; p.x = 10; p.x *= 3; return p.x; }   // 30
        """, 30)]
    [InlineData("""
        struct P { int x; };
        int main() { struct P p; p.x = 5; p.x++; return p.x; }   // 6
        """, 6)]
    [InlineData("struct P { int x; }; int main() { struct P p; p.x = 10; int y = p.x++; return y + p.x; }", 21)]
    // ---- p.x = v как выражение (раньше был NRE: assign.Name == null) ----
    [InlineData("""
    struct P { int x; };
    int main() {
        struct P p;
        p.x = 0;
        int y = (p.x = 7) + 3;
        return y + p.x;   // 10 + 7 = 17
    }
    """, 17)]

    [InlineData("""
    struct P { int x; };
    int main() {
        struct P p;
        return (p.x = 5) * 2;   // 10
    }
    """, 10)]

    // ---- p.x op= v как выражение ----
    [InlineData("""
    struct P { int x; };
    int main() {
        struct P p;
        p.x = 3;
        int y = (p.x += 4) * 2;
        return y + p.x;   // 14 + 7 = 21
    }
    """, 21)]

    [InlineData("""
    struct P { int x; };
    int main() {
        struct P p;
        p.x = 16;
        int y = (p.x >>= 2) + 1;
        return y + p.x;   // 5 + 4 = 9
    }
    """, 9)]

    // Вложенный: p->x через указатель
    [InlineData("""
    struct P { int x; };
    int main() {
        struct P p;
        struct P *q = &p;
        q->x = 0;
        int y = (q->x = 9) + 1;
        return y + p.x;   // 10 + 9 = 19
    }
    """, 19)]
    // ============================================================
    // Поля-указатели в структурах (struct node *next).
    // ============================================================

    // ---- sizeof поля-указателя: всегда 8 ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n;
        return sizeof(n.next);
    }
    """, 8)]

    // ---- sizeof структуры только с указателем ----
    [InlineData("""
    struct wrapper { struct wrapper *p; };
    int main() { return sizeof(struct wrapper); }
    """, 8)]

    // ---- sizeof struct с указателем в начале ----
    [InlineData("""
    struct node { struct node *next; int val; };
    int main() { return sizeof(struct node); }
    """, 16)]

    // ---- sizeof struct с указателем в середине ----
    [InlineData("""
    struct s { int a; struct s *p; int b; };
    int main() { return sizeof(struct s); }
    """, 24)]

    // ---- NULL в поле-указателе (сравнение с 0) ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n;
        n.next = 0;
        if (n.next == 0) return 1;
        return 0;
    }
    """, 1)]

    // ---- Поле-указатель указывает на себя (сравнение pointer==pointer) ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n;
        n.next = &n;
        if (n.next == &n) return 1;
        return 0;
    }
    """, 1)]

    // ---- Чтение поля-указателя как значения (dot), без цепочки -> ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n1, n2;
        n1.next = &n2;
        n2.val = 55;
        struct node *q = n1.next;
        return q->val;
    }
    """, 55)]

    // ---- p->next->val (цепочка через указатель) ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n1, n2;
        n1.val = 10; n1.next = &n2;
        n2.val = 20; n2.next = 0;
        struct node *p = &n1;
        return p->next->val;
    }
    """, 20)]

    // ---- n.next->val (dot затем ->) ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n1, n2;
        n1.next = &n2;
        n2.val = 42;
        return n1.next->val;
    }
    """, 42)]

    // ---- Цепочка из трёх узлов ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n1, n2, n3;
        n1.val = 1; n1.next = &n2;
        n2.val = 2; n2.next = &n3;
        n3.val = 3; n3.next = 0;
        struct node *p = &n1;
        return p->next->next->val;
    }
    """, 3)]

    // ---- Запись через цепочку ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n1, n2;
        n1.next = &n2;
        n2.val = 0;
        n1.next->val = 42;
        return n2.val;
    }
    """, 42)]

    // ---- Переназначение поля-указателя через цепочку ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n1, n2, n3;
        n1.val = 1; n1.next = &n2;
        n2.val = 2; n2.next = &n3;
        n3.val = 3; n3.next = 0;
        n1.next = n1.next->next;
        return n1.next->val;
    }
    """, 3)]

    // ---- Разыменование поля-указателя: (*n.next).val ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n1, n2;
        n1.next = &n2;
        n2.val = 88;
        return (*n1.next).val;
    }
    """, 88)]

    // ---- Разнотипные структуры через указатель ----
    [InlineData("""
    struct foo { int x; };
    struct bar { int y; struct foo *f; };
    int main() {
        struct foo f;
        struct bar b;
        f.x = 7;
        b.f = &f;
        return b.f->x;
    }
    """, 7)]

    // ---- Массив структур с полями-указателями (без цепочки ->) ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n[2];
        n[0].next = &n[1];
        n[1].val = 33;
        struct node *p = n[0].next;
        return p->val;
    }
    """, 33)]

    // ---- Указатель-на-указатель-на-структуру ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n;
        n.val = 42;
        n.next = 0;
        struct node *p = &n;
        struct node **pp = &p;
        return (*pp)->val;
    }
    """, 42)]

    // ---- &n.next: адрес поля-указателя ----
    [InlineData("""
    struct node { int val; struct node *next; };
    int main() {
        struct node n;
        struct node *a;
        struct node *b;
        a = &n.next;
        b = &n.next;
        return a == b;
    }
    """, 1)]
    public void Struct_Operations(string program, ulong res) => RunCompile(program, res);

    [Theory]
    // ---- Базовое поле-массив: запись/чтение по индексу ----
    [InlineData("""
        struct S { int arr[4]; };
        int main() {
            struct S s;
            s.arr[0] = 10; s.arr[1] = 20; s.arr[2] = 30; s.arr[3] = 40;
            return s.arr[0] + s.arr[1] + s.arr[2] + s.arr[3];   // 100
        }
        """, 100)]
    // ---- Динамический индекс ----
    [InlineData("""
        struct S { int arr[5]; };
        int main() {
            struct S s;
            int i;
            for (i = 0; i < 5; i++) s.arr[i] = i * 2;
            return s.arr[0] + s.arr[1] + s.arr[4];   // 0 + 2 + 8 = 10
        }
        """, 10)]
    // ---- Доступ через указатель p->arr[i] ----
    [InlineData("""
        struct S { int arr[3]; };
        int main() {
            struct S s;
            s.arr[0] = 1; s.arr[1] = 2; s.arr[2] = 3;
            struct S *p = &s;
            return p->arr[1] + p->arr[2];   // 5
        }
        """, 5)]
    // ---- Compound-присваивание и ++ для элемента поля-массива ----
    [InlineData("""
        struct S { int arr[3]; };
        int main() {
            struct S s;
            s.arr[0] = 10;
            s.arr[0] += 5;
            s.arr[0]++;
            int x = (s.arr[1] = 7);
            return s.arr[0] + x;   // 16 + 7 = 23
        }
        """, 23)]
    // ---- sizeof структуры и поля-массива ----
    [InlineData("""
        struct S { int arr[4]; char c; };
        int main() {
            struct S s;
            // arr: 16 байт (offset 0), c: 2 байта (offset 16), size -> 24
            return sizeof(struct S) + sizeof(s.arr);   // 24 + 16 = 40
        }
        """, 40)]
    // ---- Вложенная структура с массивом ----
    [InlineData("""
        struct Inner { int v[3]; };
        struct Outer { int prefix; struct Inner in; };
        int main() {
            struct Outer o;
            o.prefix = 1;
            o.in.v[0] = 7;
            o.in.v[2] = 8;
            return o.prefix + o.in.v[0] + o.in.v[2];   // 16
        }
        """, 16)]
    // ---- Массив структур с полями-массивами ----
    [InlineData("""
        struct Row { int a[3]; };
        struct Row rows[2];
        int main() {
            rows[0].a[0] = 1;
            rows[0].a[2] = 2;
            rows[1].a[1] = 3;
            return rows[0].a[0] + rows[0].a[2] + rows[1].a[1];   // 6
        }
        """, 6)]
    // ---- Распад поля-массива в указатель и передача в функцию ----
    [InlineData("""
        struct S { int a[4]; };
        int sum(int *p, int n) {
            int s = 0;
            for (int i = 0; i < n; i++) s += p[i];
            return s;
        }
        int main() {
            struct S s;
            s.a[0] = 1; s.a[1] = 2; s.a[2] = 3; s.a[3] = 4;
            int *p = s.a;
            return sum(s.a, 4) + p[3];   // 10 + 4 = 14
        }
        """, 14)]
    // ---- Арифметика указателей на поле-массив ----
    [InlineData("""
        struct S { int a[3]; };
        int main() {
            struct S s;
            s.a[0] = 5;
            s.a[1] = 7;
            return *(s.a + 1);   // 7
        }
        """, 7)]
    // ---- Поле-массив указателей ----
    [InlineData("""
        struct S { int *ptrs[2]; };
        int main() {
            int x = 3;
            int y = 4;
            struct S s;
            s.ptrs[0] = &x;
            s.ptrs[1] = &y;
            return *s.ptrs[0] + *s.ptrs[1];   // 7
        }
        """, 7)]
    // ---- Поле-массив структур ----
    [InlineData("""
        struct Item { int x; int y; };
        struct S { struct Item items[3]; };
        int main() {
            struct S s;
            s.items[0].x = 1;
            s.items[0].y = 2;
            s.items[1].x = 3;
            return s.items[0].x + s.items[0].y + s.items[1].x;   // 6
        }
        """, 6)]
    // ---- Глобальная структура с полем-массивом ----
    [InlineData("""
        struct S { int a[3]; };
        struct S g;
        int main() {
            g.a[0] = 7;
            g.a[2] = 8;
            return g.a[0] + g.a[2];   // 15
        }
        """, 15)]
    // ---- Многоуровневая цепочка: массив структур -> поле-массив -> элемент структуры ----
    [InlineData("""
        struct P { int x; int y; };
        struct Shape { struct P pts[2]; };
        struct Shape shapes[2];
        int main() {
            shapes[1].pts[0].x = 5;
            shapes[1].pts[1].y = 6;
            return shapes[1].pts[0].x + shapes[1].pts[1].y;   // 11
        }
        """, 11)]
    // ---- Адрес элемента поля-массива ----
    [InlineData("""
        struct S { int a[3]; };
        int main() {
            struct S s;
            s.a[0] = 1; s.a[1] = 2; s.a[2] = 3;
            int *p = &s.a[1];
            *p = 9;
            int *q = &s.a[0];
            return q[0] + q[1] + q[2];   // 1 + 9 + 3 = 13
        }
        """, 13)]
    // ---- sizeof(s.a) / sizeof(s.a[0]) ----
    [InlineData("""
        struct S { int a[6]; };
        int main() {
            struct S s;
            return sizeof(s.a) / sizeof(s.a[0]);   // 6
        }
        """, 6)]
    // ---- Префиксный ++ и compound-присваивание как выражения ----
    [InlineData("""
        struct S { int a[2]; };
        int main() {
            struct S s;
            s.a[0] = 4;
            s.a[1] = 0;
            int x = (++s.a[0]) + (s.a[1] = 3);   // 5 + 3 = 8
            return x + s.a[0] + s.a[1];          // 8 + 5 + 3 = 16
        }
        """, 16)]
    // ---- Поле-массив структур распадается в указатель на структуру ----
    [InlineData("""
        struct Item { int v; };
        struct S { struct Item items[2]; };
        int main() {
            struct S s;
            s.items[0].v = 4;
            s.items[1].v = 5;
            struct Item *p = s.items;
            return p[0].v + p[1].v;   // 9
        }
        """, 9)]
    // ---- Постфиксный/префиксный декремент и compound как выражение ----
    [InlineData("""
        struct S { int a[2]; };
        int main() {
            struct S s;
            s.a[0] = 5;
            s.a[1] = 7;
            int y = s.a[1]--;
            int z = --s.a[0];
            int x = (s.a[0] += 5);
            return y + s.a[1] + z + s.a[0] + x;   // 7+6+4+9+9 = 35
        }
        """, 35)]
    // ---- Арифметика указателя на структуру с полем-массивом ----
    [InlineData("""
        struct S { int a[2]; };
        struct S arr[2];
        int main() {
            arr[0].a[0] = 1;
            arr[1].a[1] = 9;
            struct S *p = arr;
            return (p + 1)->a[1] + p->a[0];   // 9 + 1 = 10
        }
        """, 10)]
    // ---- const-поле-массив: запись должна быть ошибкой ----
    public void Struct_Array_Fields(string program, ulong res) => RunCompile(program, res);

    [Fact]
    public void Struct_Const_Array_Field_Assignment_Error()
        => RunCompile_Error("""
            struct S { const int a[2]; };
            int main() {
                struct S s;
                s.a[0] = 1;
                return 0;
            }
            """);
}
