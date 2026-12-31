using Nantuc.Compiler.C.Lexer;
using Nantuc.Compiler.C.Parser;
using Nantuc.Diagnostics;
using Nantuc.VmApplication;
using Nantuc.VmApplication.Extensions.Host;
using Nantuc.VmApplication.Project;
using Xunit.Abstractions;

namespace Nantuc.Tests.Compiler;

public class PreprocessorTests(ITestOutputHelper outPut) : CompileTestBase(outPut)
{
    [Theory]
    // object-like #define, в том числе пустое тело и цепочка макросов
    [InlineData("""
        #define ANSWER 42
        int main() { return ANSWER; }
        """, 42)]
    [InlineData("""
        #define A 2
        #define B (A + 3)
        int main() { return B * 2; }
        """, 10)]
    [InlineData("""
        #define X 1
        #define X 2
        int main() { return X; }
        """, 2)]
    // #undef: определённый макрос исчезает, неопределённый - no-op
    [InlineData("""
        #define FLAG 1
        #undef FLAG
        #undef NEVER_DEFINED
        #ifdef FLAG
        int main() { return 1; }
        #else
        int main() { return 2; }
        #endif
        """, 2)]
    // #ifdef / #ifndef
    [InlineData("""
        #define FLAG
        int main() {
        #ifdef FLAG
            return 10;
        #else
            return 20;
        #endif
        }
        """, 10)]
    [InlineData("""
        int main() {
        #ifndef FLAG
            return 11;
        #else
            return 22;
        #endif
        }
        """, 11)]
    // #if с целочисленным выражением
    [InlineData("""
        #define VERSION 3
        #if VERSION >= 2 && VERSION < 4
        int main() { return 1; }
        #else
        int main() { return 0; }
        #endif
        """, 1)]
    [InlineData("""
        #if 0
        int main() { return 1; }
        #elif 0
        int main() { return 2; }
        #elif 1
        int main() { return 3; }
        #else
        int main() { return 4; }
        #endif
        """, 3)]
    [InlineData("""
        #if (1 + 2 * 3 == 7) && (10 / 2 == 5) && ((1 << 3) == 8) && (5 & 1)
        int main() { return 1; }
        #else
        int main() { return 0; }
        #endif
        """, 1)]
    [InlineData("""
        #if 0 && 1
        int main() { return 1; }
        #elif 1 || UNDEFINED_MACRO
        int main() { return 2; }
        #else
        int main() { return 3; }
        #endif
        """, 2)]
    [InlineData("""
        #define IS_POSITIVE(x) ((x) > 0)
        #if IS_POSITIVE(5)
        int main() { return 4; }
        #else
        int main() { return 0; }
        #endif
        """, 4)]
    [InlineData("""
        #if (1 ? 2 : 3) == 2 && 'A' == 65 && ~0 == -1
        int main() { return 7; }
        #else
        int main() { return 0; }
        #endif
        """, 7)]
    // defined: и без скобок, и со скобками; неопределённый идентификатор = 0
    [InlineData("""
        #define FEATURE 1
        #if defined(FEATURE) && defined FEATURE && !defined(MISSING)
        int main() { return 5; }
        #else
        int main() { return 6; }
        #endif
        """, 5)]
    [InlineData("""
        #if UNDEFINED_MACRO
        int main() { return 1; }
        #else
        int main() { return 2; }
        #endif
        """, 2)]
    // вложенные условия и отбрасывание неактивной ветви (даже с несуществующим кодом)
    [InlineData("""
        #define LEVEL 2
        #if LEVEL == 1
            #error this must not be processed
        #elif LEVEL == 2
            #if 0
                int broken() { return missing_function(undefined_variable); }
            #else
                int main() { return 9; }
            #endif
        #else
            #error this must not be processed either
        #endif
        """, 9)]
    // define/undef в неактивной ветви не выполняются
    [InlineData("""
        #if 0
        #define VALUE 1
        #else
        #define VALUE 2
        #endif
        int main() { return VALUE; }
        """, 2)]
    // function-like макросы: один и несколько параметров, вложенный вызов
    [InlineData("""
        #define SQUARE(x) ((x) * (x))
        int main() { return SQUARE(6); }
        """, 36)]
    [InlineData("""
        #define ADD(a, b) ((a) + (b))
        int main() { return ADD(20, 22); }
        """, 42)]
    [InlineData("""
        #define ADD(a, b) ((a) + (b))
        #define INC(x) ADD(x, 1)
        int main() { return INC(INC(40)); }
        """, 42)]
    // без вызова function-like макрос не раскрывается
    [InlineData("""
        #define ID(x) (x)
        int ID = 41;
        int main() { return ID + 1; }
        """, 42)]
    // #include больше не разбирается грамматикой, но по-прежнему накапливается
    [InlineData("""
        #pragma once
        #pragma pack(1)
        #
        int main() { return 0; }
        """, 0)]
    public void Preprocessor_Directives(string program, ulong expected) => RunCompile(program, expected);

