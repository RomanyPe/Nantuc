using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.Lexer;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C.Parser;

// ============================================================
// Препроцессор на уровне токенов.
//
// Поддерживаются:
//   - #define NAME [тело] и #define NAME(a, b) тело (object-like / function-like);
//   - #undef NAME;
//   - #if / #elif / #else / #endif, #ifdef / #ifndef, оператор defined;
//   - #include (как и раньше, путь попадает в ProgramNode.IncludesList);
//   - #pragma - распознаётся и сохраняется в ProgramNode.Pragmas (задел на будущее);
//   - пустая директива '#' (null directive).
//
// Директивы обрабатываются до разбора грамматики: неактивные ветви
// отбрасываются, активные токены раскрываются и попадают в парсер.
// ============================================================
public partial class Parser
{
    private const int MaxMacroExpansionTokens = 1_000_000;

    private readonly Dictionary<string, MacroDefinition> _macros = new(StringComparer.Ordinal);

    private sealed class MacroDefinition(
        string name,
        bool isFunctionLike,
        List<string> parameters,
        List<Token> body)
    {
        public string Name { get; } = name;
        public bool IsFunctionLike { get; } = isFunctionLike;
        public List<string> Parameters { get; } = parameters;
        public List<Token> Body { get; } = body;
    }

    private sealed class ConditionalFrame(
        Token opener,
        string directive,
        bool parentActive,
        bool currentActive)
    {
        public Token Opener { get; } = opener;
        public string Directive { get; } = directive;
        public bool ParentActive { get; } = parentActive;
        public bool BranchTaken { get; set; } = currentActive;
        public bool CurrentActive { get; set; } = currentActive;
        public bool SeenElse { get; set; }
        public bool IsActive => ParentActive && CurrentActive;
    }

    private sealed class ExpansionToken(Token token, HashSet<string> hidden)
    {
        public Token Token { get; } = token;
        public HashSet<string> Hidden { get; } = hidden;
    }

    private void Preprocess(ProgramNode program)
    {
        if (_tokens.Count == 0) return;

        var output = new List<Token>(_tokens.Count);
        var activeTokens = new List<Token>();
        var conditionals = new List<ConditionalFrame>();
        bool isActive = true;

        int lastIndex = _tokens[^1].Type == TokenType.EOF ? _tokens.Count - 1 : _tokens.Count;
        int i = 0;
        while (i < lastIndex)
        {
            if (!IsDirectiveStart(i))
            {
                if (isActive) activeTokens.Add(_tokens[i]);
                i++;
                continue;
            }

            // Директива завершает накопленный фрагмент: макросы в нём
            // раскрываются с тем состоянием #define/#undef, которое было до директивы.
            FlushActiveTokens(output, activeTokens);

            Token hash = _tokens[i];
            int end = FindDirectiveLineEnd(i);
            int nameIndex = i + 1;
            if (nameIndex >= end)
            {
                i = end;                                        // null directive: '#'
                continue;
            }

            Token nameToken = _tokens[nameIndex];
            if (nameToken.Type is not (TokenType.Identifier or TokenType.Keyword))
            {
                if (isActive)
                    ThrowInvalidDirectiveSyntax(hash, nameToken.Value, "expected directive name");
                i = end;
                continue;
            }

            var args = new List<Token>(Math.Max(0, end - nameIndex - 1));
            for (int j = nameIndex + 1; j < end; j++)
                args.Add(_tokens[j]);

            isActive = ProcessDirective(program, conditionals, isActive, hash, nameToken, args);
            i = end;
        }

        FlushActiveTokens(output, activeTokens);

        if (conditionals.Count > 0)
        {
            ConditionalFrame unclosed = conditionals[^1];
            _erRep.CurrentSourceSpan = unclosed.Opener.SourceSpan;
            _erRep.Throw(ErrorCode.Parser_UnclosedDirective,
                DiagnosticData.Of(_fileName),
                DiagnosticData.Of(unclosed.Directive),
                DiagnosticData.Of(unclosed.Opener.Line),
                DiagnosticData.Of(unclosed.Opener.Column));
        }

        if (_tokens[^1].Type == TokenType.EOF)
            output.Add(_tokens[^1]);

        _tokens = output;
        _position = 0;
    }

