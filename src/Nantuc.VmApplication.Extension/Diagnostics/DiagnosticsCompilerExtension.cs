using Nantuc.Diagnostics;

namespace Nantuc.VmApplication.Extensions.Diagnostics;

public static class DiagnosticsCompilerExtension
{

    extension(IReadOnlyDictionary<ErrorCode, string> templates)
    {
        public void ValidateAllCodesCovered()
        {
            foreach (var c in ErrorCodeExtension.ErrorCodesValidateTable.Where(c => !templates.ContainsKey(c)))
            {
                throw new InvalidOperationException($"Missing message template for error code {c.AsText}");
            }
        }

        public bool TryValidateAllCodesCovered(out ErrorCode code)
        {
            foreach (var c in ErrorCodeExtension.ErrorCodesValidateTable.Where(c => !templates.ContainsKey(c)))
            {
                code = c;
                return false;
            }

            code = default;
            return true;
        }
    }
}