    [Theory]
    [InlineData("#if 1\nint main() { return 0; }", ErrorCode.Parser_UnclosedDirective)]
    [InlineData("#ifdef FLAG\nint main() { return 0; }", ErrorCode.Parser_UnclosedDirective)]
    [InlineData("#ifndef FLAG\nint main() { return 0; }", ErrorCode.Parser_UnclosedDirective)]
    [InlineData("#if 1\n#if 1\n#endif\nint main() { return 0; }", ErrorCode.Parser_UnclosedDirective)]
    [InlineData("#else\nint main() { return 0; }", ErrorCode.Parser_UnexpectedDirective)]
    [InlineData("#elif 1\nint main() { return 0; }", ErrorCode.Parser_UnexpectedDirective)]
    [InlineData("#endif\nint main() { return 0; }", ErrorCode.Parser_UnexpectedDirective)]
    [InlineData("#if 1\n#endif\n#else\nint main() { return 0; }", ErrorCode.Parser_UnexpectedDirective)]
    [InlineData("#if 1\n#else\n#else\n#endif\nint main() { return 0; }", ErrorCode.Parser_DuplicateElse)]
    [InlineData("#if 1\n#else\n#elif 1\n#endif\nint main() { return 0; }", ErrorCode.Parser_DuplicateElse)]
    [InlineData("#define\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveSyntax)]
    [InlineData("#undef\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveSyntax)]
    [InlineData("#ifdef\n#endif\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveSyntax)]
    [InlineData("#ifndef FLAG EXTRA\n#endif\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveSyntax)]
    [InlineData("#define F(x\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveSyntax)]
    [InlineData("#define F(x, x) x\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveSyntax)]
    [InlineData("#define F(x,) x\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveSyntax)]
    [InlineData("#define F(...) __VA_ARGS__\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveSyntax)]
    [InlineData("#if\n#endif\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveExpression)]
    [InlineData("#if 1 +\n#endif\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveExpression)]
    [InlineData("#if 1 / 0\n#endif\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveExpression)]
    [InlineData("#if (1 + 2\n#endif\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveExpression)]
    [InlineData("#if defined()\n#endif\nint main() { return 0; }", ErrorCode.Parser_InvalidDirectiveExpression)]
    [InlineData("#define F(x) x\nint main() { return F(1, 2); }", ErrorCode.Parser_MacroArgumentCountMismatch)]
    [InlineData("#define F() 1\nint main() { return F(2); }", ErrorCode.Parser_MacroArgumentCountMismatch)]
    [InlineData("#unknown\nint main() { return 0; }", ErrorCode.Parser_UnknownDirective)]
    public void Preprocessor_Errors(string program, ErrorCode expected)
    {
        using var host = VmHostFactory.CreateDefault();
        var result = host.Project.Compile(program, 0, false, SourceLanguage.NantucC);

        Assert.False(result.Success);
        Assert.NotNull(result.Errors);
        Assert.Contains(result.Errors, error => error.ErrorCode == expected);
    }

    [Fact]
    public void Preprocessor_UnclosedDirective_MessageHasDirectiveAndPosition()
    {
        const string program = "int main() {\n#if 1\n    return 0;\n";
        using var host = VmHostFactory.CreateDefault();
        var result = host.Project.Compile(program, 0, false, SourceLanguage.NantucC);

        Assert.False(result.Success);
        var error = Assert.Single(result.Errors!);
        Assert.Equal(ErrorCode.Parser_UnclosedDirective, error.ErrorCode);
        Assert.Contains("unterminated #if", error.Message);
        Assert.Contains("2:1", error.Message);
    }

    [Fact]
    public void Preprocessor_Pragma_IsRecordedForFutureHandling()
    {
        const string source = "#pragma once\n#pragma pack(1)\n#pragma\nint main() { return 0; }\n";
        var reporter = new ErrorReporter(null);
        var tokens = new Lexer(source, reporter, "pragma.nc").Tokenize();
        var ast = new Parser(tokens, reporter, "pragma.nc").Parse();

        Assert.Collection(ast.Pragmas,
            pragma =>
            {
                Assert.Equal("once", pragma.Name);
                Assert.Equal("", pragma.Arguments);
                Assert.Equal(1, pragma.Line);
                Assert.Equal(1, pragma.Column);
            },
            pragma =>
            {
                Assert.Equal("pack", pragma.Name);
                Assert.Equal("( 1 )", pragma.Arguments);
                Assert.Equal(2, pragma.Line);
            },
            pragma =>
            {
                Assert.Equal("", pragma.Name);
                Assert.Equal("", pragma.Arguments);
                Assert.Equal(3, pragma.Line);
            });
    }

    [Fact]
    public void Preprocessor_PragmaInInactiveBranch_IsNotRecorded()
    {
        const string source = "#if 0\n#pragma once\n#endif\n#pragma pack(1)\nint main() { return 0; }\n";
        var reporter = new ErrorReporter(null);
        var tokens = new Lexer(source, reporter, "pragma.nc").Tokenize();
        var ast = new Parser(tokens, reporter, "pragma.nc").Parse();

        var pragma = Assert.Single(ast.Pragmas);
        Assert.Equal("pack", pragma.Name);
        Assert.Equal(4, pragma.Line);
    }

    [Fact]
    public void Preprocessor_Include_StillResolvesAfterPreprocessing()
    {
        const string source = "#if 1\n#include \"lib.nc\"\n#endif\nint main() { return value(); }\n";
        var reporter = new ErrorReporter(null);
        var tokens = new Lexer(source, reporter, "main.nc").Tokenize();
        var ast = new Parser(tokens, reporter, "main.nc").Parse();

        Assert.Equal(["lib.nc"], ast.IncludesList);
    }

    [Fact]
    public void Preprocessor_Include_PathCanComeFromMacro()
    {
        const string source = "#define HEADER \"lib.nc\"\n#include HEADER\nint main() { return value(); }\n";
        var reporter = new ErrorReporter(null);
        var tokens = new Lexer(source, reporter, "main.nc").Tokenize();
        var ast = new Parser(tokens, reporter, "main.nc").Parse();

        Assert.Equal(["lib.nc"], ast.IncludesList);
    }

    [Theory]
    [InlineData(ErrorCode.Parser_UnclosedDirective, 1211)]
    [InlineData(ErrorCode.Parser_UnexpectedDirective, 1212)]
    [InlineData(ErrorCode.Parser_DuplicateElse, 1213)]
    [InlineData(ErrorCode.Parser_InvalidDirectiveSyntax, 1214)]
    [InlineData(ErrorCode.Parser_InvalidDirectiveExpression, 1215)]
    [InlineData(ErrorCode.Parser_MacroArgumentCountMismatch, 1216)]
    [InlineData(ErrorCode.Parser_MacroExpansionTooDeep, 1217)]
    public void Preprocessor_ErrorCodes_AreStable(ErrorCode code, int expected)
    {
        Assert.Equal(expected, (int)code);
        Assert.Contains(code, ErrorCodeExtension.ErrorCodesValidateTable.AsEnumerable());
        Assert.True(DefaultErrorMessageProvider.DefaultTemplates.ContainsKey(code));
    }
}
