using System.Text;
using DemaConsulting.PdfKit.Content;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     One operation of a content stream: an operator with its operands, or an inline image.
/// </summary>
/// <remarks>
///     <para>
///         A content stream (ISO 32000-2 §7.8.2) is a sequence of operations, each written as its operands
///         followed by its operator, for example <c>10 20 m</c>. <see cref="PdfContentParser"/> reads existing
///         content into operations and <see cref="Serialize"/> writes operations back, so an application can load
///         a page's content as a <see cref="List{T}"/> of operations, edit the list (remove, insert, replace, or
///         reorder operations), and store it with <see cref="PdfPage.SetContent(IEnumerable{PdfContentOperation})"/>.
///         An inline image (<c>BI … ID … EI</c>) is a single operation whose <see cref="Operator"/> is <c>BI</c>,
///         with its parameters and data instead of operands.
///     </para>
///     <para>
///         The operation itself is immutable: <see cref="Operands"/> is a read-only copy of the list it was created
///         with, and an edit replaces an operation with a new one. The operand objects and the inline image
///         parameter dictionary are not copied, so an array or dictionary operand that is changed afterwards
///         changes the operation; share them only while nobody changes them. Under that condition, instances are
///         thread-safe.
///     </para>
///     <para>
///         <strong>Common operators.</strong> The text-showing operators are <c>Tj</c>, <c>TJ</c>, <c>'</c>
///         (move to the next line and show), and <c>"</c> (set spacing, next line, and show); removing exactly these
///         removes the visible text while the text object (<c>BT</c> … <c>ET</c>) and the font, position, and
///         spacing operators stay. Other groups: text objects <c>BT</c>, <c>ET</c>; text state <c>Tf</c>, <c>Tc</c>,
///         <c>Tw</c>, <c>Tz</c>, <c>TL</c>, <c>Tr</c>, <c>Ts</c>; text positioning <c>Td</c>, <c>TD</c>, <c>Tm</c>,
///         <c>T*</c>; path painting <c>S</c>, <c>s</c>, <c>f</c>, <c>F</c>, <c>f*</c>, <c>B</c>, <c>B*</c>, <c>b</c>,
///         <c>b*</c>; and drawing an image or form XObject <c>Do</c>. A shading is painted by <c>sh</c>.
///     </para>
/// </remarks>
public sealed class PdfContentOperation
{
    /// <summary>
    ///     The longest operator accepted, in bytes.
    /// </summary>
    /// <remarks>
    ///     The longest operator ISO 32000-2 defines has three characters; 64 leaves room for producer extensions in
    ///     <c>BX</c>/<c>EX</c> sections, while a longer run of regular bytes is binary garbage, not an operator.
    /// </remarks>
    internal const int MaxOperatorLength = 64;

    /// <summary>
    ///     The largest number of operands of one operation.
    /// </summary>
    /// <remarks>
    ///     No operator of ISO 32000-2 takes more than a few dozen operands (<c>scn</c> with an n-component color
    ///     space, at most 32 components per PDF 1.7 Annex C); 4,096 bounds the memory of one operation while
    ///     leaving ample room.
    /// </remarks>
    internal const int MaxOperands = 4096;

    /// <summary>
    ///     The operator of an inline image.
    /// </summary>
    internal const string InlineImageOperator = "BI";

    /// <summary>
    ///     The inline image key abbreviations of ISO 32000-2 Table 91 and their full names.
    /// </summary>
    private static readonly Dictionary<string, string> KeyAbbreviations = new(StringComparer.Ordinal)
    {
        ["BPC"] = "BitsPerComponent",
        ["CS"] = "ColorSpace",
        ["D"] = "Decode",
        ["DP"] = "DecodeParms",
        ["F"] = "Filter",
        ["H"] = "Height",
        ["IM"] = "ImageMask",
        ["I"] = "Interpolate",
        ["W"] = "Width",
        ["L"] = "Length",
    };

    /// <summary>
    ///     The inline image color space abbreviations of ISO 32000-2 Table 92 and their full names.
    /// </summary>
    private static readonly Dictionary<string, string> ColorSpaceAbbreviations = new(StringComparer.Ordinal)
    {
        ["G"] = "DeviceGray",
        ["RGB"] = "DeviceRGB",
        ["CMYK"] = "DeviceCMYK",
        ["I"] = "Indexed",
    };

