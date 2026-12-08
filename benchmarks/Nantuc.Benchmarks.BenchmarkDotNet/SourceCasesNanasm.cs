using System.Collections.Generic;
using Nantuc.VmApplication.Project;

namespace Nantuc.Benchmarks.BenchmarkDotNet;

internal static class SourceCasesNanasm
{
    // Call: sum(r0, r1) в цикле. Args в r0/r1, return в r0.
    // Ожидаемо ~7 инструкций на итерацию против ~55 у Nantuc C.
    public const string callMc = """
main:
    LDI r0, 0
    LDI r1, 3000000
    LDI r2, 0
loop:
    CMP r1, r2
    JZ done
    CALL sum
    DEC r1
    JMP loop
done:
    END
sum:
    ADD r0, r1
    RET
""";

    public const string mathMc = """
main:
    LDI r0, 0
    LDI r1, 3000000
    LDI r2, 0
loop:
    CMP r1, r2
    JZ done
    ADD r0, r1
    DEC r1
    JMP loop
done:
    END
""";

    public const string aluTput1Mc = """
main:
    LDI r0, 0
    LDI r7, 1
    LDI r6, 800000
    LDI r2, 0
loop:
    CMP r6, r2
    JZ done
    ADD r0, r7
    ADD r0, r7
    ADD r0, r7
    ADD r0, r7
    DEC r6
    JMP loop
done:
    END
""";

    public const string aluTput4Mc = """
main:
    LDI r0, 0
    LDI r1, 0
    LDI r2, 0
    LDI r3, 0
    LDI r7, 1
    LDI r6, 800000
    LDI r5, 0
loop:
    CMP r6, r5
    JZ done
    ADD r0, r7
    ADD r1, r7
    ADD r2, r7
    ADD r3, r7
    DEC r6
    JMP loop
done:
    ADD r0, r1
    ADD r2, r3
    ADD r0, r2
    END
""";

    public const string aluTputMixedMc = """
main:
    LDI r0, 0
    LDI r1, 0
    LDI r2, 0
    LDI r3, 0
    LDI r7, 1
    LDI r6, 800000
    LDI r5, 0
loop:
    CMP r6, r5
    JZ done
    ADD r0, r7
    SUB r1, r7
    AND r2, r7
    OR  r3, r7
    DEC r6
    JMP loop
done:
    ADD r0, r1
    ADD r2, r3
    ADD r0, r2
    END
""";

    // Memory: arr[25000] base=0x10000, int = 64-bit, shift 3 = *8
    // r0=outer, r1=total, r2=0, r3=n, r4=base, r5=3, r6=i, r7=off, r8=addr, r9=sum, r10=val
    public const string memoryMc = """
main:
    LDI r0, 20
    LDI r1, 0
    LDI r2, 0
    LDI r3, 25000
    LDI r4, 0x10000
    LDI r5, 3
outer:
    CMP r0, r2
    JZ done
    // fill
    LDI r6, 0
fill:
    CMP r6, r3
    JZ fill_done
    MOV r7, r6
    SHL r7, r5
    MOV r8, r4
    ADD r8, r7
    STORE_IND.64 r6, r8
    INC r6
    JMP fill
fill_done:
    // sum
    LDI r6, 0
    LDI r9, 0
sum_loop:
    CMP r6, r3
    JZ sum_done
    MOV r7, r6
    SHL r7, r5
    MOV r8, r4
    ADD r8, r7
    LOAD_IND.64 r10, r8
    ADD r9, r10
    INC r6
    JMP sum_loop
sum_done:
    ADD r1, r9
    DEC r0
    JMP outer
done:
    END
""";

    public const string bitOpsMc = """
main:
    LDI r0, 1
    LDI r1, 1
    LDI r2, 0
    LDI r3, 0
    LDI r4, 0
    LDI r6, 3000000
    LDI r5, 0
loop:
    CMP r6, r5
    JZ done
    SHR r0, r1
    AND r2, r0
    OR  r3, r0
    XOR r4, r0
    DEC r6
    JMP loop
done:
    ADD r0, r2
    ADD r3, r4
    ADD r0, r3
    END
""";

