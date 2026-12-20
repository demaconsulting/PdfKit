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
///         Robustness rules: arrays and dictionaries may nest at most <see cref="MaxNestingDepth"/> levels, and
///         no deeper than the stack space left on the calling thread allows, so hostile input cannot exhaust the
///         call stack. Every value parsed is charged to a <see cref="ValueBudget"/>, shared by all parsers of one
///         document or private to the parser, so a small compressed input cannot expand into an unbounded number
///         of objects. A stream whose <c>/Length</c> is missing, wrong, or an unresolvable reference is delimited
///         by searching for the <c>endstream</c> keyword instead. A missing
///         <c>endobj</c>, a dictionary entry without a value, an empty object body, and references with
///         out-of-range numbers (read as null) are tolerated. A generation number in an object header that is out of range
///         (above 65535) is rejected, unless the caller asks for the lenient reading (see
///         <see cref="ParseIndirectObject"/>), which reads it as 0. Duplicate dictionary keys keep the last value.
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
    ///     Real documents rarely nest more than ten levels; 64 leaves ample room while keeping the work of the
    ///     recursive descent small. The stack check at each level keeps it safe on threads with small stacks.
    /// </remarks>
    public const int MaxNestingDepth = 64;

    /// <summary>
    ///     The default limit on the values parsed, in budget units of about 50 bytes: 16,777,216 (16 Mi).
    /// </summary>
    /// <remarks>
    ///     Each value is charged by its approximate memory (see <see cref="ValueBudget"/>): a number costs one
    ///     unit, a name or string more. Measured, a unit holds about 46 to 52 bytes of live objects, so the limit
    ///     keeps parsed objects to roughly 0.8 to 0.9 GiB, comparable to the 512 MiB limit on decoded stream
    ///     data. Well-formed documents hold far less: about 300,000 typical objects (dictionaries such as pages
    ///     and annotations) or a million objects of 16 numbers each fit, and content streams are stream data, not
    ///     parsed values. Without this
    ///     limit, a Flate-compressed object stream of a few hundred kilobytes can decode to hundreds of megabytes
    ///     of <c>0 0 0 …</c> and expand into tens of gigabytes of parsed objects.
    /// </remarks>
    public const long MaxParsedValues = 16L * 1024 * 1024;

    /// <summary>
    ///     The largest number of digits of a generation number that lenient parsing reads as 0 when it is out of range:
    ///     24 (a generation number past 2<sup>64</sup>, as in some damaged files, has 20 digits).
    /// </summary>
    public const int MaxLenientGenerationDigits = 24;

    /// <summary>
    ///     The number of bytes after an <c>endstream</c> candidate that are examined to see whether the object
    ///     ends there: 4,096.
    /// </summary>
    private const int EndLookAheadBytes = 4096;

    /// <summary>
    ///     The number of value units that may be read after an earlier <c>endstream</c> candidate to see whether a
    ///     stream object follows it: 65,536.
    /// </summary>
    private const long StreamSearchValues = 65536;

    /// <summary>
    ///     The keyword that ends stream data.
    /// </summary>
    private static readonly byte[] EndStreamKeyword = "endstream"u8.ToArray();

    /// <summary>
    ///     The keyword that ends an indirect object.
    /// </summary>
    private static readonly byte[] EndObjKeyword = "endobj"u8.ToArray();

    /// <summary>
    ///     The keyword that ends an object header.
    /// </summary>
    private static readonly byte[] ObjKeyword = "obj"u8.ToArray();

    /// <summary>
    ///     The resolver used for an indirect <c>/Length</c>, or <see langword="null"/>.
    /// </summary>
    private readonly IPdfObjectResolver? _resolver;

    /// <summary>
    ///     The budget every parsed value is charged to.
    /// </summary>
    private readonly ValueBudget _budget;

    /// <summary>
    ///     Initializes a new instance of the <see cref="ObjectParser"/> class.
    /// </summary>
    /// <param name="lexer">The lexer to read tokens from; parsing starts at its current position.</param>
    /// <param name="resolver">
    ///     The resolver for a stream's indirect <c>/Length</c>, or <see langword="null"/> when references cannot
    ///     be resolved yet (while the cross-reference data is being read); the stream data is then delimited by
    ///     searching for <c>endstream</c>.
    /// </param>
    /// <param name="budget">
    ///     The budget the parsed values are charged to, normally shared by all parsers of one document; or
    ///     <see langword="null"/> for a private budget of <see cref="MaxParsedValues"/>, which bounds what this
    ///     parser alone can build.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="lexer"/> is null.</exception>
    public ObjectParser(Lexer lexer, IPdfObjectResolver? resolver = null, ValueBudget? budget = null)
    {
        ArgumentNullException.ThrowIfNull(lexer);
        Lexer = lexer;
        _resolver = resolver;
        _budget = budget ?? new ValueBudget(MaxParsedValues);
    }

    /// <summary>
    ///     Gets the lexer the parser reads from; its position is just past the last parsed value.
    /// </summary>
    public Lexer Lexer { get; }

    /// <summary>
    ///     Gets or sets the list that records the offsets of the arrays and dictionaries being read, outermost
    ///     first, or <see langword="null"/> to record nothing.
    /// </summary>
    /// <remarks>
    ///     A container adds its offset when it starts and removes it when it ends, so after a read has thrown, the
    ///     list holds the containers that were open at the failure. The content parser uses it to know which later
    ///     openers are doomed to fail the same way. The caller clears the list before a read.
    /// </remarks>
    public List<int>? OpenContainers { get; set; }

    /// <summary>
    ///     Parses one direct object at the current position.
    /// </summary>
    /// <remarks>
    ///     Used for trailer dictionaries and for the objects inside object streams. A dictionary is never
    ///     upgraded to a stream here: streams exist only as indirect objects.
    /// </remarks>
    /// <returns>The parsed object.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the data at the position is not a valid object, ends early, nests too deeply for the limit
    ///     or the remaining stack space, or holds more values than the budget has left.
    /// </exception>
    public PdfObject ParseObject() => ParseValue(Lexer.NextToken(), 0);

    /// <summary>
    ///     Parses an indirect object <c>n g obj … endobj</c> at the current position.
    /// </summary>
    /// <remarks>
    ///     When the value is a dictionary followed by the <c>stream</c> keyword, the stream data is located: by
    ///     <c>/Length</c> when it is a non-negative integer (directly, or through the resolver) that ends just
    ///     before <c>endstream</c> (whitespace and comments may lie between), and otherwise (a missing, wrong, or
    ///     unresolvable length, direct or indirect) by searching for the first <c>endstream</c> keyword that is
    ///     followed by <c>endobj</c> (see <see cref="FindEndStream"/> for the tolerated exceptions, such as a stream
    ///     whose <c>endobj</c> is missing), and dropping the end-of-line marker before it. An
    ///     empty body reads as null, and a missing <c>endobj</c>
    ///     is tolerated (the position is then left after the value).
    /// </remarks>
    /// <param name="expectedNumber">
    ///     The object number the caller expects, checked against the header before the body is parsed; or
    ///     <see langword="null"/> to accept any number.
    /// </param>
    /// <param name="lenientGeneration">
    ///     <see langword="true"/> to read a generation number that is out of range (above 65535, up to
    ///     <see cref="MaxLenientGenerationDigits"/> digits, including one too large for an integer) as 0 and report it
    ///     in <see cref="IndirectObject.WrittenGeneration"/>, instead of rejecting the header; the default rejects it.
    /// </param>
    /// <returns>The parsed object with its identity and extent.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when there is no valid <c>n g obj</c> header, the header declares a different object number,
    ///     the body is not a valid object (including nesting too deep or more values than the budget has left),
    ///     or a stream has no <c>endstream</c> keyword.
    /// </exception>
    public IndirectObject ParseIndirectObject(int? expectedNumber = null, bool lenientGeneration = false)
    {
        // Parse and check the object header
        Lexer.SkipWhitespaceAndComments();
        var offset = Lexer.Position;
        var id = ParseObjectHeader(offset, expectedNumber, lenientGeneration, out var written);

        // Parse the body; an empty body (endobj straight after the header) is the null object
        var token = Lexer.NextToken();
        if (token.IsKeyword("endobj"))
        {
            return new IndirectObject(id, PdfNull.Instance, offset, Lexer.Position, false, written);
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

        return new IndirectObject(id, value, offset, Lexer.Position, repaired, written);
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
    /// <param name="lenientGeneration">Whether an out-of-range generation number is read as 0.</param>
    /// <param name="written">
    ///     Receives the generation as written when it was out of range and read as 0; <see langword="null"/> otherwise.
    /// </param>
    /// <returns>The object identity.</returns>
    /// <exception cref="PdfFormatException">Thrown when the header is missing, invalid, or for another object.</exception>
    private PdfObjectId ParseObjectHeader(int offset, int? expectedNumber, bool lenientGeneration, out string? written)
    {
        // The header is a non-negative object number, a generation number up to 65535, and the obj keyword
        written = null;
        var number = Lexer.NextToken();
        var generation = Lexer.NextToken();
        var generationEnd = Lexer.Position;
        var keyword = Lexer.NextToken();
        var generationValue = generation.Kind == TokenKind.Integer ? generation.IntegerValue : -1;
        if (lenientGeneration && IsOutOfRangeGeneration(generation, generationEnd, out var text))
        {
            // The generation names no object version that can exist; the object is read as generation 0
            written = text;
            generationValue = 0;
        }

        if (number.Kind != TokenKind.Integer || number.IntegerValue is < 0 or > int.MaxValue ||
            generationValue is < 0 or > PdfObjectId.MaxGeneration ||
            !keyword.IsKeyword("obj"))
        {
            throw new PdfFormatException("Expected an indirect object header 'n g obj'.", offset) { Code = PdfErrorCodes.FormatSyntax };
        }

        // Reject a header for a different object before spending time on its body
        if (expectedNumber is { } expected && number.IntegerValue != expected)
        {
            throw new PdfFormatException(
                $"The object header declares object {number.IntegerValue}, but object {expected} was expected.",
                offset)
            {
                Code = PdfErrorCodes.FormatSyntax,
            };
        }

        return new PdfObjectId((int)number.IntegerValue, (int)generationValue);
    }

    /// <summary>
    ///     Determines whether a generation token is a run of digits whose value is above the largest generation number.
    /// </summary>
    /// <remarks>
    ///     The lexer reads an integer above the 64-bit range as a real, so the token's own bytes are checked: only
    ///     ASCII digits (no sign, no decimal point), at most <see cref="MaxLenientGenerationDigits"/> of them, count, so
    ///     that <c>1.5</c> and <c>-3</c> are still rejected.
    /// </remarks>
    /// <param name="token">The generation token.</param>
    /// <param name="end">The offset just after the token.</param>
    /// <param name="text">Receives the digits as written.</param>
    /// <returns><see langword="true"/> when the token is an out-of-range run of digits.</returns>
    private bool IsOutOfRangeGeneration(Token token, int end, out string text)
    {
        text = string.Empty;
        if (token.Kind is not (TokenKind.Integer or TokenKind.Real) ||
            (token.Kind == TokenKind.Integer && token.IntegerValue is >= 0 and <= PdfObjectId.MaxGeneration))
        {
            return false;
        }

        var span = Lexer.Data.Span;
        if (token.Offset < 0 || end > span.Length || end - token.Offset is < 1 or > MaxLenientGenerationDigits)
        {
            return false;
        }

        var digits = span[token.Offset..end];
        if (SkipDigits(digits, 0, digits.Length) != digits.Length)
        {
            return false;
        }

        text = System.Text.Encoding.ASCII.GetString(digits);
        return true;
    }

    /// <summary>
    ///     Builds the object that starts with a given token, charging it to the value budget.
    /// </summary>
    /// <param name="token">The first token of the object.</param>
    /// <param name="depth">The number of enclosing arrays and dictionaries.</param>
    /// <returns>The object.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the token cannot start an object or the value budget is exhausted.
    /// </exception>
    private PdfObject ParseValue(Token token, int depth)
    {
        _budget.Charge(CostOf(token), token.Offset);
        return token.Kind switch
        {
            TokenKind.Integer => ParseIntegerOrReference(token),
            TokenKind.Real => new PdfReal(token.RealValue),
            TokenKind.LiteralString => new PdfString(token.Bytes!, PdfStringFormat.Literal),
            TokenKind.HexString => new PdfString(token.Bytes!, PdfStringFormat.Hexadecimal),
            TokenKind.Name => PdfName.FromBytes(token.Bytes!),
            TokenKind.ArrayStart => ParseArray(token.Offset, depth + 1),
            TokenKind.DictionaryStart => ParseDictionary(token.Offset, depth + 1),
            TokenKind.Keyword => ParseKeyword(token),
            TokenKind.EndOfInput => throw new PdfFormatException("The data ended where an object was expected.", token.Offset) { Code = PdfErrorCodes.FormatSyntax },
            _ => throw new PdfFormatException($"Unexpected {token} where an object was expected.", token.Offset) { Code = PdfErrorCodes.FormatSyntax },
        };
    }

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
        _ => throw new PdfFormatException($"Unexpected keyword '{token.Text}' where an object was expected.", token.Offset) { Code = PdfErrorCodes.FormatSyntax },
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
        OpenContainers?.Add(offset);
        var array = new PdfArray();
        while (true)
        {
            var token = Lexer.NextToken();
            switch (token.Kind)
            {
                case TokenKind.ArrayEnd:
                    OpenContainers?.RemoveAt(OpenContainers.Count - 1);
                    return array;

                case TokenKind.EndOfInput:
                    throw new PdfFormatException("Unterminated array.", offset) { Code = PdfErrorCodes.FormatSyntax };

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
        OpenContainers?.Add(offset);
        var dictionary = new PdfDictionary();
        while (true)
        {
            // Read the key, or the end of the dictionary
            var key = Lexer.NextToken();
            if (key.Kind == TokenKind.DictionaryEnd)
            {
                OpenContainers?.RemoveAt(OpenContainers.Count - 1);
                return dictionary;
            }

            if (key.Kind == TokenKind.EndOfInput)
            {
                throw new PdfFormatException("Unterminated dictionary.", offset) { Code = PdfErrorCodes.FormatSyntax };
            }

            if (key.Kind != TokenKind.Name)
            {
                throw new PdfFormatException($"Dictionary key must be a name, not {key}.", key.Offset) { Code = PdfErrorCodes.FormatSyntax };
            }

            // Read the value; a key directly followed by the end of the dictionary has the null value. The key
            // is charged like a name value, plus one unit for its slot in the dictionary
            var name = PdfName.FromBytes(key.Bytes!);
            _budget.Charge(CostOf(key) + 1, key.Offset);
            var value = Lexer.NextToken();
            if (value.Kind == TokenKind.DictionaryEnd)
            {
                dictionary[name] = PdfNull.Instance;
                OpenContainers?.RemoveAt(OpenContainers.Count - 1);
                return dictionary;
            }

            dictionary[name] = ParseValue(value, depth);
        }
    }

    /// <summary>
    ///     Gets the number of budget units a value costs, which approximates its memory in units of about
    ///     50 bytes.
    /// </summary>
    /// <remarks>
    ///     A number, reference, boolean, null, array, or dictionary costs one unit: its object and its slot in
    ///     the enclosing container. A name costs three units plus one for every eight bytes, because it keeps its
    ///     bytes and its decoded text besides the object. A string costs two units plus one for every 32 bytes,
    ///     because it keeps a copy of its bytes. Internal rather than private so that the content parser, which
    ///     builds the scalar operands of content operations itself, charges them exactly as this parser would.
    /// </remarks>
    /// <param name="token">The first token of the value.</param>
    /// <returns>The cost in units; at least one.</returns>
    internal static long CostOf(Token token) => token.Kind switch
    {
        TokenKind.Name => 3 + (token.Bytes!.Length / 8),
        TokenKind.LiteralString or TokenKind.HexString => 2 + (token.Bytes!.Length / 32),
        _ => 1,
    };

    /// <summary>
    ///     Rejects nesting beyond <see cref="MaxNestingDepth"/>, or beyond what the stack space left on the
    ///     calling thread allows.
    /// </summary>
    /// <param name="offset">The offset of the container, for the error report.</param>
    /// <param name="depth">The nesting depth of the container.</param>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the depth exceeds the limit, or (as a refusal) when the stack space is running out.
    /// </exception>
    private static void CheckDepth(int offset, int depth)
    {
        if (depth > MaxNestingDepth)
        {
            throw new PdfFormatException(
                $"Arrays and dictionaries are nested more than {MaxNestingDepth} levels deep.",
                offset)
            {
                Code = PdfErrorCodes.LimitNestingDepth,
            };
        }

        PdfFormatException.EnsureSufficientStack();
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
            var keyword = SkipWhitespaceAndComments(span, dataEnd, span.Length);
            if (IsKeywordAt(span, keyword, EndStreamKeyword))
            {
                Lexer.Position = keyword + EndStreamKeyword.Length;
                repaired = false;
                return new PdfStream(dictionary, Lexer.Data[dataStart..dataEnd]);
            }
        }

        // Otherwise the data ends at the end-of-line marker before the endstream keyword that ends the object
        var found = FindEndStream(Lexer.Data, dataStart);
        if (found < 0)
        {
            throw new PdfFormatException("The stream has no 'endstream' keyword.", dataStart) { Code = PdfErrorCodes.FormatStreamInvalid };
        }

        Lexer.Position = found + EndStreamKeyword.Length;
        repaired = true;
        return new PdfStream(dictionary, Lexer.Data[dataStart..TrimEndOfLine(span, dataStart, found)]);
    }

    /// <summary>
    ///     Finds the <c>endstream</c> keyword that ends a stream whose declared length cannot be used.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The first <c>endstream</c> that starts a token (the byte before it is whitespace, a delimiter, or the
    ///         start of the data) and is followed by <c>endobj</c> or the end of the data is chosen, so that the
    ///         text <c>endstream</c> inside the payload, or the tail of a longer word ending in <c>endstream</c>,
    ///         does not cut the data short.
    ///     </para>
    ///     <para>
    ///         An earlier <c>endstream</c> that is glued to the data and followed by <c>endobj</c>, or that is followed
    ///         by another plausible end of the object (an <c>n g obj</c>
    ///         header, <c>xref</c>, <c>trailer</c>, or <c>startxref</c>), is preferred only when the text up to the
    ///         chosen one reads as objects, one of which is a stream object (its dictionary directly followed by
    ///         <c>stream</c> and an end-of-line marker; see <see cref="ChooseEndStream"/>): that is a stream whose
    ///         <c>endobj</c> is missing, and it must not swallow the next object. Without such a stream the header
    ///         after the earlier
    ///         <c>endstream</c> is object text inside the payload, which must not start an object. When no
    ///         <c>endstream</c> is followed by <c>endobj</c>, the first plausible one that starts a token is used,
    ///         then the first plausible one glued to the data (a malformed stream with no end-of-line before the
    ///         keyword), then the first <c>endstream</c>. Every candidate is judged by a bounded look-ahead, so the
    ///         search stays linear.
    ///     </para>
    /// </remarks>
    /// <param name="data">The data.</param>
    /// <param name="dataStart">The offset of the first data byte.</param>
    /// <returns>The offset of the chosen <c>endstream</c> keyword, or -1 when there is none.</returns>
    private static int FindEndStream(ReadOnlyMemory<byte> data, int dataStart)
    {
        var span = data.Span;
        var candidates = new EndStreamCandidates();
        var position = dataStart;
        while (position <= span.Length)
        {
            var found = Lexer.IndexOfKeyword(span, EndStreamKeyword, position, requireLeadingBoundary: false);
            if (found < 0)
            {
                break;
            }

            var after = found + EndStreamKeyword.Length;
            var atToken = found == dataStart || !Lexer.IsRegular(span[found - 1]);
            if (IsStrictObjectEnd(span, after))
            {
                if (atToken)
                {
                    return ChooseEndStream(data, candidates, found);
                }

                candidates.NoteGlued(found, strict: true);
            }
            else if (IsPlausibleObjectEnd(span, after))
            {
                candidates.NoteWeakOrGlued(found, atToken);
            }

            candidates.NoteAny(found);
            position = after;
        }

        return candidates.Fallback;
    }

    /// <summary>
    ///     The <c>endstream</c> candidates seen while searching for the end of a stream, other than one that
    ///     starts a token and is followed by <c>endobj</c> (which ends the search).
    /// </summary>
    private struct EndStreamCandidates
    {
        /// <summary>
        ///     The first <c>endstream</c> of any kind, or -1.
        /// </summary>
        private int _first = -1;

        /// <summary>
        ///     The first <c>endstream</c> glued to the data that looks like the end of the object, or -1.
        /// </summary>
        private int _glued = -1;

        /// <summary>
        ///     The first <c>endstream</c> that starts a token and is followed by the start of another object (not
        ///     <c>endobj</c>), or -1.
        /// </summary>
        private int _weak = -1;

        /// <summary>
        ///     The last <c>endstream</c> glued to the data and followed by <c>endobj</c>, or -1.
        /// </summary>
        private int _strictGlued = -1;

        /// <summary>
        ///     Initializes a new instance of the <see cref="EndStreamCandidates"/> struct with no candidates.
        /// </summary>
        public EndStreamCandidates()
        {
        }

        /// <summary>
        ///     Gets the first token-start candidate followed by another object, or -1.
        /// </summary>
        public readonly int Weak => _weak;

        /// <summary>
        ///     Gets the last candidate glued to the data and followed by <c>endobj</c>, or -1.
        /// </summary>
        public readonly int StrictGlued => _strictGlued;

        /// <summary>
        ///     Gets the candidate to use when no token-start <c>endstream</c> is followed by <c>endobj</c>: the first
        ///     weak one, then the first glued one, then the first of any kind; or -1 when there is none.
        /// </summary>
        public readonly int Fallback
        {
            get
            {
                if (_weak >= 0)
                {
                    return _weak;
                }

                return _glued >= 0 ? _glued : _first;
            }
        }

        /// <summary>
        ///     Records an <c>endstream</c> of any kind.
        /// </summary>
        /// <param name="found">The offset of the keyword.</param>
        public void NoteAny(int found) => _first = _first < 0 ? found : _first;

        /// <summary>
        ///     Records an <c>endstream</c> glued to the data that looks like the end of the object.
        /// </summary>
        /// <param name="found">The offset of the keyword.</param>
        /// <param name="strict">Whether <c>endobj</c> (not another object) follows it.</param>
        public void NoteGlued(int found, bool strict)
        {
            _glued = _glued < 0 ? found : _glued;
            if (strict)
            {
                _strictGlued = found;
            }
        }

        /// <summary>
        ///     Records an <c>endstream</c> followed by the start of another object, which is a weak candidate when
        ///     it starts a token and a glued one otherwise.
        /// </summary>
        /// <param name="found">The offset of the keyword.</param>
        /// <param name="atToken">Whether the keyword starts a token.</param>
        public void NoteWeakOrGlued(int found, bool atToken)
        {
            // Only the first token-start weak candidate matters: a later one is rejected whenever it is
            if (atToken)
            {
                _weak = _weak < 0 ? found : _weak;
            }
            else
            {
                NoteGlued(found, strict: false);
            }
        }
    }

    /// <summary>
    ///     Chooses between an <c>endstream</c> that starts a token and is followed by <c>endobj</c> and earlier
    ///     candidates: one followed by another plausible end of the object, and one glued to the data (no
    ///     whitespace before it) and followed by <c>endobj</c>.
    /// </summary>
    /// <remarks>
    ///     The text after an earlier candidate must read as objects (<c>n g obj</c>, a value, optionally
    ///     <c>endobj</c>) up to one whose dictionary is directly followed by a <c>stream</c> keyword and an
    ///     end-of-line marker; that next real object has a stream of its own, so the earlier <c>endstream</c>
    ///     ends the payload, and the later one belongs to that object. A <c>stream</c> token anywhere else, such as
    ///     a string <c>(stream)</c> in a plain object or in the payload, does not count. The glued candidate
    ///     considered is the last one, so it is the last candidate before the next real object header; it is
    ///     preferred over a weak one unless a stream object starts before it. The reading is limited to
    ///     <see cref="StreamSearchValues"/> values per candidate and at most two candidates are read, so the cost
    ///     stays bounded.
    /// </remarks>
    /// <param name="data">The data.</param>
    /// <param name="candidates">The earlier candidates.</param>
    /// <param name="strict">The offset of the token-start candidate followed by <c>endobj</c>.</param>
    /// <returns>
    ///     The earlier candidate that a stream object follows; otherwise <paramref name="strict"/>.
    /// </returns>
    private static int ChooseEndStream(ReadOnlyMemory<byte> data, EndStreamCandidates candidates, int strict)
    {
        // A weak candidate wins when a stream object starts after it, unless a glued candidate lies before that
        // stream object (then the glued one is the later possibility of ending the payload)
        var weak = candidates.Weak;
        var glued = candidates.StrictGlued;
        var weakStream = weak < 0 ? -1 : FindStreamObject(data, weak, strict);
        if (weakStream >= 0 && (glued < 0 || weakStream < glued))
        {
            return weak;
        }

        // A glued endstream that ends the payload of a stream whose own text is damaged: the next object that
        // follows it has a stream of its own, so the later token-start endstream belongs to that object
        if (glued >= 0 && FindStreamObject(data, glued, strict) >= 0)
        {
            return glued;
        }

        return weakStream >= 0 ? weak : strict;
    }

    /// <summary>
    ///     Finds the first stream object that the text after an <c>endstream</c> candidate reads as, never reading
    ///     beyond a later candidate.
    /// </summary>
    /// <param name="data">The data.</param>
    /// <param name="candidate">The offset of the earlier <c>endstream</c> candidate.</param>
    /// <param name="strict">The offset of the later candidate, where the reading stops.</param>
    /// <returns>The offset after the <c>stream</c> keyword of the first stream object, or -1 when there is none.</returns>
    private static int FindStreamObject(ReadOnlyMemory<byte> data, int candidate, int strict)
    {
        var parser = new ObjectParser(
            new Lexer(data[..strict], candidate + EndStreamKeyword.Length),
            budget: new ValueBudget(StreamSearchValues));
        return parser.FindStreamObject();
    }

    /// <summary>
    ///     Finds the first stream object that the text from the current position reads as, before the data ends or
    ///     stops reading as objects.
    /// </summary>
    /// <returns>
    ///     The offset after the <c>stream</c> keyword of the first object whose dictionary is followed directly by
    ///     <c>stream</c> and an end-of-line marker; -1 when the text is not a sequence of objects, ends, or
    ///     exceeds the value limit first.
    /// </returns>
    private int FindStreamObject()
    {
        try
        {
            while (true)
            {
                Lexer.SkipWhitespaceAndComments();
                if (Lexer.PeekToken().IsKeyword("endobj"))
                {
                    // The end of the object the earlier candidate belongs to
                    Lexer.NextToken();
                    continue;
                }

                ParseObjectHeader(Lexer.Position, null, false, out _);
                var token = Lexer.NextToken();
                if (token.IsKeyword("endobj"))
                {
                    continue;
                }

                var value = ParseValue(token, 0);
                if (value is PdfDictionary && Lexer.PeekToken().IsKeyword("stream"))
                {
                    Lexer.NextToken();
                    return SkipStreamEndOfLine(Lexer.Data.Span, Lexer.Position) > Lexer.Position ? Lexer.Position : -1;
                }

                if (Lexer.PeekToken().IsKeyword("endobj"))
                {
                    Lexer.NextToken();
                }
            }
        }
        catch (PdfFormatException)
        {
            // Not a sequence of objects: the text before the later candidate is stream data
            return -1;
        }
    }

    /// <summary>
    ///     Determines whether the bytes after an <c>endstream</c> keyword are <c>endobj</c> or the end of the data.
    /// </summary>
    /// <remarks>
    ///     Whitespace and comments are skipped within <see cref="EndLookAheadBytes"/> bytes.
    /// </remarks>
    /// <param name="span">The data.</param>
    /// <param name="position">The position just after the <c>endstream</c> keyword.</param>
    /// <returns><see langword="true"/> when <c>endobj</c> follows, or nothing does.</returns>
    private static bool IsStrictObjectEnd(ReadOnlySpan<byte> span, int position)
    {
        var limit = (int)Math.Min(span.Length, (long)position + EndLookAheadBytes);
        var next = SkipWhitespaceAndComments(span, position, limit);
        return next >= span.Length || (next < limit && IsKeywordAt(span, next, EndObjKeyword));
    }

    /// <summary>
    ///     Determines whether the bytes after an <c>endstream</c> keyword look like the end of the object.
    /// </summary>
    /// <remarks>
    ///     Whitespace and comments are skipped (within <see cref="EndLookAheadBytes"/> bytes), then the data must
    ///     end, or <c>endobj</c>, <c>xref</c>, <c>trailer</c>, <c>startxref</c>, or an <c>n g obj</c> header
    ///     must follow. The latter cases keep a stream whose own <c>endobj</c> is missing from swallowing the
    ///     next object.
    /// </remarks>
    /// <param name="span">The data.</param>
    /// <param name="position">The position just after the <c>endstream</c> keyword.</param>
    /// <returns><see langword="true"/> when the object plausibly ends here.</returns>
    private static bool IsPlausibleObjectEnd(ReadOnlySpan<byte> span, int position)
    {
        var limit = (int)Math.Min(span.Length, (long)position + EndLookAheadBytes);
        var next = SkipWhitespaceAndComments(span, position, limit);
        if (next >= span.Length)
        {
            return true;
        }

        if (next >= limit)
        {
            return false;
        }

        if (IsKeywordAt(span, next, EndObjKeyword) || IsKeywordAt(span, next, "xref"u8) ||
            IsKeywordAt(span, next, "trailer"u8) || IsKeywordAt(span, next, "startxref"u8))
        {
            return true;
        }

        return IsObjectHeaderAt(span, next, limit);
    }

    /// <summary>
    ///     Determines whether an <c>n g obj</c> header stands at a position, within a limit.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="position">The position to test.</param>
    /// <param name="limit">The offset the header must end before.</param>
    /// <returns><see langword="true"/> when the position starts one to ten digits, one to <see cref="MaxLenientGenerationDigits"/> digits, and <c>obj</c>.</returns>
    private static bool IsObjectHeaderAt(ReadOnlySpan<byte> span, int position, int limit)
    {
        var i = position;
        var number = SkipDigits(span, i, limit);
        if (number - i is < 1 or > 10 || number >= limit || !Lexer.IsWhitespace(span[number]))
        {
            return false;
        }

        i = SkipWhitespaceAndComments(span, number, limit);
        var generation = SkipDigits(span, i, limit);
        if (generation - i is < 1 or > MaxLenientGenerationDigits || generation >= limit || !Lexer.IsWhitespace(span[generation]))
        {
            return false;
        }

        i = SkipWhitespaceAndComments(span, generation, limit);
        return i < limit && IsKeywordAt(span, i, ObjKeyword);
    }

    /// <summary>
    ///     Moves forward over ASCII digits.
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="position">The position to start at.</param>
    /// <param name="limit">The offset to stop at.</param>
    /// <returns>The offset of the first non-digit, or <paramref name="limit"/>.</returns>
    private static int SkipDigits(ReadOnlySpan<byte> span, int position, int limit)
    {
        while (position < limit && span[position] is >= (byte)'0' and <= (byte)'9')
        {
            position++;
        }

        return position;
    }

    /// <summary>
    ///     Moves forward over whitespace and <c>%</c> comments (a comment ends before its CR or LF).
    /// </summary>
    /// <param name="span">The data.</param>
    /// <param name="position">The position to start at.</param>
    /// <param name="limit">The offset to stop at.</param>
    /// <returns>The offset of the first byte that is neither whitespace nor part of a comment, or <paramref name="limit"/>.</returns>
    private static int SkipWhitespaceAndComments(ReadOnlySpan<byte> span, int position, int limit)
    {
        while (position < limit)
        {
            var value = span[position];
            if (Lexer.IsWhitespace(value))
            {
                position++;
            }
            else if (value == (byte)'%')
            {
                while (position < limit && span[position] is not ((byte)'\r' or (byte)'\n'))
                {
                    position++;
                }
            }
            else
            {
                break;
            }
        }

        return position;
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
        var value = dictionary.Get(PdfNames.Length);
        if (value is PdfReference && _resolver is not null)
        {
            try
            {
                value = _resolver.Resolve(value);
            }
            catch (PdfFormatException)
            {
                // An unresolvable length (missing, cyclic, damaged, or refused object) falls back to the keyword
                // search, which runs after this handler has finished
                return null;
            }
        }

        return value is PdfInteger { Value: >= 0 } integer ? integer.Value : null;
    }

    /// <summary>
    ///     A limit on the values parsed, in units of about 50 bytes of memory, shared by the parsers that build
    ///     one set of objects.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Decoded stream data is limited in bytes, but parsing turns each value of a few bytes (such as
    ///         <c>0 </c> or <c>/a </c>) into an object of tens to hundreds of bytes, and parsed objects are cached
    ///         for the life of a document. The budget counts parsed values by their approximate memory instead: a
    ///         number, reference, boolean, null, array, or dictionary costs one unit; a name three units plus one
    ///         for every eight bytes; a string two units plus one for every 32 bytes; and a dictionary key one unit
    ///         more than the name, for its slot. The parser stops with <see cref="PdfFormatException"/> when a
    ///         value would exceed the budget. The object store shares one budget among all its parsers, charges
    ///         the header entries of the object streams it caches (two units each), and refunds the values of a
    ///         load that fails, so the budget tracks the values the document holds plus those being parsed.
    ///     </para>
    ///     <para>
    ///         An instance is not thread-safe; it belongs to one document or one parser.
    ///     </para>
    /// </remarks>
    public sealed class ValueBudget
    {
        /// <summary>
        ///     Initializes a new instance of the <see cref="ValueBudget"/> class with nothing charged.
        /// </summary>
        /// <param name="limit">The largest number of units that may be charged; not negative.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="limit"/> is negative.</exception>
        public ValueBudget(long limit)
        {
            ArgumentOutOfRangeException.ThrowIfNegative(limit);
            Limit = limit;
        }

        /// <summary>
        ///     Gets the largest number of units that may be charged.
        /// </summary>
        public long Limit { get; }

        /// <summary>
        ///     Gets the number of units charged and not refunded.
        /// </summary>
        public long Used { get; private set; }

        /// <summary>
        ///     Gets the number of units that may still be charged.
        /// </summary>
        public long Remaining => Limit - Used;

        /// <summary>
        ///     Gets a value indicating whether a charge has been refused because it would have exceeded the limit.
        /// </summary>
        /// <remarks>
        ///     Lets a caller that tolerates malformed syntax (the content parser) tell the budget's refusal, which it
        ///     must pass on, from a syntax error it recovers from, since both are reported as
        ///     <see cref="PdfFormatException"/>. Once set, the flag stays set.
        /// </remarks>
        public bool IsExceeded { get; private set; }

        /// <summary>
        ///     Charges the units of values parsed from the data.
        /// </summary>
        /// <param name="count">The number of units; not negative.</param>
        /// <param name="offset">
        ///     The byte offset of the value that exceeds the budget, for the error report; or <see langword="null"/>
        ///     when the units have no single position.
        /// </param>
        /// <exception cref="PdfFormatException">
        ///     Thrown when the charge would exceed the limit; nothing is charged then and <see cref="IsExceeded"/> is
        ///     set.
        /// </exception>
        public void Charge(long count, long? offset)
        {
            if (TryCharge(count))
            {
                return;
            }

            // The limit is a resource limit of the library, not a rule of the file format, so say so: a large
            // valid document reaches it as well as a hostile one
            IsExceeded = true;
            var message =
                $"Reading the document needs more parsed objects than the library's resource limit of {Limit} " +
                "units for one document allows; the document is too large for this release, or hostile.";
            throw offset is { } position && position >= 0
                ? new PdfFormatException(message, position) { Code = PdfErrorCodes.LimitExceeded }
                : new PdfFormatException(message) { Code = PdfErrorCodes.LimitExceeded };
        }

        /// <summary>
        ///     Charges units when the budget allows them.
        /// </summary>
        /// <param name="count">The number of units; not negative.</param>
        /// <returns><see langword="true"/> when the units were charged; <see langword="false"/> when they do not fit.</returns>
        public bool TryCharge(long count)
        {
            if (count > Remaining)
            {
                return false;
            }

            Used += count;
            return true;
        }

        /// <summary>
        ///     Returns units charged earlier, when the objects they built are discarded.
        /// </summary>
        /// <param name="count">The number of units; not negative and not more than <see cref="Used"/>.</param>
        public void Refund(long count) => Used -= Math.Min(count, Used);
    }
}
