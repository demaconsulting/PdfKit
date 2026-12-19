using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The inline image part of the content parser: the parameters between <c>BI</c> and <c>ID</c>, and the end of
///     the data, which has no length of its own in most files.
/// </summary>
public sealed partial class PdfContentParser
{
    /// <summary>
    ///     The number of bytes after a candidate <c>EI</c> that must look like content for the candidate to end the
    ///     data.
    /// </summary>
    /// <remarks>
    ///     Binary image data rarely holds 64 bytes in a row that are all printable ASCII or white space and also
    ///     read as valid tokens, while content after an inline image always does.
    /// </remarks>
    private const int LookAheadLength = 64;

    /// <summary>
    ///     The keyword that ends inline image data.
    /// </summary>
    private static ReadOnlySpan<byte> EndKeyword => "EI"u8;

    /// <summary>
    ///     How a scan for the end of inline image data judges the byte before <c>EI</c>.
    /// </summary>
    private enum EndScanMode
    {
        /// <summary>White space must precede <c>EI</c>.</summary>
        Plain,

        /// <summary>White space or the <c>&gt;</c> of an ASCII filter's end marker may precede <c>EI</c>.</summary>
        Ascii,

        /// <summary>The data must end with the JPEG end marker <c>FF D9</c>, directly or before white space.</summary>
        JpegEnd,
    }

    /// <summary>
    ///     Reads an inline image after its <c>BI</c> operator.
    /// </summary>
    /// <param name="offset">The byte offset of <c>BI</c>.</param>
    /// <returns>The operation, or <see langword="null"/> when the image was dropped (no <c>ID</c>).</returns>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    private PdfContentOperation? ReadInlineImage(int offset)
    {
        if (!TryReadInlineImage(offset, out var parameters, out var end))
        {
            return null;
        }

        // Keep a copy of the data, which the operation owns
        var data = _content.Span[end.DataStart..end.DataEnd].ToArray();
        _budget.Charge(OperationCost + 2 + (data.Length / 32), offset);
        _lexer.Position = end.Resume;
        _operationCount++;
        return PdfContentOperation.CreateParsedInlineImage(parameters, data, offset);
    }

    /// <summary>
    ///     Reads the parameters of an inline image after its <c>BI</c> operator and finds the end of its data, which
    ///     the reader of operations and the scan reader share.
    /// </summary>
    /// <param name="offset">The byte offset of <c>BI</c>.</param>
    /// <param name="parameters">Receives the parameters as written, when the image is not dropped.</param>
    /// <param name="end">Receives where the data starts and ends and where reading continues.</param>
    /// <returns><see langword="true"/> when the image has data; <see langword="false"/> when it was dropped (no <c>ID</c>).</returns>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    private bool TryReadInlineImage(int offset, out PdfDictionary parameters, out InlineImageEnd end)
    {
        // Read the parameters; a dropped image releases what its parameters charged
        var before = _budget.Used;
        end = default;
        var read = ReadInlineImageParameters(offset);
        if (read is null)
        {
            _budget.Refund(_budget.Used - before);
            parameters = new PdfDictionary();
            return false;
        }

        parameters = read;

        // One white-space byte separates ID from the data
        var span = _content.Span;
        var dataStart = _lexer.Position;
        if (dataStart < span.Length && Lexer.IsWhitespace(span[dataStart]))
        {
            dataStart++;
        }

        // Find the end of the data and continue after EI
        end = FindInlineImageEnd(dataStart, PdfContentOperation.ExpandInlineImageParameters(parameters));
        if (!end.Found)
        {
            Report(
                PdfContentIssueKind.InlineImageEndNotFound,
                "The end (EI) of the inline image data was not found; the rest of the content is its data.",
                offset,
                _operationCount);
        }

        return true;
    }