    /// <summary>
    ///     The inline image filter abbreviations of ISO 32000-2 Table 92 and their full names.
    /// </summary>
    private static readonly Dictionary<string, string> FilterAbbreviations = new(StringComparer.Ordinal)
    {
        ["AHx"] = "ASCIIHexDecode",
        ["A85"] = "ASCII85Decode",
        ["LZW"] = "LZWDecode",
        ["Fl"] = "FlateDecode",
        ["RL"] = "RunLengthDecode",
        ["CCF"] = "CCITTFaxDecode",
        ["DCT"] = "DCTDecode",
    };

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfContentOperation"/> class for an operator and its
    ///     operands.
    /// </summary>
    /// <remarks>
    ///     The operator is checked to be something a reader reads back as the same operator: 1 to 64 regular ASCII
    ///     characters (no white space and no delimiters), not starting like a number (a digit, sign, or point), and
    ///     not <c>true</c>, <c>false</c>, or <c>null</c>, which are operands; the braces <c>{</c> and <c>}</c> are
    ///     accepted on their own. The operator is not checked against the operators ISO 32000-2 defines, so
    ///     compatibility operators of other producers can be written too. Inline images are created with
    ///     <see cref="CreateInlineImage"/>, so <c>BI</c>, <c>ID</c>, and <c>EI</c> are refused here. The operands are
    ///     copied into a read-only list; the objects are not copied. The operands are a span, not a list, so that an
    ///     array operand (a <see cref="PdfArray"/>, which is itself a list of objects) is always one operand: write
    ///     <c>new PdfContentOperation("TJ", array)</c> for one array operand and <c>new PdfContentOperation("m",
    ///     [.. list])</c> to pass the objects of a list as the operands.
    /// </remarks>
    /// <param name="operator">The operator, for example <c>re</c> or <c>Tj</c>.</param>
    /// <param name="operands">
    ///     The operands in written order, at most 4,096; each a direct object (no stream and no indirect reference,
    ///     also not inside an array or dictionary operand).
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="operator"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the operator is not valid as described, an operand is null or holds a stream or a reference, or
    ///     there are more than 4,096 operands.
    /// </exception>
    public PdfContentOperation(string @operator, params ReadOnlySpan<PdfObject> operands)
    {
        ArgumentNullException.ThrowIfNull(@operator);

        // Refuse what would not read back as this operator with these operands
        ValidateOperator(@operator);
        if (operands.Length > MaxOperands)
        {
            throw new ArgumentException($"An operation has at most {MaxOperands} operands.", nameof(operands));
        }

        for (var index = 0; index < operands.Length; index++)
        {
            if (operands[index] is not { } operand || !IsDirect(operand, 0))
            {
                throw new ArgumentException(
                    $"Operand {index} must be a direct object, not null, a stream, or a reference.",
                    nameof(operands));
            }
        }

        Operator = @operator;
        Operands = operands.ToArray().AsReadOnly();
        Offset = -1;
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfContentOperation"/> class from parsed values, without
    ///     checks.
    /// </summary>
    /// <remarks>
    ///     Used by <see cref="PdfContentParser"/>, which reads whatever the content holds: operators of any regular
    ///     bytes (ISO 8859-1 text) up to 64 bytes and operands that may contain references written in an array.
    /// </remarks>
    /// <param name="operator">The operator text; must not be null.</param>
    /// <param name="operands">The operands; owned by the operation from now on.</param>
    /// <param name="offset">The byte offset of the operation's first token.</param>
    internal PdfContentOperation(string @operator, PdfObject[] operands, int offset)
    {
        Operator = @operator;
        Operands = operands.AsReadOnly();
        Offset = offset;
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfContentOperation"/> class for an inline image.
    /// </summary>
    /// <param name="parameters">The image parameters as written.</param>
    /// <param name="data">The image data; owned by the operation from now on.</param>
    /// <param name="offset">The byte offset of <c>BI</c>, or -1.</param>
    private PdfContentOperation(PdfDictionary parameters, byte[] data, int offset)
    {
        Operator = InlineImageOperator;
        Operands = Array.Empty<PdfObject>().AsReadOnly();
        InlineImageParameters = parameters;
        InlineImageData = data;
        Offset = offset;
    }

    /// <summary>
    ///     Gets the operator, for example <c>re</c>, <c>Tj</c>, or <c>BI</c> for an inline image.
    /// </summary>
    /// <remarks>
    ///     Operators read from content are the bytes of the operator read as ISO 8859-1 text.
    /// </remarks>
    public string Operator { get; }

    /// <summary>
    ///     Gets the operands in written order; empty for an inline image.
    /// </summary>
    public IReadOnlyList<PdfObject> Operands { get; }

    /// <summary>
    ///     Gets a value indicating whether the operation is an inline image (<c>BI … ID … EI</c>).
    /// </summary>
    public bool IsInlineImage => InlineImageParameters is not null;

    /// <summary>
    ///     Gets the parameters of an inline image as written, abbreviated keys and names kept so the image is
    ///     written back faithfully; <see langword="null"/> for other operations.
    /// </summary>
    /// <remarks>
    ///     Use <see cref="GetExpandedInlineImageParameters"/> for the parameters with full keys and names.
    /// </remarks>
    public PdfDictionary? InlineImageParameters { get; }

    /// <summary>
    ///     Gets the data of an inline image as written (still encoded by its filters); empty for other operations.
    /// </summary>
    public ReadOnlyMemory<byte> InlineImageData { get; }

    /// <summary>
    ///     Gets the zero-based byte offset of the operation's first token (its first operand, or the operator when
    ///     it has none; <c>BI</c> for an inline image) in the content it was parsed from, or -1 for an operation
    ///     created by the application.
    /// </summary>
    public int Offset { get; }

    /// <summary>
    ///     Creates an inline image operation.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The parameters are written as given, so abbreviated keys (<c>/W</c>, <c>/H</c>, <c>/CS</c>,
    ///         <c>/BPC</c>, <c>/F</c>) and full keys are both accepted; they are not checked against ISO 32000-2
    ///         §8.9.7. The dictionary is not copied (changing it changes the operation); the data is copied.
    ///     </para>
    ///     <para>
    ///         An inline image ends at <c>EI</c>, which readers must find after the data. When the data is not
    ///         ASCII-encoded and its length is neither given (<c>/L</c>) nor computable from the parameters (an
    ///         unfiltered image in a device or indexed color space, or an image mask), data that holds <c>EI</c>
    ///         after white space may be split there when it is read back; give <c>/L</c> for such data.
    ///     </para>
    /// </remarks>
    /// <param name="parameters">The image parameters; must hold only direct objects.</param>
    /// <param name="data">The image data, encoded by the filters the parameters name.</param>
    /// <returns>The inline image operation, whose <see cref="Operator"/> is <c>BI</c>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="parameters"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when a parameter value holds a stream or a reference.</exception>
    public static PdfContentOperation CreateInlineImage(PdfDictionary parameters, ReadOnlyMemory<byte> data)
    {
        ArgumentNullException.ThrowIfNull(parameters);
        if (!IsDirect(parameters, 0))
        {
            throw new ArgumentException(
                "Inline image parameters may hold only direct objects, not streams or references.",
                nameof(parameters));
        }

        return new PdfContentOperation(parameters, data.ToArray(), -1);
    }

    /// <summary>
    ///     Writes operations as content-stream bytes.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The syntax is the deterministic syntax of the content builder: one operation per line, operands
    ///         separated by single spaces, integers as written, reals in plain invariant decimal rounded to ten
    ///         decimal places (keeping their decimal point, so they read back as reals), and names, strings, arrays,
    ///         and dictionaries in object syntax with its escapes. An inline image is written as <c>BI</c>, one
    ///         parameter per line, <c>ID</c>, a single space, the data, and <c>EI</c> on a line of its own.
    ///     </para>
    ///     <para>
    ///         Parsing the result gives the same operations (same operators, operand types, and values, reals
    ///         after rounding); comments and the original white space are not kept. Pure and thread-safe as long as
    ///         nobody changes the operations' objects meanwhile.
    ///     </para>
    ///     <para>
    ///         It pairs with <see cref="PdfContentParser.Parse(PdfStream, IPdfObjectResolver?)"/> for the
    ///         streams that <see cref="PdfPage.SetContent(IEnumerable{PdfContentOperation})"/> does not cover: parse the
    ///         data of a form XObject, a tiling pattern, or a Type 3 glyph procedure, edit the operations, and store
    ///         <c>PdfStream.Create(Serialize(operations))</c> with <see cref="PdfDocument.SetObject"/>. The resources
    ///         the operations name must still exist in the owner of the stream. The result is the bytes of a content
    ///         stream; it is not validated as a whole.
    ///     </para>
    /// </remarks>
    /// <param name="operations">The operations in order; may be empty.</param>
    /// <returns>A new array holding the content-stream bytes.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="operations"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when an operation is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an operand cannot be written: a name holding a NUL byte, an array or dictionary that contains
    ///     itself, or nesting deeper than 64 levels.
    /// </exception>
    public static byte[] Serialize(IEnumerable<PdfContentOperation> operations)
    {
        ArgumentNullException.ThrowIfNull(operations);

        // Write each operation through the one writer that also serves the content builder
        var writer = new ContentWriter();
        foreach (var operation in operations)
        {
            if (operation is null)
            {
                throw new ArgumentException("The operations must not contain null.", nameof(operations));
            }

            writer.Operation(operation);
        }

        return writer.ToArray();
    }

    /// <summary>
    ///     Creates a dictionary holding the inline image parameters with every abbreviation expanded.
    /// </summary>
    /// <remarks>
    ///     Applies ISO 32000-2 Tables 91 and 92: the keys <c>BPC</c>, <c>CS</c>, <c>D</c>, <c>DP</c>, <c>F</c>,
    ///     <c>H</c>, <c>IM</c>, <c>I</c>, <c>W</c>, and <c>L</c> become <c>BitsPerComponent</c>, <c>ColorSpace</c>,
    ///     <c>Decode</c>, <c>DecodeParms</c>, <c>Filter</c>, <c>Height</c>, <c>ImageMask</c>, <c>Interpolate</c>,
    ///     <c>Width</c>, and <c>Length</c>; the color space names <c>G</c>, <c>RGB</c>, <c>CMYK</c>, and <c>I</c>
    ///     (also inside a color space array) become <c>DeviceGray</c>, <c>DeviceRGB</c>, <c>DeviceCMYK</c>, and
    ///     <c>Indexed</c>; and the filter names <c>AHx</c>, <c>A85</c>, <c>LZW</c>, <c>Fl</c>, <c>RL</c>,
    ///     <c>CCF</c>, and <c>DCT</c> (alone or in an array) become their full names. Other keys and values are
    ///     kept; when a parameter is written in both forms, the later entry wins. Values that are not expanded are
    ///     shared with <see cref="InlineImageParameters"/>, not copied.
    /// </remarks>
    /// <returns>A new dictionary with the expanded parameters.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the operation is not an inline image.</exception>
    public PdfDictionary GetExpandedInlineImageParameters() =>
        ExpandInlineImageParameters(
            InlineImageParameters ?? throw new InvalidOperationException("The operation is not an inline image."));

    /// <summary>
    ///     Returns the operation in content-stream syntax, for diagnostics.
    /// </summary>
    /// <remarks>
    ///     Operations are written as <see cref="Serialize"/> writes them, without the final line feed. The data of
    ///     an inline image is summarized by its length instead of written out, for example
    ///     <c>BI /W 2 /H 2 ID (4 bytes) EI</c>.
    /// </remarks>
    /// <returns>The text of the operation.</returns>
    public override string ToString()
    {
        try
        {
            // Inline images: the parameters and the length of the data, which may be binary
            if (InlineImageParameters is { } parameters)
            {
                var text = new StringBuilder(InlineImageOperator);
                foreach (var (key, value) in parameters)
                {
                    text.Append(' ').Append(ToSyntax(key)).Append(' ').Append(ToSyntax(value));
                }

                return text.Append($" ID ({InlineImageData.Length} bytes) EI").ToString();
            }

            // Other operations: the serialized text without the line feed
            return Encoding.Latin1.GetString(Serialize([this])).TrimEnd('\n');
        }
        catch (InvalidOperationException)
        {
            // An operand that cannot be written must not make diagnostics throw
            return $"{Operator} (operands cannot be written)";
        }
    }

    /// <summary>
    ///     Creates an inline image operation from parsed values, without checks.
    /// </summary>
    /// <param name="parameters">The parameters as written; owned by the operation from now on.</param>
    /// <param name="data">The data; owned by the operation from now on.</param>
    /// <param name="offset">The byte offset of <c>BI</c>.</param>
    /// <returns>The operation.</returns>
    internal static PdfContentOperation CreateParsedInlineImage(PdfDictionary parameters, byte[] data, int offset) =>
        new(parameters, data, offset);

    /// <summary>
    ///     Creates a dictionary holding the given inline image parameters with every abbreviation expanded.
    /// </summary>
    /// <remarks>
    ///     The single implementation of the expansion described at <see cref="GetExpandedInlineImageParameters"/>,
    ///     also used by the parser to compute the data length while the operation does not exist yet.
    /// </remarks>
    /// <param name="parameters">The parameters as written.</param>
    /// <returns>A new dictionary with the expanded parameters.</returns>
    internal static PdfDictionary ExpandInlineImageParameters(PdfDictionary parameters)
    {
        var expanded = new PdfDictionary();
        foreach (var (key, value) in parameters)
        {
            // Expand the key, then the abbreviated names its value may hold
            var name = KeyAbbreviations.TryGetValue(key.Value, out var full) ? new PdfName(full) : key;
            expanded[name] = name.Value switch
            {
                "ColorSpace" => ExpandNames(value, ColorSpaceAbbreviations),
                "Filter" => ExpandNames(value, FilterAbbreviations),
                _ => value,
            };
        }

        return expanded;
    }

    /// <summary>
    ///     Expands abbreviated names in a value: the value itself when it is a name, or the names directly in it
    ///     when it is an array.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="abbreviations">The abbreviations and their full names.</param>
    /// <returns>The value with expanded names; a new array when the value is an array, otherwise a name or the value.</returns>
    private static PdfObject ExpandNames(PdfObject value, Dictionary<string, string> abbreviations) => value switch
    {
        PdfName name => ExpandName(name, abbreviations),
        PdfArray array => new PdfArray(array.Select(item => item is PdfName name ? ExpandName(name, abbreviations) : item)),
        _ => value,
    };

    /// <summary>
    ///     Expands one abbreviated name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <param name="abbreviations">The abbreviations and their full names.</param>
    /// <returns>The full name, or the name itself when it is not an abbreviation.</returns>
    private static PdfName ExpandName(PdfName name, Dictionary<string, string> abbreviations) =>
        abbreviations.TryGetValue(name.Value, out var full) ? new PdfName(full) : name;

    /// <summary>
    ///     Checks that an operator reads back as the same operator.
    /// </summary>
    /// <param name="operator">The operator.</param>
    /// <exception cref="ArgumentException">Thrown when the operator is not valid (see the constructor).</exception>
    private static void ValidateOperator(string @operator)
    {
        // The braces are delimiters that the lexer passes on as operators of their own
        if (@operator is "{" or "}")
        {
            return;
        }

        // A run of regular ASCII bytes that does not start like a number and is no operand keyword
        var valid = @operator.Length is > 0 and <= MaxOperatorLength &&
                    @operator.All(character => character is > ' ' and < (char)0x7F && Lexer.IsRegular((byte)character)) &&
                    @operator[0] is not ('+' or '-' or '.' or (>= '0' and <= '9')) &&
                    @operator is not ("true" or "false" or "null");
        if (!valid)
        {
            throw new ArgumentException(
                $"'{@operator}' is not a valid operator: use 1 to {MaxOperatorLength} printable ASCII characters " +
                "without white space or delimiters, not starting like a number, and not true, false, or null.",
                nameof(@operator));
        }

        // Inline images have their own syntax and factory
        if (@operator is InlineImageOperator or "ID" or "EI")
        {
            throw new ArgumentException(
                "Inline images are created with CreateInlineImage, not as an operator.",
                nameof(@operator));
        }
    }

    /// <summary>
    ///     Determines whether a value holds only direct objects, so it can be written inline in a content stream.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="depth">
    ///     The nesting depth; values nested deeper than 64 levels are left to the serializer, which refuses them.
    /// </param>
    /// <returns><see langword="false"/> when the value is or contains a reference or a stream.</returns>
    private static bool IsDirect(PdfObject value, int depth) => value switch
    {
        PdfReference or PdfStream => false,
        _ when depth > ObjectParser.MaxNestingDepth => true,
        PdfDictionary dictionary => dictionary.Values.All(item => IsDirect(item, depth + 1)),
        PdfArray array => array.All(item => IsDirect(item, depth + 1)),
        _ => true,
    };

    /// <summary>
    ///     Writes one value in object syntax as text, for <see cref="ToString"/>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <returns>The text.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the value cannot be written.</exception>
    private static string ToSyntax(PdfObject value)
    {
        var writer = new ContentWriter();
        writer.Value(value);
        return Encoding.Latin1.GetString(writer.ToArray());
    }
}
