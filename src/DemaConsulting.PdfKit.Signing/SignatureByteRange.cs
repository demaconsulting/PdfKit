using System.Formats.Asn1;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     What checking the <c>/ByteRange</c> of a signature found.
/// </summary>
/// <param name="Values">The four values when they are four non-negative integers, otherwise empty.</param>
/// <param name="IsValid">Whether the byte range is well formed and ends at a revision boundary.</param>
/// <param name="Problem">The description of the first problem, or null when valid.</param>
/// <param name="Contents">The signature contents decoded from the gap and trimmed to their encoded length, or null.</param>
/// <param name="CoveredRevisionIndex">The index of the revision the byte range ends with, or null.</param>
/// <param name="CoversWholeFile">Whether the byte range ends at the end of the file.</param>
internal sealed record ByteRangeCheck(
    IReadOnlyList<long> Values,
    bool IsValid,
    string? Problem,
    byte[]? Contents,
    int? CoveredRevisionIndex,
    bool CoversWholeFile);

/// <summary>
///     The <c>/ByteRange</c> and <c>/Contents</c> mechanics of a PDF signature: placeholders, patching after an
///     incremental save, the digest of the signed bytes, and the checks a verifier makes on an untrusted byte range.
/// </summary>
/// <remarks>
///     <para>
///         A signature covers the whole revision except its own <c>/Contents</c> hexadecimal string, which cannot be
///         known before the bytes around it are fixed (ISO 32000-2 §12.8.1). The signer therefore writes a
///         zero-filled <c>/Contents</c> of reserved size and a <c>/ByteRange</c> of four ten-digit placeholders,
///         learns their exact positions (delimiters included) from <see cref="PdfSaveResult.GetPositions"/>, and
///         overwrites both in place with values of the same length: the byte range as <c>[0 a b c]</c> padded with
///         spaces inside the brackets, and the signature as uppercase hexadecimal followed by the remaining zeros.
///     </para>
///     <para>
///         For verification the byte range is read from a hostile file, so every value is checked with overflow-safe
///         arithmetic before any byte is touched: four non-negative integers starting at 0, a gap that is exactly one
///         hexadecimal string of bounded size, and an end inside the file that is a revision boundary. The signature
///         contents are taken from the raw gap bytes rather than the parsed dictionary, so they are available even
///         when an encrypted document's parser decrypted an indirect string. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class SignatureByteRange
{
    /// <summary>
    ///     The value of each placeholder integer: ten digits, enough for any offset below 10 GB.
    /// </summary>
    public const long PlaceholderValue = 9_999_999_999;

    /// <summary>
    ///     Creates the zero-filled hexadecimal <c>/Contents</c> placeholder.
    /// </summary>
    /// <param name="size">The number of bytes to reserve; positive.</param>
    /// <returns>A new string (track it by reference identity).</returns>
    public static PdfString CreateContentsPlaceholder(int size) =>
        new(new byte[size], PdfStringFormat.Hexadecimal);

    /// <summary>
    ///     Creates the <c>/ByteRange</c> placeholder: four distinct ten-digit integers.
    /// </summary>
    /// <returns>A new array (track it by reference identity).</returns>
    public static PdfArray CreateByteRangePlaceholder() =>
        new([
            new PdfInteger(PlaceholderValue), new PdfInteger(PlaceholderValue),
            new PdfInteger(PlaceholderValue), new PdfInteger(PlaceholderValue),
        ]);

    /// <summary>
    ///     Gets the number of signature bytes a written <c>/Contents</c> placeholder can hold.
    /// </summary>
    /// <param name="contents">The written range of the placeholder, delimiters included.</param>
    /// <returns>The capacity in bytes.</returns>
    public static int Capacity(PdfByteRange contents) => (int)((contents.Length - 2) / 2);

    /// <summary>
    ///     Computes the byte range around the written <c>/Contents</c> and writes it over the placeholder.
    /// </summary>
    /// <param name="file">The saved file, patched in place.</param>
    /// <param name="contents">The written range of the <c>/Contents</c> placeholder, delimiters included.</param>
    /// <param name="byteRange">The written range of the <c>/ByteRange</c> placeholder, brackets included.</param>
    /// <returns>The four byte range values.</returns>
    /// <exception cref="PdfSigningException">Thrown when the values do not fit the placeholder.</exception>
    public static long[] Patch(byte[] file, PdfByteRange contents, PdfByteRange byteRange)
    {
        // The signed bytes are everything except the hexadecimal string, delimiters included
        var gapEnd = contents.Offset + contents.Length;
        var values = new long[] { 0, contents.Offset, gapEnd, file.LongLength - gapEnd };

        // Write "[0 a b c" padded with spaces up to the closing bracket, so the length is unchanged
        var text = "[" + string.Join(' ', values.Select(value => value.ToString(CultureInfo.InvariantCulture)));
        if (text.Length + 1 > byteRange.Length)
        {
            throw new PdfSigningException("The byte range does not fit its placeholder; the file is too large to sign.");
        }

        var patched = text.PadRight((int)byteRange.Length - 1) + "]";
        Encoding.ASCII.GetBytes(patched).CopyTo(file, byteRange.Offset);
        return values;
    }

    /// <summary>
    ///     Writes the signature contents into the written <c>/Contents</c> placeholder as uppercase hexadecimal.
    /// </summary>
    /// <param name="file">The saved and patched file.</param>
    /// <param name="contents">The written range of the placeholder, delimiters included.</param>
    /// <param name="value">The signature contents; at most <see cref="Capacity"/> bytes.</param>
    /// <exception cref="ArgumentException">Thrown when the value is larger than the placeholder.</exception>
    public static void WriteContents(byte[] file, PdfByteRange contents, byte[] value)
    {
        if (value.Length > Capacity(contents))
        {
            throw new ArgumentException("The signature contents are larger than the reserved space.", nameof(value));
        }

        // The rest of the placeholder keeps its zero digits, which verifiers ignore after the encoded length
        Encoding.ASCII.GetBytes(Convert.ToHexString(value)).CopyTo(file, contents.Offset + 1);
    }

    /// <summary>
    ///     Computes the digest of the bytes a byte range covers.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <param name="values">The four checked byte range values.</param>
    /// <param name="name">The hash algorithm.</param>
    /// <returns>The digest.</returns>
    public static byte[] Digest(ReadOnlySpan<byte> file, IReadOnlyList<long> values, HashAlgorithmName name)
    {
        using var hash = IncrementalHash.CreateHash(name);
        hash.AppendData(file.Slice((int)values[0], (int)values[1]));
        hash.AppendData(file.Slice((int)values[2], (int)values[3]));
        return hash.GetHashAndReset();
    }

    /// <summary>
    ///     Copies the bytes a byte range covers into one array.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <param name="values">The four checked byte range values.</param>
    /// <returns>The signed bytes.</returns>
    public static byte[] GetSignedBytes(ReadOnlySpan<byte> file, IReadOnlyList<long> values)
    {
        var result = new byte[values[1] + values[3]];
        file.Slice((int)values[0], (int)values[1]).CopyTo(result);
        file.Slice((int)values[2], (int)values[3]).CopyTo(result.AsSpan((int)values[1]));
        return result;
    }

    /// <summary>
    ///     Checks an untrusted <c>/ByteRange</c> against the file and its revisions and extracts the signature contents.
    /// </summary>
    /// <param name="file">The whole file.</param>
    /// <param name="byteRange">The resolved <c>/ByteRange</c> value, or null when absent.</param>
    /// <param name="revisions">The revisions of the file, oldest first.</param>
    /// <param name="maxContentsSize">The largest signature contents accepted, in bytes.</param>
    /// <returns>The findings; never throws for malformed values.</returns>
    public static ByteRangeCheck Check(
        ReadOnlySpan<byte> file,
        PdfObject? byteRange,
        IReadOnlyList<PdfRevision> revisions,
        int maxContentsSize)
    {
        // Exactly four non-negative integers
        if (byteRange is not PdfArray { Count: 4 } array ||
            array.Any(item => item is not PdfInteger { Value: >= 0 }))
        {
            return Invalid([], "The /ByteRange is not an array of four non-negative integers.");
        }

        var values = array.Select(item => ((PdfInteger)item).Value).ToArray();
        var (start, gapStart, gapEnd, tail) = (values[0], values[1], values[2], values[3]);
        var length = (long)file.Length;

        // Starts at 0, a gap after the first part, and a second part inside the file (overflow-safe)
        if (start != 0 || gapStart < 1 || gapEnd <= gapStart || gapEnd > length || tail > length - gapEnd)
        {
            return Invalid(values, "The /ByteRange does not start at 0 or does not lie inside the file.");
        }

        // The gap is one hexadecimal string of bounded size
        var gap = gapEnd - gapStart;
        if (gap < 2 || (gap - 2) / 2 > maxContentsSize)
        {
            return Invalid(values, "The /ByteRange gap is empty or larger than the maximum signature contents size.");
        }

        var gapBytes = file.Slice((int)gapStart, (int)gap);
        if (gapBytes[0] != '<' || gapBytes[^1] != '>' || (gap - 2) % 2 != 0 || !IsHex(gapBytes[1..^1]))
        {
            return Invalid(values, "The /ByteRange gap is not exactly the hexadecimal /Contents string.");
        }

        var contents = TrimToEncodedLength(Convert.FromHexString(Encoding.ASCII.GetString(gapBytes[1..^1])));

        // The covered bytes end at a revision boundary (with or without the end-of-line after %%EOF)
        var end = gapEnd + tail;
        var covered = FindRevision(file, revisions, end);
        var coversWholeFile = end == length;
        if (covered is null && !(revisions.Count == 0 && coversWholeFile))
        {
            return new ByteRangeCheck(
                values, false, "The /ByteRange does not end at the end of a revision.", contents, null, coversWholeFile);
        }

        return new ByteRangeCheck(values, true, null, contents, covered, coversWholeFile);
    }

    /// <summary>
    ///     Finds the revision a byte range ending at an offset covers.
    /// </summary>
    /// <param name="file">The file.</param>
    /// <param name="revisions">The revisions.</param>
    /// <param name="end">The end of the covered bytes.</param>
    /// <returns>The revision index, or null when the offset is not a revision boundary.</returns>
    private static int? FindRevision(ReadOnlySpan<byte> file, IReadOnlyList<PdfRevision> revisions, long end)
    {
        foreach (var revision in revisions)
        {
            // The revision end includes one end-of-line after %%EOF; a signature may stop before it
            var boundary = revision.EndOffset;
            if (boundary <= 0)
            {
                continue;
            }

            var withoutEol = boundary;
            while (withoutEol > boundary - 2 && withoutEol > 0 && file[(int)withoutEol - 1] is (byte)'\r' or (byte)'\n')
            {
                withoutEol--;
            }

            if (end == boundary || end == withoutEol)
            {
                return revision.Index;
            }
        }

        return null;
    }

    /// <summary>
    ///     Determines whether every byte is a hexadecimal digit.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns><see langword="true"/> when all are hexadecimal digits.</returns>
    private static bool IsHex(ReadOnlySpan<byte> bytes)
    {
        foreach (var value in bytes)
        {
            if (!char.IsAsciiHexDigit((char)value))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Trims the zero padding after the encoded signature, using the length of its outer ASN.1 value.
    /// </summary>
    /// <param name="contents">The decoded gap bytes.</param>
    /// <returns>The encoded value, or the bytes without trailing zeros when they are not one ASN.1 value.</returns>
    private static byte[] TrimToEncodedLength(byte[] contents)
    {
        try
        {
            AsnDecoder.ReadEncodedValue(contents, AsnEncodingRules.BER, out _, out _, out var consumed);
            return contents[..consumed];
        }
        catch (AsnContentException)
        {
            var end = contents.Length;
            while (end > 0 && contents[end - 1] == 0)
            {
                end--;
            }

            return contents[..end];
        }
    }

    /// <summary>
    ///     Creates the findings for an invalid byte range.
    /// </summary>
    /// <param name="values">The values read, or empty.</param>
    /// <param name="problem">The problem.</param>
    /// <returns>The findings.</returns>
    private static ByteRangeCheck Invalid(IReadOnlyList<long> values, string problem) =>
        new(values, false, problem, null, null, false);
}
