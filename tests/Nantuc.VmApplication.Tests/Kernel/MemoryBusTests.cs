using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.RamSystem;

namespace Nantuc.Tests.Kernel;

/// <summary>
/// Поведение проверяемых операций <see cref="MemoryBus"/>, диагностических
/// чтений и границ нативного буфера.
/// </summary>
public class MemoryBusTests
{
    [Fact]
    public void Length_MatchesRequestedRamSize()
    {
        using var ram = new MemoryBus(RamSize.B64);

        Assert.Equal(RamSize.B64.Bytes, ram.Length);
        Assert.Equal(RamSize.B64.Bytes, (ulong)ram.NativeReadOnlyBuffer.Length);
    }

    [Fact]
    public void CheckedRead_OutOfBounds_ReturnsZeroAndSegmentationFault()
    {
        using var ram = new MemoryBus(RamSize.B64);

        uint value = ram.ReadInt32LE(ram.Length);

        Assert.Equal(0U, value);
        Assert.Equal(BiosStatus.SegmentationFault, ram.LastStatus);
        Assert.Equal(ram.Length, ram.FaultData);
        Assert.Equal(BiosStatus.SegmentationFault, ram.UpdateAndReadStatus());
        Assert.Equal(BiosStatus.Success, ram.UpdateAndReadStatus());
    }

    [Fact]
    public void CheckedRead_Misaligned_ReturnsZeroAndAlignmentFault()
    {
        using var ram = new MemoryBus(RamSize.B64);

        ushort value = ram.ReadInt16LE(1);

        Assert.Equal((ushort)0, value);
        Assert.Equal(BiosStatus.AlignmentFault, ram.LastStatus);
        Assert.Equal(1UL, ram.FaultData);
    }

    [Fact]
    public void CheckedWrite_Misaligned_DoesNotThrowAndReportsAlignmentFault()
    {
        using var ram = new MemoryBus(RamSize.B64);

        ram.WriteInt64LE(4, 0xDEAD_BEEF);

        Assert.Equal(BiosStatus.AlignmentFault, ram.LastStatus);
        Assert.Equal(4UL, ram.FaultData);
        Assert.Equal(0, ram.ReadInt8LE(4));
    }

    [Fact]
    public void CheckedWrite_OutOfBounds_DoesNotThrowAndReportsSegmentationFault()
    {
        using var ram = new MemoryBus(RamSize.B64);

        ram.WriteInt8LE(ram.Length, 0xAA);

        Assert.Equal(BiosStatus.SegmentationFault, ram.LastStatus);
        Assert.Equal(ram.Length, ram.FaultData);
    }

    [Fact]
    public void TryPeek_DoesNotChangeLastStatusOrFaultData()
    {
        using var ram = new MemoryBus(RamSize.B64);
        _ = ram.ReadInt16LE(1);
        BiosStatus before = ram.LastStatus;
        ulong faultBefore = ram.FaultData;

        BiosStatus peekStatus = ram.TryPeekInt32LE(0, out uint value);

        Assert.Equal(BiosStatus.Success, peekStatus);
        Assert.Equal(0U, value);
        Assert.Equal(before, ram.LastStatus);
        Assert.Equal(faultBefore, ram.FaultData);
    }

    [Fact]
    public void TryPeek_OutOfBounds_ReturnsFaultWithoutTouchingStatus()
    {
        using var ram = new MemoryBus(RamSize.B64);

        BiosStatus status = ram.TryPeekInt32LE(ram.Length, out _);

        Assert.Equal(BiosStatus.SegmentationFault, status);
        Assert.Equal(BiosStatus.Success, ram.LastStatus);
    }

    [Fact]
    public void TryPeek_Misaligned_ReturnsAlignmentFault()
    {
        using var ram = new MemoryBus(RamSize.B64);

        Assert.Equal(BiosStatus.AlignmentFault, ram.TryPeekInt32LE(2, out _));
        Assert.Equal(BiosStatus.AlignmentFault, ram.TryPeekInt64LE(4, out _));
    }

    [Fact]
    public void LoadProgram_CopiesBytesAtRequestedAddress()
    {
        using var ram = new MemoryBus(RamSize.B64);
        byte[] program = [0x11, 0x22, 0x33, 0x44];

        ram.LoadProgram(program, 8);

        Assert.Equal(0x11, ram.ReadInt8LE(8));
        Assert.Equal(0x22, ram.ReadInt8LE(9));
        Assert.Equal(0x33, ram.ReadInt8LE(10));
        Assert.Equal(0x44, ram.ReadInt8LE(11));
        Assert.Equal(BiosStatus.Success, ram.LastStatus);
    }

    [Fact]
    public void LoadProgram_OutOfBounds_Throws()
    {
        using var ram = new MemoryBus(RamSize.B64);
        byte[] program = new byte[9];

        Assert.Throws<ArgumentOutOfRangeException>(
            () => ram.LoadProgram(program, ram.Length - 8));
    }

    [Fact]
    public void ClearMemory_ZeroesAllBytes()
    {
        using var ram = new MemoryBus(RamSize.B64);
        ram.WriteInt64LE(0, ulong.MaxValue);

        ram.ClearMemory();

        Assert.Equal(0UL, ram.ReadInt64LE(0));
        Assert.Equal(BiosStatus.Success, ram.LastStatus);
    }

    [Fact]
    public void NativeReadOnlyView_Indexer_ReadsBytesAndValidatesBounds()
    {
        using var ram = new MemoryBus(RamSize.B64);
        ram.WriteInt8LE(3, 0xAB);
        IReadOnlyNativeBuffer view = ram.NativeReadOnlyBuffer;

        Assert.Equal(0xAB, view[3]);
        Assert.Throws<ArgumentOutOfRangeException>(() => view[(nuint)RamSize.B64.Bytes]);
    }

    [Fact]
    public void NativeReadOnlyView_AfterDispose_ThrowsObjectDisposedOnLengthAndIndexer()
    {
        var ram = new MemoryBus(RamSize.B64);
        IReadOnlyNativeBuffer view = ram.NativeReadOnlyBuffer;

        ram.Dispose();

        Assert.Throws<ObjectDisposedException>(() => view.Length);
        Assert.Throws<ObjectDisposedException>(() => view[0]);
    }
}
