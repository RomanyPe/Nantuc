using Nantuc.Common;
using Nantuc.Compiler.Asm.Parser;
using Nantuc.Diagnostics;

namespace Nantuc.Tests.Kernel;

/// <summary>
/// Контрольный тест кодировщика: байты, которые строит <see cref="ProgramBuilder"/>,
/// должны полностью совпадать с байтами текстового nanasm.
/// </summary>
public class NanasmEncoderCompatibilityTests
{
    [Fact]
    public void ProgramBuilder_SingleInstructions_MatchNanasmBytes()
    {
        (string Asm, byte[] Expected)[] cases =
        [
            ("NOP", new ProgramBuilder().Emit(OpCode.NOP).ToArray()),
            ("END", new ProgramBuilder().Emit(OpCode.END).ToArray()),
            ("RET", new ProgramBuilder().Emit(OpCode.RET).ToArray()),
            ("HALT", new ProgramBuilder().Emit(OpCode.HALT).ToArray()),
            ("WAKE", new ProgramBuilder().Emit(OpCode.WAKE).ToArray()),

            ("MOV r2, r0", new ProgramBuilder().Emit(OpCode.MOV, RegType.r2, RegType.r0).ToArray()),
            ("ADD r2, r1", new ProgramBuilder().Emit(OpCode.ADD, RegType.r2, RegType.r1).ToArray()),
            ("SUB r2, r1", new ProgramBuilder().Emit(OpCode.SUB, RegType.r2, RegType.r1).ToArray()),
            ("MULT_INT r2, r1", new ProgramBuilder().Emit(OpCode.MULT_INT, RegType.r2, RegType.r1).ToArray()),
            ("DIV r2, r1", new ProgramBuilder().Emit(OpCode.DIV, RegType.r2, RegType.r1).ToArray()),
            ("MOD r2, r1", new ProgramBuilder().Emit(OpCode.MOD, RegType.r2, RegType.r1).ToArray()),
            ("AND r2, r1", new ProgramBuilder().Emit(OpCode.AND, RegType.r2, RegType.r1).ToArray()),
            ("OR r2, r1", new ProgramBuilder().Emit(OpCode.OR, RegType.r2, RegType.r1).ToArray()),
            ("XOR r2, r1", new ProgramBuilder().Emit(OpCode.XOR, RegType.r2, RegType.r1).ToArray()),
            ("SHR r2, r1", new ProgramBuilder().Emit(OpCode.SHR, RegType.r2, RegType.r1).ToArray()),
            ("SHL r2, r1", new ProgramBuilder().Emit(OpCode.SHL, RegType.r2, RegType.r1).ToArray()),
            ("CMP r0, r1", new ProgramBuilder().Emit(OpCode.CMP, RegType.r0, RegType.r1).ToArray()),
            ("TEST r0, r1", new ProgramBuilder().Emit(OpCode.TEST, RegType.r0, RegType.r1).ToArray()),
            ("IN r0, r1", new ProgramBuilder().Emit(OpCode.IN, RegType.r0, RegType.r1).ToArray()),
            ("OUT r0, r1", new ProgramBuilder().Emit(OpCode.OUT, RegType.r0, RegType.r1).ToArray()),

            ("INC r0", new ProgramBuilder().Emit(OpCode.INC, RegType.r0).ToArray()),
            ("DEC r0", new ProgramBuilder().Emit(OpCode.DEC, RegType.r0).ToArray()),
            ("NOT r0", new ProgramBuilder().Emit(OpCode.NOT, RegType.r0).ToArray()),
            ("PUSH r0", new ProgramBuilder().Emit(OpCode.PUSH, RegType.r0).ToArray()),
            ("POP r1", new ProgramBuilder().Emit(OpCode.POP, RegType.r1).ToArray()),
            ("JMP_IND r0", new ProgramBuilder().Emit(OpCode.JMP_IND, RegType.r0).ToArray()),
            ("CALL_IND r0", new ProgramBuilder().Emit(OpCode.CALL_IND, RegType.r0).ToArray()),
            ("WAKE_INT r0", new ProgramBuilder().Emit(OpCode.WAKE_INT, RegType.r0).ToArray()),

            ("LDI r0, 0x1122334455667788",
                new ProgramBuilder().EmitImm(OpCode.LDI, 0x1122_3344_5566_7788, RegType.r0).ToArray()),
            ("LOAD.8 r1, 0x100",
                new ProgramBuilder().EmitImm(OpCode.LOAD, 0x100, RegType.r1, size: OpCodeSize.S8).ToArray()),
            ("LOAD.16 r1, 0x100",
                new ProgramBuilder().EmitImm(OpCode.LOAD, 0x100, RegType.r1, size: OpCodeSize.S16).ToArray()),
            ("LOAD.32 r1, 0x100",
                new ProgramBuilder().EmitImm(OpCode.LOAD, 0x100, RegType.r1, size: OpCodeSize.S32).ToArray()),
            ("LOAD.64 r1, 0x100",
                new ProgramBuilder().EmitImm(OpCode.LOAD, 0x100, RegType.r1, size: OpCodeSize.S64).ToArray()),
            ("STORE.8 r0, 0x100",
                new ProgramBuilder().EmitImm(OpCode.STORE, 0x100, RegType.r0, size: OpCodeSize.S8).ToArray()),
            ("STORE.16 r0, 0x100",
                new ProgramBuilder().EmitImm(OpCode.STORE, 0x100, RegType.r0, size: OpCodeSize.S16).ToArray()),
            ("STORE.32 r0, 0x100",
                new ProgramBuilder().EmitImm(OpCode.STORE, 0x100, RegType.r0, size: OpCodeSize.S32).ToArray()),
            ("STORE.64 r0, 0x100",
                new ProgramBuilder().EmitImm(OpCode.STORE, 0x100, RegType.r0, size: OpCodeSize.S64).ToArray()),

            ("LOAD_UNSAFE.64 r1, 0x100",
                new ProgramBuilder().EmitImm(OpCode.LOAD_UNSAFE, 0x100, RegType.r1, size: OpCodeSize.S64).ToArray()),
            ("STORE_UNSAFE.64 r0, 0x100",
                new ProgramBuilder().EmitImm(OpCode.STORE_UNSAFE, 0x100, RegType.r0, size: OpCodeSize.S64).ToArray()),
            ("LOAD_IND_UNSAFE.64 r1, r0",
                new ProgramBuilder().Emit(OpCode.LOAD_IND_UNSAFE, RegType.r1, RegType.r0, OpCodeSize.S64).ToArray()),
            ("STORE_IND_UNSAFE.64 r0, r1",
                new ProgramBuilder().Emit(OpCode.STORE_IND_UNSAFE, RegType.r0, RegType.r1, OpCodeSize.S64).ToArray()),
            ("LOAD_IND.64 r1, r0",
                new ProgramBuilder().Emit(OpCode.LOAD_IND, RegType.r1, RegType.r0, OpCodeSize.S64).ToArray()),
            ("STORE_IND.64 r0, r1",
                new ProgramBuilder().Emit(OpCode.STORE_IND, RegType.r0, RegType.r1, OpCodeSize.S64).ToArray()),

            ("JMP 0x20", new ProgramBuilder().EmitImm(OpCode.JMP, 0x20).ToArray()),
            ("JZ 0x20", new ProgramBuilder().EmitImm(OpCode.JZ, 0x20).ToArray()),
            ("JNZ 0x20", new ProgramBuilder().EmitImm(OpCode.JNZ, 0x20).ToArray()),
            ("JG 0x20", new ProgramBuilder().EmitImm(OpCode.JG, 0x20).ToArray()),
            ("JL 0x20", new ProgramBuilder().EmitImm(OpCode.JL, 0x20).ToArray()),
            ("JA 0x20", new ProgramBuilder().EmitImm(OpCode.JA, 0x20).ToArray()),
            ("JB 0x20", new ProgramBuilder().EmitImm(OpCode.JB, 0x20).ToArray()),
            ("CALL 0x20", new ProgramBuilder().EmitImm(OpCode.CALL, 0x20).ToArray()),

            ("CASTZ.32 r0",
                new ProgramBuilder().Emit(OpCode.CASTZ, RegType.r0, size: OpCodeSize.S32).ToArray()),
            ("CASTS.16 r0",
                new ProgramBuilder().Emit(OpCode.CASTS, RegType.r0, size: OpCodeSize.S16).ToArray()),

            ("ABORT SegmentationFault",
                new ProgramBuilder().EmitImm(OpCode.ABORT, (ulong)BiosStatus.SegmentationFault).ToArray()),
            ("ABORT 9",
                new ProgramBuilder().EmitImm(OpCode.ABORT, 9).ToArray()),
            ("PROBE r1, r2",
                new ProgramBuilder().Emit(OpCode.PROBE, RegType.r1, RegType.r2).ToArray()),
        ];

        var parser = new AssemblerParser();
        var reporter = new ErrorReporter(null);
        var failures = new List<string>();

        foreach ((string asm, byte[] expected) in cases)
        {
            byte[] actual = parser.Assemble(asm, baseAddress: 0, reporter);
            if (!actual.AsSpan().SequenceEqual(expected))
            {
                failures.Add(
                    $"{asm}:{Environment.NewLine}" +
                    $"  expected {Convert.ToHexString(expected)}{Environment.NewLine}" +
                    $"  actual   {Convert.ToHexString(actual)}");
            }
        }

        Assert.True(failures.Count == 0,
            $"ProgramBuilder/InstructionEncoder drift:{Environment.NewLine}{string.Join(Environment.NewLine, failures)}");
    }