    /// <summary>
    ///     Reads the key and value pairs of an inline image up to <c>ID</c>.
    /// </summary>
    /// <param name="offset">The byte offset of <c>BI</c>, for issues.</param>
    /// <returns>
    ///     The parameters, with the lexer just after <c>ID</c>; or <see langword="null"/> when the image is dropped
    ///     because the content ends, or an operator appears, before <c>ID</c> (the lexer is then at that operator).
    /// </returns>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    private PdfDictionary? ReadInlineImageParameters(int offset)
    {
        var parameters = new PdfDictionary();
        PdfName? key = null;
        while (true)
        {
            if (!TryNextToken(out var token))
            {
                continue;
            }

            // ID ends the parameters; the end of the content or another operator drops the image
            if (token.IsKeyword("ID"))
            {
                return parameters;
            }

            if (TryDropInlineImage(token, offset))
            {
                return null;
            }

            // A name in key position starts a pair; anything else there is skipped
            if (key is null)
            {
                key = ReadInlineImageKey(token);
                continue;
            }

            // The value of the pending key
            ReadInlineImageValue(token, key, parameters);
            key = null;
        }
    }

    /// <summary>
    ///     Drops an inline image when the token shows that no <c>ID</c> will come: the content ends or an operator appears.
    /// </summary>
    /// <param name="token">The token read among the parameters, not <c>ID</c>.</param>
    /// <param name="offset">The byte offset of <c>BI</c>, for issues.</param>
    /// <returns>
    ///     <see langword="true"/> after reporting the drop, with the lexer at the token; <see langword="false"/> when the
    ///     token is a legitimate part of the parameters.
    /// </returns>
    private bool TryDropInlineImage(Token token, int offset)
    {
        if (token.Kind != TokenKind.EndOfInput && (token.Kind != TokenKind.Keyword || IsOperandKeyword(token)))
        {
            return false;
        }

        Report(
            PdfContentIssueKind.SyntaxError,
            token.Kind == TokenKind.EndOfInput
                ? "The inline image has no ID before the end of the content; it is dropped."
                : $"The operator '{token.Text}' appears before the ID of the inline image; the image is dropped.",
            token.Kind == TokenKind.EndOfInput ? offset : token.Offset,
            -1);
        _lexer.Position = token.Offset;
        return true;
    }

    /// <summary>
    ///     Reads the value of the pending key of an inline image parameter, starting at the given token.
    /// </summary>
    /// <param name="token">The first token of the value.</param>
    /// <param name="key">The pending key.</param>
    /// <param name="parameters">The parameters, which receive the pair when the value reads.</param>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    private void ReadInlineImageValue(Token token, PdfName key, PdfDictionary parameters)
    {
        if (token.Kind is TokenKind.ArrayEnd or TokenKind.DictionaryEnd)
        {
            ReportUnexpectedParameter(token);
        }
        else if (TryReadValue(token, out var value, out _))
        {
            parameters[key] = value;
        }
    }

    /// <summary>
    ///     Reads the token in key position of an inline image parameter.
    /// </summary>
    /// <param name="token">The token, neither <c>ID</c>, an operator, nor the end of the content.</param>
    /// <returns>The key when the token is a name; otherwise <see langword="null"/>, after skipping the token or value.</returns>
    /// <exception cref="PdfFormatException">Thrown when the value budget is exceeded or the stack runs low.</exception>
    private PdfName? ReadInlineImageKey(Token token)
    {
        if (token.Kind == TokenKind.Name)
        {
            // A key costs what a dictionary key costs in the object parser: the name and its slot
            _budget.Charge(ObjectParser.CostOf(token) + 1, token.Offset);
            return PdfName.FromBytes(token.Bytes!);
        }

        // A value where a key belongs is skipped whole, so an array or dictionary is not read as pairs
        ReportUnexpectedParameter(token);
        if (token.Kind is not (TokenKind.ArrayEnd or TokenKind.DictionaryEnd) && TryReadValue(token, out _, out var cost))
        {
            _budget.Refund(cost);
        }

        return null;
    }

    /// <summary>
    ///     Reports a token that is out of place among inline image parameters.
    /// </summary>
    /// <param name="token">The token.</param>
    private void ReportUnexpectedParameter(Token token) =>
        Report(
            PdfContentIssueKind.UnexpectedToken,
            $"Unexpected {token} among the inline image parameters, where a name key and its value belong; it is skipped.",
            token.Offset,
            -1);

