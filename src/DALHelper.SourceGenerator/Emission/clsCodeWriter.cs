using System.Text;

namespace DALHelper.SourceGenerator.Emission;

/// <summary>Minimal indentation-tracking text writer used to build generated C# source.</summary>
internal sealed class clsCodeWriter
{
    private readonly StringBuilder _builder = new();
    private int _indentLevel;

    public void WriteLine(string line = "")
    {
        if (line.Length == 0)
        {
            _builder.AppendLine();
            return;
        }

        _builder.Append(' ', _indentLevel * 4).AppendLine(line);
    }

    public void OpenBrace()
    {
        WriteLine("{");
        _indentLevel++;
    }

    public void CloseBrace()
    {
        _indentLevel--;
        WriteLine("}");
    }

    public override string ToString() => _builder.ToString();
}
