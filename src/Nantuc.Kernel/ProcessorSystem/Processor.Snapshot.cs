using Nantuc.Common;
using static Nantuc.Common.InstructionDecoder;

namespace Nantuc.Kernel.ProcessorSystem;

public sealed partial class Processor
{
    // ============================================================
    // Снимок состояния для внешних наблюдателей.
    // ============================================================

    public ProcessorSnapshot CurrentProcessorSnapshot
    {
        get
        {
            Span<ulong> arr = stackalloc ulong[32];
            CopyRegisters(arr);

            ulong ip = _registers[RegType.rIP.Int()];

            var fetchStatus = _ram.TryPeekInt32LE(ip, out uint inst);
            if (fetchStatus != BiosStatus.Success)
            {
                return new(arr, _isRunning, _isSleeping, inst, ip, fetchStatus);
            }

            ulong data = 0;
            var op = GetOpCode(inst);
            if (op <= OpCodeExtension.LastValue && HasNeed64IntData(op))
            {
                ulong dataIp = ip.AlignUp(8UL);
                fetchStatus = _ram.TryPeekInt64LE(dataIp, out data);
                if (fetchStatus != BiosStatus.Success)
                {
                    return new(arr, _isRunning, _isSleeping, inst, dataIp, fetchStatus);
                }
            }

            return new(arr, _isRunning, _isSleeping, inst, data, BiosStatus.Success);
        }
    }

}