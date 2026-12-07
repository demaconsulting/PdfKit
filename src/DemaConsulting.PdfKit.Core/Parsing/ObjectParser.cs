using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     Builds object-model values from lexical tokens: direct objects, and indirect objects with their
///     stream data.
/// </summary>
/// <remarks>
///     <para>
///         The parser implements the object syntax of ISO 32000-2 §7.3: it turns the tokens of the
///         <see cref="Lexer"/> into <see cref="PdfObject"/> instances, recognizes <c>n g R</c> references with a
///         two-token lookahead, and parses <c>n g obj … endobj</c> indirect objects including stream data.
///     </para>
///     <para>
///         Robustness rules: arrays and dictionaries may nest at most <see cref="MaxNestingDepth"/> levels, so
///         hostile input cannot exhaust the call stack. A stream whose <c>/Length</c> is missing, wrong, or an
///         unresolvable reference is delimited by searching for the <c>endstream</c> keyword instead. A missing
///         <c>endobj</c>, a dictionary entry without a value, an empty object body, and references with
///         out-of-range numbers (read as null) are tolerated. Duplicate dictionary keys keep the last value.
///         Anything else that is not valid syntax is reported as <see cref="PdfFormatException"/> with an offset.
///     </para>
///     <para>
///         The parser never decrypts: it returns values exactly as written, which leaves decryption to the
///         object store. It holds the lexer's position and is therefore not thread-safe. Stream data is a slice
///         of the lexer's memory, not a copy.
///     </para>
/// </remarks>
internal sealed class ObjectParser
{
    /// <summary>
    ///     The maximum depth of nested arrays and dictionaries.
    /// </summary>
    /// <remarks>
    ///     Real documents rarely nest more than ten levels; 64 leaves ample room while keeping the recursive
    ///     descent far from exhausting the stack.
    /// </remarks>
    public const int MaxNestingDepth = 64;

    /// <summary>
    ///     The keyword that ends stream data.
    /// </summary>
    private static readonly byte[] EndStreamKeyword = "endstream"u8.ToArray();

    /// <summary>
    ///     The resolver used for an indirect <c>/Length</c>, or <see langword="null"/>.
    /// </summary>
    private readonly IPdfObjectResolver? _resolver;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ObjectParser"/> class.
    /// </summary>
    /// <param name="lexer">The lexer to read tokens from; parsing starts at its current position.</param>
    /// <param name="resolver">
    ///     The resolver for a stream's indirect <c>/Length</c>, or <see langword="null"/> when references cannot
    ///     be resolved yet (while the cross-reference data is being read); the stream data is then delimited by
    ///     searching for <c>endstream</c>.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="lexer"/> is null.</exception>
    public ObjectParser(Lexer lexer, IPdfObjectResolver? resolver = null)
    {
        ArgumentNullException.ThrowIfNull(lexer);
        Lexer = lexer;
        _resolver = resolver;
    }

    /// <summary>
    ///     Gets the lexer the parser reads from; its position is just past the last parsed value.
    /// </summary>
    public Lexer Lexer { get; }

    /// <summary>
    ///     Parses one direct object at the current position.
    /// </summary>
    /// <remarks>
    ///     Used for trailer dictionaries and for the objects inside object streams. A dictionary is never
    ///     upgraded to a stream here: streams exist only as indirect objects.
    /// </remarks>
    /// <returns>The parsed object.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data at the position is not a valid object, ends early, or nests too deeply.
    /// </exception>
    public PdfObject ParseObject() => ParseValue(Lexer.NextToken(), 0);

    /// <summary>
    ///     Parses an indirect object <c>n g obj … endobj</c> at the current position.
    /// </summary>
    /// <remarks>
    ///     When the value is a dictionary followed by the <c>stream</c> keyword, the stream data is located: by
    ///     <c>/Length</c> when it is a non-negative integer (directly, or through the resolver) that ends just
    ///     before <c>endstream</c>, and otherwise by searching for the first <c>endstream</c> keyword and
    ///     dropping the end-of-line marker before it. An empty body reads as null, and a missing <c>endobj</c>
    ///     is tolerated (the position is then left after the value).
    /// </remarks>
    /// <param name="expectedNumber">
    ///     The object number the caller expects, checked against the header before the body is parsed; or
    ///     <see langword="null"/> to accept any number.
    /// </param>
    /// <returns>The parsed object with its identity and extent.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when there is no valid <c>n g obj</c> header, the header declares a different object number,
    ///     the body is not a valid object, or a stream has no <c>endstream</c> keyword.
    /// </exception>
    public IndirectObject ParseIndirectObject(int? expectedNumber = null)
    {
        // Parse and check the object header
        Lexer.SkipWhitespaceAndComments();
        var offset = Lexer.Position;
        var id = ParseObjectHeader(offset, expectedNumber);

        // Parse the body; an empty body (endobj straight after the header) is the null object
        var token = Lexer.NextToken();
        if (token.IsKeyword("endobj"))
        {
            return new IndirectObject(id, PdfNull.Instance, offset, Lexer.Position, false);
        }

        var value = ParseValue(token, 0);

        // A dictionary directly followed by the stream keyword is a stream
        var repaired = false;
        if (value is PdfDictionary dictionary && Lexer.PeekToken().IsKeyword("stream"))
        {
            Lexer.NextToken();
            value = ReadStream(dictionary, out repaired);
        }

        // Consume endobj when present; tolerate its absence
        if (Lexer.PeekToken().IsKeyword("endobj"))
        {
            Lexer.NextToken();
        }

        return new IndirectObject(id, value, offset, Lexer.Position, repaired);
    }

