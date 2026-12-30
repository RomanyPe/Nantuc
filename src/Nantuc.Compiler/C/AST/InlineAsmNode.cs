namespace Nantuc.Compiler.C.AST;

public class InlineAsmNode(string asmCode) : ASTNode
{
    public string AsmCode { get; set; } = asmCode;
    public List<InlineAsmOperand> Operands { get; set; } = [];
    public override string NameNode => nameof(InlineAsmNode);

    public override IEnumerable<ASTNode> Children
        => [.. Operands.Select(operand => operand.Value).OfType<ASTNode>()];

}
