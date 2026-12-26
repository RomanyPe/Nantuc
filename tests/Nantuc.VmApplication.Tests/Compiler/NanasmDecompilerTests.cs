using Nantuc.Compiler.Asm;
using Nantuc.Compiler.Asm.Parser;
using Nantuc.Diagnostics;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Extensions.Disassembler;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Project;

namespace Nantuc.Tests.Compiler;

public class NanasmDecompilerTests
{
    private static (byte[] Bytes, int CodeSize) Assemble(string source)
    {
        var assembler = new DirectAssembler(0, new ErrorReporter(null));
        new AssemblerParser().Assemble(source, assembler, allowDataSection: true);
        return (assembler.Build(), assembler.CodeSectionSize);
    }

    private static byte[] Reassemble(string source, out int codeSize)
    {
        var assembler = new DirectAssembler(0, new ErrorReporter(null));
        new AssemblerParser().Assemble(source, assembler, allowDataSection: true);
        byte[] bytes = assembler.Build();
        codeSize = assembler.CodeSectionSize;
        return bytes;
    }

    [Fact]
    public void Decompile_AllInstructionFormats_RoundTrips()
    {
        string source = """
            .text
            start:
                NOP
                MOV r1, r2
                ADD r3, r4
                SUB r5, r6
                MULT_INT r7, r8
                DIV r9, r10
                MOD r11, r12
                AND r13, r14
                OR r15, r16
                XOR r17, r18
                SHR r19, r20
                SHL r21, r22
                IN r23, r24
                OUT r25, r26
                CMP r0, r1
                TEST r2, r3
                INC r4
                DEC r5
                NOT r6
                PUSH r7
                POP r8
                JMP_IND r9
                CALL_IND r10
                WAKE_INT r11
                LDI r12, 0xFFFFFFFFFFFFFFFF
                LOAD.S8 r13, 0x10
                LOAD.S16 r14, 0x20
                LOAD.S32 r15, 0x30
                LOAD.S64 r16, 0x40
                STORE.S8 r17, 0x50
                STORE.S16 r18, 0x60
                STORE.S32 r19, 0x70
                STORE.S64 r20, 0x80
                LOAD_IND.S8 r21, r22
                LOAD_IND.S16 r23, r24
                LOAD_IND.S32 r25, r26
                LOAD_IND.S64 r27, r0
                STORE_IND.S8 r1, r2
                STORE_IND.S16 r3, r4
                STORE_IND.S32 r5, r6
                STORE_IND.S64 r7, r8
                CASTZ.S8 r9
                CASTZ.S16 r10
                CASTZ.S32 r11
                CASTS.S8 r12
                CASTS.S16 r13
                CASTS.S32 r14
                JZ target
                JNZ target
                JG target
                JL target
                JA target
                JB target
                CALL target
                JMP target
            target:
                HALT
                WAKE
                RET
                END
            """;

        (byte[] original, int codeSize) = Assemble(source);
        var result = Disassembler.Disassemble(original, codeSize);

        string decompiled = result.ToNanasm();

        Assert.Contains("label_1:", decompiled);
        Assert.Contains("CASTS.S32 r14", decompiled);
        Assert.DoesNotContain(".data", decompiled);

        byte[] reassembled = Reassemble(decompiled, out int reassembledCodeSize);
        Assert.Equal(codeSize, reassembledCodeSize);
        Assert.Equal(original, reassembled);
    }

    [Fact]
    public void Decompile_WithDataSection_RoundTripsAndUsesByteDirectives()
    {
        string source = """
            .text
                LDI r0, message
                LOAD.S64 r1, value
                STORE.S32 r2, value
                JMP done
            .data
            value:
                .quad 0x1122334455667788
            message:
                .ascii "hi"
                .zero 6
            .text
            done:
                END
            """;

        (byte[] original, int codeSize) = Assemble(source);
        Assert.True(codeSize < original.Length);

        var result = Disassembler.Disassemble(original, codeSize);
        Assert.True(result.HasDataSection);

        string decompiled = result.ToNanasm();

        Assert.Contains(".data", decompiled);
        Assert.Contains(".byte ", decompiled);
        Assert.DoesNotContain(".quad", decompiled);
        Assert.DoesNotContain(".ascii", decompiled);
        Assert.Contains("label_1:", decompiled);
        Assert.Contains("LDI r0, label_3", decompiled);
        Assert.Contains("LOAD.S64 r1, label_2", decompiled);
        Assert.Contains("STORE.S32 r2, label_2", decompiled);

        byte[] reassembled = Reassemble(decompiled, out int reassembledCodeSize);
        Assert.Equal(codeSize, reassembledCodeSize);
        Assert.Equal(original, reassembled);
    }

    [Fact]
    public void Compile_WithData_DecompileToNanasm_RoundTrips()
    {
        const string source = """
            int g = 7;
            int arr[3] = { 1, 2, 3 };
            char* text = "hello";

            int main()
            {
                return g + arr[1] + text[1];
            }
            """;

        using var host = VmHostFactory.CreateDefault();
        var compiled = host.Project.Compile(source, 0, false, SourceLanguage.NantucC);
        Assert.True(compiled.Success);
        Assert.True(compiled.CodeSize > 0);
        Assert.True(compiled.CodeSize < compiled.Program!.Length);

        string decompiled = compiled.DecompileToNanasm(compiled.CodeSize);

        Assert.Contains(".data", decompiled);
        Assert.Contains("label_1:", decompiled);

        byte[] reassembled = Reassemble(decompiled, out int reassembledCodeSize);
        Assert.Equal(compiled.CodeSize, reassembledCodeSize);
        Assert.Equal(compiled.Program, reassembled);
    }

    [Fact]
    public void Decompile_UnalignedDataSection_Throws()
    {
        byte[] program = [0x01, 0x00, 0x00, 0x00, 0xAA, 0xBB, 0xCC, 0xDD];
        var result = Disassembler.Disassemble(program, codeSize: 4);

        Assert.True(result.HasDataSection);
        Assert.Throws<NotSupportedException>(() => result.ToNanasm());
    }

    [Fact]
    public void Decompile_TrailingUndecodedBytes_Throws()
    {
        byte[] program = [0x01, 0x00, 0x00, 0x00, 0xAA, 0xBB, 0xCC];
        var result = Disassembler.Disassemble(program, codeSize: 5);

        Assert.Equal(4, result.BytesConsumed);
        Assert.Throws<NotSupportedException>(() => result.ToNanasm());
    }

#if ENABLE_UNSAFE_OPCODES
    [Fact]
    public void Decompile_UnsafeInstructions_RoundTrips()
    {
        string source = """
            .text
                LOAD_UNSAFE.S64 r1, 0x100
                STORE_UNSAFE.S32 r2, 0x108
                LOAD_IND_UNSAFE.S16 r3, r4
                STORE_IND_UNSAFE.S8 r5, r6
                END
            """;

        (byte[] original, int codeSize) = Assemble(source);
        string decompiled = Disassembler.Disassemble(original, codeSize).ToNanasm();

        byte[] reassembled = Reassemble(decompiled, out _);
        Assert.Equal(original, reassembled);
    }
#endif
}