    /// <summary>
    ///     Determines whether a keyword stands at an exact position, followed by a token boundary.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="position">The position to test.</param>
    /// <param name="keyword">The keyword bytes.</param>
    /// <returns><see langword="true"/> when the keyword is at the position as a token of its own.</returns>
    private static bool IsKeywordAt(ReadOnlySpan<byte> span, int position, ReadOnlySpan<byte> keyword)
    {
        var after = position + keyword.Length;
        return after <= span.Length &&
               span[position..after].SequenceEqual(keyword) &&
               (after == span.Length || !Lexer.IsRegular(span[after]));
    }

    /// <summary>
    ///     Gets the offset just before the end-of-line marker that precedes a position.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="start">The lowest offset the result may have.</param>
    /// <param name="end">The position (where <c>endstream</c> begins).</param>
    /// <returns><paramref name="end"/> less one CR LF, LF, or CR, but not below <paramref name="start"/>.</returns>
    private static int TrimEndOfLine(ReadOnlySpan<byte> span, int start, int end)
    {
        if (end > start && span[end - 1] == (byte)'\n')
        {
            end--;
        }

        if (end > start && span[end - 1] == (byte)'\r')
        {
            end--;
        }

        return end;
    }

    /// <summary>
    ///     Reads the <c>n g obj</c> header of an indirect object.
    /// </summary>
    /// <param name="offset">The offset of the header, for error reports.</param>
    /// <param name="expectedNumber">The expected object number, or <see langword="null"/>.</param>
    /// <returns>The object identity.</returns>
    /// <exception cref="PdfFormatException">Thrown when the header is missing, invalid, or for another object.</exception>
    private PdfObjectId ParseObjectHeader(int offset, int? expectedNumber)
    {
        // The header is a non-negative object number, a generation number up to 65535, and the obj keyword
        var number = Lexer.NextToken();
        var generation = Lexer.NextToken();
        var keyword = Lexer.NextToken();
        if (number.Kind != TokenKind.Integer || number.IntegerValue is < 0 or > int.MaxValue ||
            generation.Kind != TokenKind.Integer || generation.IntegerValue is < 0 or > PdfObjectId.MaxGeneration ||
            !keyword.IsKeyword("obj"))
        {
            throw new PdfFormatException("Expected an indirect object header 'n g obj'.", offset);
        }

        // Reject a header for a different object before spending time on its body
        if (expectedNumber is { } expected && number.IntegerValue != expected)
        {
            throw new PdfFormatException(
                $"The object header declares object {number.IntegerValue}, but object {expected} was expected.",
                offset);
        }

        return new PdfObjectId((int)number.IntegerValue, (int)generation.IntegerValue);
    }

    /// <summary>
    ///     Builds the object that starts with a given token.
    /// </summary>
    /// <param name="token">The first token of the object.</param>
    /// <param name="depth">The number of enclosing arrays and dictionaries.</param>
    /// <returns>The object.</returns>
    /// <exception cref="PdfFormatException">Thrown when the token cannot start an object.</exception>
    private PdfObject ParseValue(Token token, int depth) => token.Kind switch
    {
        TokenKind.Integer => ParseIntegerOrReference(token),
        TokenKind.Real => new PdfReal(token.RealValue),
        TokenKind.LiteralString => new PdfString(token.Bytes!, PdfStringFormat.Literal),
        TokenKind.HexString => new PdfString(token.Bytes!, PdfStringFormat.Hexadecimal),
        TokenKind.Name => PdfName.FromBytes(token.Bytes!),
        TokenKind.ArrayStart => ParseArray(token.Offset, depth + 1),
        TokenKind.DictionaryStart => ParseDictionary(token.Offset, depth + 1),
        TokenKind.Keyword => ParseKeyword(token),
        TokenKind.EndOfInput => throw new PdfFormatException("The data ended where an object was expected.", token.Offset),
        _ => throw new PdfFormatException($"Unexpected {token} where an object was expected.", token.Offset),
    };