    /// <summary>
    ///     Finds the end of inline image data by the rules described at <see cref="ReadOperations"/>.
    /// </summary>
    /// <param name="dataStart">The offset of the first data byte.</param>
    /// <param name="parameters">The parameters with abbreviations expanded.</param>
    /// <returns>Where the data starts and ends and where reading continues.</returns>
    private InlineImageEnd FindInlineImageEnd(int dataStart, PdfDictionary parameters)
    {
        var span = _content.Span;

        // (1) and (2): a declared or computed length, when EI follows it
        foreach (var length in new[] { GetInteger(parameters, "Length"), ComputeDataLength(parameters, span.Length - dataStart) })
        {
            if (length is { } value && TryEndAtLength(span, dataStart, value, out var end))
            {
                return end;
            }
        }

        // (3): a scan for an EI that ends the data, first with the stricter rule of the filter
        var filter = GetFirstFilter(parameters);
        if (filter == "DCTDecode" && TryScanForEnd(dataStart, EndScanMode.JpegEnd, out var jpegEnd))
        {
            return jpegEnd;
        }

        var mode = filter is "ASCIIHexDecode" or "ASCII85Decode" ? EndScanMode.Ascii : EndScanMode.Plain;
        if (TryScanForEnd(dataStart, mode, out var scanned))
        {
            return scanned;
        }

        // (4): no end at all; the rest of the content is the data
        return new InlineImageEnd(dataStart, span.Length, span.Length, false);
    }

    /// <summary>
    ///     Checks whether the data ends after a given length: white space, <c>EI</c>, and a token boundary follow.
    /// </summary>
    /// <remarks>
    ///     A producer that wrote CR LF after <c>ID</c> means the line feed as part of the separator; when the length
    ///     does not fit from the first data byte, it is tried once more after such a line feed.
    /// </remarks>
    /// <param name="span">The content.</param>
    /// <param name="dataStart">The offset of the first data byte.</param>
    /// <param name="length">The length of the data.</param>
    /// <param name="end">Receives the end when the check succeeds.</param>
    /// <returns><see langword="true"/> when <c>EI</c> follows the data.</returns>
    private static bool TryEndAtLength(ReadOnlySpan<byte> span, int dataStart, long length, out InlineImageEnd end)
    {
        var starts = dataStart > 0 && span[dataStart - 1] == (byte)'\r' && dataStart < span.Length && span[dataStart] == (byte)'\n'
            ? new[] { dataStart, dataStart + 1 }
            : [dataStart];
        foreach (var start in starts)
        {
            if (length <= span.Length - start && TryFindEndKeyword(span, start + (int)length, out var resume))
            {
                end = new InlineImageEnd(start, start + (int)length, resume, true);
                return true;
            }
        }

        end = default;
        return false;
    }

    /// <summary>
    ///     Checks whether optional white space, <c>EI</c>, and a token boundary follow a position.
    /// </summary>
    /// <param name="span">The content.</param>
    /// <param name="position">The position just after the data.</param>
    /// <param name="resume">Receives the offset just after <c>EI</c>.</param>
    /// <returns><see langword="true"/> when <c>EI</c> follows.</returns>
    private static bool TryFindEndKeyword(ReadOnlySpan<byte> span, int position, out int resume)
    {
        while (position < span.Length && Lexer.IsWhitespace(span[position]))
        {
            position++;
        }

        resume = position + EndKeyword.Length;
        return resume <= span.Length &&
               span[position..resume].SequenceEqual(EndKeyword) &&
               (resume == span.Length || !Lexer.IsRegular(span[resume]));
    }

    /// <summary>
    ///     Scans the data for the first <c>EI</c> that ends it.
    /// </summary>
    /// <param name="dataStart">The offset of the first data byte.</param>
    /// <param name="mode">How the byte before <c>EI</c> is judged.</param>
    /// <param name="end">Receives the end when one is found.</param>
    /// <returns><see langword="true"/> when an end was found.</returns>
    private bool TryScanForEnd(int dataStart, EndScanMode mode, out InlineImageEnd end)
    {
        var span = _content.Span;
        var position = dataStart;
        while (position <= span.Length - EndKeyword.Length)
        {
            // The vectorized search finds each candidate; the checks decide whether it ends the data
            var relative = span[position..].IndexOf(EndKeyword);
            if (relative < 0)
            {
                break;
            }

            var candidate = position + relative;
            position = candidate + 1;
            if (TryAcceptEnd(dataStart, candidate, mode, out var dataEnd))
            {
                end = new InlineImageEnd(dataStart, dataEnd, candidate + EndKeyword.Length, true);
                return true;
            }
        }

        end = default;
        return false;
    }