    public const string mulMc = """
main:
    LDI r0, 1
    LDI r1, 3
    LDI r6, 3000000
    LDI r2, 0
loop:
    CMP r6, r2
    JZ done
    MULT_INT r0, r1
    DEC r6
    JMP loop
done:
    END
""";

    public const string branchMc = """
main:
    LDI r5, 500000
    LDI r6, 0
    LDI r2, 0
    LDI r3, 0
    LDI r7, 1
    LDI r4, 0
loop:
    CMP r5, r4
    JZ done
    INC r6
    TEST r6, r7
    JNZ then_branch
    INC r3
    JMP after_if
then_branch:
    INC r2
after_if:
    DEC r5
    JMP loop
done:
    ADD r2, r3
    END
""";

    // DIV/MOD пишут в первый регистр → нужен temp через MOV.
    public const string divModMc = """
main:
    LDI r0, 1000000
    LDI r1, 7
    LDI r2, 0
    LDI r6, 500000
    LDI r4, 0
loop:
    CMP r6, r4
    JZ done
    MOV r3, r0
    DIV r3, r1
    ADD r2, r3
    MOV r3, r0
    MOD r3, r1
    ADD r2, r3
    INC r0
    DEC r6
    JMP loop
done:
    END
""";

    // Recursion: down(n) = n>0 ? down(n-1) : 0.
    // r0 = аргумент/результат, r1 = outer, r2 = 0, r3 = total.
    public const string recursionMc = """
main:
    LDI r3, 0
    LDI r1, 500
    LDI r2, 0
outer:
    CMP r1, r2
    JZ done
    LDI r0, 500
    CALL down
    ADD r3, r0
    DEC r1
    JMP outer
done:
    END
down:
    CMP r0, r2
    JZ down_base
    DEC r0
    CALL down
    RET
down_base:
    LDI r0, 0
    RET
""";

    // Pointer: arr[1000] base=0x10000.
    // r0=p, r1=n, r2=0, r3=3, r4=i, r5=off, r6=addr, r7=sum, r8=rep, r9=val
    public const string pointerMc = """
main:
    LDI r0, 0x10000
    LDI r1, 1000
    LDI r2, 0
    LDI r3, 3
    // fill
    LDI r4, 0
fill:
    CMP r4, r1
    JZ fill_done
    MOV r5, r4
    SHL r5, r3
    MOV r6, r0
    ADD r6, r5
    STORE_IND.64 r4, r6
    INC r4
    JMP fill
fill_done:
    // sum loop
    LDI r7, 0
    LDI r8, 2000
rep:
    CMP r8, r2
    JZ done
    LDI r4, 0
sum_loop:
    CMP r4, r1
    JZ sum_done
    MOV r5, r4
    SHL r5, r3
    MOV r6, r0
    ADD r6, r5
    LOAD_IND.64 r9, r6
    ADD r7, r9
    INC r4
    JMP sum_loop
sum_done:
    DEC r8
    JMP rep
done:
    END
""";

    // Struct: pts[1000], Point{int x; int y} = 16 байт/элемент, base=0x10000.
    // r0=base, r1=n, r2=0, r3=4, r4=8, r5=rep, r6=total, r7=i,
    // r8=off, r9=addrX, r10=addrY, r11=tmp, r12=sum, r13=vx, r14=vy, r15=1
    public const string structMc = """
main:
    LDI r0, 0x10000
    LDI r1, 1000
    LDI r2, 0
    LDI r3, 4
    LDI r4, 8
    LDI r15, 1
    LDI r5, 200
    LDI r6, 0
outer:
    CMP r5, r2
    JZ done
    // fill
    LDI r7, 0
fill:
    CMP r7, r1
    JZ fill_done
    MOV r8, r7
    SHL r8, r3
    MOV r9, r0
    ADD r9, r8
    STORE_IND.64 r7, r9
    MOV r11, r7
    ADD r11, r15
    MOV r10, r9
    ADD r10, r4
    STORE_IND.64 r11, r10
    INC r7
    JMP fill
fill_done:
    // sum
    LDI r7, 0
    LDI r12, 0
sum_loop:
    CMP r7, r1
    JZ sum_done
    MOV r8, r7
    SHL r8, r3
    MOV r9, r0
    ADD r9, r8
    LOAD_IND.64 r13, r9
    MOV r10, r9
    ADD r10, r4
    LOAD_IND.64 r14, r10
    ADD r12, r13
    ADD r12, r14
    INC r7
    JMP sum_loop
sum_done:
    ADD r6, r12
    DEC r5
    JMP outer
done:
    END
""";

