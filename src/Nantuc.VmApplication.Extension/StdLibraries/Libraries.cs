namespace Nantuc.VmApplication.Extensions.StdLibraries;

public static class Libraries
{
    public const string heap_nanasm =
        """
        func_HeapGet:
            MOV r0, rHP;
            RET;

        func_HeapSet:
            MOV rHP, r0;
            RET;

        func_GetSP:
            MOV r0, rSP;
            RET;

        func_Load64:  LOAD_IND.64 r0, r0;  RET;
        func_Store64: STORE_IND.64 r1, r0; RET;

        func_Load32:  LOAD_IND.32 r0, r0;  RET;
        func_Store32: STORE_IND.32 r1, r0; RET;

        func_Load16:  LOAD_IND.16 r0, r0;  RET;
        func_Store16: STORE_IND.16 r1, r0; RET;

        func_Load8:   LOAD_IND.8 r0, r0;   RET;
        func_Store8:  STORE_IND.8 r1, r0;  RET;
        """;

    public const string io_nanasm =
        """
        func_In:
            IN r1, r0;
            MOV r0, r1;
            RET;

        func_Out:
            OUT r0, r1;
            RET;
        """;

    public const string mem_nc =
        """
        #include "heap.nanasm"

        extern ulong Load64(ulong addr);
        extern void  Store64(ulong addr, ulong value);
        extern ulong Load8(ulong addr);
        extern void  Store8(ulong addr, ulong value);

        void* memset(void* dst, int val, ulong len) {
            ulong p = (ulong)dst;
            byte b = (byte)val;

            // Выравнивание до 8 байт
            while (len > 0 && (p & 7) != 0) {
                Store8(p++, b);
                len--;
            }

            // Заполнение блоками по 8 байт
            if (len >= 8) {
                ulong w = b;
                w |= w << 8;
                w |= w << 16;
                w |= w << 32;

                while (len >= 8) {
                    Store64(p, w);
                    p += 8;
                    len -= 8;
                }
            }

            // Хвост
            while (len > 0) {
                Store8(p++, b);
                len--;
            }
            return dst;
        }

        void* memcpy(void* dst, void* src, ulong len) {
            ulong d = (ulong)dst;
            ulong s = (ulong)src;
            if (d == s || len == 0) return dst;

            // Если оба указателя выровнены одинаково, копируем по 8 байт
            if (((d ^ s) & 7) == 0) {
                while (len > 0 && (d & 7) != 0) {
                    Store8(d++, (byte)Load8(s++));
                    len--;
                }
                while (len >= 8) {
                    Store64(d, Load64(s));
                    d += 8;
                    s += 8;
                    len -= 8;
                }
            }

            while (len > 0) {
                Store8(d++, (byte)Load8(s++));
                len--;
            }
            return dst;
        }

        void* memmove(void* dst, void* src, ulong len) {
            ulong d = (ulong)dst;
            ulong s = (ulong)src;
            if (d == s || len == 0) return dst;

            if (d < s) {
                return memcpy(dst, src, len);
            }

            // Копирование с конца при перекрытии (d > s)
            d += len;
            s += len;
            while (len > 0) {
                Store8(--d, (byte)Load8(--s));
                len--;
            }
            return dst;
        }

        int memcmp(void* a, void* b, ulong len) {
            ulong pa = (ulong)a;
            ulong pb = (ulong)b;
            for (ulong i = 0; i < len; i++) {
                int va = (int)(byte)Load8(pa + i);
                int vb = (int)(byte)Load8(pb + i);
                if (va != vb) return va - vb;
            }
            return 0;
        }
        """;