    /// <summary>
    ///     Builds the object for a keyword token: <c>true</c>, <c>false</c>, or <c>null</c>.
    /// </summary>
    /// <param name="token">The keyword token.</param>
    /// <returns>The boolean or null object.</returns>
    /// <exception cref="PdfFormatException">Thrown for any other keyword.</exception>
    private static PdfObject ParseKeyword(Token token) => token.Text switch
    {
        "true" => PdfBoolean.True,
        "false" => PdfBoolean.False,
        "null" => PdfNull.Instance,
        _ => throw new PdfFormatException($"Unexpected keyword '{token.Text}' where an object was expected.", token.Offset),
    };

    /// <summary>
    ///     Builds an integer, or a reference when the integer starts an <c>n g R</c> sequence.
    /// </summary>
    /// <remarks>
    ///     The two following tokens are read ahead and the position is restored unless they complete a
    ///     reference. A reference whose numbers are out of range (negative, or a generation above 65535) cannot
    ///     name any object and is read as null, which is what resolving it would give. A malformed token in the
    ///     lookahead simply means "not a reference"; it is reported later, if at all, when read normally.
    /// </remarks>
    /// <param name="first">The integer token.</param>
    /// <returns>The integer, the reference, or null.</returns>
    private PdfObject ParseIntegerOrReference(Token first)
    {
        var saved = Lexer.Position;
        try
        {
            var second = Lexer.NextToken();
            if (second.Kind == TokenKind.Integer && Lexer.NextToken().IsKeyword("R"))
            {
                return first.IntegerValue is >= 0 and <= int.MaxValue &&
                       second.IntegerValue is >= 0 and <= PdfObjectId.MaxGeneration
                    ? new PdfReference((int)first.IntegerValue, (int)second.IntegerValue)
                    : PdfNull.Instance;
            }
        }
        catch (PdfFormatException)
        {
            // Not a reference; the malformed token is left for the caller to read
        }

        Lexer.Position = saved;
        return new PdfInteger(first.IntegerValue);
    }

    /// <summary>
    ///     Parses the elements of an array after its <c>[</c>.
    /// </summary>
    /// <param name="offset">The offset of the <c>[</c>, for error reports.</param>
    /// <param name="depth">The nesting depth of this array.</param>
    /// <returns>The array.</returns>
    /// <exception cref="PdfFormatException">Thrown when the array nests too deeply, ends early, or holds an invalid element.</exception>
    private PdfArray ParseArray(int offset, int depth)
    {
        CheckDepth(offset, depth);
        var array = new PdfArray();
        while (true)
        {
            var token = Lexer.NextToken();
            switch (token.Kind)
            {
                case TokenKind.ArrayEnd:
                    return array;

                case TokenKind.EndOfInput:
                    throw new PdfFormatException("Unterminated array.", offset);

                default:
                    array.Add(ParseValue(token, depth));
                    break;
            }
        }
    }

    /// <summary>
    ///     Parses the entries of a dictionary after its <c>&lt;&lt;</c>.
    /// </summary>
    /// <param name="offset">The offset of the <c>&lt;&lt;</c>, for error reports.</param>
    /// <param name="depth">The nesting depth of this dictionary.</param>
    /// <returns>The dictionary.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the dictionary nests too deeply, ends early, has a key that is not a name, or holds an
    ///     invalid value.
    /// </exception>
    private PdfDictionary ParseDictionary(int offset, int depth)
    {
        CheckDepth(offset, depth);
        var dictionary = new PdfDictionary();
        while (true)
        {
            // Read the key, or the end of the dictionary
            var key = Lexer.NextToken();
            if (key.Kind == TokenKind.DictionaryEnd)
            {
                return dictionary;
            }

            if (key.Kind == TokenKind.EndOfInput)
            {
                throw new PdfFormatException("Unterminated dictionary.", offset);
            }

            if (key.Kind != TokenKind.Name)
            {
                throw new PdfFormatException($"Dictionary key must be a name, not {key}.", key.Offset);
            }

            // Read the value; a key directly followed by the end of the dictionary has the null value
            var name = PdfName.FromBytes(key.Bytes!);
            var value = Lexer.NextToken();
            if (value.Kind == TokenKind.DictionaryEnd)
            {
                dictionary[name] = PdfNull.Instance;
                return dictionary;
            }

            dictionary[name] = ParseValue(value, depth);
        }
    }