    private bool IsDirectiveStart(int index)
    {
        Token token = _tokens[index];
        if (token.Type != TokenType.Operator || token.Value != "#") return false;
        // В C директива должна быть первым токеном строки (пробелы и комментарии уже отброшены лексером).
        return index == 0 || _tokens[index - 1].Line != token.Line;
    }

    private int FindDirectiveLineEnd(int hashIndex)
    {
        int line = _tokens[hashIndex].Line;
        int end = hashIndex + 1;
        while (end < _tokens.Count
               && _tokens[end].Type != TokenType.EOF
               && _tokens[end].Line == line)
        {
            end++;
        }

        return end;
    }

    private void FlushActiveTokens(List<Token> output, List<Token> activeTokens)
    {
        if (activeTokens.Count == 0) return;
        output.AddRange(ExpandMacroTokens(activeTokens));
        activeTokens.Clear();
    }

    private bool ProcessDirective(
        ProgramNode program,
        List<ConditionalFrame> conditionals,
        bool isActive,
        Token hash,
        Token nameToken,
        List<Token> args)
    {
        string directive = nameToken.Value;
        switch (directive)
        {
            case "if":
            {
                bool parentActive = isActive;
                bool condition = parentActive && EvaluateCondition(args, hash, directive) != 0;
                var frame = new ConditionalFrame(hash, directive, parentActive, condition);
                conditionals.Add(frame);
                return frame.IsActive;
            }

            case "ifdef":
            case "ifndef":
            {
                bool parentActive = isActive;
                string? macroName = ReadMacroNameForIfDef(args, hash, directive, parentActive);
                bool isDefined = macroName is not null && _macros.ContainsKey(macroName);
                bool condition = directive == "ifdef" ? isDefined : !isDefined;
                var frame = new ConditionalFrame(hash, directive, parentActive, condition);
                conditionals.Add(frame);
                return frame.IsActive;
            }

            case "elif":
            {
                if (conditionals.Count == 0)
                    ThrowUnexpectedDirective(hash, directive);

                ConditionalFrame frame = conditionals[^1];
                if (frame.SeenElse)
                    ThrowDuplicateElse(hash, directive);

                bool condition = false;
                if (frame.ParentActive && !frame.BranchTaken)
                    condition = EvaluateCondition(args, hash, directive) != 0;

                frame.CurrentActive = condition;
                if (condition) frame.BranchTaken = true;
                return frame.IsActive;
            }

            case "else":
            {
                if (conditionals.Count == 0)
                    ThrowUnexpectedDirective(hash, directive);

                ConditionalFrame frame = conditionals[^1];
                if (frame.SeenElse)
                    ThrowDuplicateElse(hash, directive);
                if (frame.ParentActive && args.Count > 0)
                    ThrowInvalidDirectiveSyntax(hash, directive, $"unexpected token '{args[0].Value}'");

                frame.SeenElse = true;
                frame.CurrentActive = frame.ParentActive && !frame.BranchTaken;
                if (frame.CurrentActive) frame.BranchTaken = true;
                return frame.IsActive;
            }

            case "endif":
            {
                if (conditionals.Count == 0)
                    ThrowUnexpectedDirective(hash, directive);

                ConditionalFrame frame = conditionals[^1];
                if (frame.ParentActive && args.Count > 0)
                    ThrowInvalidDirectiveSyntax(hash, directive, $"unexpected token '{args[0].Value}'");

                conditionals.RemoveAt(conditionals.Count - 1);
                return conditionals.Count == 0 || conditionals[^1].IsActive;
            }
        }

        // В неактивной ветви остальные директивы (включая define/undef/include)
        // не выполняются и не диагностируются — как в C.
        if (!isActive) return false;

        switch (directive)
        {
            case "define":
                DefineMacro(hash, args);
                break;

            case "undef":
                UndefineMacro(hash, args);
                break;

            case "include":
                ParseIncludeArguments(program, hash, args);
                break;

            case "pragma":
                ParsePragmaArguments(program, hash, args);
                break;

            default:
                _erRep.CurrentSourceSpan = hash.SourceSpan;
                _erRep.Throw(ErrorCode.Parser_UnknownDirective,
                    DiagnosticData.Of(_fileName),
                    DiagnosticData.Of(directive));
                break;
        }

        return isActive;
    }

