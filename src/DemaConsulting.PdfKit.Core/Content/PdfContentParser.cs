using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Reads content-stream data into content operations, tolerating malformed content.
/// </summary>
/// <remarks>
///     <para>
///         Content streams (ISO 32000-2 §7.8.2) are sequences of operands followed by operators. The parser returns
///         one <see cref="PdfContentOperation"/> per operator: numbers, strings, names, arrays, dictionaries,
///         <c>true</c>, <c>false</c>, and <c>null</c> are operands, and every other keyword (including <c>'</c>,
///         <c>"</c>, <c>T*</c>, and the braces <c>{</c> and <c>}</c>) is an operator. Operators are not checked
///         against the operators ISO 32000-2 defines, so unknown operators pass through, and operand counts are not
///         checked either: that is the business of whoever executes the operations. An inline image
///         (<c>BI … ID … EI</c>) becomes one operation; see <see cref="PdfContentOperation.IsInlineImage"/>.
///     </para>
///     <para>
///         <strong>Malformed content.</strong> Lexical defects never throw. Each is recorded in <see cref="Issues"/>
///         and parsing resumes: a stray <c>]</c> or <c>&gt;&gt;</c> is skipped; a stray <c>)</c> or <c>&gt;</c>, or a
///         string of hexadecimal digits holding another character, skips one byte, keeping the operands read so
///         far; a malformed number skips its bytes; an unterminated string ends parsing; an array or dictionary
///         operand that is not valid is skipped up to its opening delimiter and its contents are read as plain
///         tokens (after 512 such containers the rest are read as plain tokens without a new attempt); an
///         operator longer than 64 bytes is skipped with its operands; more than 4,096 operands before
///         one operator drop the oldest; operands at the end without an operator are dropped. Inline images find
///         the end of their data as described for <see cref="ReadOperations"/>.
///     </para>
///     <para>
///         <strong>Bounded resources.</strong> Arrays and dictionaries nest at most 64 levels, an operation holds at
///         most 4,096 operands, and every value parsed is charged to a budget of about 0.8 GiB of objects (the
///         library's limit for the objects of one document): <see cref="Parse(ReadOnlyMemory{byte})"/> charges every
///         operation it keeps, <see cref="ReadOperations"/> only the operation being read, since the caller decides
///         what to keep. Only exceeding the budget throws. At most 1,000 issues are recorded; further issues are
///         not. The work is linear in the content size.
///     </para>
///     <para>
///         A parser reads its content once and is not thread-safe. The content memory is not copied and must not
///         change while it is read; inline image data is copied into each operation.
///     </para>
/// </remarks>
public sealed partial class PdfContentParser
{
    /// <summary>
    ///     The largest number of issues recorded by one parser.
    /// </summary>
    /// <remarks>
    ///     Hostile content can produce an issue every few bytes; the first thousand are enough to diagnose any
    ///     file while bounding the memory of the list.
    /// </remarks>
    internal const int MaxIssues = 1000;

    /// <summary>
    ///     The most arrays and dictionaries one parser tries to read and fails on; the containers after them are
    ///     read as plain tokens without a new attempt.
    /// </summary>
    /// <remarks>
    ///     A failed read throws an exception through up to 64 nested levels, which allocates about 20 KiB, and
    ///     content made of openers (<c>[[[[…</c>) fails once per opener, so without the limit a few megabytes of
    ///     content take gigabytes of allocation and minutes.
    /// </remarks>
    internal const int MaxMalformedContainers = 512;

    /// <summary>
    ///     The budget units charged for each operation, besides its operands: the operation object, its operand
    ///     array, and the read-only view of it, about 100 bytes together.
    /// </summary>
    private const long OperationCost = 2;

    /// <summary>
    ///     The content being parsed.
    /// </summary>
    private readonly ReadOnlyMemory<byte> _content;

    /// <summary>
    ///     The issues recorded so far.
    /// </summary>
    private readonly List<PdfContentIssue> _issues = [];

    /// <summary>
    ///     The lexer that reads the content.
    /// </summary>
    private readonly Lexer _lexer;

    /// <summary>
    ///     The budget every parsed value is charged to.
    /// </summary>
    private readonly ObjectParser.ValueBudget _budget;

    /// <summary>
    ///     The object parser that reads array and dictionary operands from the lexer.
    /// </summary>
    private readonly ObjectParser _objects;

