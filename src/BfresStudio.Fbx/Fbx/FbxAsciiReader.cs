using System.Globalization;
using System.Text;

namespace BfresStudio.Fbx;

/// <summary>Reads the text form of an FBX file into the same tree of records the binary form gives.</summary>
/// <remarks>
/// A record is <c>Name: value, value {</c> with its records inside braces. Values are quoted strings, numbers and bare words, and a value list ends at the end of the line unless the line ends in a comma.
/// An array is <c>*count { a: 1,2,3 }</c>, which is read as one array value of doubles. Lines starting with a semicolon are comments.
/// </remarks>
internal sealed class FbxAsciiReader(string text)
{
    private int _at;

    public static bool IsAscii(ReadOnlySpan<byte> file)
    {
        string head = Encoding.ASCII.GetString(file[..Math.Min(file.Length, 64)]);
        return head.Contains("FBX", StringComparison.Ordinal) && !FbxBinaryReader.IsBinary(file);
    }

    public static FbxNode Read(byte[] file) => new FbxAsciiReader(Encoding.UTF8.GetString(file)).ReadChildren();

    private FbxNode ReadChildren()
    {
        FbxNode holder = new("");
        while (true)
        {
            SkipSpaceAndComments();
            if (_at >= text.Length) break;
            if (text[_at] == '}') { _at++; break; }
            holder.Children.Add(ReadRecord());
        }
        return holder;
    }

    private FbxNode ReadRecord()
    {
        int start = _at;
        while (_at < text.Length && text[_at] != ':' && text[_at] != '\n') _at++;
        if (_at >= text.Length || text[_at] != ':') throw new InvalidDataException($"FBX text: a record name has no colon near character {start}");
        FbxNode node = new(text[start.._at].Trim());
        _at++;

        while (true)
        {
            SkipInlineSpace();
            if (_at >= text.Length) return node;
            char c = text[_at];
            if (c == '{')
            {
                _at++;
                foreach (FbxNode child in ReadChildren().Children) node.Children.Add(child);
                return node;
            }
            if (c == '\n' || c == '\r') return Finish(node);

            node.Values.Add(ReadValue());
            SkipInlineSpace();
            if (_at < text.Length && text[_at] == ',')
            {
                _at++;
                SkipSpaceAndComments();
            }
        }
    }

    // A record whose values ended with the line: a block may still follow on the next line.
    private FbxNode Finish(FbxNode node)
    {
        int save = _at;
        SkipSpaceAndComments();
        if (_at < text.Length && text[_at] == '{')
        {
            _at++;
            foreach (FbxNode child in ReadChildren().Children) node.Children.Add(child);
        }
        else _at = save;
        return node;
    }

    private object ReadValue()
    {
        char c = text[_at];
        if (c == '"') return ReadString();
        if (c == '*') return ReadArray();

        int start = _at;
        while (_at < text.Length && text[_at] is not (',' or '\n' or '\r' or '{' or '}' or ' ' or '\t')) _at++;
        string token = text[start.._at];
        if (long.TryParse(token, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long whole)) return whole;
        if (double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out double real)) return real;
        return token;
    }

    private string ReadString()
    {
        _at++;
        int start = _at;
        while (_at < text.Length && text[_at] != '"') _at++;
        string value = text[start.._at];
        _at++;
        return value;
    }

    // *count { a: numbers }, as an array of doubles.
    private double[] ReadArray()
    {
        _at++;
        while (_at < text.Length && char.IsDigit(text[_at])) _at++;
        SkipSpaceAndComments();
        if (_at >= text.Length || text[_at] != '{') return [];
        _at++;

        List<double> numbers = [];
        foreach (FbxNode child in ReadChildren().Children)
            foreach (object v in child.Values)
                if (v is long l) numbers.Add(l);
                else if (v is double d) numbers.Add(d);
                else if (v is double[] inner) numbers.AddRange(inner);
        return [.. numbers];
    }

    private void SkipInlineSpace()
    {
        while (_at < text.Length && text[_at] is ' ' or '\t') _at++;
    }

    private void SkipSpaceAndComments()
    {
        while (_at < text.Length)
        {
            char c = text[_at];
            if (char.IsWhiteSpace(c)) _at++;
            else if (c == ';') while (_at < text.Length && text[_at] != '\n') _at++;
            else break;
        }
    }
}