    private string? ReadMacroNameForIfDef(List<Token> args, Token hash, string directive, bool strict)
    {
        if (args.Count == 0 || args[0].Type != TokenType.Identifier)
        {
            if (strict)
            {
                string detail = args.Count == 0
                    ? "expected macro name"
                    : $"expected macro name, got '{args[0].Value}'";
                ThrowInvalidDirectiveSyntax(hash, directive, detail);
            }

            return null;
        }

        if (strict && args.Count > 1)
            ThrowInvalidDirectiveSyntax(hash, directive, $"unexpected token '{args[1].Value}' after macro name");

        return args[0].Value;
    }

    private void DefineMacro(Token hash, List<Token> args)
    {
        if (args.Count == 0 || args[0].Type != TokenType.Identifier)
        {
            string detail = args.Count == 0
                ? "expected macro name"
                : $"expected macro name, got '{args[0].Value}'";
            ThrowInvalidDirectiveSyntax(hash, "define", detail);
        }

        Token nameToken = args[0];
        int pos = 1;
        bool isFunctionLike = false;
        var parameters = new List<string>();

        if (pos < args.Count
            && args[pos].Type == TokenType.Punctuation
            && args[pos].Value == "("
            && IsAdjacent(nameToken, args[pos]))
        {
            isFunctionLike = true;
            pos++;
            if (pos < args.Count
                && args[pos].Type == TokenType.Punctuation
                && args[pos].Value == ")")
            {
                pos++;
            }
            else
            {
                while (true)
                {
                    if (pos >= args.Count)
                        ThrowInvalidDirectiveSyntax(hash, "define", "unterminated macro parameter list");

                    if (args[pos].Type == TokenType.Punctuation && args[pos].Value == ".")
                        ThrowInvalidDirectiveSyntax(hash, "define", "variadic macros are not supported");

                    if (args[pos].Type != TokenType.Identifier)
                        ThrowInvalidDirectiveSyntax(hash, "define", $"expected parameter name, got '{args[pos].Value}'");

                    string parameter = args[pos].Value;
                    if (parameters.Contains(parameter, StringComparer.Ordinal))
                        ThrowInvalidDirectiveSyntax(hash, "define", $"duplicate macro parameter '{parameter}'");
                    parameters.Add(parameter);
                    pos++;

                    if (pos >= args.Count)
                        ThrowInvalidDirectiveSyntax(hash, "define", "unterminated macro parameter list");

                    if (args[pos].Type == TokenType.Punctuation && args[pos].Value == ",")
                    {
                        pos++;
                        continue;
                    }

                    if (args[pos].Type == TokenType.Punctuation && args[pos].Value == ")")
                    {
                        pos++;
                        break;
                    }

                    ThrowInvalidDirectiveSyntax(hash, "define", $"expected ',' or ')', got '{args[pos].Value}'");
                }
            }
        }

        var body = new List<Token>(args.Count - pos);
        for (int j = pos; j < args.Count; j++)
            body.Add(args[j]);

        _macros[nameToken.Value] = new MacroDefinition(nameToken.Value, isFunctionLike, parameters, body);
    }

    private void UndefineMacro(Token hash, List<Token> args)
    {
        if (args.Count == 0 || args[0].Type != TokenType.Identifier)
            ThrowInvalidDirectiveSyntax(hash, "undef", "expected macro name");

        if (args.Count > 1)
            ThrowInvalidDirectiveSyntax(hash, "undef", $"unexpected token '{args[1].Value}' after macro name");

        // #undef неопределённого макроса - no-op, как в C.
        _macros.Remove(args[0].Value);
    }