    // Sort: arr[200] base=0x10000, bubble sort.
    // r0=base, r1=200, r2=0, r3=3, r4=8, r5=rep, r6=total,
    // r7=i/j, r8=off, r9=addr, r10=tmp, r11=tmp2,
    // r12=199, r13=1000, r14=37, r15=13,
    // r16=addr_j, r17=addr_j1, r18=vj, r19=vj1, r20=pass/arr0, r21=1592/tmp
    public const string sortMc = """
main:
    LDI r0, 0x10000
    LDI r1, 200
    LDI r2, 0
    LDI r3, 3
    LDI r4, 8
    LDI r12, 199
    LDI r13, 1000
    LDI r14, 37
    LDI r15, 13
    LDI r5, 50
    LDI r6, 0
outer:
    CMP r5, r2
    JZ done
    // fill
    LDI r7, 0
fill:
    CMP r7, r1
    JZ fill_done
    MOV r10, r7
    MULT_INT r10, r14
    MOV r11, r5
    MULT_INT r11, r15
    ADD r10, r11
    MOV r11, r10
    MOD r11, r13
    MOV r8, r7
    SHL r8, r3
    MOV r9, r0
    ADD r9, r8
    STORE_IND.64 r11, r9
    INC r7
    JMP fill
fill_done:
    // bubble sort
    LDI r20, 0
pass_loop:
    CMP r20, r12
    JZ pass_done
    LDI r7, 0
    MOV r10, r12
    SUB r10, r20
j_loop:
    CMP r7, r10
    JZ j_done
    MOV r8, r7
    SHL r8, r3
    MOV r16, r0
    ADD r16, r8
    LOAD_IND.64 r18, r16
    MOV r17, r16
    ADD r17, r4
    LOAD_IND.64 r19, r17
    CMP r18, r19
    JG swap
    JMP next_j
swap:
    STORE_IND.64 r19, r16
    STORE_IND.64 r18, r17
next_j:
    INC r7
    JMP j_loop
j_done:
    INC r20
    JMP pass_loop
pass_done:
    // total += arr[0] + arr[199]
    LOAD_IND.64 r20, r0
    ADD r6, r20
    LDI r21, 199
    SHL r21, r3
    MOV r20, r0
    ADD r20, r21
    LOAD_IND.64 r20, r20
    ADD r6, r20
    DEC r5
    JMP outer
done:
    END
""";

    public static IEnumerable<BenchCase> AllCases { get; } =
    [
        new BenchCase("Call_Asm",         callMc,         SourceLanguage.Nanasm),
        new BenchCase("Math_Asm",         mathMc,         SourceLanguage.Nanasm),
        new BenchCase("AluTput1_Asm",     aluTput1Mc,     SourceLanguage.Nanasm),
        new BenchCase("AluTput4_Asm",     aluTput4Mc,     SourceLanguage.Nanasm),
        new BenchCase("AluTputMixed_Asm", aluTputMixedMc, SourceLanguage.Nanasm),
        new BenchCase("Memory_Asm",       memoryMc,       SourceLanguage.Nanasm),
        new BenchCase("BitOps_Asm",       bitOpsMc,       SourceLanguage.Nanasm),
        new BenchCase("Mul_Asm",          mulMc,          SourceLanguage.Nanasm),
        new BenchCase("Branch_Asm",       branchMc,       SourceLanguage.Nanasm),
        new BenchCase("DivMod_Asm",       divModMc,       SourceLanguage.Nanasm),
        new BenchCase("Recursion_Asm",    recursionMc,    SourceLanguage.Nanasm),
        new BenchCase("Pointer_Asm",      pointerMc,      SourceLanguage.Nanasm),
        new BenchCase("Struct_Asm",       structMc,       SourceLanguage.Nanasm),
        new BenchCase("Sort_Asm",         sortMc,         SourceLanguage.Nanasm),
    ];
}