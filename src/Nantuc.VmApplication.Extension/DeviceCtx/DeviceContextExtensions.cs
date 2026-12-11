using Nantuc.VmApplication.Emulator;

namespace Nantuc.VmApplication.Extensions.DeviceCtx;

public static class DeviceContextExtensions
{
    extension(DeviceContext ctx)
    {
        // ===== Массивы =====

        public byte[] GetRamAsNewArray(nuint start, nuint length)
        {
            ctx.ThrowIfRunning("Cannot copy the RAM of a running device");
            return ctx.NativeReadOnlyBuffer.ToArray(start, length);
        }

        public byte[] GetRamAsNewArray(nuint start)
        {
            ctx.ThrowIfRunning("Cannot copy the RAM of a running device");
            return ctx.NativeReadOnlyBuffer.ToArray(start);
        }

        public byte[] GetAllRamAsNewArray()
        {
            ctx.ThrowIfRunning("Cannot copy the RAM of a running device");
            return ctx.NativeReadOnlyBuffer.ToArray();
        }

        // ===== Span / Memory / byte[] =====

        public void CopyRamTo(Span<byte> destination, nuint start)
        {
            ctx.ThrowIfRunning("Cannot copy the RAM of a running device");
            ctx.NativeReadOnlyBuffer.CopyTo(destination, start);
        }

        public void CopyRamTo(Span<byte> destination, nuint start, nuint length)
        {
            ctx.ThrowIfRunning("Cannot copy the RAM of a running device");
            ctx.NativeReadOnlyBuffer.CopyTo(destination, start, length);
        }

        public void CopyRamTo(byte[] destination, int destinationIndex, nuint start, int length)
        {
            ctx.ThrowIfRunning("Cannot copy the RAM of a running device");
            ctx.NativeReadOnlyBuffer.CopyTo(destination, destinationIndex, start, length);
        }

        public void CopyRamTo(Memory<byte> destination, nuint start)
        {
            ctx.ThrowIfRunning("Cannot copy the RAM of a running device");
            ctx.NativeReadOnlyBuffer.CopyTo(destination, start);
        }

        // ===== Try* =====

        public bool TryCopyRamTo(Span<byte> destination, nuint start) =>
            !ctx.IsRunning && ctx.NativeReadOnlyBuffer.TryCopyTo(destination, start);

        // ===== Типизированные чтения =====

        public T ReadRam<T>(nuint byteOffset) where T : unmanaged
        {
            ctx.ThrowIfRunning("Cannot copy the RAM of a running device");
            return ctx.NativeReadOnlyBuffer.Read<T>(byteOffset);
        }

        public void CopyRamTo<T>(Span<T> destination, nuint byteOffset) where T : unmanaged
        {
            ctx.ThrowIfRunning("Cannot copy the RAM of a running device");
            ctx.NativeReadOnlyBuffer.CopyTo(destination, byteOffset);
        }

        // ===== Поток =====

        public void CopyRamTo(Stream stream, nuint start, nuint length, int bufferSize = 81920)
        {
            ctx.ThrowIfRunning("Cannot copy the RAM of a running device");
            ctx.NativeReadOnlyBuffer.CopyTo(stream, start, length, bufferSize);
        }

        private void ThrowIfRunning(string msg)
        {
            if (ctx.IsRunning) throw new InvalidOperationException(msg);
        }
    }
}