    /// <summary>
    ///     The operands read since the last operator.
    /// </summary>
    private readonly Queue<PendingOperand> _operands = new();

    /// <summary>
    ///     A value indicating whether the operations have been requested (by <see cref="ReadOperations"/> or by one
    ///     of the static parse methods).
    /// </summary>
    private bool _requested;

    /// <summary>
    ///     A value indicating whether enumeration of the operations has started.
    /// </summary>
    private bool _enumerated;

    /// <summary>
    ///     The index the next operation will have.
    /// </summary>
    private int _operationCount;

    /// <summary>
    ///     The number of arrays and dictionaries that failed to parse so far (one more once the limit was reported).
    /// </summary>
    private int _malformedContainers;

    /// <summary>
    ///     The offsets of the arrays and dictionaries the object parser has open, filled while it reads one.
    /// </summary>
    private readonly List<int> _openContainers = [];

    /// <summary>
    ///     The containers that failed because of a container started inside them failing, by the offset of their
    ///     opening delimiter, with the failure they share.
    /// </summary>
    /// <remarks>
    ///     A container that was open where a read failed (not because of the nesting limit) fails in the same way
    ///     when it is read on its own: its content up to the failure is the same, and it nests less deeply. The
    ///     entries stay true for the rest of the content, and the failures that add them are limited by
    ///     <see cref="MaxMalformedContainers"/>.
    /// </remarks>
    private readonly Dictionary<int, DoomedContainer> _doomed = [];

    /// <summary>
    ///     A value indicating whether operands have been dropped for the pending operation (reported once).
    /// </summary>
    private bool _operandsDropped;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfContentParser"/> class.
    /// </summary>
    /// <param name="content">
    ///     The decoded content-stream data, for example <see cref="PdfPage.GetContentData(long?)"/>; may be empty. The
    ///     memory is not copied and must not change while it is read.
    /// </param>
    public PdfContentParser(ReadOnlyMemory<byte> content)
        : this(content, ObjectParser.MaxParsedValues)
    {
    }

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfContentParser"/> class with a given value budget.
    /// </summary>
    /// <remarks>
    ///     The public constructor uses the library's budget of <see cref="ObjectParser.MaxParsedValues"/> units; a
    ///     smaller budget lets tests reach the limit with small content.
    /// </remarks>
    /// <param name="content">The decoded content-stream data; may be empty.</param>
    /// <param name="valueLimit">The budget in units of about 50 bytes; not negative.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="valueLimit"/> is negative.</exception>
    internal PdfContentParser(ReadOnlyMemory<byte> content, long valueLimit)
    {
        _content = content;
        _budget = new ObjectParser.ValueBudget(valueLimit);
        _lexer = new Lexer(content) { MaxKeywordLength = PdfContentOperation.MaxOperatorLength };
        _objects = new ObjectParser(_lexer, null, _budget) { OpenContainers = _openContainers };
        Issues = _issues.AsReadOnly();
    }

    /// <summary>
    ///     Gets the number of arrays and dictionaries handed to the object parser so far, a measure of the work
    ///     spent on containers (including those that failed).
    /// </summary>
    internal int ContainerReads { get; private set; }

    /// <summary>
    ///     Gets the number of times the scan mode has tried to skip a simple container so far.
    /// </summary>
    internal int SimpleContainerSkips { get; private set; }

    /// <summary>
    ///     Gets the issues recorded so far, in the order found; the list grows while <see cref="ReadOperations"/> is
    ///     enumerated and holds at most 1,000 issues.
    /// </summary>
    public IReadOnlyList<PdfContentIssue> Issues { get; }

    /// <summary>
    ///     Gets the value budget units charged for the operations read and kept so far.
    /// </summary>
    internal long ValuesUsed => _budget.Used;

    /// <summary>
    ///     Gets a value indicating whether reading stopped because the operations exceeded the value budget.
    /// </summary>
    internal bool IsValueLimitExceeded => _budget.IsExceeded;