    public const string alloc_nc =
        """
        #include "heap.nanasm"
        #include "mem.nc"

        extern ulong HeapGet();
        extern void  HeapSet(ulong ptr);
        extern ulong GetSP();
        extern ulong Load64(ulong addr);
        extern void  Store64(ulong addr, ulong value);

        // =====================================================================
        // First-fit аллокатор с split'ом, coalescing'ом и поддержкой realloc.
        //
        // Раскладка блока (выравнивание 8 байт):
        //   +0..7    : size | FREE_BIT(бит 0)       - заголовок
        //   +8..15   : next_free (только для free)  - или начало payload
        //   +16..sz-8: продолжение payload / unused
        //   +sz-8..sz: size | FREE_BIT(бит 0)       - футер (для слияния влево)
        // =====================================================================

        ulong heapFreeList = 0;
        ulong heapCur      = 0;
        ulong heapStart    = 0;

        const ulong FREE_BIT  = 1;
        const ulong MIN_BLOCK = 24;
        const ulong HDR_FTR   = 16;

        ulong blkSize(ulong b) { return Load64(b) & ~FREE_BIT; }
        ulong blkFree(ulong b) { return Load64(b) & FREE_BIT; }

        void blkMark(ulong b, ulong size, byte isFree) {
            ulong v = size;
            if (isFree) v |= FREE_BIT;
            Store64(b, v);
            Store64(b + size - 8, v);
        }

        void blkRemove(ulong b) {
            ulong prev = 0;
            ulong curr = heapFreeList;
            while (curr != 0 && curr != b) {
                prev = curr;
                curr = Load64(curr + 8);
            }
            if (curr == 0) return;

            ulong next = Load64(b + 8);
            if (prev == 0) heapFreeList = next;
            else           Store64(prev + 8, next);
            Store64(b + 8, 0);
        }

        void blkPush(ulong b) {
            Store64(b + 8, heapFreeList);
            heapFreeList = b;
        }

        ulong mergeRight(ulong b) {
            ulong sz = blkSize(b);
            ulong nb = b + sz;
            if (nb >= heapCur || blkFree(nb) == 0) return b;

            blkRemove(nb);
            blkMark(b, sz + blkSize(nb), 1);
            return b;
        }

        ulong mergeLeft(ulong b) {
            if (b <= heapStart) return b;

            ulong pf  = Load64(b - 8);
            ulong psz = pf & ~FREE_BIT;
            if ((pf & FREE_BIT) == 0) return b;

            ulong p = b - psz;
            blkRemove(p);
            blkMark(p, psz + blkSize(b), 1);
            return p;
        }

        void heapInit() {
            if (heapCur != 0) return;
            ulong hp = HeapGet();
            if (hp == 0) hp = 0x100000;
            hp = (hp + 7) & ~7;
            heapCur   = hp;
            heapStart = hp;
        }

        ulong alloc(ulong size) {
            if (size == 0) size = 1;

            ulong need = ((size + 7) & ~7) + HDR_FTR;
            if (need < MIN_BLOCK) need = MIN_BLOCK;

            heapInit();

            // 1. Поиск в free-list (first-fit) + split
            ulong prev = 0;
            ulong curr = heapFreeList;
            while (curr != 0) {
                ulong csz  = blkSize(curr);
                ulong next = Load64(curr + 8);

                if (csz >= need) {
                    if (prev == 0) heapFreeList = next;
                    else           Store64(prev + 8, next);
                    Store64(curr + 8, 0);

                    if (csz - need >= MIN_BLOCK) {
                        ulong rest = curr + need;
                        blkMark(rest, csz - need, 1);
                        blkPush(rest);
                        blkMark(curr, need, 0);
                    } else {
                        blkMark(curr, csz, 0);
                    }
                    return curr + 8;
                }

                prev = curr;
                curr = next;
            }

            // 2. Выделение из вершины кучи (с защитой от переполнения)
            ulong sp = GetSP();
            if (need > sp || heapCur > sp - need) return 0;

            ulong b = heapCur;
            heapCur += need;
            blkMark(b, need, 0);
            HeapSet(heapCur);
            return b + 8;
        }

        void free(ulong ptr) {
            if (ptr == 0) return;
            ulong b = ptr - 8;
            if (blkFree(b)) return; // защита от double-free

            blkMark(b, blkSize(b), 1);
            b = mergeRight(b);
            b = mergeLeft(b);
            blkPush(b);
        }

        ulong calloc(ulong count, ulong elemSize) {
            if (count != 0 && elemSize > (ulong)-1 / count) return 0; // проверка переполнения
            ulong total = count * elemSize;
            ulong ptr = alloc(total);
            if (ptr != 0) {
                memset((void*)ptr, 0, total);
            }
            return ptr;
        }

        ulong realloc(ulong ptr, ulong newSize) {
            if (ptr == 0) return alloc(newSize);
            if (newSize == 0) {
                free(ptr);
                return 0;
            }

            ulong b = ptr - 8;
            ulong oldBlockSz = blkSize(b);
            ulong oldPayload = oldBlockSz - HDR_FTR;
            ulong need = ((newSize + 7) & ~7) + HDR_FTR;
            if (need < MIN_BLOCK) need = MIN_BLOCK;

            // Если текущий блок уже вмещает новый размер
            if (oldBlockSz >= need) {
                if (oldBlockSz - need >= MIN_BLOCK) {
                    ulong rest = b + need;
                    blkMark(rest, oldBlockSz - need, 1);
                    rest = mergeRight(rest);
                    blkPush(rest);
                    blkMark(b, need, 0);
                }
                return ptr;
            }

            // Попытка расширить блок на месте за счет правого свободного соседа
            ulong nb = b + oldBlockSz;
            if (nb < heapCur && blkFree(nb) != 0) {
                ulong combined = oldBlockSz + blkSize(nb);
                if (combined >= need) {
                    blkRemove(nb);
                    if (combined - need >= MIN_BLOCK) {
                        ulong rest = b + need;
                        blkMark(rest, combined - need, 1);
                        blkPush(rest);
                        blkMark(b, need, 0);
                        } else {
                    blkMark(b, combined, 0);
                }
                return ptr;
            }
        }
        // Иначе выделяем новый блок и копируем данные
        ulong newPtr = alloc(newSize);
        if (newPtr == 0) return 0;
        ulong copyLen = oldPayload;
        if (newSize < copyLen) copyLen = newSize;
        memcpy((void*)newPtr, (void*)ptr, copyLen);
        free(ptr);
        return newPtr;
    }
""";

