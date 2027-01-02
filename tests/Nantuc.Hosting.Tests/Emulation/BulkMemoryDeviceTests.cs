using Nantuc.Common;
using Nantuc.Hosting;
using Nantuc.Hosting.Emulation;
using Nantuc.Hosting.Extensions.Emulation.IO;
using Nantuc.Hosting.Extensions.Execution;
using Nantuc.Hosting.Project;
using System.Text;

namespace Nantuc.Tests.Emulation;

/// <summary>
/// Тесты устройства блочной записи, устройства выбора массива и их интеграции с ВМ.
/// </summary>
public class BulkMemoryDeviceTests
{
    // ------------------------------------------------------------------
    // BulkMemoryDevice: кольцевой приём значений
    // ------------------------------------------------------------------

    [Fact]
    public void WritePort_TargetAddress_AccumulatesLittleEndianAndWraps()
    {
        var target = new FakeTarget(64);
        var selector = new StubSelector(new byte[8]);
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.TargetAddress, 0x1122334455667788UL);
        Assert.Equal(0x1122334455667788UL, device.TargetAddress);

        // Девятый байт перезаписывает младший (кольцевой буфер).
        device.WritePort(BulkMemoryPortLayout.TargetAddress, 0xAA);
        Assert.Equal(0x11223344556677AAUL, device.TargetAddress);

