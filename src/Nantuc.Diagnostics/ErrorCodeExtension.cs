using System.Collections.Frozen;

namespace Nantuc.Diagnostics;

public static class ErrorCodeExtension
{
    public const ErrorCode MinCommon = ErrorCode.NotSupported;
    public const ErrorCode MaxCommon = ErrorCode.NotImplemented;

    public const ErrorCode MinLexer = ErrorCode.Lexer_UnexpectedCharacter;
    public const ErrorCode MaxLexer = ErrorCode.Lexer_UnterminatedString;

    public const ErrorCode MinParser = ErrorCode.Parser_UnknownType;
    public const ErrorCode MaxParser = ErrorCode.Parser_MacroExpansionTooDeep;

    public const ErrorCode MinCodeGen = ErrorCode.CodeGen_UnknownTypeSize;
    public const ErrorCode MaxCodeGen = ErrorCode.CodeGen_ArgumentIndexOutOfRange;

    public const ErrorCode MinAsm = ErrorCode.Asm_UndefinedLabel;
    public const ErrorCode MaxAsm = ErrorCode.Asm_UnknownMnemonic;

    public static (ErrorCode Min, ErrorCode Max) CommonRange => (MinCommon, MaxCommon);
    public static (ErrorCode Min, ErrorCode Max) LexerRange => (MinLexer, MaxLexer);
    public static (ErrorCode Min, ErrorCode Max) ParserRange => (MinParser, MaxParser);
    public static (ErrorCode Min, ErrorCode Max) CodeGenRange => (MinCodeGen, MaxCodeGen);
    public static (ErrorCode Min, ErrorCode Max) AsmRange => (MinAsm, MaxAsm);

    public static FrozenSet<ErrorCode> ErrorCodesValidateTable { get; } = CreateValidateTable();

    private static FrozenSet<ErrorCode> CreateValidateTable()
    {
        ReadOnlySpan<(ErrorCode Min, ErrorCode Max)> ranges =
        [
            CommonRange,
            LexerRange,
            ParserRange,
            CodeGenRange,
            AsmRange
        ];

        var codes = new HashSet<ErrorCode>();

        foreach (var (min, max) in ranges)
        {
            for (uint code = (uint)min; code <= (uint)max; code++)
            {
                codes.Add((ErrorCode)code);
            }
        }

        return codes.ToFrozenSet();
    }