    /// <summary>
    ///     Decides whether a candidate <c>EI</c> ends the inline image data.
    /// </summary>
    /// <param name="dataStart">The offset of the first data byte.</param>
    /// <param name="candidate">The offset of the candidate <c>EI</c>.</param>
    /// <param name="mode">How the byte before <c>EI</c> is judged.</param>
    /// <param name="dataEnd">Receives the end of the data (before the end of line that precedes <c>EI</c>).</param>
    /// <returns><see langword="true"/> when the candidate ends the data.</returns>
    private bool TryAcceptEnd(int dataStart, int candidate, EndScanMode mode, out int dataEnd)
    {
        var span = _content.Span;
        var after = candidate + EndKeyword.Length;
        dataEnd = candidate;

        // EI must be a token of its own
        if (after < span.Length && Lexer.IsRegular(span[after]))
        {
            return false;
        }

        // The byte before EI: white space (the end of line is not data), or the end marker of the filter
        var previous = span[candidate - 1];
        if (Lexer.IsWhitespace(previous))
        {
            dataEnd = TrimEndOfLine(span, dataStart, candidate);
        }
        else if (!((mode == EndScanMode.Ascii && previous == (byte)'>') || (mode == EndScanMode.JpegEnd && previous == 0xD9)))
        {
            return false;
        }

        // JPEG data must end with its end marker; then the bytes after EI must look like content
        if (mode == EndScanMode.JpegEnd && !(dataEnd - dataStart >= 2 && span[dataEnd - 2] == 0xFF && span[dataEnd - 1] == 0xD9))
        {
            return false;
        }

        return LooksLikeContent(after);
    }

    /// <summary>
    ///     Gets the end of the data before the white space that precedes <c>EI</c>: one end of line (CR LF, LF, or
    ///     CR) or one other white-space byte.
    /// </summary>
    /// <param name="span">The content.</param>
    /// <param name="dataStart">The offset of the first data byte; the result is never below it.</param>
    /// <param name="candidate">The offset of <c>EI</c>, preceded by white space.</param>
    /// <returns>The end of the data.</returns>
    private static int TrimEndOfLine(ReadOnlySpan<byte> span, int dataStart, int candidate)
    {
        var end = candidate - 1;
        if (span[end] == (byte)'\n' && end - 1 >= dataStart && span[end - 1] == (byte)'\r')
        {
            end--;
        }

        return Math.Max(end, dataStart);
    }

    /// <summary>
    ///     Determines whether the bytes after a candidate <c>EI</c> look like content: up to 64 bytes of printable
    ///     ASCII and white space that read as tokens.
    /// </summary>
    /// <remarks>
    ///     The bytes are checked token by token. The check ends early, successfully, at an <c>ID</c> keyword, because
    ///     the binary data of a following inline image comes after it; and a string or hexadecimal string cut off by
    ///     the end of the window is accepted, since the window, not the content, ends it.
    /// </remarks>
    /// <param name="start">The offset just after the candidate.</param>
    /// <returns><see langword="true"/> when the bytes look like content (also when there are none).</returns>
    private bool LooksLikeContent(int start)
    {
        var window = _content.Slice(start, Math.Min(LookAheadLength, _content.Length - start));
        var span = window.Span;
        var lexer = new Lexer(window);
        var checkedTo = 0;
        try
        {
            while (true)
            {
                // Each token, with the white space before it, must be printable
                var token = lexer.NextToken();
                if (!IsPrintable(span[checkedTo..lexer.Position]))
                {
                    return false;
                }

                checkedTo = lexer.Position;
                if (token.Kind == TokenKind.EndOfInput || token.IsKeyword("ID"))
                {
                    return true;
                }
            }
        }
        catch (PdfFormatException exception)
        {
            // Only a printable string cut off by the window is acceptable
            var position = lexer.Position;
            return IsPrintable(span[checkedTo..]) &&
                   exception.Offset == position &&
                   span[position] is (byte)'(' or (byte)'<';
        }
    }