    public const string string_nc =
    """
// эксперементальный модуль работы со строками, еще не проверен, используйте с осторожность
#include "mem.nc"
#include "alloc.nc"

ulong strlen(char* s) {
    ulong len = 0;
    while (s[len] != '\0') {
        len++;
    }
    return len;
}
int strcmp(char* a, char* b) {
    ulong i = 0;
    while (a[i] != '\0' && a[i] == b[i]) {
        i++;
    }
    if (a[i] < b[i]) return -1;
    if (a[i] > b[i]) return 1;
    return 0;
}

int strncmp(char* a, char* b, ulong n) {
    for (ulong i = 0; i < n; i++) {
        if (a[i] != b[i] || a[i] == '\0') {
            if (a[i] < b[i]) return -1;
            if (a[i] > b[i]) return 1;
            return 0;
        }
    }
    return 0;
}

char* strcpy(char* dst, char* src) {
    ulong i = 0;
    while (src[i] != '\0') {
        dst[i] = src[i];
        i++;
    }
    dst[i] = '\0';
    return dst;
}

char* strncpy(char* dst, char* src, ulong n) {
    ulong i = 0;
    while (i < n && src[i] != '\0') {
        dst[i] = src[i];
        i++;
    }
    while (i < n) {
        dst[i++] = '\0';
    }
    return dst;
}

char* strcat(char* dst, char* src) {
    ulong dlen = strlen(dst);
    strcpy(dst + dlen, src);
    return dst;
}

char* strchr(char* s, char c) {
    ulong i = 0;
    while (s[i] != '\0') {
        if (s[i] == c) return s + i;
        i++;
    }
    if (c == '\0') return s + i;
    return (char*)0;
}

char* strdup(char* s) {
    ulong bytes = (strlen(s) + 1) * sizeof(char);
    char* copy = (char*)alloc(bytes);
    if (copy != (char*)0) {
        memcpy((void*)copy, (void*)s, bytes);
    }
    return copy;
}
""";
    public const string print_nc =
    """
#include "io.nanasm"

extern void Out(byte value, int port);

int portWrite = 0x10;
int portFlush = 0x12;

void flush() {
    Out(1, portFlush);
}

void write8(byte c) {
    Out(c, portWrite);
}

void write16(char c) {
    write8((byte)c);
    write8((byte)(c >> 8));
}

void writeChar(char c, byte isWide) {
    if (isWide) {
        write16(c);
    } else {
        write8((byte)c);
    }
}

void printInternal(char* str, byte isWide) {
    for (int i = 0; str[i] != '\0'; i++) {
        writeChar(str[i], isWide);
    }
    flush();
}

void printNumInternal(ulong n, byte isWide) {
    if (n == 0) {
        writeChar('0', isWide);
        flush();
        return;
    }
    char buf[20]; // максимум для ulong (2^64 - 1) — 20 цифр
    int len = 0;
    while (n > 0) {
        buf[len++] = (char)('0' + (n % 10));
        n /= 10;
    }
    while (len > 0) {
        writeChar(buf[--len], isWide);
    }
    flush();
}

void printIntInternal(long n, byte isWide) {
    ulong u = (ulong)n;
    if (n < 0) {
        writeChar('-', isWide);
        u = 0 - u;
    }
    printNumInternal(u, isWide);
}

// Публичный API
void print(char* str)     { printInternal(str, 1); }
void print8(char* str)    { printInternal(str, 0); }
void printNum(ulong n)    { printNumInternal(n, 1); }
void printNum8(ulong n)   { printNumInternal(n, 0); }
void printInt(long n)     { printIntInternal(n, 1); }
void printInt8(long n)    { printIntInternal(n, 0); }
""";

