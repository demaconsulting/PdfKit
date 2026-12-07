using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     A minimal, test-only reader that extracts the indirect objects and the trailer of a simple fixture file.
/// </summary>
/// <remarks>
///     <para>
///         The security tests decrypt objects taken from independently generated (pypdf) fixtures. Reading
///         those files with the production parser would make the Security tests depend on the Parsing
///         subsystem, so this reader handles just the syntax the fixtures use: dictionaries, arrays, names
///         without escapes, integers and reals, hexadecimal strings, references, booleans, null, and streams
///         with a direct <c>/Length</c>. It finds objects by scanning for <c>n g obj</c> headers and ignores the
///         cross-reference table. Literal strings are not supported.
///     </para>
///     <para>
///         Instances are immutable after loading and only used by one test at a time.
///     </para>
/// </remarks>
internal sealed partial class FixtureObjectReader
{
    /// <summary>
    ///     The fixture text, one character per byte (Latin-1), so character positions are byte offsets.
    /// </summary>
    private readonly string _text;

    /// <summary>
    ///     The fixture bytes, from which stream data is copied.
    /// </summary>
    private readonly byte[] _bytes;

    /// <summary>
    ///     The current read position in <see cref="_text"/>.
    /// </summary>
    private int _position;

    /// <summary>
    ///     Initializes a new instance of the <see cref="FixtureObjectReader"/> class and reads the file.
    /// </summary>
    /// <param name="bytes">The fixture bytes.</param>
    private FixtureObjectReader(byte[] bytes)
    {
        _bytes = bytes;
        _text = Encoding.Latin1.GetString(bytes);

        // Read every indirect object in file order; a later definition replaces an earlier one
        foreach (Match match in ObjectHeader().Matches(_text))
        {
            var id = new PdfObjectId(
                int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                int.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
            _position = match.Index + match.Length;
            Objects[id] = ReadIndirectValue();
        }

        // Read the last trailer dictionary
        _position = _text.LastIndexOf("trailer", StringComparison.Ordinal) + "trailer".Length;
        Trailer = (PdfDictionary)ReadValue();
    }

    /// <summary>
    ///     Gets the indirect objects of the file, as written (not decrypted).
    /// </summary>
    public Dictionary<PdfObjectId, PdfObject> Objects { get; } = [];

    /// <summary>
    ///     Gets the trailer dictionary.
    /// </summary>
    public PdfDictionary Trailer { get; }

    /// <summary>
    ///     Loads an embedded fixture and reads its objects.
    /// </summary>
    /// <param name="fileName">The fixture file name.</param>
    /// <returns>The reader holding the objects and trailer.</returns>
    public static FixtureObjectReader Load(string fileName) => new(FixtureLoader.Load(fileName));

    /// <summary>
    ///     Creates a resolver over the objects of the file, for code that follows references.
    /// </summary>
    /// <returns>A new resolver holding the generation-zero objects.</returns>
    public TestObjectResolver CreateResolver()
    {
        var resolver = new TestObjectResolver();
        foreach (var (id, value) in Objects.Where(entry => entry.Key.Generation == 0))
        {
            resolver.Add(id.Number, value);
        }

        return resolver;
    }

    /// <summary>
    ///     Reads the value of an indirect object, including stream data.
    /// </summary>
    /// <returns>The value.</returns>
    private PdfObject ReadIndirectValue()
    {
        var value = ReadValue();
        SkipWhitespace();
        if (value is not PdfDictionary dictionary || !_text.AsSpan(_position).StartsWith("stream"))
        {
            return value;
        }

        // Stream data starts after the keyword and its end of line, and has the direct /Length
        _position += "stream".Length;
        _position += _text[_position] == '\r' ? 2 : 1;
        var length = (int)((PdfInteger)dictionary["Length"]).Value;
        return new PdfStream(dictionary, _bytes.AsMemory(_position, length));
    }

    /// <summary>
    ///     Reads one direct value.
    /// </summary>
    /// <returns>The value.</returns>
    /// <exception cref="NotSupportedException">Thrown for syntax this reader does not handle.</exception>
    private PdfObject ReadValue()
    {
        SkipWhitespace();
        var c = _text[_position];
        if (_text.AsSpan(_position).StartsWith("<<"))
        {
            return ReadDictionary();
        }

        return c switch
        {
            '[' => ReadArray(),
            '<' => ReadHexString(),
            '/' => new PdfName(ReadRegular(1)),
            _ when char.IsAsciiDigit(c) || c is '-' or '+' or '.' => ReadNumberOrReference(),
            _ => ReadKeyword(),
        };
    }

    /// <summary>
    ///     Reads a dictionary.
    /// </summary>
    /// <returns>The dictionary.</returns>
    private PdfDictionary ReadDictionary()
    {
        _position += 2;
        var dictionary = new PdfDictionary();
        while (true)
        {
            SkipWhitespace();
            if (_text.AsSpan(_position).StartsWith(">>"))
            {
                _position += 2;
                return dictionary;
            }

            var key = (PdfName)ReadValue();
            dictionary[key] = ReadValue();
        }
    }

    /// <summary>
    ///     Reads an array.
    /// </summary>
    /// <returns>The array.</returns>
    private PdfArray ReadArray()
    {
        _position++;
        var array = new PdfArray();
        while (true)
        {
            SkipWhitespace();
            if (_text[_position] == ']')
            {
                _position++;
                return array;
            }

            array.Add(ReadValue());
        }
    }

    /// <summary>
    ///     Reads a hexadecimal string.
    /// </summary>
    /// <returns>The string.</returns>
    private PdfString ReadHexString()
    {
        var end = _text.IndexOf('>', _position);
        var digits = new string(_text[(_position + 1)..end].Where(char.IsAsciiHexDigit).ToArray());
        _position = end + 1;
        return new PdfString(Convert.FromHexString(digits.Length % 2 == 0 ? digits : digits + "0"), PdfStringFormat.Hexadecimal);
    }

    /// <summary>
    ///     Reads a number, or a reference when the number is followed by a generation and <c>R</c>.
    /// </summary>
    /// <returns>The number or reference.</returns>
    private PdfObject ReadNumberOrReference()
    {
        var reference = Reference().Match(_text, _position);
        if (reference.Success && reference.Index == _position)
        {
            _position += reference.Length;
            return new PdfReference(
                int.Parse(reference.Groups[1].Value, CultureInfo.InvariantCulture),
                int.Parse(reference.Groups[2].Value, CultureInfo.InvariantCulture));
        }

        var text = ReadRegular(0);
        return text.Contains('.', StringComparison.Ordinal)
            ? new PdfReal(double.Parse(text, CultureInfo.InvariantCulture))
            : new PdfInteger(long.Parse(text, CultureInfo.InvariantCulture));
    }

    /// <summary>
    ///     Reads <c>true</c>, <c>false</c>, or <c>null</c>.
    /// </summary>
    /// <returns>The value.</returns>
    /// <exception cref="NotSupportedException">Thrown for any other keyword or a literal string.</exception>
    private PdfObject ReadKeyword() => ReadRegular(0) switch
    {
        "true" => PdfBoolean.True,
        "false" => PdfBoolean.False,
        "null" => PdfNull.Instance,
        var other => throw new NotSupportedException($"The fixture reader does not handle '{other}' at {_position}."),
    };

    /// <summary>
    ///     Reads a run of regular characters, after skipping a prefix.
    /// </summary>
    /// <param name="skip">The number of characters to skip first (1 for the name slash).</param>
    /// <returns>The characters read.</returns>
    private string ReadRegular(int skip)
    {
        var start = _position + skip;
        var end = start;
        while (end < _text.Length && !char.IsWhiteSpace(_text[end]) && "/<>[]()%".IndexOf(_text[end]) < 0)
        {
            end++;
        }

        _position = end;
        return _text[start..end];
    }

    /// <summary>
    ///     Skips whitespace and comments.
    /// </summary>
    private void SkipWhitespace()
    {
        while (_position < _text.Length)
        {
            if (_text[_position] == '%')
            {
                while (_position < _text.Length && _text[_position] is not ('\r' or '\n'))
                {
                    _position++;
                }
            }
            else if (char.IsWhiteSpace(_text[_position]) || _text[_position] == '\0')
            {
                _position++;
            }
            else
            {
                return;
            }
        }
    }

    /// <summary>
    ///     Matches an indirect object header at the start of a line.
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"(?<=^|[\r\n])(\d+) (\d+) obj", RegexOptions.None, 1000)]
    private static partial Regex ObjectHeader();

    /// <summary>
    ///     Matches an indirect reference <c>n g R</c>.
    /// </summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"(\d+)\s+(\d+)\s+R(?=[\s/<>\[\]]|$)", RegexOptions.None, 1000)]
    private static partial Regex Reference();
}