    /// <summary>
    ///     Parses content-stream data into an editable list of operations.
    /// </summary>
    /// <remarks>
    ///     The list belongs to the caller: remove, insert, replace, or reorder operations and write the list back
    ///     with <see cref="PdfContentOperation.Serialize"/> or <see cref="PdfPage.SetContent(IEnumerable{PdfContentOperation})"/>.
    ///     Malformed content is handled as described for the class; the issues are discarded (see
    ///     <see cref="ParseWithIssues(ReadOnlyMemory{byte})"/>). Pure and thread-safe as long as the content does not
    ///     change meanwhile.
    /// </remarks>
    /// <param name="content">The decoded content-stream data; may be empty.</param>
    /// <returns>A new list holding the operations in content order.</returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the operations exceed the value budget (content of tens of millions of values), or the
    ///     calling thread runs out of stack space for nested operands.
    /// </exception>
    public static IReadOnlyList<PdfContentOperation> Parse(ReadOnlyMemory<byte> content) => new PdfContentParser(content).ReadAll();

    /// <summary>
    ///     Decodes a content stream, such as a form XObject or a Type 3 glyph procedure, and parses it into an
    ///     editable list of operations.
    /// </summary>
    /// <param name="stream">The content stream; must not be null.</param>
    /// <param name="resolver">
    ///     The resolver for indirect filter entries, normally the document that holds the stream; may be null when
    ///     there are none.
    /// </param>
    /// <returns>A new list holding the operations in content order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a filter entry is an indirect reference and <paramref name="resolver"/> is null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the stream's filters or data are malformed, its decoded data exceeds 64 MiB (see
    ///     <see cref="Parse(PdfStream, IPdfObjectResolver?, long)"/> to choose another limit), or the
    ///     operations exceed the value budget.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the stream uses an unknown or image filter.</exception>
    public static IReadOnlyList<PdfContentOperation> Parse(PdfStream stream, IPdfObjectResolver? resolver) =>
        Parse(stream, resolver, PdfStream.DefaultMaxDecodedBytes);

    /// <summary>
    ///     Decodes a content stream with a given limit on the decoded size and parses it into an editable list of
    ///     operations.
    /// </summary>
    /// <remarks>
    ///     The limit applies to the output of each filter and is checked while decoding, as for
    ///     <see cref="PdfStream.GetDecodedData(IPdfObjectResolver?, long?)"/>.
    /// </remarks>
    /// <param name="stream">The content stream; must not be null.</param>
    /// <param name="resolver">
    ///     The resolver for indirect filter entries, normally the document that holds the stream; may be null when
    ///     there are none.
    /// </param>
    /// <param name="maxBytes">
    ///     The largest output any one filter may produce, between zero and <see cref="Array.MaxLength"/>.
    /// </param>
    /// <returns>A new list holding the operations in content order.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="stream"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="maxBytes"/> is negative or larger than <see cref="Array.MaxLength"/>.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a filter entry is an indirect reference and <paramref name="resolver"/> is null.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the stream's filters or data are malformed, its decoded data exceeds
    ///     <paramref name="maxBytes"/>, or the operations exceed the value budget.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the stream uses an unknown or image filter.</exception>
    public static IReadOnlyList<PdfContentOperation> Parse(PdfStream stream, IPdfObjectResolver? resolver, long maxBytes)
    {
        ArgumentNullException.ThrowIfNull(stream);
        ArgumentOutOfRangeException.ThrowIfNegative(maxBytes);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(maxBytes, Array.MaxLength);
        return Parse(stream.DecodeCompletely(resolver, maxBytes));
    }

    /// <summary>
    ///     Parses content-stream data into an editable list of operations and reports the issues found.
    /// </summary>
    /// <remarks>
    ///     See <see cref="Parse(ReadOnlyMemory{byte})"/>; the issues tell the caller what was skipped or repaired.
    ///     To read the operations lazily and still see the issues, create a <see cref="PdfContentParser"/> and read
    ///     <see cref="Issues"/> after enumerating <see cref="ReadOperations"/>.
    /// </remarks>
    /// <param name="content">The decoded content-stream data; may be empty.</param>
    /// <returns>
    ///     A new list holding the operations in content order, and the issues found, in order (empty for well-formed
    ///     content).
    /// </returns>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the operations exceed the value budget, or the calling thread runs out of stack space for
    ///     nested operands.
    /// </exception>
    public static PdfReadResult<IReadOnlyList<PdfContentOperation>, PdfContentIssue> ParseWithIssues(ReadOnlyMemory<byte> content)
    {
        var parser = new PdfContentParser(content);
        var operations = parser.ReadAll();
        return new PdfReadResult<IReadOnlyList<PdfContentOperation>, PdfContentIssue>(operations, parser.Issues);
    }