    public const string imath_nc =
        """
    // ---- min / max / clamp ----
    int imin(int a, int b)       { if (a < b) return a; return b; }
    int imax(int a, int b)       { if (a > b) return a; return b; }

    ulong umin(ulong a, ulong b) { if (a < b) return a; return b; }
    ulong umax(ulong a, ulong b) { if (a > b) return a; return b; }

    int iclamp(int x, int lo, int hi) {
        if (x < lo) return lo;
        if (x > hi) return hi;
        return x;
    }

    ulong uclamp(ulong x, ulong lo, ulong hi) {
        if (x < lo) return lo;
        if (x > hi) return hi;
        return x;
    }

    // ---- abs ----
    int iabs(int x) {
        if (x < 0) return -x;
        return x;
    }

    long labs(long x) {
        if (x < 0) return -x;
        return x;
    }

    // ---- gcd (Евклид) ----
    int igcd(int a, int b) {
        if (a < 0) a = -a;
        if (b < 0) b = -b;
        while (b != 0) {
            int t = a % b;
            a = b;
            b = t;
        }
        return a;
    }

    ulong ugcd(ulong a, ulong b) {
        while (b != 0) {
            ulong t = a % b;
            a = b;
            b = t;
        }
        return a;
    }

    // ---- целочисленное возведение в степень (exp >= 0) ----
    int ipow(int base, int exp) {
        int r = 1;
        while (exp > 0) {
            if (exp & 1) r *= base;
            base *= base;
            exp >>= 1;
        }
        return r;
    }

    // ---- целочисленный квадратный корень (метод Ньютона) ----
    ulong uisqrt(ulong n) {
        if (n == 0) return 0;
        ulong x = n;
        ulong y = (x >> 1) + 1;
        while (y < x) {
            x = y;
            y = (x + n / x) >> 1;
        }
        return x;
    }

    // ---- округлённое деление ----
    int idiv_floor(int a, int b) {
        int q = a / b;
        int r = a % b;
        if (r != 0 && (r < 0) != (b < 0)) q--;
        return q;
    }

    int idiv_ceil(int a, int b) {
        int q = a / b;
        int r = a % b;
        if (r != 0 && (r < 0) == (b < 0)) q++;
        return q;
    }

    ulong udiv_round_up(ulong a, ulong b) {
        ulong q = a / b;
        if (a % b != 0) q++;
        return q;
    }
    """;

