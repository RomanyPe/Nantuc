using Nantuc.Common;
using Nantuc.Contracts;
using Nantuc.Kernel.Managers;
using Nantuc.VmApplication.Emulator;
using Nantuc.VmApplication.Extensions.DeviceCtx;
using Nantuc.VmApplication.Unsafe;
using System.Diagnostics.CodeAnalysis;

namespace Nantuc.VmApplication.Extensions.AsyncDeviceExtensions;

public static class AsyncDeviceExtension
{
    extension(VmEmulator vm)
    {
        public bool TryGetAsyncDeviceContext(int id, [NotNullWhen(true)] out AsyncDeviceContext? ctx)
        {
            ctx = vm.GetRawManagerDevices()
                .TryGetDevice<AsyncDevice>(id, out var device) 
                
                ? new AsyncDeviceContext(device) 
                : null;
            return ctx != null;
        }

        public AsyncDeviceContext? GetAsyncDeviceContext(int id)
        {
            return vm.GetRawManagerDevices()
                    .TryGetDevice<AsyncDevice>(id, out var device)
                ? new AsyncDeviceContext(device)
                : null;
        }

        public int RegisterAsyncDevice(DeviceSpec spec, uint sector)
        {
            var device = vm.GetRawManagerDevices()
                .CreateAsyncDevice(spec.RamSize, spec.ProcessorFaultPolicy);
            return vm.RegisterDevice(device, spec.Name, sector);
        }

        public IdState TryRegisterAsyncDevice(DeviceSpec spec,
            uint sector, out int id)
        {
            var device = vm.GetRawManagerDevices()
                .CreateAsyncDevice(spec.RamSize, spec.ProcessorFaultPolicy);

            return vm.TryRegisterDevice(device, spec.Name, sector, out id);
        }
    }

    extension(ManagerDevices md) 
    {
        public AsyncDevice CreateAsyncDevice(
            RamSize size, 
            IProcessorPolicy processorFaultPolicy)
        {
            return new AsyncDevice(md.PortBus, size, processorFaultPolicy);
        }
    }

    extension(AsyncDeviceContext ctx)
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
