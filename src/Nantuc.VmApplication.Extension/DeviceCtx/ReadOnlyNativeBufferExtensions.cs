using Nantuc.Contracts;
using System.Buffers;
using System.Runtime.InteropServices;

namespace Nantuc.VmApplication.Extensions.DeviceCtx;

public static class ReadOnlyNativeBufferExtensions
{
    extension(IReadOnlyNativeBuffer buf)
    {
        // ===== Массивы =====

        public byte[] ToArray(nuint start, nuint length)
        {
            nuint bufLen = buf.Length;
            ArgumentOutOfRangeException.ThrowIfGreaterThan(start, bufLen, nameof(start));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(length, bufLen - start, nameof(length));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(length, (nuint)int.MaxValue, nameof(length));

            byte[] result = new byte[(int)length];
            buf.CopyTo(result, start, length);
            return result;
        }

        public byte[] ToArray(nuint start)
        {
            nuint end = buf.Length;
            ArgumentOutOfRangeException.ThrowIfGreaterThan(start, end, nameof(start));
            return buf.ToArray(start, end - start);
        }

        public byte[] ToArray() =>
            buf.ToArray(0, buf.Length);

        // ===== Span / Memory / byte[] =====

        public void CopyTo(Span<byte> destination, nuint start) =>
            buf.CopyTo(destination, start, (nuint)destination.Length);

        public void CopyTo(byte[] destination, int destinationIndex, nuint start, int length)
        {
            ArgumentNullException.ThrowIfNull(destination);
            ArgumentOutOfRangeException.ThrowIfNegative(destinationIndex);
            ArgumentOutOfRangeException.ThrowIfNegative(length);
            ArgumentOutOfRangeException.ThrowIfGreaterThan(length, destination.Length - destinationIndex);

            buf.CopyTo(destination.AsSpan(destinationIndex, length), start, (nuint)length);
        }

        public void CopyTo(Memory<byte> destination, nuint start) =>
            buf.CopyTo(destination.Span, start);

        // ===== Try* (без исключений) =====

        public bool TryCopyTo(Span<byte> destination, nuint start)
        {
            nuint bufLen = buf.Length;
            nuint len = (nuint)destination.Length;
            if (start > bufLen || len > bufLen - start) return false;

            buf.CopyTo(destination, start, len);
            return true;
        }

        // ===== Типизированные чтения =====

        public T Read<T>(nuint byteOffset) where T : unmanaged
        {
            Span<byte> buffer = stackalloc byte[System.Runtime.CompilerServices.Unsafe.SizeOf<T>()];
            buf.CopyTo(buffer, byteOffset, (nuint)buffer.Length);
            return MemoryMarshal.Read<T>(buffer);
        }

        public void CopyTo<T>(Span<T> destination, nuint byteOffset) where T : unmanaged
        {
            Span<byte> bytes = MemoryMarshal.AsBytes(destination);
            buf.CopyTo(bytes, byteOffset, (nuint)bytes.Length);
        }

        // ===== Поток =====

        public void CopyTo(Stream stream, nuint start, nuint length, int bufferSize = 81920)
        {
            ArgumentNullException.ThrowIfNull(stream);
            ArgumentOutOfRangeException.ThrowIfLessThan(bufferSize, 1);

            nuint bufLen = buf.Length;
            ArgumentOutOfRangeException.ThrowIfGreaterThan(start, bufLen, nameof(start));
            ArgumentOutOfRangeException.ThrowIfGreaterThan(length, bufLen - start, nameof(length));

            byte[] chunk = ArrayPool<byte>.Shared.Rent(bufferSize);
            try
            {
                nuint offset = start;
                nuint remaining = length;

                while (remaining > 0)
                {
                    int n = (int)Math.Min((nuint)chunk.Length, remaining);
                    buf.CopyTo(chunk.AsSpan(0, n), offset, (nuint)n);
                    stream.Write(chunk, 0, n);
                    offset += (nuint)n;
                    remaining -= (nuint)n;
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(chunk);
            }
        }
    }
}
