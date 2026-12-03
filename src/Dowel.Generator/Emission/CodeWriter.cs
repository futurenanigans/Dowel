using System.Text;

namespace Dowel.Generator.Emission;

internal sealed class CodeWriter
{
    public const string ListSeparator = ", ";

    private const int IndentWidth = 4;

    private readonly StringBuilder _builder = new();
    private int _depth;
    private bool _atBlockStart = true;

    public void Line(string text = "")
    {
        if (text.Length == 0)
        {
            _builder.AppendLine();
            return;
        }

        _builder.Append(' ', _depth * IndentWidth).AppendLine(text);
        _atBlockStart = false;
    }

    public void Open(string header = "")
    {
        if (header.Length > 0)
        {
            Line(header);
        }

        Line("{");
        _depth++;
        _atBlockStart = true;
    }

    public void Close()
    {
        _depth--;
        Line("}");
    }

    public void Separate()
    {
        if (!_atBlockStart)
        {
            _builder.AppendLine();
        }
    }

    public override string ToString()
    {
        return _builder.ToString();
    }
}
