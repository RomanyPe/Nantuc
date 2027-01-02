using Nantuc.Compiler.Asm;
using Nantuc.Compiler.Asm.Base;
using Nantuc.Compiler.Asm.IR;
using Nantuc.Compiler.Asm.IR.Emitеer;
using Nantuc.Compiler.Asm.Parser;
using Nantuc.Compiler.C;
using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator.FunctionGen;
using Nantuc.Compiler.C.Lexer;
using Nantuc.Compiler.C.Parser;
using Nantuc.Diagnostics;
using Nantuc.Hosting;
using Nantuc.Hosting.Extensions.Execution;
using Nantuc.Hosting.Project;

namespace Nantuc.Tests.Compiler;

public class SourceSpanTests
{
    private const string CSource =
        """
        int main()
        {
            int x = 1;
            return x + 2;
        }
        """;

    private const string AsmSource =
        """
        start:
            LDI r0, 1
            JMP start
        """;

    private static ProgramNode Parse(string source, string fileName, ErrorReporter reporter)
    {
        var tokens = new Lexer(source, reporter, fileName).Tokenize();
        return new Parser(tokens, reporter, fileName).Parse();
    }

    [Fact]
    public void Parser_FillsSourceSpan_ForAstNodes()
    {
        var reporter = new ErrorReporter(null);
        ProgramNode program = Parse(CSource, "main.nc", reporter);

        FunctionNode function = Assert.Single(program.FunctionNodes);
        Assert.Equal("main.nc", program.SourceSpan.FileName);
        Assert.Equal("main.nc", function.SourceSpan.FileName);
        Assert.Equal(1, function.SourceSpan.StartLine);
        Assert.Equal(2, function.Body.SourceSpan.StartLine);

        VariableNode variable = Assert.IsType<VariableNode>(function.Body.Statements[0]);
        Assert.Equal(3, variable.SourceSpan.StartLine);

        ReturnNode ret = Assert.IsType<ReturnNode>(function.Body.Statements[1]);
        Assert.Equal(4, ret.SourceSpan.StartLine);
        BinaryOpNode binary = Assert.IsType<BinaryOpNode>(ret.Value);
        Assert.Equal("main.nc", binary.SourceSpan.FileName);
        Assert.Equal(4, binary.SourceSpan.StartLine);
        Assert.Equal(12, binary.SourceSpan.StartColumn);
    }

    [Fact]
    public void Parser_AllAstNodes_HaveSourceSpan()
    {
        var reporter = new ErrorReporter(null);
        ProgramNode program = Parse(CSource, "main.nc", reporter);

        var nodes = new List<ASTNode>();
        Collect(program, nodes);

        Assert.NotEmpty(nodes);
        Assert.All(nodes, node => Assert.True(node.SourceSpan.HasValue, node.NameNode));
        Assert.All(nodes, node => Assert.Equal("main.nc", node.SourceSpan.FileName));
    }

    [Fact]
    public void CodegenError_CodeException_HasSourceSpan()
    {
        using var host = HostFactory.CreateDefault();
        var result = host.Project.Compile(
            "int main()\n{\n    break;\n    return 0;\n}\n",
            0,
            false,
            SourceLanguage.NantucC);

        var error = Assert.Single(result.Errors!);
        Assert.Equal(ErrorCode.CodeGen_BreakOutsideLoop, error.ErrorCode);
        Assert.Equal("source", error.SourceSpan.FileName);
        Assert.Equal(3, error.SourceSpan.StartLine);
        Assert.Equal(5, error.SourceSpan.StartColumn);
    }

    [Fact]
    public void ParserError_CodeException_HasSourceSpan()
    {
        var reporter = new ErrorReporter(null);
        var exception = Assert.Throws<CodeException>(
            () => Parse("int main() { return 1 }", "main.nc", reporter));

        Assert.Equal("main.nc", exception.SourceSpan.FileName);
        Assert.Equal(1, exception.SourceSpan.StartLine);
    }

    [Fact]
    public void AsmParser_FillsSourceSpan_ForAsmItems()
    {
        var reporter = new ErrorReporter(null);
        var assembler = new IRAssembler(0, reporter);
        new AssemblerParser().Assemble(
            AsmSource,
            assembler,
            allowDataSection: true,
            fileName: "prog.nanasm");

        List<AsmItem> items = assembler.GetItems();
        Assert.NotEmpty(items);
        Assert.All(items, item =>
        {
            Assert.True(item.SourceSpan.HasValue);
            Assert.Equal("prog.nanasm", item.SourceSpan.FileName);
        });
        Assert.Contains(items, item => item.SourceSpan.StartLine == 2);
        Assert.Contains(items, item => item.SourceSpan.StartLine == 3);
    }

    [Fact]
    public void DirectAndIr_DebugSymbols_AreEquivalent()
    {
        var direct = new DirectAssembler(0, new ErrorReporter(null));
        new AssemblerParser().Assemble(
            AsmSource,
            direct,
            allowDataSection: true,
            fileName: "prog.nanasm");

        var ir = new IRAssembler(0, new ErrorReporter(null));
        new AssemblerParser().Assemble(
            AsmSource,
            ir,
            allowDataSection: true,
            fileName: "prog.nanasm");

        Assert.NotEmpty(direct.DebugSymbols);
        Assert.Equal(direct.DebugSymbols, ir.DebugSymbols);
    }

    [Fact]
    public void Codegen_FillsSourceSpan_ForIrInstructions()
    {
        var reporter = new ErrorReporter(null);
        ProgramNode program = Parse(CSource, "main.nc", reporter);
        var assembler = new IRAssembler(0, reporter);
        var layouts = StructLayout.Resolve(program.StructNodes, reporter);
        new FunctionGenerator(assembler, layouts, reporter).Generate(program);

        var instructions = assembler.GetItems().OfType<AsmInstruction>().ToList();
        Assert.NotEmpty(instructions);
        Assert.All(instructions, instruction =>
        {
            Assert.True(instruction.SourceSpan.HasValue);
            Assert.Equal("main.nc", instruction.SourceSpan.FileName);
        });
        Assert.Contains(instructions, instruction => instruction.SourceSpan.StartLine == 4);
    }

    [Fact]
    public void UndefinedLabel_Error_HasSourceSpan()
    {
        var reporter = new ErrorReporter(null);
        var assembler = new DirectAssembler(0, reporter);
        new AssemblerParser().Assemble(
            "    JMP missing",
            assembler,
            allowDataSection: true,
            fileName: "prog.nanasm");

        var exception = Assert.Throws<CodeException>(() => assembler.Build());
        Assert.Equal(ErrorCode.Asm_UndefinedLabel, exception.ErrorCode);
        Assert.Equal("prog.nanasm", exception.SourceSpan.FileName);
        Assert.Equal(1, exception.SourceSpan.StartLine);
    }

    private static void Collect(ASTNode node, List<ASTNode> result)
    {
        result.Add(node);
        foreach (ASTNode child in node.Children)
            Collect(child, result);
    }
}