    extension(ErrorCode er)
    {
        public string AsText => er switch
        {
            ErrorCode.NotSupported => nameof(ErrorCode.NotSupported),
            ErrorCode.NotImplemented => nameof(ErrorCode.NotImplemented),

            ErrorCode.Lexer_UnexpectedCharacter => nameof(ErrorCode.Lexer_UnexpectedCharacter),
            ErrorCode.Lexer_InvalidNumber => nameof(ErrorCode.Lexer_InvalidNumber),
            ErrorCode.Lexer_UnterminatedString => nameof(ErrorCode.Lexer_UnterminatedString),

            ErrorCode.Parser_UnknownType => nameof(ErrorCode.Parser_UnknownType),
            ErrorCode.Parser_ExpectedToken => nameof(ErrorCode.Parser_ExpectedToken),
            ErrorCode.Parser_UnexpectedToken => nameof(ErrorCode.Parser_UnexpectedToken),
            ErrorCode.Parser_InvalidAssignment => nameof(ErrorCode.Parser_InvalidAssignment),
            ErrorCode.Parser_ArraySizeNotConstant => nameof(ErrorCode.Parser_ArraySizeNotConstant),
            ErrorCode.Parser_UnknownDirective => nameof(ErrorCode.Parser_UnknownDirective),
            ErrorCode.Parser_StructNotDefined => nameof(ErrorCode.Parser_StructNotDefined),
            ErrorCode.Parser_InvalidCharLiteral => nameof(ErrorCode.Parser_InvalidCharLiteral),
            ErrorCode.Parser_IncludeAmbiguous => nameof(ErrorCode.Parser_IncludeAmbiguous),
            ErrorCode.Parser_IncludeNotFound => nameof(ErrorCode.Parser_IncludeNotFound),
            ErrorCode.Parser_NestingTooDeep => nameof(ErrorCode.Parser_NestingTooDeep),
            ErrorCode.Parser_UnclosedDirective => nameof(ErrorCode.Parser_UnclosedDirective),
            ErrorCode.Parser_UnexpectedDirective => nameof(ErrorCode.Parser_UnexpectedDirective),
            ErrorCode.Parser_DuplicateElse => nameof(ErrorCode.Parser_DuplicateElse),
            ErrorCode.Parser_InvalidDirectiveSyntax => nameof(ErrorCode.Parser_InvalidDirectiveSyntax),
            ErrorCode.Parser_InvalidDirectiveExpression => nameof(ErrorCode.Parser_InvalidDirectiveExpression),
            ErrorCode.Parser_MacroArgumentCountMismatch => nameof(ErrorCode.Parser_MacroArgumentCountMismatch),
            ErrorCode.Parser_MacroExpansionTooDeep => nameof(ErrorCode.Parser_MacroExpansionTooDeep),

            ErrorCode.CodeGen_UnknownTypeSize => nameof(ErrorCode.CodeGen_UnknownTypeSize),
            ErrorCode.CodeGen_UnknownOpCodeSize => nameof(ErrorCode.CodeGen_UnknownOpCodeSize),
            ErrorCode.CodeGen_UnknownStructType => nameof(ErrorCode.CodeGen_UnknownStructType),
            ErrorCode.CodeGen_UnknownField => nameof(ErrorCode.CodeGen_UnknownField),
            ErrorCode.CodeGen_NonStructAccess => nameof(ErrorCode.CodeGen_NonStructAccess),
            ErrorCode.CodeGen_InvalidDotAccess => nameof(ErrorCode.CodeGen_InvalidDotAccess),
            ErrorCode.CodeGen_UndefinedVariable => nameof(ErrorCode.CodeGen_UndefinedVariable),
            ErrorCode.CodeGen_CannotGetRegisterAddress => nameof(ErrorCode.CodeGen_CannotGetRegisterAddress),
            ErrorCode.CodeGen_NonIndexableType => nameof(ErrorCode.CodeGen_NonIndexableType),
            ErrorCode.CodeGen_UnknownFunction => nameof(ErrorCode.CodeGen_UnknownFunction),
            ErrorCode.CodeGen_ArgumentCountMismatch => nameof(ErrorCode.CodeGen_ArgumentCountMismatch),
            ErrorCode.CodeGen_ParameterNotInRegister => nameof(ErrorCode.CodeGen_ParameterNotInRegister),
            ErrorCode.CodeGen_UnknownPointedType => nameof(ErrorCode.CodeGen_UnknownPointedType),
            ErrorCode.CodeGen_DirectStructLoadStore => nameof(ErrorCode.CodeGen_DirectStructLoadStore),
            ErrorCode.CodeGen_BreakOutsideLoop => nameof(ErrorCode.CodeGen_BreakOutsideLoop),
            ErrorCode.CodeGen_ContinueOutsideLoop => nameof(ErrorCode.CodeGen_ContinueOutsideLoop),
            ErrorCode.CodeGen_AssignmentToConst => nameof(ErrorCode.CodeGen_AssignmentToConst),
            ErrorCode.CodeGen_IncrementOfConst => nameof(ErrorCode.CodeGen_IncrementOfConst),
            ErrorCode.CodeGen_DuplicateLabel => nameof(ErrorCode.CodeGen_DuplicateLabel),
            ErrorCode.CodeGen_UndefinedLabel => nameof(ErrorCode.CodeGen_UndefinedLabel),
            ErrorCode.CodeGen_NotEnoughRegisters => nameof(ErrorCode.CodeGen_NotEnoughRegisters),
            ErrorCode.CodeGen_ArgumentIndexOutOfRange => nameof(ErrorCode.CodeGen_ArgumentIndexOutOfRange),

            ErrorCode.Asm_UndefinedLabel => nameof(ErrorCode.Asm_UndefinedLabel),
            ErrorCode.Asm_DuplicateLabel => nameof(ErrorCode.Asm_DuplicateLabel),
            ErrorCode.Asm_InvalidInstruction => nameof(ErrorCode.Asm_InvalidInstruction),
            ErrorCode.Asm_UnknownRegister => nameof(ErrorCode.Asm_UnknownRegister),
            ErrorCode.Asm_UnknownMnemonic => nameof(ErrorCode.Asm_UnknownMnemonic),
            _ => ((uint)er).ToString()
        };

        public bool IsValid() =>
        er is (>= MinCommon and <= MaxCommon)
           or (>= MinLexer and <= MaxLexer)
           or (>= MinParser and <= MaxParser)
           or (>= MinCodeGen and <= MaxCodeGen)
           or (>= MinAsm and <= MaxAsm);

    }

}
