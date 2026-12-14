namespace Nantuc.Benchmarks.Core;

public static class SourceCasesNantucC
{
    // ────────── Nantuc C-источники ──────────

    // Вызов функции: sum(r0, r1) в цикле.
    public const string callMc =
    """
int sum(int a, int b) { return a + b; }

int main() {
    int r0 = 0;
    int r1 = 50000;
    while (r1 != 0) {
        r0 = sum(r0, r1);
        r1--;
    }
    return r0;
}
""";

    // Простой арифметический цикл.
    public const string mathMc =
    """
int main() {
    int r0 = 0;
    int r1 = 80000;
    while (r1 != 0) {
        r0 += r1;
        r1--;
    }
    return r0;
}
""";

    // 4 ADD в один регистр за итерацию.
    public const string aluTput1Mc =
    """
int main() {
    int r0 = 0;
    int r7 = 1;
    int r6 = 50000;
    while (r6 != 0) {
        r0 += r7;
        r0 += r7;
        r0 += r7;
        r0 += r7;
        r6--;
    }
    return r0;
}
""";

    // 4 ADD в разные регистры (IRP-дружественный).
    public const string aluTput4Mc =
    """
int main() {
    int r0 = 0;
    int r1 = 0;
    int r2 = 0;
    int r3 = 0;
    int r7 = 1;
    int r6 = 50000;
    while (r6 != 0) {
        r0 += r7;
        r1 += r7;
        r2 += r7;
        r3 += r7;
        r6--;
    }
    return r0 + r1 + r2 + r3;
}
""";

    // Смесь ADD/SUB/AND/OR.
    public const string aluTputMixedMc =
    """
int main() {
    int r0 = 0;
    int r1 = 0;
    int r2 = 0;
    int r3 = 0;
    int r7 = 1;
    int r6 = 50000;
    while (r6 != 0) {
        r0 += r7;
        r1 -= r7;
        r2 &= r7;
        r3 |= r7;
        r6--;
    }
    return r0 + r1 + r2 + r3;
}
""";

    // Память: заполнение массива и его суммирование.
    public const string memoryMc =
    """
int arr[25000];

int main() {
    int outer = 1;
    int total = 0;
    while (outer != 0) {
        int i = 0;
        while (i < 25000) {
            arr[i] = i;
            i++;
        }
        int sum = 0;
        i = 0;
        while (i < 25000) {
            sum += arr[i];
            i++;
        }
        total += sum;
        outer--;
    }
    return total;
}
""";

    // Битовые операции.
    public const string bitOpsMc =
    """
int main() {
    int r0 = 1;
    int r1 = 1;
    int r2 = 0;
    int r3 = 0;
    int r4 = 0;
    int r6 = 50000;
    while (r6 != 0) {
        r0 >>= r1;
        r2 &= r0;
        r3 |= r0;
        r4 ^= r0;
        r6--;
    }
    return r0 + r2 + r3 + r4;
}
""";

    // Умножение.
    public const string mulMc =
    """
int main() {
    int r0 = 1;
    int r1 = 3;
    int r6 = 80000;
    while (r6 != 0) {
        r0 *= r1;
        r6--;
    }
    return r0;
}
""";

    // Ветвление (чёт/нечет).
    public const string branchMc =
    """
int main() {
    int r5 = 50000;
    int r6 = 0;
    int r2 = 0;
    int r3 = 0;
    while (r5 != 0) {
        r6++;
        if ((r6 & 1) != 0) {
            r2++;
        } else {
            r3++;
        }
        r5--;
    }
    return r2 + r3;
}
""";

    // DIV + MOD.
    public const string divModMc =
    """
int main() {
    int r0 = 1000000;
    int r1 = 7;
    int r2 = 0;
    int r6 = 30000;
    while (r6 != 0) {
        r2 += r0 / r1;
        r2 += r0 % r1;
        r0++;
        r6--;
    }
    return r2;
}
""";

    // Рекурсия.
    public const string recursionMc =
    """
int down(int n) {
    if (n <= 0) return 0;
    return down(n - 1);
}

int main() {
    int total = 0;
    int outer = 200;
    while (outer != 0) {
        total += down(500);
        outer--;
    }
    return total;
}
""";

    // Арифметика указателей + чтение/запись через *p.
    public const string pointerMc =
    """
int main() {
    int arr[1000];
    int *p = arr;
    int n = 1000;
    int i = 0;
    while (i < n) {
        *(p + i) = i;
        i++;
    }
    int sum = 0;
    int rep = 40;
    while (rep != 0) {
        i = 0;
        while (i < n) {
            sum += *(p + i);
            i++;
        }
        rep--;
    }
    return sum;
}
""";

    // Доступ к полям структур в массиве.
    public const string structMc =
    """
struct Point { int x; int y; };

struct Point pts[1000];

int main() {
    int rep = 15;
    int total = 0;
    while (rep != 0) {
        int i = 0;
        while (i < 1000) {
            pts[i].x = i;
            pts[i].y = i + 1;
            i++;
        }
        int sum = 0;
        i = 0;
        while (i < 1000) {
            sum += pts[i].x + pts[i].y;
            i++;
        }
        total += sum;
        rep--;
    }
    return total;
}
""";

    // Пузырьковая сортировка.
    public const string sortMc =
    """
int arr[200];

int main() {
    int rep = 2;
    int total = 0;
    while (rep != 0) {
        int i = 0;
        while (i < 200) {
            arr[i] = (i * 37 + rep * 13) % 1000;
            i++;
        }
        int pass = 0;
        while (pass < 199) {
            int j = 0;
            while (j < 199 - pass) {
                if (arr[j] > arr[j + 1]) {
                    int tmp = arr[j];
                    arr[j] = arr[j + 1];
                    arr[j + 1] = tmp;
                }
                j++;
            }
            pass++;
        }
        total += arr[0] + arr[199];
        rep--;
    }
    return total;
}
""";
}