    private void ParseIncludeArguments(ProgramNode program, Token hash, List<Token> args)
    {
        // Путь include тоже может быть задан макросом: #define HEADER "lib.nc"
        List<Token> expanded = ExpandMacroTokens(args);
        if (expanded.Count == 0 || expanded[0].Type != TokenType.String)
        {
            Token? token = expanded.Count > 0 ? expanded[0] : null;
            _erRep.CurrentSourceSpan = token?.SourceSpan ?? hash.SourceSpan;
            _erRep.Throw(ErrorCode.Parser_ExpectedToken,
                DiagnosticData.Of(_fileName),
                DiagnosticData.Of(TokenType.String.AsText),
                DiagnosticData.Of(token?.Value ?? "EOF"),
                DiagnosticData.Of(token?.Line ?? hash.Line),
                DiagnosticData.Of(token?.Column ?? hash.Column));
        }

        program.IncludesList.Add(expanded[0].Value.Trim('"'));
    }

    private static void ParsePragmaArguments(ProgramNode program, Token hash, List<Token> args)
    {
        // Задел: синтаксис #pragma распознаётся и сохраняется, но конкретные
        // прагмы пока не обрабатываются (неизвестная прагма игнорируется).
        if (args.Count == 0)
        {
            program.Pragmas.Add(new PragmaDirective("", "", hash.Line, hash.Column)
            {
                SourceSpan = hash.SourceSpan,
            });
            return;
        }

        string name = args[0].Value;
        string arguments = args.Count > 1
            ? string.Join(" ", args.Skip(1).Select(t => t.Value))
            : "";
        program.Pragmas.Add(new PragmaDirective(name, arguments, hash.Line, hash.Column)
        {
            SourceSpan = hash.SourceSpan,
        });
    }

    private static bool IsAdjacent(Token left, Token right)
        => left.Line == right.Line && right.Column == left.Column + left.Value.Length;

    // ---------- Раскрытие макросов ----------

    private List<Token> ExpandMacroTokens(List<Token> tokens)
    {
        var work = new List<ExpansionToken>(tokens.Count);
        foreach (Token token in tokens)
            work.Add(new ExpansionToken(token, []));

        int i = 0;
        while (i < work.Count)
        {
            ExpansionToken current = work[i];
            Token token = current.Token;
            if (token.Type != TokenType.Identifier
                || current.Hidden.Contains(token.Value)
                || !_macros.TryGetValue(token.Value, out MacroDefinition? macro))
            {
                i++;
                continue;
            }

            if (macro.IsFunctionLike)
            {
                if (i + 1 >= work.Count || work[i + 1].Token.Value != "(")
                {
                    i++;
                    continue;
                }

                int close = FindMatchingParen(work, i + 1);
                if (close < 0)
                {
                    i++;
                    continue;
                }

                List<List<Token>> arguments = SplitMacroArguments(work, i + 2, close);
                // C: вызов F() макроса с одним параметром передаёт один пустой аргумент.
                if (arguments.Count == 0 && macro.Parameters.Count == 1)
                    arguments.Add([]);

                if (arguments.Count != macro.Parameters.Count)
                {
                    _erRep.CurrentSourceSpan = token.SourceSpan;
                    _erRep.Throw(ErrorCode.Parser_MacroArgumentCountMismatch,
                        DiagnosticData.Of(_fileName),
                        DiagnosticData.Of(macro.Name),
                        DiagnosticData.Of(macro.Parameters.Count),
                        DiagnosticData.Of(arguments.Count),
                        DiagnosticData.Of(token.Line),
                        DiagnosticData.Of(token.Column));
                }

                var expandedArguments = new List<List<Token>>(arguments.Count);
                foreach (List<Token> argument in arguments)
                    expandedArguments.Add(ExpandMacroTokens(argument));

                List<Token> replacement = SubstituteMacroParameters(macro, expandedArguments, token);
                var hidden = new HashSet<string>(current.Hidden) { macro.Name };
                var replacementTokens = new List<ExpansionToken>(replacement.Count);
                foreach (Token replacementToken in replacement)
                    replacementTokens.Add(new ExpansionToken(replacementToken, hidden));

                work.RemoveRange(i, close - i + 1);
                work.InsertRange(i, replacementTokens);
                EnsureExpansionLimit(work.Count, token);
                continue;
            }

            var objectHidden = new HashSet<string>(current.Hidden) { macro.Name };
            var objectReplacement = new List<ExpansionToken>(macro.Body.Count);
            foreach (Token bodyToken in macro.Body)
                objectReplacement.Add(new ExpansionToken(CloneTokenAt(bodyToken, token), objectHidden));

            work.RemoveAt(i);
            work.InsertRange(i, objectReplacement);
            EnsureExpansionLimit(work.Count, token);
        }

        var result = new List<Token>(work.Count);
        foreach (ExpansionToken expansionToken in work)
            result.Add(expansionToken.Token);
        return result;
    }

