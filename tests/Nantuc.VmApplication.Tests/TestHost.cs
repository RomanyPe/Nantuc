using Nantuc.Common;
using Nantuc.Diagnostics;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Emulator.Abstraction;

namespace Nantuc.Tests;

public class TestHost
{
    [Fact]
    public void OpCode_AllValuesDefined_AndNamesMatch()
    {
        var values = Enum.GetValues<OpCode>();

        Assert.Equal(OpCodeExtension.LastValue, values.Max());
        Assert.Equal((int)OpCodeExtension.LastValue, OpCodeExtension.LastValueInt);

        foreach (var op in values)
            Assert.Equal(op.ToString(), op.AsText);

    }
    [Fact]
    public void RegType_AllValuesDefined_AndNamesMatch()
    {
        var values = Enum.GetValues<RegType>();

        Assert.Equal(RegTypeExtension.LastValue, values.Max());
        Assert.Equal((int)RegTypeExtension.LastValue, RegTypeExtension.LastValueInt);

        foreach (var op in values)
            Assert.Equal(op.ToString(), op.AsText);
    }
    [Fact]
    public void OpCodeSizeSize_AllValuesDefined_AndNamesMatch()
    {
        var values = Enum.GetValues<OpCodeSize>();

        Assert.Equal(OpCodeSizeExtension.LastValue, values.Max());
        Assert.Equal((int)OpCodeSizeExtension.LastValue, OpCodeSizeExtension.LastValueInt);

        foreach (var op in values)
            Assert.Equal(op.ToString(), op.AsText);
    }
    [Fact]
    public void BiosStatus_AllValuesDefined_AndNamesMatch()
    {
        var values = Enum.GetValues<BiosStatus>();

        Assert.Equal(BiosStatusExtension.LastValue, values.Max());
        Assert.Equal((int)BiosStatusExtension.LastValue, BiosStatusExtension.LastValueInt);

        foreach (var op in values)
            Assert.Equal(op.ToString(), op.AsText);
    }

    [Fact]
    public void ErrorCode_AllValuesDefined_AndNamesMatch()
    {
        var values = Enum.GetValues<ErrorCode>();

        // 1. Таблица диапазонов точно совпадает со всеми значениями enum (нет дыр и лишних кодов)
        Assert.True(ErrorCodeExtension.ErrorCodesValidateTable.SetEquals(values));

        // 2. Проверка Min* и Max*
        AssertRange(values, 1000, 1099, ErrorCodeExtension.MinCommon, ErrorCodeExtension.MaxCommon);
        AssertRange(values, 1100, 1199, ErrorCodeExtension.MinLexer, ErrorCodeExtension.MaxLexer);
        AssertRange(values, 1200, 1299, ErrorCodeExtension.MinParser, ErrorCodeExtension.MaxParser);
        AssertRange(values, 1300, 1399, ErrorCodeExtension.MinCodeGen, ErrorCodeExtension.MaxCodeGen);
        AssertRange(values, 1400, 1499, ErrorCodeExtension.MinAsm, ErrorCodeExtension.MaxAsm);

        // 3. Проверка AsText для всех значений и для неизвестного кода (фолбэк)
        foreach (var er in values)
            Assert.Equal(er.ToString(), er.AsText);

        Assert.Equal("9999", ((ErrorCode)9999).AsText);

        static void AssertRange(ErrorCode[] allValues, uint blockStart, uint blockEnd, ErrorCode expectedMin, ErrorCode expectedMax)
        {
            var inBlock = allValues
                .Where(v => (uint)v >= blockStart && (uint)v <= blockEnd)
                .ToArray();

            Assert.NotEmpty(inBlock);
            Assert.Equal(inBlock.Min(), expectedMin);
            Assert.Equal(inBlock.Max(), expectedMax);
        }
    }


    [Fact]
    public void TestindIdState()
    {
        using var host = VmHostFactory.CreateDefault(
            portBusSize: PortSize.B128,
            portsPerDevice: DevicePortSize.B128);
        var n = new NullPortController();
        Assert.Equal(IdState.Valid, host.Emulator.TryRegisterDevice(n, "null", 0, out _));
        Assert.NotEqual(IdState.Valid, host.Emulator.TryRegisterDevice(n, "null", 0, out _));
        Assert.NotEqual(IdState.Valid, host.Emulator.TryRegisterDevice(n, "null", 3, out _));
    }

    [Fact]
    public void TestDisposingObjects()
    {
        var obj = new NeedToDoubleDispose();
        var host = VmHostFactory.CreateDefault();
        var state = host.Emulator.TryRegisterDevice(obj, "test", 0, out int id);
        Assert.Equal(IdState.Valid, state);
        Assert.Equal(0, id);
        obj.Dispose();
        host.Dispose();
        Assert.Equal(1,obj.CounterDisposing);
    }

    [Fact]
    public void TestUnregistingObjects()
    {
        var obj = new NeedToDoubleDispose();
        using var host = VmHostFactory.CreateDefault();
        var state = host.Emulator.TryRegisterDevice(obj, "test", 0, out int id);
        Assert.Equal(IdState.Valid, state);
        Assert.Equal(0, id);
        Assert.True(host.Emulator.UnregisterDevice(id));
        var list = host.Emulator.GetAllDevices();
        Assert.Empty(list);
        Assert.True(obj.IsDisposed);
    }

    private class NeedToDoubleDispose : PortControlBase
    {
        public int CounterDisposing { get; private set; } = 0;
        public override byte ReadPort(ulong offset) => 0;

        public override void WakeProcessor() { }

        public override void WritePort(ulong offset, byte value) { }

        protected override void OnDispose() => CounterDisposing++;
    }

    private class NullPortController : PortControlBase
    {
        public override byte ReadPort(ulong offset) => 0;
        public override void WakeProcessor() { }
        public override void WritePort(ulong offset, byte value) { }

    }
}