namespace Nantuc.Common;

public static class BiosStatusExtension
{
    public const int LastValueInt = (int)LastValue;
#if ENABLE_UNSAFE_OPCODES
    public const BiosStatus LastValue = BiosStatus.UnsafeOpCodeForbidden;
#else
    public const BiosStatus LastValue = BiosStatus.StackUnderflow;
#endif
    extension(BiosStatus status)
    {
        public string AsText => status switch
        {
            BiosStatus.Success => nameof(BiosStatus.Success),
            BiosStatus.SegmentationFault => nameof(BiosStatus.SegmentationFault),
            BiosStatus.AlignmentFault => nameof(BiosStatus.AlignmentFault),
            BiosStatus.EndProgram => nameof(BiosStatus.EndProgram),
            BiosStatus.HostStopped => nameof(BiosStatus.HostStopped),
            BiosStatus.NotImplementedOpCode => nameof(BiosStatus.NotImplementedOpCode),
            BiosStatus.NullDeviceInput => nameof(BiosStatus.NullDeviceInput),
            BiosStatus.NullDeviceOutput => nameof(BiosStatus.NullDeviceOutput),
            BiosStatus.InfinityLoop => nameof(BiosStatus.InfinityLoop),
            BiosStatus.DivOnZero => nameof(BiosStatus.DivOnZero),
            BiosStatus.NotSupportedOpCode => nameof(BiosStatus.NotSupportedOpCode),
            BiosStatus.StackUnderflow => nameof(BiosStatus.StackUnderflow),
#if ENABLE_UNSAFE_OPCODES
            BiosStatus.UnsafeOpCodeForbidden => nameof(BiosStatus.UnsafeOpCodeForbidden),
#endif
            _ => ((uint)status).ToString(),
        };
    }
}