    private void EnsureExpansionLimit(int tokenCount, Token token)
    {
        if (tokenCount <= MaxMacroExpansionTokens) return;
        _erRep.CurrentSourceSpan = token.SourceSpan;
        _erRep.Throw(ErrorCode.Parser_MacroExpansionTooDeep,
            DiagnosticData.Of(_fileName),
            DiagnosticData.Of(MaxMacroExpansionTokens),
            DiagnosticData.Of(token.Line),
            DiagnosticData.Of(token.Column));
    }

    private static int FindMatchingParen(List<ExpansionToken> work, int openIndex)
    {
        int depth = 0;
        for (int j = openIndex; j < work.Count; j++)
        {
            Token token = work[j].Token;
            if (token.Type != TokenType.Punctuation) continue;
            if (token.Value == "(") depth++;
            else if (token.Value == ")")
            {
                depth--;
                if (depth == 0) return j;
            }
        }

        return -1;
    }

    private static List<List<Token>> SplitMacroArguments(List<ExpansionToken> work, int start, int end)
    {
        var arguments = new List<List<Token>>();
        if (start >= end) return arguments;

        var current = new List<Token>();
        int depth = 0;
        for (int j = start; j < end; j++)
        {
            Token token = work[j].Token;
            if (token.Type == TokenType.Punctuation)
            {
                if (token.Value == "(") depth++;
                else if (token.Value == ")") depth--;
                else if (token.Value == "," && depth == 0)
                {
                    arguments.Add(current);
                    current = [];
                    continue;
                }
            }

            current.Add(token);
        }

        arguments.Add(current);
        return arguments;
    }

    private static List<Token> SubstituteMacroParameters(
        MacroDefinition macro,
        List<List<Token>> arguments,
        Token invocation)
    {
        var result = new List<Token>(macro.Body.Count);
        foreach (Token bodyToken in macro.Body)
        {
            if (bodyToken.Type == TokenType.Identifier)
            {
                int parameterIndex = macro.Parameters.IndexOf(bodyToken.Value);
                if (parameterIndex >= 0)
                {
                    result.AddRange(arguments[parameterIndex]);
                    continue;
                }
            }

            result.Add(CloneTokenAt(bodyToken, invocation));
        }

        return result;
    }

    private static Token CloneTokenAt(Token token, Token location)
        => new(
            token.Type,
            token.Value,
            location.Line,
            location.Column,
            location.FileName,
            location.Offset,
            token.Value.Length,
            location.Line,
            location.Column + token.Value.Length);

    private void ThrowInvalidDirectiveSyntax(Token hash, string directive, string detail)
    {
        _erRep.CurrentSourceSpan = hash.SourceSpan;
        _erRep.Throw(ErrorCode.Parser_InvalidDirectiveSyntax,
            DiagnosticData.Of(_fileName),
            DiagnosticData.Of(directive),
            DiagnosticData.Of(hash.Line),
            DiagnosticData.Of(hash.Column),
            DiagnosticData.Of(detail));
    }

    private void ThrowUnexpectedDirective(Token hash, string directive)
    {
        _erRep.CurrentSourceSpan = hash.SourceSpan;
        _erRep.Throw(ErrorCode.Parser_UnexpectedDirective,
            DiagnosticData.Of(_fileName),
            DiagnosticData.Of(directive),
            DiagnosticData.Of(hash.Line),
            DiagnosticData.Of(hash.Column));
    }

    private void ThrowDuplicateElse(Token hash, string directive)
    {
        _erRep.CurrentSourceSpan = hash.SourceSpan;
        _erRep.Throw(ErrorCode.Parser_DuplicateElse,
            DiagnosticData.Of(_fileName),
            DiagnosticData.Of(directive),
            DiagnosticData.Of(hash.Line),
            DiagnosticData.Of(hash.Column));
    }
}
