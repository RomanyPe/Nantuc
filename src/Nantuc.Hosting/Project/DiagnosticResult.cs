using Nantuc.Diagnostics;

namespace Nantuc.Hosting.Project;

public readonly record struct DiagnosticResult(string Message, ErrorCode ErrorCode)
{
    public override string ToString() => $"[{(int)ErrorCode}] {Message}";
}