    /// <summary>
    ///     Rejects nesting beyond <see cref="MaxNestingDepth"/>.
    /// </summary>
    /// <param name="offset">The offset of the container, for the error report.</param>
    /// <param name="depth">The nesting depth of the container.</param>
    /// <exception cref="PdfFormatException">Thrown when the depth exceeds the limit.</exception>
    private static void CheckDepth(int offset, int depth)
    {
        if (depth > MaxNestingDepth)
        {
            throw new PdfFormatException(
                $"Arrays and dictionaries are nested more than {MaxNestingDepth} levels deep.",
                offset);
        }
    }

    /// <summary>
    ///     Locates the data of a stream whose <c>stream</c> keyword has just been read and builds the stream.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="repaired">Set to <see langword="true"/> when the data was delimited by searching for <c>endstream</c>.</param>
    /// <returns>The stream; its data is a slice of the lexer's memory.</returns>
    /// <exception cref="PdfFormatException">Thrown when no <c>endstream</c> keyword follows the data.</exception>
    private PdfStream ReadStream(PdfDictionary dictionary, out bool repaired)
    {
        var span = Lexer.Data.Span;
        var dataStart = SkipStreamEndOfLine(span, Lexer.Position);

        // Use the declared length when it ends right before the endstream keyword
        if (GetDeclaredLength(dictionary) is { } length && length <= span.Length - dataStart)
        {
            var dataEnd = dataStart + (int)length;
            var keyword = dataEnd;
            while (keyword < span.Length && Lexer.IsWhitespace(span[keyword]))
            {
                keyword++;
            }

            if (IsKeywordAt(span, keyword, EndStreamKeyword))
            {
                Lexer.Position = keyword + EndStreamKeyword.Length;
                repaired = false;
                return new PdfStream(dictionary, Lexer.Data[dataStart..dataEnd]);
            }
        }

        // Otherwise the data ends at the end-of-line marker before the first endstream keyword
        var found = Lexer.IndexOfKeyword(span, EndStreamKeyword, dataStart, requireLeadingBoundary: false);
        if (found < 0)
        {
            throw new PdfFormatException("The stream has no 'endstream' keyword.", dataStart);
        }

        Lexer.Position = found + EndStreamKeyword.Length;
        repaired = true;
        return new PdfStream(dictionary, Lexer.Data[dataStart..TrimEndOfLine(span, dataStart, found)]);
    }

    /// <summary>
    ///     Skips the end-of-line marker after the <c>stream</c> keyword.
    /// </summary>
    /// <remarks>
    ///     The standard requires CR LF or LF (ISO 32000-2 §7.3.8.1). A lone CR, and spaces or tabs before the
    ///     marker, are tolerated. Nothing is skipped when no marker follows, because the data may begin with any
    ///     byte.
    /// </remarks>
    /// <param name="span">The data.</param>
    /// <param name="position">The position just after the <c>stream</c> keyword.</param>
    /// <returns>The offset of the first data byte.</returns>
    private static int SkipStreamEndOfLine(ReadOnlySpan<byte> span, int position)
    {
        // Skip spaces and tabs only when an end-of-line marker follows them
        var marker = position;
        while (marker < span.Length && span[marker] is (byte)' ' or (byte)'\t')
        {
            marker++;
        }

        if (marker >= span.Length || span[marker] is not ((byte)'\r' or (byte)'\n'))
        {
            return position;
        }

        // Skip CR LF, LF, or a lone CR
        if (span[marker] == (byte)'\r')
        {
            marker++;
        }

        if (marker < span.Length && span[marker] == (byte)'\n')
        {
            marker++;
        }

        return marker;
    }

    /// <summary>
    ///     Gets the declared stream length when it is usable.
    /// </summary>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <returns>
    ///     The non-negative <c>/Length</c> value, read directly or through the resolver; <see langword="null"/>
    ///     when it is missing, not an integer, negative, or a reference that cannot be resolved.
    /// </returns>
    private long? GetDeclaredLength(PdfDictionary dictionary)
    {
        var value = dictionary.Get(PdfName.Length);
        if (value is PdfReference && _resolver is not null)
        {
            try
            {
                value = _resolver.Resolve(value);
            }
            catch (PdfFormatException)
            {
                // An unresolvable length (missing, cyclic, or damaged object) falls back to the keyword search
                return null;
            }
        }

        return value is PdfInteger { Value: >= 0 } integer ? integer.Value : null;
    }
}
