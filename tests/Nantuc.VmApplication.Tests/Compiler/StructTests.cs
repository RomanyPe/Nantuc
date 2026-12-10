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
}