    /// <summary>
    ///     Determines whether bytes are all printable ASCII or white space other than NUL.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns><see langword="true"/> when every byte is printable or white space.</returns>
    private static bool IsPrintable(ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes)
        {
            if (value is not ((>= 0x20 and <= 0x7E) or 0x09 or 0x0A or 0x0C or 0x0D))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Computes the length of unfiltered inline image data from its parameters, where it is fully determined.
    /// </summary>
    /// <remarks>
    ///     Applies to image masks (one bit per pixel) and to images in a device color space (one, three, or four
    ///     components) or an indexed color space (one component) with 1, 2, 4, 8, or 16 bits per component; each
    ///     row is padded to whole bytes (ISO 32000-2 §8.9.3). Named color spaces from the resources are not
    ///     consulted.
    /// </remarks>
    /// <param name="parameters">The parameters with abbreviations expanded.</param>
    /// <param name="available">The number of bytes left in the content; longer results are not returned.</param>
    /// <returns>The length in bytes, or <see langword="null"/> when it cannot be computed.</returns>
    private static long? ComputeDataLength(PdfDictionary parameters, int available)
    {
        // Filtered data has no computable length
        var filter = parameters.Get("Filter");
        if (filter is not (null or PdfArray { Count: 0 }))
        {
            return null;
        }

        // The sample layout: one bit for an image mask, else components and bits per component
        var isMask = parameters.Get("ImageMask") is PdfBoolean { Value: true };
        var components = isMask ? 1 : GetComponentCount(parameters.Get("ColorSpace"));
        var bits = isMask ? 1 : GetInteger(parameters, "BitsPerComponent") ?? 0;
        if (GetInteger(parameters, "Width") is not { } width || GetInteger(parameters, "Height") is not { } height ||
            width == 0 || height == 0 || components == 0 || bits is not (1 or 2 or 4 or 8 or 16))
        {
            return null;
        }

        // Rows are padded to whole bytes; a row longer than the content cannot fit
        var rowBytes = ((width * bits * components) + 7) / 8;
        return rowBytes > available ? null : height * rowBytes;
    }

    /// <summary>
    ///     Gets the number of color components of an inline image color space that needs no resources.
    /// </summary>
    /// <param name="colorSpace">The expanded color space value.</param>
    /// <returns>1, 3, or 4 for a device space, 1 for an indexed space, and 0 otherwise.</returns>
    private static int GetComponentCount(PdfObject? colorSpace) => colorSpace switch
    {
        PdfName { Value: "DeviceGray" } => 1,
        PdfName { Value: "DeviceRGB" } => 3,
        PdfName { Value: "DeviceCMYK" } => 4,
        PdfArray { Count: > 0 } array when array[0] is PdfName { Value: "Indexed" } => 1,
        _ => 0,
    };

    /// <summary>
    ///     Gets the name of the first filter of expanded inline image parameters.
    /// </summary>
    /// <param name="parameters">The parameters with abbreviations expanded.</param>
    /// <returns>The filter name, or <see langword="null"/> when there is none.</returns>
    private static string? GetFirstFilter(PdfDictionary parameters) => parameters.Get("Filter") switch
    {
        PdfName name => name.Value,
        PdfArray { Count: > 0 } array when array[0] is PdfName first => first.Value,
        _ => null,
    };

    /// <summary>
    ///     Gets a non-negative integer parameter.
    /// </summary>
    /// <param name="parameters">The parameters.</param>
    /// <param name="key">The key.</param>
    /// <returns>The value, or <see langword="null"/> when it is missing, not an integer, negative, or beyond 32 bits.</returns>
    private static long? GetInteger(PdfDictionary parameters, string key) =>
        parameters.Get(key) is PdfInteger { Value: >= 0 and <= int.MaxValue } integer ? integer.Value : null;

    /// <summary>
    ///     Where inline image data starts and ends, and where reading continues.
    /// </summary>
    /// <param name="DataStart">The offset of the first data byte.</param>
    /// <param name="DataEnd">The offset just after the last data byte.</param>
    /// <param name="Resume">The offset just after <c>EI</c>, or the end of the content.</param>
    /// <param name="Found">Whether <c>EI</c> was found.</param>
    private readonly record struct InlineImageEnd(int DataStart, int DataEnd, int Resume, bool Found);
}
