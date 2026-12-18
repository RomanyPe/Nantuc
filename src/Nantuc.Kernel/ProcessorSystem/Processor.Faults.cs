using Nantuc.Common;
using System.Runtime.CompilerServices;

namespace Nantuc.Kernel.ProcessorSystem;

public sealed partial class Processor
{
    // ============================================================
    // Обработка сбоев.
    // ============================================================

    [MethodImpl(MethodImplOptions.NoInlining)]
    private BiosStatus RecordFaultContext(BiosStatus s, ulong data)
    {
        _lastFaultData = data;
        return s;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private BiosStatus SetStatusNotImplementedOpCode(OpCode code)
    {
        return RecordFaultContext(BiosStatus.NotImplementedOpCode,(ulong)code);
    }

    private static bool IsTerminal(BiosStatus s) =>
        s is BiosStatus.EndProgram or BiosStatus.NotImplementedOpCode
          or BiosStatus.NotSupportedOpCode
#if ENABLE_UNSAFE_OPCODES
        or BiosStatus.UnsafeOpCodeForbidden
#endif
          or BiosStatus.HostStopped or BiosStatus.InfinityLoop;
}