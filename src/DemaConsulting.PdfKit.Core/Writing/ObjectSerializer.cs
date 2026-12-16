using System.Globalization;
using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;
using DemaConsulting.PdfKit.Security;

namespace DemaConsulting.PdfKit.Writing;

/// <summary>
///     The choices that control how <see cref="ObjectSerializer"/> writes objects.
/// </summary>
/// <remarks>
///     Immutable and thread-safe, provided the collections passed in are not modified while a serializer uses them.
/// </remarks>
/// <param name="CompressStreams">
///     Whether streams that have no <c>/Filter</c> and no <c>/DecodeParms</c> (other than XMP metadata streams)
///     are Flate-compressed on output.
/// </param>
/// <param name="Remap">
///     The written identity of each in-memory object, used to renumber references on a full save; a reference
///     whose target is not in the map is written as <c>null</c>. <see langword="null"/> to write references
///     unchanged (incremental save).
/// </param>
/// <param name="TrackedObjects">
///     The objects whose written positions are recorded, compared by reference identity; empty for none.
/// </param>
/// <param name="Resolver">
///     The resolver used to follow a stream's <c>/Filter</c> and <c>/DecodeParms</c> entries (and filter-array
///     elements) given as indirect references, so that a crypt filter named through a reference is not written
///     either; <see langword="null"/> when the written values hold no such references, in which case references
///     are written as they are.
/// </param>
/// <param name="Encryptor">
///     The security handler that encrypts the strings and streams of the objects written with
///     <see cref="ObjectSerializer.WriteIndirectObject"/> (except the encryption dictionary itself); <see langword="null"/>
///     writes everything in the clear. Direct values written without an object (the bodies packed into object
///     streams, the trailer) are never encrypted.
/// </param>
internal sealed record SerializerSettings(
    bool CompressStreams,
    IReadOnlyDictionary<PdfObjectId, PdfObjectId>? Remap,
    IReadOnlyCollection<PdfObject> TrackedObjects,
    IPdfObjectResolver? Resolver,
    StandardSecurityHandler? Encryptor = null)
{
    /// <summary>
    ///     Gets settings that write streams as they are, references unchanged, track nothing, follow no
    ///     references, and encrypt nothing.
    /// </summary>
    public static SerializerSettings Plain { get; } = new(false, null, [], null);
}

/// <summary>
///     Writes PDF objects in PDF syntax (ISO 32000-2 §7.3) to a <see cref="PdfOutput"/>.
/// </summary>
/// <remarks>
///     <para>
///         The serializer is the single place that turns the object model into bytes, so that every writer (full
///         save, incremental update, object streams, cross-reference streams) produces identical syntax. The
///         output is deterministic and readable by PdfKit's own parser: integers are invariant decimal; reals
///         never use an exponent and always contain a decimal point; names escape every byte outside the regular
///         printable range as <c>#XX</c>; strings keep their literal or hexadecimal form; containers use single
///         spaces; streams always carry a direct <c>/Length</c> equal to the bytes written.
///     </para>
///     <para>
///         The serializer never changes the objects it writes. A stream's <c>/Length</c>, the <c>/Filter</c> of a
///         stream compressed on output, and the removal of crypt filters exist only in the written bytes. Stream data
///         is always held decrypted, so the crypt filters (and the decode parameters that belong to them) of a stored
///         stream are never written; entries given as indirect references are followed through
///         <see cref="SerializerSettings.Resolver"/> and, when they name a crypt filter, written inline without it.
///         When <see cref="SerializerSettings.Encryptor"/> is set, the strings and stream data of every indirect
///         object except the encryption dictionary are encrypted as they are written (after compression, so the
///         <c>/Length</c> is the encrypted length), the <c>/Contents</c> string of a signature dictionary stays in the
///         clear, and a metadata stream that the document leaves unencrypted is written with an <c>/Identity</c> crypt
///         filter in front of its filters.
///         Cyclic direct objects, nesting deeper than the parser accepts, and names
///         containing a NUL byte cannot be written and are reported as <see cref="InvalidOperationException"/>
///         rather than producing a file that cannot be read back. Instances are not thread-safe; one instance
///         serves one save operation.
///     </para>
/// </remarks>
internal sealed class ObjectSerializer
{
    /// <summary>
    ///     The number of decimal places a real number keeps; smaller fractions are rounded away.
    /// </summary>
    /// <remarks>
    ///     Ten places are far finer than any PDF coordinate needs (1/72 inch units) and keep the plain decimal
    ///     form short; values whose magnitude is below 5E-11 are written as <c>0.0</c>.
    /// </remarks>
    private const int RealDecimals = 10;