    [Fact]
    public void ProgramBuilder_InstructionSequenceWithImmediates_MatchesNanasmBytes()
    {
        const ulong value = 0x1122_3344_5566_7788;
        const ulong address = 0x100;
        const ulong branchTarget = 0x40;

        const string asm = """
            NOP
            LDI r0, 0x1122334455667788
            STORE.64 r0, 0x100
            LOAD.64 r1, 0x100
            ADD r2, r1
            JZ 0x40
            PUSH r0
            POP r1
            CALL 0x40
            RET
            END
            """;

        byte[] expected = new ProgramBuilder()
            .Emit(OpCode.NOP)
            .EmitImm(OpCode.LDI, value, RegType.r0)
            .EmitImm(OpCode.STORE, address, RegType.r0, size: OpCodeSize.S64)
            .EmitImm(OpCode.LOAD, address, RegType.r1, size: OpCodeSize.S64)
            .Emit(OpCode.ADD, RegType.r2, RegType.r1)
            .EmitImm(OpCode.JZ, branchTarget, RegType.r0)
            .Emit(OpCode.PUSH, RegType.r0)
            .Emit(OpCode.POP, RegType.r1)
            .EmitImm(OpCode.CALL, branchTarget)
            .Emit(OpCode.RET)
            .Emit(OpCode.END)
            .ToArray();

        byte[] actual = new AssemblerParser().Assemble(asm, baseAddress: 0, new ErrorReporter(null));

        Assert.Equal(Convert.ToHexString(expected), Convert.ToHexString(actual));
    }
}