    /// <summary>
    ///     Reads the operations one at a time, lazily, in content order.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         The sequence is read in a single pass as it is enumerated, so a caller that executes operations as
    ///         they come (an interpreter) holds one operation at a time. <see cref="Issues"/> grows as the sequence
    ///         is enumerated. The operations can be read once: a second call, or a second enumeration of the
    ///         sequence, throws.
    ///     </para>
    ///     <para>
    ///         <strong>Inline images.</strong> After <c>BI</c>, name keys and values are read up to <c>ID</c>; one
    ///         white-space byte after <c>ID</c> is skipped and the data begins. Its end is found by the first rule
    ///         that applies: (1) the length given by <c>/L</c> or <c>/Length</c>, when white space, <c>EI</c>, and a
    ///         delimiter or the end of the content follow it; (2) for an unfiltered image in a device or indexed
    ///         color space, or an image mask, the length computed from width, height, components, and bits per
    ///         component, checked the same way; (3) the first <c>EI</c> preceded by white space (or by <c>&gt;</c>
    ///         for ASCII filters, or by the JPEG end marker <c>FF D9</c> for <c>DCTDecode</c>, whose data must end
    ///         with it if any candidate does), followed by white space, a delimiter, or the end, and followed by up
    ///         to 64 bytes of printable ASCII and white space that read as tokens (the check stops at an <c>ID</c>,
    ///         after which a following inline image has its own data); the one end of line before <c>EI</c> is not
    ///         data; (4) otherwise the rest of the content is the data and
    ///         <see cref="PdfContentIssueKind.InlineImageEndNotFound"/> is recorded. Abbreviated keys and names
    ///         are kept as written (see <see cref="PdfContentOperation.GetExpandedInlineImageParameters"/>). An
    ///         inline image without <c>ID</c> is dropped with an issue; when an operator other than <c>ID</c>
    ///         appears among its parameters, the image is dropped and parsing resumes at that operator.
    ///     </para>
    /// </remarks>
    /// <returns>The operations, read as the sequence is enumerated.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the operations have already been requested.</exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown during enumeration when one operation exceeds the value budget, or the calling thread runs out of
    ///     stack space for nested operands.
    /// </exception>
    public IEnumerable<PdfContentOperation> ReadOperations()
    {
        // Refuse a second request eagerly, so the caller gets the error where the mistake is
        if (_requested)
        {
            throw new InvalidOperationException("The operations of a parser can be read only once; create a new parser.");
        }

        _requested = true;
        return Enumerate(retain: false);
    }

    /// <summary>
    ///     Reads all operations into a new list, keeping every value charged to the budget.
    /// </summary>
    /// <remarks>
    ///     The implementation of the static parse methods, which keep every operation, so the budget bounds the
    ///     memory of the whole list.
    /// </remarks>
    /// <returns>A new list holding the operations in content order.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the operations have already been requested.</exception>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    internal List<PdfContentOperation> ReadAll()
    {
        if (_requested)
        {
            throw new InvalidOperationException("The operations of a parser can be read only once; create a new parser.");
        }

        _requested = true;
        return Enumerate(retain: true).ToList();
    }

    /// <summary>
    ///     Enumerates the operations of the content in a single pass.
    /// </summary>
    /// <param name="retain">
    ///     <see langword="true"/> when the caller keeps every operation, so their values stay charged to the budget;
    ///     <see langword="false"/> to release the charges of each operation once the caller has received it.
    /// </param>
    /// <returns>The operations.</returns>
    /// <exception cref="InvalidOperationException">Thrown when the sequence is enumerated a second time.</exception>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    private IEnumerable<PdfContentOperation> Enumerate(bool retain)
    {
        if (_enumerated)
        {
            throw new InvalidOperationException("The operations of a parser can be read only once; create a new parser.");
        }

        _enumerated = true;
        while (ReadOperation() is { } operation)
        {
            yield return operation;

            // A lazy reader holds one operation at a time: what the caller keeps is the caller's business
            if (!retain)
            {
                _budget.Refund(_budget.Used);
            }
        }
    }