    /// <summary>
    ///     The uppercase hexadecimal digits, indexed by nibble value.
    /// </summary>
    private static readonly byte[] HexDigits = "0123456789ABCDEF"u8.ToArray();

    /// <summary>
    ///     The containers currently being written, used to detect a container that contains itself.
    /// </summary>
    private readonly HashSet<PdfObject> _inProgress = new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The tracked objects, by reference identity.
    /// </summary>
    private readonly HashSet<PdfObject> _tracked;

    /// <summary>
    ///     The written positions of the tracked objects, by reference identity.
    /// </summary>
    private readonly Dictionary<PdfObject, List<(long Offset, long Length)>> _positions =
        new(ReferenceEqualityComparer.Instance);

    /// <summary>
    ///     The identity of the indirect object being written when its strings and stream data are encrypted; null when
    ///     nothing is encrypted (no encryptor, the encryption dictionary, or no object).
    /// </summary>
    private PdfObjectId? _encryptionId;

    /// <summary>
    ///     Whether the string being written is one the standard leaves in the clear inside an encrypted object.
    /// </summary>
    private bool _isClearString;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ObjectSerializer"/> class.
    /// </summary>
    /// <param name="output">The output to write to.</param>
    /// <param name="settings">The serialization choices.</param>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public ObjectSerializer(PdfOutput output, SerializerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(settings);
        Output = output;
        Settings = settings;
        _tracked = new HashSet<PdfObject>(settings.TrackedObjects, ReferenceEqualityComparer.Instance);
    }

    /// <summary>
    ///     Gets the output the serializer writes to.
    /// </summary>
    public PdfOutput Output { get; }

    /// <summary>
    ///     Gets the serialization choices.
    /// </summary>
    public SerializerSettings Settings { get; }

    /// <summary>
    ///     Gets the positions recorded for the tracked objects written so far: for each object written at least
    ///     once, the absolute offset and length of every place it was written, delimiters included.
    /// </summary>
    public IReadOnlyDictionary<PdfObject, List<(long Offset, long Length)>> Positions => _positions;

    /// <summary>
    ///     Serializes a direct value to a new byte array.
    /// </summary>
    /// <remarks>
    ///     Used for the bodies of objects packed into an object stream, which are written into the stream data
    ///     rather than directly to the file. Positions are not tracked, because bytes inside a compressed stream
    ///     cannot be patched in place.
    /// </remarks>
    /// <param name="value">The value; must not be a stream.</param>
    /// <param name="settings">The serialization choices (only <see cref="SerializerSettings.Remap"/> applies).</param>
    /// <returns>The bytes of the value.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the value cannot be written (see <see cref="WriteValue"/>).</exception>
    public static byte[] ToBytes(PdfObject value, SerializerSettings settings)
    {
        ArgumentNullException.ThrowIfNull(value);
        ArgumentNullException.ThrowIfNull(settings);

        // Serialize into memory with tracking disabled; packed objects are encrypted with their object stream
        using var memory = new MemoryStream();
        using (var output = new PdfOutput(memory))
        {
            var serializer = new ObjectSerializer(output, settings with { TrackedObjects = [], Encryptor = null });
            serializer.WriteValue(value);
            output.Flush();
        }

        return memory.ToArray();
    }

    /// <summary>
    ///     Formats a real number as plain decimal PDF syntax.
    /// </summary>
    /// <remarks>
    ///     PDF numbers have no exponent syntax (ISO 32000-2 §7.3.3), so the shortest round-trip text of the value
    ///     rounded to <see cref="RealDecimals"/> places is expanded to plain decimal form. The result always
    ///     contains a decimal point so that it reads back as a real, and negative zero is written as
    ///     <c>0.0</c>. Examples: 1E-07 → <c>0.0000001</c>; 1E+20 → <c>100000000000000000000.0</c>; 1E-11 →
    ///     <c>0.0</c>. Pure and thread-safe.
    /// </remarks>
    /// <param name="value">The value; must be finite (as every <see cref="PdfReal"/> is).</param>
    /// <returns>The PDF text of the value.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is not finite.</exception>
    public static string FormatReal(double value)
    {
        if (!double.IsFinite(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), value, "A PDF real number must be finite.");
        }

        // Round away sub-precision noise; zero of either sign is written without a sign
        var rounded = Math.Round(value, RealDecimals, MidpointRounding.AwayFromZero);
        if (rounded is 0)
        {
            return "0.0";
        }

        // Start from the shortest round-trip text and expand any exponent into plain digits
        var text = rounded.ToString("R", CultureInfo.InvariantCulture);
        var exponentIndex = text.IndexOfAny(['E', 'e']);
        if (exponentIndex >= 0)
        {
            text = ExpandExponent(
                text[..exponentIndex],
                int.Parse(text[(exponentIndex + 1)..], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
        }

        return text.Contains('.') ? text : text + ".0";
    }

    /// <summary>
    ///     Writes an indirect object: <c>n g obj</c>, the value, and <c>endobj</c>.
    /// </summary>
    /// <param name="id">The identity to write in the header (already the written identity; it is not remapped).</param>
    /// <param name="value">The value; may be a stream.</param>
    /// <returns>The offset of the object header, for the cross-reference entry.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the value cannot be written (see <see cref="WriteValue"/>).</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the value is a stream whose indirect <c>/Filter</c> or <c>/DecodeParms</c> cannot be followed
    ///     through <see cref="SerializerSettings.Resolver"/> (a reference cycle or an unreadable object).
    /// </exception>
    public long WriteIndirectObject(PdfObjectId id, PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);

        // Header, body, and trailer keyword each on their own line; the object's identity selects the key of its
        // strings and stream data, except for the encryption dictionary, which stays in the clear
        var offset = Output.Position;
        Output.WriteAscii(string.Create(CultureInfo.InvariantCulture, $"{id.Number} {id.Generation} obj\n"));
        _encryptionId = Settings.Encryptor is { } encryptor && encryptor.EncryptDictionaryId != id ? id : null;
        try
        {
            if (value is PdfStream stream)
            {
                WriteStream(stream);
            }
            else
            {
                WriteValue(value);
            }
        }
        finally
        {
            _encryptionId = null;
        }

        Output.WriteAscii("\nendobj\n");
        return offset;
    }

    /// <summary>
    ///     Writes a direct value.
    /// </summary>
    /// <remarks>
    ///     References are written through <see cref="SerializerSettings.Remap"/>. When the value is tracked, its
    ///     position is recorded.
    /// </remarks>
    /// <param name="value">The value; must not be a stream (streams are indirect objects only).</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="value"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the value is or contains a stream, contains itself, nests more than
    ///     <see cref="ObjectParser.MaxNestingDepth"/> containers deep, or contains a name with a NUL byte.
    /// </exception>
    public void WriteValue(PdfObject value)
    {
        ArgumentNullException.ThrowIfNull(value);
        WriteNested(value, 0);
    }

    /// <summary>
    ///     Expands the mantissa and exponent of a number in exponent notation into plain decimal digits.
    /// </summary>
    /// <param name="mantissa">The mantissa, for example <c>-1.25</c>.</param>
    /// <param name="exponent">The power of ten.</param>
    /// <returns>The plain decimal text, possibly without a decimal point.</returns>
    private static string ExpandExponent(string mantissa, int exponent)
    {
        // Separate the sign, the digits, and where the decimal point sits among them
        var negative = mantissa.StartsWith('-');
        var unsigned = negative ? mantissa[1..] : mantissa;
        var point = unsigned.IndexOf('.');
        var digits = point < 0 ? unsigned : unsigned.Remove(point, 1);
        var newPoint = (point < 0 ? unsigned.Length : point) + exponent;

        // Move the point, padding with zeros on whichever side runs out of digits
        string plain;
        if (newPoint <= 0)
        {
            plain = "0." + new string('0', -newPoint) + digits;
        }
        else if (newPoint >= digits.Length)
        {
            plain = digits + new string('0', newPoint - digits.Length);
        }
        else
        {
            plain = digits[..newPoint] + "." + digits[newPoint..];
        }

        return negative ? "-" + plain : plain;
    }

    /// <summary>
    ///     Determines whether a name byte must be written as a <c>#XX</c> escape.
    /// </summary>
    /// <param name="value">The byte.</param>
    /// <returns>
    ///     <see langword="true"/> for bytes outside <c>0x21</c>–<c>0x7E</c> and for the delimiters and the
    ///     number sign, which would end or change the name.
    /// </returns>
    private static bool NeedsNameEscape(byte value) =>
        value is < 0x21 or > 0x7E or (byte)'(' or (byte)')' or (byte)'<' or (byte)'>' or (byte)'[' or (byte)']'
            or (byte)'{' or (byte)'}' or (byte)'/' or (byte)'%' or (byte)'#';

    /// <summary>
    ///     Writes a value at a nesting depth, recording its position when it is tracked.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="depth">The number of containers enclosing the value.</param>
    /// <exception cref="InvalidOperationException">Thrown when the value cannot be written.</exception>
    private void WriteNested(PdfObject value, int depth)
    {
        var start = Output.Position;
        switch (value)
        {
            case PdfNull:
                Output.WriteAscii("null");
                break;
            case PdfBoolean boolean:
                Output.WriteAscii(boolean.Value ? "true" : "false");
                break;
            case PdfInteger integer:
                Output.WriteAscii(integer.Value.ToString(CultureInfo.InvariantCulture));
                break;
            case PdfReal real:
                Output.WriteAscii(FormatReal(real.Value));
                break;
            case PdfName name:
                WriteName(name);
                break;
            case PdfString text:
                WriteString(text);
                break;
            case PdfReference reference:
                WriteReference(reference);
                break;
            case PdfArray array:
                WriteContainer(array, depth + 1, () => WriteArrayBody(array, depth + 1));
                break;
            case PdfDictionary dictionary:
                WriteContainer(dictionary, depth + 1, () => WriteDictionaryBody(dictionary, null, depth + 1));
                break;
            case PdfStream:
                throw new InvalidOperationException(
                    "A stream can only be written as an indirect object; add it to the document and refer to it.");
            default:
                throw new InvalidOperationException($"The object type {value.GetType().Name} cannot be written.");
        }

        Track(value, start);
    }

    /// <summary>
    ///     Records the position of a value just written, when it is tracked.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="start">The offset of its first byte.</param>
    private void Track(PdfObject value, long start)
    {
        if (!_tracked.Contains(value))
        {
            return;
        }

        if (!_positions.TryGetValue(value, out var list))
        {
            list = [];
            _positions.Add(value, list);
        }

        list.Add((start, Output.Position - start));
    }

    /// <summary>
    ///     Writes a container after checking the nesting depth and that it does not contain itself.
    /// </summary>
    /// <param name="container">The array or dictionary.</param>
    /// <param name="depth">The nesting depth of the container (1 for an outermost container).</param>
    /// <param name="writeBody">Writes the container's delimiters and contents.</param>
    /// <exception cref="InvalidOperationException">Thrown when the container is too deep or contains itself.</exception>
    private void WriteContainer(PdfObject container, int depth, Action writeBody)
    {
        // The parser refuses deeper nesting, so writing it would produce an unreadable file
        if (depth > ObjectParser.MaxNestingDepth)
        {
            throw new InvalidOperationException(
                $"The object nests arrays and dictionaries more than {ObjectParser.MaxNestingDepth} levels deep.");
        }

        // A direct container that contains itself has no finite serialization
        if (!_inProgress.Add(container))
        {
            throw new InvalidOperationException(
                "A direct array or dictionary contains itself; use an indirect reference to form a cycle.");
        }

        try
        {
            writeBody();
        }
        finally
        {
            _inProgress.Remove(container);
        }
    }

    /// <summary>
    ///     Writes the delimiters and elements of an array, separated by single spaces.
    /// </summary>
    /// <param name="array">The array.</param>
    /// <param name="depth">The nesting depth of the array.</param>
    private void WriteArrayBody(PdfArray array, int depth)
    {
        Output.WriteByte((byte)'[');
        for (var i = 0; i < array.Count; i++)
        {
            if (i > 0)
            {
                Output.WriteByte((byte)' ');
            }

            WriteNested(array[i], depth);
        }

        Output.WriteByte((byte)']');
    }

    /// <summary>
    ///     Writes the delimiters and entries of a dictionary in insertion order, applying stream overrides.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="overrides">
    ///     Entries to write instead of the stored ones, in the stored key's position when present and appended
    ///     otherwise; a <see langword="null"/> value omits the entry. The last override of a key wins;
    ///     <see langword="null"/> for none. The dictionary itself is not changed.
    /// </param>
    /// <param name="depth">The nesting depth of the dictionary.</param>
    private void WriteDictionaryBody(PdfDictionary dictionary, IReadOnlyList<KeyValuePair<PdfName, PdfObject?>>? overrides, int depth)
    {
        Output.WriteAscii("<<");
        var first = true;

        // The value of a signature is the one string an encrypted file never encrypts
        var keepContentsClear = _encryptionId is not null &&
                                dictionary.Get(PdfNames.Contents) is PdfString &&
                                Settings.Encryptor!.IsSignatureDictionary(dictionary);

        // Stored entries, each replaced by its override when one exists
        foreach (var (key, stored) in dictionary)
        {
            PdfObject? value = stored;
            foreach (var (overrideKey, overrideValue) in overrides ?? [])
            {
                if (overrideKey == key)
                {
                    value = overrideValue;
                }
            }

            if (value is not null)
            {
                WriteEntry(key, value, depth, ref first, isClear: keepContentsClear && key == PdfNames.Contents && value is PdfString);
            }
        }

        // Overrides for keys the dictionary does not have are appended
        foreach (var (key, value) in overrides ?? [])
        {
            if (value is not null && !dictionary.ContainsKey(key))
            {
                WriteEntry(key, value, depth, ref first);
            }
        }

        Output.WriteAscii(">>");
    }

    /// <summary>
    ///     Writes one dictionary entry, preceded by a space unless it is the first.
    /// </summary>
    /// <param name="key">The key.</param>
    /// <param name="value">The value.</param>
    /// <param name="depth">The nesting depth of the dictionary.</param>
    /// <param name="first">Whether no entry has been written yet; cleared by this method.</param>
    /// <param name="isClear">Whether the value is a string that an encrypted file leaves in the clear.</param>
    private void WriteEntry(PdfName key, PdfObject value, int depth, ref bool first, bool isClear = false)
    {
        if (!first)
        {
            Output.WriteByte((byte)' ');
        }

        first = false;
        WriteName(key);
        Output.WriteByte((byte)' ');
        _isClearString = isClear;
        try
        {
            WriteNested(value, depth);
        }
        finally
        {
            _isClearString = false;
        }
    }

    /// <summary>
    ///     Computes the <c>/Filter</c> and <c>/DecodeParms</c> a stream is written with: its stored entries
    ///     without crypt filters.
    /// </summary>
    /// <remarks>
    ///     The single rule for what a stream's filter entries look like on output, shared by
    ///     <see cref="WriteIndirectObject"/> and by the full save, which walks the written entries to decide which
    ///     objects are reachable (an object referred to only by a removed entry is not written). Entries given as
    ///     indirect references are followed through <paramref name="resolver"/>; on a removal the changed entries
    ///     are direct values that may still hold references, which are written like any other. Has no side effects;
    ///     the dictionary is not changed.
    /// </remarks>
    /// <param name="dictionary">The stream dictionary; must not be null.</param>
    /// <param name="resolver">The resolver for indirect entries; may be null, in which case references are not followed.</param>
    /// <param name="filter">Receives the <c>/Filter</c> to write, or <see langword="null"/> to omit it.</param>
    /// <param name="parameters">Receives the <c>/DecodeParms</c> to write, or <see langword="null"/> to omit it.</param>
    /// <returns>
    ///     <see langword="true"/> when a crypt filter was removed and the outputs replace the stored entries;
    ///     <see langword="false"/> when the stored entries are written as they are (the outputs are those entries).
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="dictionary"/> is null.</exception>
    /// <exception cref="PdfFormatException">Thrown by the resolver when an indirect entry cannot be followed.</exception>
    public static bool TryGetWrittenFilterEntries(
        PdfDictionary dictionary,
        IPdfObjectResolver? resolver,
        out PdfObject? filter,
        out PdfObject? parameters)
    {
        ArgumentNullException.ThrowIfNull(dictionary);
        return FilterPipeline.TryRemoveCryptFilters(
            dictionary.Get(PdfNames.Filter),
            dictionary.Get(PdfNames.DecodeParms),
            resolver,
            out filter,
            out parameters);
    }

    /// <summary>
    ///     Writes a stream: its dictionary with a direct <c>/Length</c> (with <c>/Filter</c> when compressed on
    ///     output, and always without crypt filters), then the data between <c>stream</c> and <c>endstream</c>.
    /// </summary>
    /// <param name="stream">The stream.</param>
    /// <exception cref="InvalidOperationException">Thrown when the dictionary cannot be written.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown by <see cref="SerializerSettings.Resolver"/> when an indirect filter entry cannot be followed.
    /// </exception>
    private void WriteStream(PdfStream stream)
    {
        // Crypt filters are never written, even when named through an indirect entry: the data is in the clear
        // and the written file has no /Encrypt
        var overrides = new List<KeyValuePair<PdfName, PdfObject?>>(3);
        var hasFilter = stream.Dictionary.ContainsKey(PdfNames.Filter);
        var hasParameters = stream.Dictionary.ContainsKey(PdfNames.DecodeParms);
        if (TryGetWrittenFilterEntries(stream.Dictionary, Settings.Resolver, out var filter, out var parameters))
        {
            overrides.Add(new(PdfNames.Filter, filter));
            overrides.Add(new(PdfNames.DecodeParms, parameters));
            hasFilter = filter is not null;
            hasParameters = parameters is not null;
        }

        // Compress unfiltered streams when asked, except XMP metadata, which stays searchable; the filter entries
        // as finally written are kept, because the identity crypt filter below is put in front of them
        var data = stream.EncodedData;
        var writtenFilter = filter;
        var writtenParameters = parameters;
        if (ShouldCompress(stream.Dictionary, hasFilter, hasParameters))
        {
            data = FlateFilter.Encode(data.Span);
            overrides.RemoveAll(entry => entry.Key == PdfNames.Filter);
            overrides.Add(new(PdfNames.Filter, PdfNames.FlateDecode));
            writtenFilter = PdfNames.FlateDecode;
            writtenParameters = null;
        }

        // Encrypt what is written, after compression; a metadata stream the document leaves in the clear is marked
        // with the identity crypt filter instead, so that a reader does not decrypt it
        if (_encryptionId is { } encryptionId)
        {
            var encryptor = Settings.Encryptor!;
            if (encryptor.IsMetadataLeftInClear(stream.Dictionary))
            {
                // The entries as finally written: stored (or crypt-free) entries, or the compression filter
                var (identityFilter, identityParameters) = WithIdentityCryptFilter(writtenFilter, writtenParameters, Settings.Resolver);
                overrides.RemoveAll(entry => entry.Key == PdfNames.Filter || entry.Key == PdfNames.DecodeParms);
                overrides.Add(new(PdfNames.Filter, identityFilter));
                overrides.Add(new(PdfNames.DecodeParms, identityParameters));
            }
            else
            {
                data = encryptor.EncryptStreamData(encryptionId, stream.Dictionary, data);
            }
        }

        // The length is always the bytes really written, as a direct integer
        overrides.Insert(0, new(PdfNames.Length, new PdfInteger(data.Length)));

        // Dictionary, then the data framed by the keywords on their own lines
        var start = Output.Position;
        WriteContainer(stream.Dictionary, 1, () => WriteDictionaryBody(stream.Dictionary, overrides, 1));
        Track(stream.Dictionary, start);
        Output.WriteAscii("\nstream\n");
        Output.Write(data.Span);
        Output.WriteAscii("\nendstream");
        Track(stream, start);
    }

    /// <summary>
    ///     Puts the <c>/Crypt</c> filter with the <c>/Identity</c> crypt filter in front of a stream's filters, which
    ///     marks the stream as left in the clear (ISO 32000-2 §7.6.6).
    /// </summary>
    /// <param name="filter">The <c>/Filter</c> entry as written without the new filter; null for none.</param>
    /// <param name="parameters">The <c>/DecodeParms</c> entry as written; null for none.</param>
    /// <param name="resolver">The resolver for entries given as references; may be null.</param>
    /// <returns>The <c>/Filter</c> and <c>/DecodeParms</c> to write.</returns>
    /// <exception cref="PdfFormatException">Thrown by the resolver when an entry cannot be followed.</exception>
    private static (PdfObject Filter, PdfObject Parameters) WithIdentityCryptFilter(
        PdfObject? filter,
        PdfObject? parameters,
        IPdfObjectResolver? resolver)
    {
        var identity = new PdfDictionary
        {
            { PdfNames.Type, new PdfName("CryptFilterDecodeParms") },
            { "Name", new PdfName("Identity") },
        };
        var crypt = new PdfName("Crypt");

        // Entries given as references are followed, so that the new arrays hold values
        var resolvedFilter = resolver is null || filter is null ? filter : resolver.Resolve(filter);
        var resolvedParameters = resolver is null || parameters is null ? parameters : resolver.Resolve(parameters);
        if (resolvedFilter is null or PdfNull)
        {
            return (crypt, identity);
        }

        // The crypt filter comes first; the decode parameters stay aligned with their filters
        var filters = new PdfArray { crypt };
        var parameterList = new PdfArray { identity };
        var parameterArray = resolvedParameters as PdfArray;
        var names = resolvedFilter as PdfArray ?? [resolvedFilter];
        for (var i = 0; i < names.Count; i++)
        {
            filters.Add(names[i]);
            parameterList.Add(GetOwnParameters(resolvedParameters, parameterArray, i));
        }

        return (filters, parameterList);
    }

    /// <summary>
    ///     Gets the decode parameters that belong to the filter at a position.
    /// </summary>
    /// <param name="parameters">The <c>/DecodeParms</c> entry; may be null.</param>
    /// <param name="parameterArray">The entry as an array, or null when it is not one.</param>
    /// <param name="index">The position of the filter.</param>
    /// <returns>The parameters, or null for none.</returns>
    private static PdfObject GetOwnParameters(PdfObject? parameters, PdfArray? parameterArray, int index)
    {
        if (parameterArray is not null)
        {
            return index < parameterArray.Count ? parameterArray[index] : PdfNull.Instance;
        }

        // A single parameter dictionary belongs to the first filter
        return index == 0 && parameters is PdfDictionary single ? single : PdfNull.Instance;
    }

    /// <summary>
    ///     Determines whether a stream is compressed on output.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="hasFilter">Whether the stream is written with a <c>/Filter</c>.</param>
    /// <param name="hasParameters">Whether the stream is written with <c>/DecodeParms</c>.</param>
    /// <returns>
    ///     <see langword="true"/> when compression is enabled and the stream is written with no <c>/Filter</c>, no
    ///     <c>/DecodeParms</c>, and is not an XMP metadata stream.
    /// </returns>
    private bool ShouldCompress(PdfDictionary dictionary, bool hasFilter, bool hasParameters) =>
        Settings.CompressStreams &&
        !hasFilter &&
        !hasParameters &&
        !StandardSecurityHandler.IsMetadataStream(dictionary, Settings.Resolver);

    /// <summary>
    ///     Writes a name with its leading slash, escaping bytes that are not regular printable characters.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <exception cref="InvalidOperationException">Thrown when the name contains a NUL byte, which PDF cannot express.</exception>
    private void WriteName(PdfName name)
    {
        Output.WriteByte((byte)'/');
        foreach (var b in name.Bytes.Span)
        {
            if (b == 0)
            {
                throw new InvalidOperationException($"The name {name} contains a NUL byte, which cannot be written.");
            }

            if (NeedsNameEscape(b))
            {
                Output.Write([(byte)'#', HexDigits[b >> 4], HexDigits[b & 0x0F]]);
            }
            else
            {
                Output.WriteByte(b);
            }
        }
    }

    /// <summary>
    ///     Writes a string in the syntax recorded in its <see cref="PdfString.Format"/>.
    /// </summary>
    /// <remarks>
    ///     A literal string escapes the backslash and both parentheses, and writes CR and LF as <c>\r</c> and
    ///     <c>\n</c> because readers normalize raw line breaks inside literals; every other byte is written raw,
    ///     so binary strings survive. A hexadecimal string writes uppercase digit pairs.
    /// </remarks>
    /// <param name="text">The string.</param>
    private void WriteString(PdfString text)
    {
        // Inside an encrypted object the stored (plain) bytes are written encrypted, in the same syntax
        ReadOnlySpan<byte> bytes = _encryptionId is { } id && !_isClearString
            ? Settings.Encryptor!.EncryptString(id, text.Bytes.Span)
            : text.Bytes.Span;
        if (text.Format == PdfStringFormat.Hexadecimal)
        {
            Output.WriteByte((byte)'<');
            foreach (var b in bytes)
            {
                Output.Write([HexDigits[b >> 4], HexDigits[b & 0x0F]]);
            }

            Output.WriteByte((byte)'>');
            return;
        }

        Output.WriteByte((byte)'(');
        foreach (var b in bytes)
        {
            switch (b)
            {
                case (byte)'\\' or (byte)'(' or (byte)')':
                    Output.Write([(byte)'\\', b]);
                    break;
                case (byte)'\r':
                    Output.Write("\\r"u8);
                    break;
                case (byte)'\n':
                    Output.Write("\\n"u8);
                    break;
                default:
                    Output.WriteByte(b);
                    break;
            }
        }

        Output.WriteByte((byte)')');
    }

    /// <summary>
    ///     Writes a reference as <c>n g R</c>, through the remap when one is set.
    /// </summary>
    /// <param name="reference">The reference.</param>
    private void WriteReference(PdfReference reference)
    {
        // A reference to an object that is not written (free, missing, or unreachable) becomes null
        var id = reference.Id;
        if (Settings.Remap is { } remap && !remap.TryGetValue(id, out id))
        {
            Output.WriteAscii("null");
            return;
        }

        Output.WriteAscii(string.Create(CultureInfo.InvariantCulture, $"{id.Number} {id.Generation} R"));
    }
}
