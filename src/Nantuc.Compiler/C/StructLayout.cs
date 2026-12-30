using Nantuc.Compiler.C.AST;
using Nantuc.Compiler.C.CodeGenerator;
using Nantuc.Diagnostics;

namespace Nantuc.Compiler.C;

public class StructLayout
{
    public string Name { get; }
    public int Size { get; }
    private readonly Dictionary<string,FieldInfo> _fields = [];

    private const int PointerSize = 8;   // OpCodeSize.S64

    public StructLayout(string name, List<StructField> fieldDecls,
                        Dictionary<string, StructLayout> structTable, ErrorReporter ErrorReporter)
    {
        Name = name;
        int offset = 0;

        foreach (var f in fieldDecls)
        {
            int align, size;

            if (f.IsPointer)
            {
                align = PointerSize;
                size = PointerSize;
            }
            else
            {
                align = CodeGenUtils.GetAlignment(f.Type, structTable);
                size = CodeGenUtils.GetTypeSize(f.Type, structTable, ErrorReporter);
            }

            if (f.IsArray)
                size *= f.ArraySize;

            offset = (offset + align - 1) & ~(align - 1);

            _fields.Add(f.Name, new FieldInfo(
                f.Name, f.Type, offset, size,
                f.IsConst, f.IsPointedConst,
                f.PointerLevel, f.PointedType, f.ArraySize));

            offset += size;
        }
        Size = (offset + 7) & ~7;
    }

    public static Dictionary<string, StructLayout> Resolve(List<StructDeclNode> decls, ErrorReporter ErrorReporter)
    {
        var layouts = new Dictionary<string, StructLayout>();
        var remaining = new Queue<StructDeclNode>(decls);
        int lastResolved;
        do
        {
            lastResolved = 0;
            int count = remaining.Count;
            for (int i = 0; i < count; i++)
            {
                var decl = remaining.Dequeue();
                // Проверяем, все ли вложенные структурные типы уже разрешены
                bool canResolve = true;
                foreach (var f in decl.Fields)
                {
                    if (f.IsPointer) continue;
                    if (!CodeGenUtils.IsPrimitiveType(f.Type) && !layouts.ContainsKey(f.Type))
                    {
                        canResolve = false;
                        break;
                    }
                }
                if (canResolve)
                {
                    layouts[decl.Name] = new StructLayout(decl.Name, decl.Fields, layouts, ErrorReporter);
                    lastResolved++;
                }
                else
                {
                    remaining.Enqueue(decl);
                }
            }
        } while (remaining.Count > 0 && lastResolved > 0);

        if (remaining.Count > 0)
            ErrorReporter.Throw(ErrorCode.Parser_StructNotDefined, DiagnosticData.Of(string.Join(", ", remaining.Select(d => d.Name))));
        return layouts;
    }

    public FieldInfo? GetField(string name)
    {
        _fields.TryGetValue(name, out var f);
        return f;
    }
}

public record FieldInfo(
    string Name, string Type, int Offset, int Size,
    bool IsConst, bool IsPointedConst,
    int PointerLevel = 0,
    string? PointedType = null,
    int ArraySize = 0)
{
    public bool IsPointer => PointerLevel > 0;
    public bool IsArray => ArraySize > 0;
    // value type поля: "node", "node*", "node**", "int", ...
    // Для поля-массива это тип элемента массива.
    public string ValueType => IsPointer ? Type + new string('*', PointerLevel) : Type;
}
