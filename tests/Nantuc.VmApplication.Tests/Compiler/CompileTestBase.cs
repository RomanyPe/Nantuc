using Microsoft.VisualStudio.TestPlatform.TestHost;
using Nantuc.Common;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Emulator;
using Nantuc.VmApplication.Extensions.Disassembler;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Project;
using Xunit.Abstractions;

namespace Nantuc.Tests.Compiler;

public abstract class CompileTestBase(ITestOutputHelper outPut)
{
    protected readonly ITestOutputHelper _outPut = outPut;

    protected void RunCompile(string program, ulong res)
    {
        using var host = VmHostFactory.CreateDefault();
        var handle = DeviceSpec.Create(RamSize.MB16, name: "test");
        var deviceId = host.Emulator.RegisterDevice(handle, sector: 0);
        var deviceCtx = host.Emulator.GetDeviceContext(deviceId)!;

        // Предполагаем, что 3-й аргумент (false) отвечает за включение IR

        var res1 = host.Project.Compile(program, 0, false, SourceLanguage.MiniC);
        var res2 = host.Project.CompileToIR(program, 0, false, SourceLanguage.MiniC);

        if (!res1.Success)
        {
            _outPut.WriteLine(string.Join("\n", (res1.Errors ?? []).Select(c => c.Message)));
            _outPut.WriteLine(program);
        }
        Assert.True(res1.Success);

        var c = res2.Errors == null || res2.Errors.Count != 0;
        if (!c)
        {
            _outPut.WriteLine(string.Join("\n", (res2.Errors ?? []).Select(c => c.Message)));
            _outPut.WriteLine(program);
        }
        Assert.True(c);

        EqualResCompile(res1, res2);

        var comp =  res1;

        Assert.True(deviceCtx.TryLoadProgram(comp.Program!, 0, out var err), err);

        deviceCtx.Run();
        var regs = deviceCtx.GetRegistersSnapshot();

        if (res != regs[RegType.r0])
        {
            _outPut.WriteLine($"Expected: {res}");
            _outPut.WriteLine($"Actual: {regs[RegType.r0]}");
            _outPut.WriteLine("--- MiniC ---");
            _outPut.WriteLine(program);
            _outPut.WriteLine("--- NANASM ---");
            _outPut.WriteLine(comp.DisassembleToString());
            Assert.Fail($"Mismatch in compilation.");
        }
    }

    private void EqualResCompile(CompilationResult resDirect, CompilationToIRResult resIR)
    {
        var bytecodeIr = resIR.Build();
        var directSpan = resDirect.Program.AsSpan();
        var irSpan = bytecodeIr.Program.AsSpan();

        if (!directSpan.SequenceEqual(irSpan))
        {
            int diffByteIndex = directSpan.CommonPrefixLength(irSpan);

            _outPut.WriteLine($"[Bytecode Mismatch at byte index: {diffByteIndex} (0x{diffByteIndex:X})]");
            _outPut.WriteLine($"Direct length: {directSpan.Length} bytes | IR length: {irSpan.Length} bytes");

            var directLines = resDirect.DisassembleToString().Split(Environment.NewLine);
            var irLines = bytecodeIr.DisassembleToString().Split(Environment.NewLine);

            // Находим первую строку в листинге NANASM, где инструкции начинают отличаться
            int diffLineIndex = 0;
            int minLines = Math.Min(directLines.Length, irLines.Length);
            while (diffLineIndex < minLines && directLines[diffLineIndex] == irLines[diffLineIndex])
            {
                diffLineIndex++;
            }

            _outPut.WriteLine($"First differing NANASM line: #{diffLineIndex + 1}");
            if (diffLineIndex < directLines.Length)
                _outPut.WriteLine($"  Direct: {directLines[diffLineIndex]}");
            if (diffLineIndex < irLines.Length)
                _outPut.WriteLine($"  IR:     {irLines[diffLineIndex]}");

            _outPut.WriteLine("--- Direct NANASM ---");
            _outPut.WriteLine(resDirect.DisassembleToString());
            _outPut.WriteLine("--- IR NANASM ---");
            _outPut.WriteLine(bytecodeIr.DisassembleToString());

            Assert.Fail($"Bytecode mismatch at byte {diffByteIndex} (0x{diffByteIndex:X}), instruction line #{diffLineIndex + 1}.");
        }
    }

    protected void RunCompile_Error(string program)
    {
        using var host = VmHostFactory.CreateDefault();

        var comp = host.Project.Compile(program, 0, false, SourceLanguage.MiniC);

        if (comp.Success)
        {
            _outPut.WriteLine("Expected compilation to FAIR, but it succeeded:");
            _outPut.WriteLine(program);
            _outPut.WriteLine("--- NANASM ---");
            _outPut.WriteLine(comp.DisassembleToString());
        }
        Assert.False(comp.Success, "Compilation unexpectedly succeeded");
        Assert.NotNull(comp.Errors);
        Assert.NotEmpty(comp.Errors);
    }

    protected void RunCompile_WithLibs(string program, ulong res, ReadOnlySpan<(string name, string content)> libs)
    {
        using var host = VmHostFactory.CreateDefault();
        var handle = DeviceSpec.Create(RamSize.MB16, name: "test");
        var deviceId = host.Emulator.RegisterDevice(handle, sector: 0);
        var deviceCtx = host.Emulator.GetDeviceContext(deviceId)!;

        foreach (var (name, content) in libs)
            host.Project.SaveFileInclude(name, content);

        var res1 = host.Project.Compile(program, 0, false, SourceLanguage.MiniC);
        var res2 = host.Project.CompileToIR(program, 0, false, SourceLanguage.MiniC);

        if (!res1.Success)
        {
            _outPut.WriteLine(string.Join("\n", (res1.Errors ?? []).Select(c => c.Message)));
            _outPut.WriteLine(program);
        }
        Assert.True(res1.Success);

        var co = res2.Errors == null || res2.Errors.Count != 0;
        if (!co)
        {
            _outPut.WriteLine(string.Join("\n", (res2.Errors ?? []).Select(c => c.Message)));
            _outPut.WriteLine(program);
        }
        Assert.True(co);

        EqualResCompile(res1, res2);

        var comp = res1;
        Assert.True(deviceCtx.TryLoadProgram(comp.Program!, 0, out var err), err);

        var resultRun = deviceCtx.Run();
        bool c = resultRun.Status == BiosStatus.EndProgram;

        if (!c)
        {
            _outPut.WriteLine(resultRun.ToString());
        }
        Assert.True(c);

        var regs = deviceCtx.GetRegistersSnapshot();

        if (res != regs[RegType.r0])
        {
            _outPut.WriteLine($"Expected: {res}");
            _outPut.WriteLine($"Actual: {regs[RegType.r0]}");
            _outPut.WriteLine("--- MiniC ---");
            _outPut.WriteLine(program);
            _outPut.WriteLine("--- NANASM ---");
            _outPut.WriteLine(comp.DisassembleToString());
            Assert.Fail($"Mismatch in compilation.");
        }
    }
}