        // Следующий байт перезаписывает уже второй по счёту.
        device.WritePort(BulkMemoryPortLayout.TargetAddress, 0xBB);
        Assert.Equal(0x112233445566BBAAUL, device.TargetAddress);
    }

    [Fact]
    public void WritePort_Length_AccumulatesLittleEndian()
    {
        var target = new FakeTarget(64);
        var selector = new StubSelector(new byte[8]);
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.Length, 0x0000000123456789UL);
        Assert.Equal(0x0000000123456789UL, device.Length);
        Assert.Equal(0UL, device.TargetAddress);
    }

    [Fact]
    public void WritePort_Trigger_CopiesSelectedArrayIntoWritableMemory()
    {
        byte[] source = [10, 20, 30, 40, 50, 60, 70, 80];
        var target = new FakeTarget(256);
        var selector = new StubSelector(source);
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.TargetAddress, 0x40);
        WriteValue(device, BulkMemoryPortLayout.Length, (ulong)source.Length);
        device.WritePort(BulkMemoryPortLayout.Trigger, 0);

        Assert.Equal(BulkMemoryTransferStatus.Success, device.LastTransferStatus);
        Assert.Null(device.LastError);
        Assert.Equal(1, device.TransferCount);
        Assert.Equal((ulong)source.Length, device.BytesTransferred);
        Assert.Equal(source, target.Memory.AsSpan(0x40, source.Length).ToArray());
        Assert.Equal((byte)BulkMemoryTransferStatus.Success, device.ReadPort(BulkMemoryPortLayout.Status));
        Assert.All(target.Memory.AsSpan(0, 0x40).ToArray(), b => Assert.Equal(0, b));
        Assert.All(target.Memory.AsSpan(0x40 + source.Length).ToArray(), b => Assert.Equal(0, b));
    }

    [Fact]
    public void WritePort_Trigger_AnyValueStartsTransferAndIsRepeatable()
    {
        byte[] source = [1, 2, 3, 4];
        var target = new FakeTarget(64);
        var selector = new StubSelector(source);
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.TargetAddress, 0);
        WriteValue(device, BulkMemoryPortLayout.Length, 4);
        device.WritePort(BulkMemoryPortLayout.Trigger, 1);
        device.WritePort(BulkMemoryPortLayout.Trigger, 255);

        Assert.Equal(2, device.TransferCount);
        Assert.Equal(8UL, device.BytesTransferred);
        Assert.Equal(BulkMemoryTransferStatus.Success, device.LastTransferStatus);
        Assert.Equal(source, target.Memory.AsSpan(0, 4).ToArray());
    }

    [Fact]
    public void Trigger_WithoutSelection_ReportsNoArraySelected()
    {
        var target = new FakeTarget(64);
        var selector = new StubSelector(null);
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.Length, 4);
        device.WritePort(BulkMemoryPortLayout.Trigger, 1);

        Assert.Equal(BulkMemoryTransferStatus.NoArraySelected, device.LastTransferStatus);
        Assert.NotNull(device.LastError);
        Assert.Equal(0UL, device.BytesTransferred);
        Assert.Equal((byte)BulkMemoryTransferStatus.NoArraySelected, device.ReadPort(BulkMemoryPortLayout.Status));
        Assert.All(target.Memory, b => Assert.Equal(0, b));
    }

    [Fact]
    public void Trigger_LengthGreaterThanSource_ReportsSourceOutOfBounds()
    {
        var target = new FakeTarget(64);
        var selector = new StubSelector(new byte[4]);
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.Length, 8);
        device.WritePort(BulkMemoryPortLayout.Trigger, 1);

        Assert.Equal(BulkMemoryTransferStatus.SourceOutOfBounds, device.LastTransferStatus);
        Assert.Equal(0UL, device.BytesTransferred);
        Assert.All(target.Memory, b => Assert.Equal(0, b));
    }

    [Fact]
    public void Trigger_TargetOutOfBounds_ReportsTargetOutOfBounds()
    {
        var target = new FakeTarget(16);
        var selector = new StubSelector(new byte[8]);
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.TargetAddress, 12);
        WriteValue(device, BulkMemoryPortLayout.Length, 8);
        device.WritePort(BulkMemoryPortLayout.Trigger, 1);

        Assert.Equal(BulkMemoryTransferStatus.TargetOutOfBounds, device.LastTransferStatus);
        Assert.Equal(0UL, device.BytesTransferred);
        Assert.All(target.Memory, b => Assert.Equal(0, b));
    }

    [Fact]
    public void Trigger_TargetRejectsWrite_ReportsWriteFailedWithTargetError()
    {
        var target = new FakeTarget(64) { AcceptWrites = false, RejectionError = "target is read-only" };
        var selector = new StubSelector(new byte[4]);
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.Length, 4);
        device.WritePort(BulkMemoryPortLayout.Trigger, 1);

        Assert.Equal(BulkMemoryTransferStatus.WriteFailed, device.LastTransferStatus);
        Assert.Equal("target is read-only", device.LastError);
        Assert.Equal(0UL, device.BytesTransferred);
    }

    [Fact]
    public void Trigger_ZeroLength_IsSuccessfulNoOp()
    {
        var target = new FakeTarget(16);
        var selector = new StubSelector(new byte[4]);
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.TargetAddress, 0xFFFF);
        device.WritePort(BulkMemoryPortLayout.Trigger, 1);

        Assert.Equal(BulkMemoryTransferStatus.Success, device.LastTransferStatus);
        Assert.Equal(0UL, device.BytesTransferred);
        Assert.All(target.Memory, b => Assert.Equal(0, b));
    }

    [Fact]
    public void Trigger_UsesFull64BitTargetAddress()
    {
        var target = new RecordingTarget(0x2_0000_0000UL);
        var selector = new StubSelector([0xDE, 0xAD, 0xBE, 0xEF]);
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.TargetAddress, 0x1_0000_0010UL);
        WriteValue(device, BulkMemoryPortLayout.Length, 4);
        device.WritePort(BulkMemoryPortLayout.Trigger, 1);

        Assert.Equal(BulkMemoryTransferStatus.Success, device.LastTransferStatus);
        Assert.Equal(0x1_0000_0010UL, target.LastAddress);
        Assert.Equal(new byte[] { 0xDE, 0xAD, 0xBE, 0xEF }, target.LastData);
    }

    [Fact]
    public void Selector_CanBeReplacedWithoutRecreatingDevice()
    {
        var target = new FakeTarget(64);
        var first = new StubSelector([1, 1, 1, 1]);
        var second = new StubSelector([2, 2, 2, 2]);
        using var device = new BulkMemoryDevice(target, first);

        WriteValue(device, BulkMemoryPortLayout.TargetAddress, 0);
        WriteValue(device, BulkMemoryPortLayout.Length, 4);
        device.WritePort(BulkMemoryPortLayout.Trigger, 1);
        Assert.Equal(new byte[] { 1, 1, 1, 1 }, target.Memory.AsSpan(0, 4).ToArray());

        device.Selector = second;
        device.WritePort(BulkMemoryPortLayout.Trigger, 1);
        Assert.Equal(new byte[] { 2, 2, 2, 2 }, target.Memory.AsSpan(0, 4).ToArray());

        Assert.Throws<ArgumentNullException>(() => device.Selector = null!);
    }

    [Fact]
    public void SelectorFailure_IsReportedAsWriteFailed()
    {
        var target = new FakeTarget(64);
        var selector = new StubSelector(new byte[4]) { ThrowOnRead = true };
        using var device = new BulkMemoryDevice(target, selector);

        WriteValue(device, BulkMemoryPortLayout.Length, 4);
        device.WritePort(BulkMemoryPortLayout.Trigger, 1);

        Assert.Equal(BulkMemoryTransferStatus.WriteFailed, device.LastTransferStatus);
        Assert.Contains("selector failure", device.LastError!);
    }

    [Fact]
    public void DisposedDevice_RejectsWrites()
    {
        var target = new FakeTarget(64);
        var selector = new StubSelector(new byte[4]);
        var device = new BulkMemoryDevice(target, selector);
        device.Dispose();

        Assert.Throws<ObjectDisposedException>(
            () => device.WritePort(BulkMemoryPortLayout.Trigger, 1));
    }

    // ------------------------------------------------------------------
    // MemoryArraySelectorDevice
    // ------------------------------------------------------------------

    [Fact]
    public void Selector_RegisterAndSelectByAutoIdAndName()
    {
        using var selector = new MemoryArraySelectorDevice();
        byte[] first = [1, 2];
        byte[] second = [3, 4, 5];

        uint firstId = selector.RegisterArray(first, "first");
        uint secondId = selector.RegisterArray(second, "second");

        Assert.Equal(0u, firstId);
        Assert.Equal(1u, secondId);
        Assert.Equal(2, selector.Count);

        Assert.True(selector.TrySelect("second"));
        Assert.Equal(secondId, selector.SelectedId);
        Assert.Equal("second", selector.SelectedName);
        Assert.True(selector.TryGetSelectedArray(out var selected));
        Assert.Equal(second, selected.ToArray());

        Assert.True(selector.TrySelect(firstId));
        Assert.Equal(firstId, selector.SelectedId);
        Assert.True(selector.TryGetSelectedArray(out selected));
        Assert.Equal(first, selected.ToArray());
    }

    [Fact]
    public void Selector_RegistrationRejectsDuplicates()
    {
        using var selector = new MemoryArraySelectorDevice();
        Assert.True(selector.TryRegisterArray(5, new byte[] { 1 }, "same"));
        Assert.False(selector.TryRegisterArray(5, new byte[] { 2 }, "other"));
        Assert.False(selector.TryRegisterArray(6, new byte[] { 2 }, "same"));
        Assert.Throws<ArgumentException>(() => selector.RegisterArray(new byte[] { 3 }, "same"));
        Assert.Equal(1, selector.Count);
    }

    [Fact]
    public void Selector_UnknownSelection_ClearsSelectionAndReportsError()
    {
        using var selector = new MemoryArraySelectorDevice();
        selector.RegisterArray(new byte[] { 1 }, "known");
        Assert.True(selector.TrySelect("known"));

        Assert.False(selector.TrySelect("missing"));
        Assert.Null(selector.SelectedId);
        Assert.False(selector.TryGetSelectedArray(out _));
        Assert.Equal(ArraySelectorPortLayout.StatusError, selector.ReadPort(ArraySelectorPortLayout.Status));
        Assert.Contains("missing", selector.LastError);
    }

    [Fact]
    public void Selector_UnregisterSelectedArray_ClearsSelection()
    {
        using var selector = new MemoryArraySelectorDevice();
        uint id = selector.RegisterArray(new byte[] { 1, 2 }, "array");
        Assert.True(selector.TrySelect(id));

        Assert.True(selector.UnregisterArray(id));
        Assert.False(selector.UnregisterArray(id));
        Assert.Null(selector.SelectedId);
        Assert.False(selector.TryGetSelectedArray(out _));
        Assert.Equal(ArraySelectorPortLayout.StatusNone, selector.ReadPort(ArraySelectorPortLayout.Status));
    }

    [Fact]
    public void SelectorPorts_SelectById()
    {
        using var selector = new MemoryArraySelectorDevice();
        selector.TryRegisterArray(7, new byte[] { 7, 7 }, "seven");
        selector.TryRegisterArray(9, "\t\t"u8.ToArray(), "nine");

        WriteSelectorId(selector, 9);
        selector.WritePort(ArraySelectorPortLayout.Commit, 1);

        Assert.Equal(9u, selector.SelectedId);
        Assert.Equal("nine", selector.SelectedName);
        Assert.Equal(ArraySelectorPortLayout.StatusSelected, selector.ReadPort(ArraySelectorPortLayout.Status));
        Assert.True(selector.TryGetSelectedArray(out var array));
        Assert.Equal("\t\t"u8.ToArray(), array.ToArray());

        // Повторная запись 4 байт полностью перезаписывает кольцевой буфер ID.
        WriteSelectorId(selector, 7);
        selector.WritePort(ArraySelectorPortLayout.Commit, 1);
        Assert.Equal(7u, selector.SelectedId);
        Assert.Equal("seven", selector.SelectedName);
    }

    [Fact]
    public void SelectorPorts_SelectByNameUtf8()
    {
        using var selector = new MemoryArraySelectorDevice();
        selector.TryRegisterArray(1, new byte[] { 1, 2, 3 }, "массив");

        selector.WritePort(ArraySelectorPortLayout.Mode, ArraySelectorPortLayout.NameMode);
        foreach (byte b in Encoding.UTF8.GetBytes("массив"))
            selector.WritePort(ArraySelectorPortLayout.Data, b);
        selector.WritePort(ArraySelectorPortLayout.Commit, 1);

        Assert.Equal(1u, selector.SelectedId);
        Assert.Equal("массив", selector.SelectedName);
        Assert.True(selector.TryGetSelectedArray(out var array));
        Assert.Equal(new byte[] { 1, 2, 3 }, array.ToArray());
    }

    [Fact]
    public void SelectorPorts_UnknownId_ReportsError()
    {
        using var selector = new MemoryArraySelectorDevice();
        selector.TryRegisterArray(1, new byte[] { 1 }, "one");
        Assert.True(selector.TrySelect(1));

        WriteSelectorId(selector, 42);
        selector.WritePort(ArraySelectorPortLayout.Commit, 1);

        Assert.Null(selector.SelectedId);
        Assert.False(selector.TryGetSelectedArray(out _));
        Assert.Equal(ArraySelectorPortLayout.StatusError, selector.ReadPort(ArraySelectorPortLayout.Status));
        Assert.Contains("42", selector.LastError);
    }

    [Fact]
    public void SelectorPorts_Reset_ClearsModeInputAndSelection()
    {
        using var selector = new MemoryArraySelectorDevice();
        selector.TryRegisterArray(1, new byte[] { 1 }, "one");
        Assert.True(selector.TrySelect(1));

        selector.WritePort(ArraySelectorPortLayout.Mode, ArraySelectorPortLayout.NameMode);
        selector.WritePort(ArraySelectorPortLayout.Data, (byte)'o');
        selector.WritePort(ArraySelectorPortLayout.Reset, 1);

        Assert.Null(selector.SelectedId);
        Assert.Equal(ArraySelectorPortLayout.StatusNone, selector.ReadPort(ArraySelectorPortLayout.Status));

        // После сброса режим снова ID: данные трактуются как ID, а не как имя.
        WriteSelectorId(selector, 1);
        selector.WritePort(ArraySelectorPortLayout.Commit, 1);
        Assert.Equal(1u, selector.SelectedId);
    }

    // ------------------------------------------------------------------
    // Интеграция с ВМ
    // ------------------------------------------------------------------

    [Fact]
    public void VmProgram_SelectsArrayAndTriggersBlockWriteIntoItsOwnRam()
    {
        using var host = HostFactory.CreateDefault();

        int cpuId = host.Emulator.RegisterDevice(DeviceSpec.Create(RamSize.KB1, name: "cpu"), sector: 0);
        var cpu = host.Emulator.GetDeviceContext(cpuId)!;

        var selector = new MemoryArraySelectorDevice();
        byte[] first = [1, 1, 1, 1, 1, 1, 1, 1];
        byte[] second = [0xA1, 0xA2, 0xA3, 0xA4, 0xA5, 0xA6, 0xA7, 0xA8];
        selector.TryRegisterArray(7, first, "first");
        selector.TryRegisterArray(9, second, "second");
        host.Emulator.RegisterDevice(selector, "selector", sector: 1);

        var bulk = new BulkMemoryDevice(cpu, selector);
        host.Emulator.RegisterDevice(bulk, "bulk", sector: 2);

        // Sector 1 base = 0x10 (selector), sector 2 base = 0x20 (bulk).
        string program = """
            // Выбор массива с ID 9 через порты селектора (little-endian, 4 байта).
            LDI r1, 9
            LDI r2, 0x10
            OUT r1, r2
            LDI r1, 0
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            LDI r1, 1
            LDI r2, 0x11
            OUT r1, r2

            // Адрес назначения 0x100.
            LDI r1, 0x00
            LDI r2, 0x20
            OUT r1, r2
            LDI r1, 0x01
            OUT r1, r2
            LDI r1, 0
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2

            // Длина 8 байт.
            LDI r1, 8
            LDI r2, 0x21
            OUT r1, r2
            LDI r1, 0
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2

            // Запуск блочной записи.
            LDI r1, 1
            LDI r2, 0x22
            OUT r1, r2
            END
            """;

        var comp = host.Project.CompileToIR(program, 0, false, SourceLanguage.Nanasm).Build();
        Assert.True(comp.Success, string.Join("\n", comp.Errors ?? []));
        Assert.True(cpu.TryLoadProgram(comp.Program!, 0, out var err), err);

        var result = cpu.Run();
        Assert.Equal(BiosStatus.EndProgram, result.Fault.Status);

        Assert.Equal(9u, selector.SelectedId);
        Assert.Equal(BulkMemoryTransferStatus.Success, bulk.LastTransferStatus);
        Assert.Equal(8UL, bulk.BytesTransferred);
        Assert.Equal(0x100UL, bulk.TargetAddress);
        Assert.Equal(8UL, bulk.Length);

        var ram = new byte[8];
        cpu.NativeReadOnlyBuffer.CopyTo(ram, 0x100, 8);
        Assert.Equal(second, ram);
    }

    [Fact]
    public void VmProgram_SelectsArrayByNameAndTriggersBlockWrite()
    {
        using var host = HostFactory.CreateDefault();

        int cpuId = host.Emulator.RegisterDevice(DeviceSpec.Create(RamSize.KB1, name: "cpu"), sector: 0);
        var cpu = host.Emulator.GetDeviceContext(cpuId)!;

        var selector = new MemoryArraySelectorDevice();
        byte[] data = [0x11, 0x22, 0x33, 0x44];
        selector.TryRegisterArray(3, data, "tiles");
        host.Emulator.RegisterDevice(selector, "selector", sector: 1);

        var bulk = new BulkMemoryDevice(cpu, selector);
        host.Emulator.RegisterDevice(bulk, "bulk", sector: 2);

        string program = """
            // Режим выбора по имени.
            LDI r1, 1
            LDI r2, 0x12
            OUT r1, r2

            // Имя "tiles" по байтам UTF-8.
            LDI r2, 0x10
            LDI r1, 0x74
            OUT r1, r2
            LDI r1, 0x69
            OUT r1, r2
            LDI r1, 0x6C
            OUT r1, r2
            LDI r1, 0x65
            OUT r1, r2
            LDI r1, 0x73
            OUT r1, r2

            // Подтверждение выбора.
            LDI r1, 1
            LDI r2, 0x11
            OUT r1, r2

            // Адрес назначения 0x80.
            LDI r2, 0x20
            LDI r1, 0x80
            OUT r1, r2
            LDI r1, 0
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2

            // Длина 4 байта.
            LDI r2, 0x21
            LDI r1, 4
            OUT r1, r2
            LDI r1, 0
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2
            OUT r1, r2

            // Запуск.
            LDI r2, 0x22
            LDI r1, 1
            OUT r1, r2
            END
            """;

        var comp = host.Project.CompileToIR(program, 0, false, SourceLanguage.Nanasm).Build();
        Assert.True(comp.Success, string.Join("\n", comp.Errors ?? []));
        Assert.True(cpu.TryLoadProgram(comp.Program!, 0, out var err), err);

        var result = cpu.Run();
        Assert.Equal(BiosStatus.EndProgram, result.Fault.Status);

        Assert.Equal(3u, selector.SelectedId);
        Assert.Equal("tiles", selector.SelectedName);
        Assert.Equal(BulkMemoryTransferStatus.Success, bulk.LastTransferStatus);

        var ram = new byte[4];
        cpu.NativeReadOnlyBuffer.CopyTo(ram, 0x80, 4);
        Assert.Equal(data, ram);
    }

    [Fact]
    public void BlockWrite_DoesNotChangeHeapPointer()
    {
        using var host = HostFactory.CreateDefault();

        int cpuId = host.Emulator.RegisterDevice(DeviceSpec.Create(RamSize.KB1, name: "cpu"), sector: 0);
        var cpu = host.Emulator.GetDeviceContext(cpuId)!;

        var selector = new MemoryArraySelectorDevice();
        byte[] data = [1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16];
        uint arrayId = selector.RegisterArray(data);
        Assert.True(selector.TrySelect(arrayId));
        host.Emulator.RegisterDevice(selector, "selector", sector: 1);

        var bulk = new BulkMemoryDevice(cpu, selector);
        host.Emulator.RegisterDevice(bulk, "bulk", sector: 2);

        // Загрузка программы выставляет указатель кучи после её конца.
        Assert.True(cpu.TryLoadProgram(new byte[16], 0, out var err), err);
        var before = cpu.GetRegistersSnapshot();
        Assert.True(before[RegType.rHP] > 0);

        WriteValue(bulk, BulkMemoryPortLayout.TargetAddress, 0x200);
        WriteValue(bulk, BulkMemoryPortLayout.Length, 16);
        bulk.WritePort(BulkMemoryPortLayout.Trigger, 1);

        Assert.Equal(BulkMemoryTransferStatus.Success, bulk.LastTransferStatus);
        var after = cpu.GetRegistersSnapshot();
        Assert.Equal(before[RegType.rHP], after[RegType.rHP]);

        var ram = new byte[16];
        cpu.NativeReadOnlyBuffer.CopyTo(ram, 0x200, 16);
        Assert.Equal(data, ram);
    }

    // ------------------------------------------------------------------
    // Вспомогательные типы
    // ------------------------------------------------------------------

    private static void WriteValue(BulkMemoryDevice device, ulong port, ulong value)
    {
        for (int i = 0; i < BulkMemoryPortLayout.ValueBytes; i++)
            device.WritePort(port, (byte)(value >> (i * 8)));
    }

    private static void WriteSelectorId(MemoryArraySelectorDevice selector, uint id)
    {
        for (int i = 0; i < ArraySelectorPortLayout.ValueBytes; i++)
            selector.WritePort(ArraySelectorPortLayout.Data, (byte)(id >> (i * 8)));
    }

    private sealed class StubSelector(byte[]? array) : IMemoryArraySelector
    {
        public byte[]? Array { get; set; } = array;
        public bool ThrowOnRead { get; set; }

        public bool TryGetSelectedArray(out ReadOnlyMemory<byte> array)
        {
            if (ThrowOnRead)
                throw new InvalidOperationException("selector failure");

            if (Array is null)
            {
                array = default;
                return false;
            }

            array = Array;
            return true;
        }
    }

    private sealed class FakeTarget(int length) : IBulkMemoryTarget
    {
        public byte[] Memory { get; } = new byte[length];
        public ulong Length => (ulong)Memory.Length;
        public bool AcceptWrites { get; set; } = true;
        public string RejectionError { get; set; } = "rejected";

        public bool TryWrite(ulong address, ReadOnlySpan<byte> data, out string? error)
        {
            if (!AcceptWrites)
            {
                error = RejectionError;
                return false;
            }

            if (address > Length || (ulong)data.Length > Length - address)
            {
                error = "out of bounds";
                return false;
            }

            data.CopyTo(Memory.AsSpan((int)address));
            error = null;
            return true;
        }
    }

    private sealed class RecordingTarget(ulong length) : IBulkMemoryTarget
    {
        public ulong Length { get; } = length;
        public ulong LastAddress { get; private set; }
        public byte[]? LastData { get; private set; }

        public bool TryWrite(ulong address, ReadOnlySpan<byte> data, out string? error)
        {
            if (address > Length || (ulong)data.Length > Length - address)
            {
                error = "out of bounds";
                return false;
            }

            LastAddress = address;
            LastData = data.ToArray();
            error = null;
            return true;
        }
    }
}
