using Nantuc.Diagnostics;

namespace Nantuc.Compiler.Asm.Parser;

public partial class AssemblerParser
{
    // ============================================================
    // Разбиение исходника на строки, обработка комментариев и секций.
    // ============================================================
    private void ProcessLines(string code)
    {
        foreach (string line in SplitStatements(code))
        {
            if (line.StartsWith('.'))
            {
                if (ProcessSectionDirective(line)) continue;

                if (_inDataSection && TryProcessDataDirective(line, out string? err))
                {
                    if (err != null)
                        _asm.ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction,
                            DiagnosticData.Of(err));
                    continue;
                }
            }

            if (_inDataSection) { ProcessDataLine(line); continue; }

            ProcessCodeLine(line);
        }

        if (_pendingLabel != null)
            _asm.ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction,
                DiagnosticData.Of($"Label '{_pendingLabel}' has no data"));
    }

    private static IEnumerable<string> SplitStatements(string code)
        => new StatementScanner(code).Scan();

    private bool ProcessSectionDirective(string line)
    {
        string? section = GetSectionDirective(line);
        if (section == "data")
        {
            if (!_allowDataSection)
                _asm.ErrorReporter.Throw(ErrorCode.NotSupported,
                    DiagnosticData.Of(".data section is not allowed in this context (inline Asm)"));
            _inDataSection = true;
            return true;
        }
        if (section == "text")
        {
            _inDataSection = false;
            return true;
        }
        return false;
    }

    private void ProcessDataLine(string line)
    {
        // "label:" или "label: rest"
        if (line.EndsWith(':'))
        {
            if (_pendingLabel != null)
                _asm.ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction,
                    DiagnosticData.Of($"Label '{_pendingLabel}' has no data before next label"));
            _pendingLabel = line[..^1].Trim();
            return;
        }

        if (line.Contains(':'))
        {
            var parts = line.Split([':'], 2);
            string label = parts[0].Trim();
            string rest = parts[1].Trim();

            if (_pendingLabel != null)
                _asm.ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction,
                    DiagnosticData.Of($"Label '{_pendingLabel}' has no data"));
            _pendingLabel = label;

            if (!string.IsNullOrEmpty(rest))
            {
                if (!TryProcessDataDirective(rest, out string? e))
                    _asm.ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction, 
                        DiagnosticData.Of(rest));
                if (e != null)
                    _asm.ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction, 
                        DiagnosticData.Of(e));
            }
            return;
        }

        if (TryProcessDataDirective(line, out string? err))
        {
            if (err != null)
                _asm.ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction,
                    DiagnosticData.Of(err));
            return;
        }
        _asm.ErrorReporter.Throw(ErrorCode.Asm_InvalidInstruction,
            DiagnosticData.Of(line));
    }

    private void ProcessCodeLine(string line)
    {
        if (line.EndsWith(':'))
        {
            _asm.MarkLabel(line[..^1].Trim());
            return;
        }

        if (line.Contains(':'))
        {
            var parts = line.Split([':'], 2);
            _asm.MarkLabel(parts[0].Trim());
            string rest = parts[1].Trim();
            if (!string.IsNullOrEmpty(rest)) ParseInstruction(rest);
            return;
        }

        ParseInstruction(line);
    }

    private static string? GetSectionDirective(string line)
    {
        string lower = line.Trim().ToLowerInvariant();
        if (lower is ".data" or ".bss" or ".section .data" or ".section .bss") return "data";
        if (lower is ".text" or ".code" or ".section .text" or ".section .code") return "text";
        return null;
    }

    /// <summary>Нормализует "LOAD . S8" -> "LOAD.S8". Аллоцирует только при наличии " . ".</summary>
    private static string NormalizeSizeExtension(string instruction)
    {
        int dot = instruction.IndexOf('.');
        if (dot < 0) return instruction;

        bool hasSpaceBefore = dot > 0 && char.IsWhiteSpace(instruction[dot - 1]);
        bool hasSpaceAfter = dot + 1 < instruction.Length && char.IsWhiteSpace(instruction[dot + 1]);
        if (!hasSpaceBefore && !hasSpaceAfter) return instruction;

        return GetRexExtensionAsm().Replace(instruction, "$1.$2");
    }

    private void FlushPendingData()
    {
        if (_pendingData.Count == 0) return;
        foreach (var item in _pendingData)
            _asm.EmitData(item.Label ?? "", item.Data, item.Relocations);
        _pendingData.Clear();
    }

    /// <summary>
    /// Однопроходный сканер инструкций: учитывает строковые/символьные литералы,
    /// комментарии <c>//</c> и разделители <c>;</c>/перевод строки.
    /// </summary>
    private sealed class StatementScanner(string code)
    {
        private readonly string _code = code;
        private readonly List<string> _statements = [];
        private int _start;
        private char _quoteChar; // '\0' - вне кавычек, '"' или '\'' - внутри литерала

        public IEnumerable<string> Scan()
        {
            for (int i = 0; i < _code.Length; i++)
            {
                char c = _code[i];

                if (_quoteChar != '\0')
                {
                    ScanQuoted(c, ref i);
                    continue;
                }

                // Вход в строковый или символьный литерал
                if (c == '"' || c == '\'')
                {
                    _quoteChar = c;
                    continue;
                }

                // Однострочный комментарий '//' вне кавычек
                if (c == '/' && i + 1 < _code.Length && _code[i + 1] == '/')
                {
                    AddStatement(_start, i);
                    int nl = _code.IndexOf('\n', i + 2);
                    if (nl < 0)
                    {
                        _start = _code.Length; // Комментарий до самого конца файла
                        break;
                    }
                    i = nl;
                    _start = nl + 1;
                    continue;
                }

                // Разделитель инструкций вне кавычек
                if (c == '\n' || c == ';')
                {
                    AddStatement(_start, i);
                    _start = i + 1;
                }
            }

            AddStatement(_start, _code.Length);
            return _statements;
        }

        private void ScanQuoted(char c, ref int i)
        {
            // Пропускаем экранированный символ (например, \" или \\)
            if (c == '\\' && i + 1 < _code.Length)
            {
                i++;
                return;
            }
            // Закрытие кавычки
            if (c == _quoteChar)
            {
                _quoteChar = '\0';
                return;
            }
            // Если внутри кавычек встретился перевод строки - сбрасываем состояние,
            // чтобы незакрытая кавычка не сломала парсинг следующих строк
            if (c == '\n')
            {
                AddStatement(_start, i);
                _start = i + 1;
                _quoteChar = '\0';
            }
        }

        private void AddStatement(int start, int end)
        {
            string statement = _code[start..end].Trim();
            if (statement.Length > 0)
                _statements.Add(statement);
        }
    }
}