    /// <summary>
    ///     Reads tokens up to and including the next operator and builds its operation.
    /// </summary>
    /// <returns>The operation, or <see langword="null"/> at the end of the content.</returns>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    private PdfContentOperation? ReadOperation()
    {
        while (true)
        {
            // A malformed token has been reported and skipped; read on
            if (!TryNextToken(out var token))
            {
                continue;
            }

            switch (token.Kind)
            {
                case TokenKind.EndOfInput:
                    DropOperands(PdfContentIssueKind.OperandsWithoutOperator, "at the end of the content");
                    return null;

                case TokenKind.ArrayEnd:
                case TokenKind.DictionaryEnd:
                    Report(
                        PdfContentIssueKind.UnexpectedToken,
                        $"Unexpected '{(token.Kind == TokenKind.ArrayEnd ? "]" : ">>")}' outside an array or dictionary; it is skipped.",
                        token.Offset,
                        -1);
                    break;

                case TokenKind.Keyword when !IsOperandKeyword(token):
                    if (ReadOperator(token) is { } operation)
                    {
                        return operation;
                    }

                    break;

                default:
                    if (TryReadValue(token, out var value, out var cost))
                    {
                        AddOperand(new PendingOperand(value, token.Offset, cost));
                    }

                    break;
            }
        }
    }

    /// <summary>
    ///     Builds the operation of an operator token from the pending operands, or handles an operator that
    ///     produces no plain operation.
    /// </summary>
    /// <param name="token">The operator keyword.</param>
    /// <returns>The operation; <see langword="null"/> when the operator was skipped or its inline image dropped.</returns>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    private PdfContentOperation? ReadOperator(Token token)
    {
        var text = token.Text!;

        // A run of regular bytes this long is binary garbage, not an operator; the lexer limited the text, so the
        // true length is the distance it advanced
        if (text.Length > PdfContentOperation.MaxOperatorLength)
        {
            Report(
                PdfContentIssueKind.OperatorTooLong,
                $"An operator of {_lexer.Position - token.Offset} bytes is longer than {PdfContentOperation.MaxOperatorLength} bytes; it is skipped with its operands.",
                token.Offset,
                -1);
            DropOperands(null, null);
            return null;
        }

        // An inline image takes no operands and has its own syntax
        if (text == PdfContentOperation.InlineImageOperator)
        {
            DropOperands(PdfContentIssueKind.OperandsWithoutOperator, "before an inline image");
            return ReadInlineImage(token.Offset);
        }

        // Any other operator takes the pending operands
        _budget.Charge(OperationCost, token.Offset);
        var offset = _operands.Count > 0 ? _operands.Peek().Offset : token.Offset;
        var operands = _operands.Select(operand => operand.Value).ToArray();
        _operands.Clear();
        _operandsDropped = false;
        _operationCount++;
        return new PdfContentOperation(text, operands, offset);
    }

    /// <summary>
    ///     Reads an operand value that starts with a given token: a scalar built directly, or an array or dictionary
    ///     read by the object parser, and charges it to the budget.
    /// </summary>
    /// <param name="token">The first token of the value: a number, string, name, operand keyword, or opening delimiter.</param>
    /// <param name="value">Receives the value, when there is one.</param>
    /// <param name="cost">Receives the budget units charged for the value.</param>
    /// <returns>
    ///     <see langword="true"/> when the value was read; <see langword="false"/> when an array or dictionary was
    ///     malformed, which has been reported, with reading resumed after its opening delimiter.
    /// </returns>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    private bool TryReadValue(Token token, out PdfObject value, out long cost)
    {
        // Scalars are built here, charged exactly as the object parser charges them
        if (token.Kind is not (TokenKind.ArrayStart or TokenKind.DictionaryStart))
        {
            cost = ObjectParser.CostOf(token);
            _budget.Charge(cost, token.Offset);
            value = CreateScalar(token);
            return true;
        }

        var delimiter = token.Kind == TokenKind.ArrayStart ? 1 : 2;
        if (_malformedContainers >= MaxMalformedContainers)
        {
            // Each failed read throws an exception through up to 64 nested levels, which costs about as much as
            // parsing thousands of ordinary tokens. A hostile stream of openers ("[[[[…") fails once per opener, so
            // after a fixed number of failures the remaining containers are not attempted at all.
            if (_malformedContainers == MaxMalformedContainers)
            {
                _malformedContainers++;
                Report(
                    PdfContentIssueKind.SyntaxError,
                    $"More than {MaxMalformedContainers} arrays or dictionaries are malformed; the rest are not read as values.",
                    token.Offset,
                    -1);
            }

            _lexer.Position = token.Offset + delimiter;
            value = PdfNull.Instance;
            cost = 0;
            return false;
        }

        // A container that was open where the last read failed fails there again: it is read as the failed one was,
        // so the failure is repeated without reading the container, which would take as long as the first time
        if (!_budget.IsExceeded && _doomed.TryGetValue(token.Offset, out var doomed))
        {
            ReportMalformedContainer(doomed.Message, doomed.Offset, token, delimiter);
            value = PdfNull.Instance;
            cost = 0;
            return false;
        }

        // Containers are read by the object parser from their opening delimiter
        var before = _budget.Used;
        _lexer.Position = token.Offset;
        _openContainers.Clear();
        ContainerReads++;
        try
        {
            value = _objects.ParseObject();
            cost = _budget.Used - before;
            return true;
        }
        catch (PdfFormatException exception) when (!exception.IsRefusal && !_budget.IsExceeded)
        {
            // Release what the failed container charged and read its contents as plain tokens instead
            _budget.Refund(_budget.Used - before);
            ReportMalformedContainer(exception.Message, exception.Offset, token, delimiter);

            // Unless the nesting limit failed it (a container that starts deeper in the failed one nests less deeply),
            // every container that was open at the failure fails the same way when it is read on its own
            if (exception.Code != PdfErrorCodes.LimitNestingDepth)
            {
                var failure = new DoomedContainer(exception.Message, exception.Offset);
                foreach (var opener in _openContainers)
                {
                    _doomed[opener] = failure;
                }
            }

            value = PdfNull.Instance;
            cost = 0;
            return false;
        }
    }

    /// <summary>
    ///     Counts and reports a malformed array or dictionary, and moves the lexer after its opening delimiter, so
    ///     that its contents are read as plain tokens.
    /// </summary>
    /// <param name="message">The message of the failure.</param>
    /// <param name="failureOffset">The offset of the failure, when it has one.</param>
    /// <param name="token">The opening delimiter.</param>
    /// <param name="delimiter">The length of the opening delimiter: 1 for an array, 2 for a dictionary.</param>
    private void ReportMalformedContainer(string message, long? failureOffset, Token token, int delimiter)
    {
        _malformedContainers++;
        Report(
            PdfContentIssueKind.SyntaxError,
            $"{message} The {(delimiter == 1 ? "array" : "dictionary")} is skipped up to its opening delimiter.",
            (int)(failureOffset ?? token.Offset),
            -1);
        _lexer.Position = token.Offset + delimiter;
    }

    /// <summary>
    ///     Reads the next token, reporting and skipping a malformed one.
    /// </summary>
    /// <remarks>
    ///     An unterminated string ends parsing (the lexer is moved to the end of the content). A malformed number
    ///     skips its run of regular bytes, so that re-reading it cannot repeat for every byte; any other defect (a
    ///     stray <c>)</c> or <c>&gt;</c>, or a hexadecimal string holding another character) skips one byte.
    /// </remarks>
    /// <param name="token">Receives the token when one was read.</param>
    /// <returns><see langword="true"/> when a token was read; <see langword="false"/> when a defect was skipped.</returns>
    /// <exception cref="PdfFormatException">Thrown when the stack runs low (a refusal, which is passed on).</exception>
    private bool TryNextToken(out Token token)
    {
        try
        {
            token = _lexer.NextToken();
            return true;
        }
        catch (PdfFormatException exception) when (!exception.IsRefusal)
        {
            // The lexer stays at the start of the token it could not read
            var span = _content.Span;
            var start = _lexer.Position;
            token = default;
            if (exception.Offset == start && span[start] is (byte)'(' or (byte)'<')
            {
                Report(PdfContentIssueKind.SyntaxError, $"{exception.Message} The rest of the content is ignored.", start, -1);
                _lexer.Position = span.Length;
                return false;
            }

            var skip = start + 1;
            while (Lexer.IsRegular(span[start]) && skip < span.Length && Lexer.IsRegular(span[skip]))
            {
                skip++;
            }

            Report(PdfContentIssueKind.SyntaxError, $"{exception.Message} It is skipped.", (int)(exception.Offset ?? start), -1);
            _lexer.Position = skip;
            return false;
        }
    }

    /// <summary>
    ///     Adds an operand to the pending operands, dropping the oldest when the limit is reached.
    /// </summary>
    /// <param name="operand">The operand.</param>
    private void AddOperand(PendingOperand operand)
    {
        if (_operands.Count == PdfContentOperation.MaxOperands)
        {
            // Keep the newest operands, which are the ones an operator uses, and report once per operation
            var dropped = _operands.Dequeue();
            _budget.Refund(dropped.Cost);
            if (!_operandsDropped)
            {
                Report(
                    PdfContentIssueKind.TooManyOperands,
                    $"More than {PdfContentOperation.MaxOperands} operands precede one operator; the oldest are dropped.",
                    dropped.Offset,
                    _operationCount);
                _operandsDropped = true;
            }
        }

        _operands.Enqueue(operand);
    }

    /// <summary>
    ///     Drops the pending operands, reporting them when there are any.
    /// </summary>
    /// <param name="kind">The kind of issue to report, or <see langword="null"/> when the caller has reported already.</param>
    /// <param name="where">Where the operands were found, for the message.</param>
    private void DropOperands(PdfContentIssueKind? kind, string? where)
    {
        if (_operands.Count > 0 && kind is { } issueKind)
        {
            Report(
                issueKind,
                $"{_operands.Count} operand(s) {where} have no operator; they are dropped.",
                _operands.Peek().Offset,
                -1);
        }

        // Dropped operands are garbage, so their charges are released
        foreach (var operand in _operands)
        {
            _budget.Refund(operand.Cost);
        }

        _operands.Clear();
        _operandsDropped = false;
    }

    /// <summary>
    ///     Records an issue, unless the limit on recorded issues has been reached.
    /// </summary>
    /// <param name="kind">The kind of issue.</param>
    /// <param name="message">The description.</param>
    /// <param name="offset">The byte offset, or -1.</param>
    /// <param name="operationIndex">The index of the related operation, or -1.</param>
    private void Report(PdfContentIssueKind kind, string message, int offset, int operationIndex)
    {
        if (_issues.Count < MaxIssues)
        {
            _issues.Add(new PdfContentIssue(kind, message, offset, operationIndex));
        }
    }

    /// <summary>
    ///     Determines whether a keyword is an operand (<c>true</c>, <c>false</c>, or <c>null</c>) rather than an
    ///     operator.
    /// </summary>
    /// <param name="token">The keyword token.</param>
    /// <returns><see langword="true"/> for the operand keywords.</returns>
    private static bool IsOperandKeyword(Token token) => token.Text is "true" or "false" or "null";

    /// <summary>
    ///     Builds the object of a scalar token.
    /// </summary>
    /// <param name="token">A number, string, name, or operand keyword token.</param>
    /// <returns>The object.</returns>
    private static PdfObject CreateScalar(Token token) => token.Kind switch
    {
        TokenKind.Integer => new PdfInteger(token.IntegerValue),
        TokenKind.Real => new PdfReal(token.RealValue),
        TokenKind.LiteralString => new PdfString(token.Bytes!, PdfStringFormat.Literal),
        TokenKind.HexString => new PdfString(token.Bytes!, PdfStringFormat.Hexadecimal),
        TokenKind.Name => PdfName.FromBytes(token.Bytes!),
        _ => token.Text switch
        {
            "true" => PdfBoolean.True,
            "false" => PdfBoolean.False,
            _ => PdfNull.Instance,
        },
    };

    /// <summary>
    ///     An operand read before its operator.
    /// </summary>
    /// <param name="Value">The operand value.</param>
    /// <param name="Offset">The byte offset of its first token.</param>
    /// <param name="Cost">The budget units charged for it.</param>
    private readonly record struct PendingOperand(PdfObject Value, int Offset, long Cost);

    /// <summary>
    ///     The failure shared by the containers that were open where a read failed.
    /// </summary>
    /// <param name="Message">The message of the failure.</param>
    /// <param name="Offset">The offset of the failure, when it has one.</param>
    private sealed record DoomedContainer(string Message, long? Offset);
}