    public const string bitops_nc =
    """
// ---- popcount (алгоритм Кернигана) ----
int upopcount(ulong x) {
    int c = 0;
    while (x != 0) {
        x &= x - 1;
        c++;
    }
    return c;
}

// ---- count leading zeros (0..64) ----
int uclz(ulong x) {
    if (x == 0) return 64;
    int n = 0;
    if ((x >> 32) == 0) { n += 32; x <<= 32; }
    if ((x >> 48) == 0) { n += 16; x <<= 16; }
    if ((x >> 56) == 0) { n += 8;  x <<= 8;  }
    if ((x >> 60) == 0) { n += 4;  x <<= 4;  }
    if ((x >> 62) == 0) { n += 2;  x <<= 2;  }
    if ((x >> 63) == 0) { n += 1; }
    return n;
}

// ---- count trailing zeros (0..64) ----
int uctz(ulong x) {
    if (x == 0) return 64;
    int n = 0;
    if ((x & 0xFFFFFFFF) == 0) { n += 32; x >>= 32; }
    if ((x & 0xFFFF) == 0)     { n += 16; x >>= 16; }
    if ((x & 0xFF) == 0)       { n += 8;  x >>= 8;  }
    if ((x & 0xF) == 0)        { n += 4;  x >>= 4;  }
    if ((x & 0x3) == 0)        { n += 2;  x >>= 2;  }
    if ((x & 0x1) == 0)        { n += 1; }
    return n;
}

// ---- циклические сдвиги ----
ulong rotl64(ulong x, int n) {
    n &= 63;
    if (n == 0) return x;
    return (x << n) | (x >> (64 - n));
}

ulong rotr64(ulong x, int n) {
    n &= 63;
    if (n == 0) return x;
    return (x >> n) | (x << (64 - n));
}

// ---- зеркальное отражение бит ----
ulong urev64(ulong x) {
    x = ((x & 0x5555555555555555) << 1)  | ((x >> 1)  & 0x5555555555555555);
    x = ((x & 0x3333333333333333) << 2)  | ((x >> 2)  & 0x3333333333333333);
    x = ((x & 0x0F0F0F0F0F0F0F0F) << 4)  | ((x >> 4)  & 0x0F0F0F0F0F0F0F0F);
    x = ((x & 0x00FF00FF00FF00FF) << 8)  | ((x >> 8)  & 0x00FF00FF00FF00FF);
    x = ((x & 0x0000FFFF0000FFFF) << 16) | ((x >> 16) & 0x0000FFFF0000FFFF);
    return (x << 32) | (x >> 32);
}

// ---- следующая степень двойки ----
ulong unext_pow2(ulong x) {
    if (x <= 1) return 1;
    if ((x & (x - 1)) == 0) return x;
    int s = 64 - uclz(x);
    if (s >= 64) return 0;
    return (ulong)1 << s;
}
""";

    public const string ovf_nc =
    """
// ============ Signed 32-bit ============
// INT_MAX = 2147483647, INT_MIN = -2147483647 - 1
int add_ovf_i32(int a, int b, int* out) {
    int s = a + b;
    if ((a >= 0) == (b >= 0) && (a >= 0) != (s >= 0)) return 1;
    *out = s;
    return 0;
}

int sub_ovf_i32(int a, int b, int* out) {
    int s = a - b;
    if ((a >= 0) != (b >= 0) && (a >= 0) != (s >= 0)) return 1;
    *out = s;
    return 0;
}
int mul_ovf_i32(int a, int b, int* out) {
    if (a == 0 || b == 0) {
    *out = 0;
    return 0;
    }
    if (a == -1 && b == -2147483647 - 1) return 1;
    if (b == -1 && a == -2147483647 - 1) return 1;
    int s = a * b;
    if (s / b != a) return 1;
    *out = s;
    return 0;
}
// ============ Unsigned 64-bit ============
int add_ovf_u64(ulong a, ulong b, ulong* out) {
    ulong s = a + b;
    *out = s;
    if (s < a) return 1;
    return 0;
}
int sub_ovf_u64(ulong a, ulong b, ulong* out) {
    ulong s = a - b;
    *out = s;
    if (a < b) return 1;
    return 0;
}
int mul_ovf_u64(ulong a, ulong b, ulong* out) {
    if (a == 0 || b == 0) {
    *out = 0;
    return 0;
}
ulong s = a * b;
    if (s / a != b) return 1;
    *out = s;
    return 0;
}
""";
}