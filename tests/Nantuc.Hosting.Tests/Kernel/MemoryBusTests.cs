using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.RamSystem;

namespace Nantuc.Tests.Kernel;

/// <summary>
/// Поведение TryRead/TryWrite операций <see cref="MemoryBus"/>,
/// диагностических чтений и границ нативного буфера.
/// </summary>
/// <remarks>
/// <para>Семантика после перехода на Try-паттерн:</para>
/// <list type="bullet">
///   <item><description>
///     <c>TryRead*</c>/<c>TryWrite*</c> возвращают <c>true</c> при успехе
///     и <c>false</c> при ошибке.
///   </description></item>
///   <item><description>
///     На ошибке причина и адрес сохраняются в <see cref="MemoryBus.LastStatus"/>
///     и <see cref="MemoryBus.FaultData"/>; сброс — через
///     <see cref="MemoryBus.UpdateAndReadStatus"/>.
///   </description></item>
///   <item><description>
///     На успехе поля статуса <b>не трогаются</b> (важно для горячего пути).
///   </description></item>
///   <item><description>
///     Выравнивание адреса проверяется только через
///     <see cref="System.Diagnostics.Debug.Assert"/> и является контрактом
///     вызывающего; поэтому runtime-тестов на <c>AlignmentFault</c> для
///     Try-методов больше нет.
///   </description></item>
/// </list>
/// </remarks>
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
    public void TryRead_OutOfBounds_ReturnsFalseAndSegmentationFault()
    {
        using var ram = new MemoryBus(RamSize.B64);

        bool ok = ram.TryReadInt32LE(ram.Length, out uint value);

        Assert.False(ok);
        Assert.Equal(0U, value);
        Assert.Equal(BiosStatus.SegmentationFault, ram.LastStatus);
        Assert.Equal(ram.Length, ram.FaultData);
        Assert.Equal(BiosStatus.SegmentationFault, ram.UpdateAndReadStatus());
        Assert.Equal(BiosStatus.Success, ram.UpdateAndReadStatus());
    }

    [Fact]
    public void TryRead_OutOfBounds_SameForAllSizes()
    {
        using var ram = new MemoryBus(RamSize.B64);

        Assert.False(ram.TryReadInt8LE(ram.Length, out _));
        Assert.False(ram.TryReadInt16LE(ram.Length, out _));
        Assert.False(ram.TryReadInt32LE(ram.Length, out _));
        Assert.False(ram.TryReadInt64LE(ram.Length, out _));
        Assert.Equal(BiosStatus.SegmentationFault, ram.LastStatus);
    }

    [Fact]
    public void TryRead_InBounds_ReturnsTrueAndDoesNotTouchStatus()
    {
        using var ram = new MemoryBus(RamSize.B64);

        // Сначала оставляем "грязный" статус от предыдущей ошибки.
        Assert.False(ram.TryReadInt32LE(ram.Length, out _));
        BiosStatus before = ram.LastStatus;
        ulong faultBefore = ram.FaultData;
        Assert.Equal(BiosStatus.SegmentationFault, before);

        // Успешный доступ не должен сбрасывать/менять статус.
        Assert.True(ram.TryReadInt64LE(0, out ulong value));

        Assert.Equal(0UL, value);
        Assert.Equal(before, ram.LastStatus);
        Assert.Equal(faultBefore, ram.FaultData);
    }

    [Fact]
    public void TryWrite_OutOfBounds_DoesNotThrowAndReportsSegmentationFault()
    {
        using var ram = new MemoryBus(RamSize.B64);

        bool ok = ram.TryWriteInt8LE(ram.Length, 0xAA);

        Assert.False(ok);
        Assert.Equal(BiosStatus.SegmentationFault, ram.LastStatus);
        Assert.Equal(ram.Length, ram.FaultData);
    }

    [Fact]
    public void TryWrite_OutOfBounds_SameForAllSizes()
    {
        using var ram = new MemoryBus(RamSize.B64);

        Assert.False(ram.TryWriteInt8LE(ram.Length, 0));
        Assert.False(ram.TryWriteInt16LE(ram.Length, 0));
        Assert.False(ram.TryWriteInt32LE(ram.Length, 0));
        Assert.False(ram.TryWriteInt64LE(ram.Length, 0));
        Assert.Equal(BiosStatus.SegmentationFault, ram.LastStatus);
    }

    [Fact]
    public void TryRead_TryWrite_RoundTripForAllSizes()
    {
        using var ram = new MemoryBus(RamSize.B64);

        Assert.True(ram.TryWriteInt8LE(8, 0xAB));
        Assert.True(ram.TryWriteInt16LE(16, 0x1234));
        Assert.True(ram.TryWriteInt32LE(24, 0xDEAD_BEEFU));
        Assert.True(ram.TryWriteInt64LE(32, 0xCAFE_F00D_DEAD_BEEFUL));

        Assert.True(ram.TryReadInt8LE(8, out byte b8));
        Assert.True(ram.TryReadInt16LE(16, out ushort b16));
        Assert.True(ram.TryReadInt32LE(24, out uint b32));
        Assert.True(ram.TryReadInt64LE(32, out ulong b64));

        Assert.Equal(0xAB, b8);
        Assert.Equal(0x1234, b16);
        Assert.Equal(0xDEAD_BEEFU, b32);
        Assert.Equal(0xCAFE_F00D_DEAD_BEEFUL, b64);
    }

    [Fact]
    public void TryPeek_DoesNotChangeLastStatusOrFaultData()
    {
        using var ram = new MemoryBus(RamSize.B64);

        // Грязный статус от неудачного Try-доступа.
        Assert.False(ram.TryReadInt32LE(ram.Length, out _));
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
    public void LoadProgram_CopiesBytesAtRequestedAddress()
    {
        using var ram = new MemoryBus(RamSize.B64);
        byte[] program = [0x11, 0x22, 0x33, 0x44];

        ram.LoadProgram(program, 8);

        Assert.True(ram.TryReadInt8LE(8, out byte b0));
        Assert.True(ram.TryReadInt8LE(9, out byte b1));
        Assert.True(ram.TryReadInt8LE(10, out byte b2));
        Assert.True(ram.TryReadInt8LE(11, out byte b3));

        Assert.Equal(0x11, b0);
        Assert.Equal(0x22, b1);
        Assert.Equal(0x33, b2);
        Assert.Equal(0x44, b3);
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
        Assert.True(ram.TryWriteInt64LE(0, ulong.MaxValue));

        ram.ClearMemory();

        Assert.True(ram.TryReadInt64LE(0, out ulong value));
        Assert.Equal(0UL, value);
    }

    [Fact]
    public void NativeReadOnlyView_Indexer_ReadsBytesAndValidatesBounds()
    {
        using var ram = new MemoryBus(RamSize.B64);
        Assert.True(ram.TryWriteInt8LE(3, 0xAB));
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