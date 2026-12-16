using System.Security.Cryptography;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Writing;

/// <summary>
///     Writes an incremental update: the original file unchanged, followed by the new and changed objects and a
///     new cross-reference section (ISO 32000-2 §7.5.6).
/// </summary>
/// <remarks>
///     <para>
///         An incremental update leaves every byte of the original in place, which is what keeps existing
///         digital signatures valid and what a new signature appends to. The update writes the changed objects
///         with their original numbers and generations in ascending number order, then a section of the same
///         kind as the original's newest section (a classic table for a classic or hybrid file, a
///         cross-reference stream otherwise), whose <c>/Prev</c> points at that section. A line feed separates
///         the update from an original that does not end with a line break.
///     </para>
///     <para>
///         Offsets are written in the original's convention: when the original's offsets are counted from a
///         header preceded by other bytes, the same base is subtracted from every offset the update records, so
///         readers apply one correction to the whole file. An update without changes writes nothing after the
///         original. Object streams are never used in an update, and an update whose cross-reference stream number
///         or <c>/Size</c> would exceed <see cref="int.MaxValue"/> (an original using object number
///         <see cref="int.MaxValue"/>) is refused before anything is written. Encrypted documents are refused because
///         an update would have to encrypt its new objects, which is not supported (a full save can encrypt). The new and changed streams are written
///         without <c>/Crypt</c> filters, such as those of pages imported from an encrypted document, following
///         a <c>/Filter</c> or <c>/DecodeParms</c> given as an indirect reference through the input's resolver. An
///         unchanged object that only a removed entry referred to stays in the original bytes, which are never
///         changed, and is not written again. The class is
///         stateless; one call must not run concurrently with changes to the objects being written.
///     </para>
/// </remarks>
internal static class IncrementalWriter
{
    /// <summary>
    ///     Writes an incremental update.
    /// </summary>
    /// <param name="output">The writable stream to write to; need not be seekable; left open.</param>
    /// <param name="input">The original file and the changes.</param>
    /// <param name="options">
    ///     The save options; only <see cref="PdfSaveOptions.CompressStreams"/> and
    ///     <see cref="PdfSaveOptions.TrackedObjects"/> apply.
    /// </param>
    /// <returns>What was written; positions count from the first byte of the original.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the stream is not writable, the options are invalid, an identity appears twice in the
    ///     changes, or an offset or size of the input is negative.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the trailer has an <c>/Encrypt</c> entry.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when a changed object cannot be written, or, before anything is written, when the update's
    ///     cross-reference stream number or <c>/Size</c> would exceed <see cref="int.MaxValue"/> (save the
    ///     document in full instead).
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when a changed stream's indirect <c>/Filter</c> or <c>/DecodeParms</c> cannot be followed (a
    ///     reference cycle or an unreadable object).
    /// </exception>
    /// <exception cref="IOException">Thrown when the stream fails.</exception>
    public static PdfSaveResult Write(Stream output, IncrementalSaveInput input, PdfSaveOptions options)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();
        var changes = Validate(input);

        // An update of an encrypted file would have to encrypt the new objects, which PdfKit cannot do
        if (input.Trailer.ContainsKey(PdfNames.Encrypt))
        {
            throw new PdfUnsupportedFeatureException("Incremental updates of encrypted documents are not supported.") { Code = PdfErrorCodes.EncryptionUnsupportedWrite };
        }

        // The new section's numbers, checked before anything is written: a cross-reference stream takes the
        // first number past every existing one, and /Size must stay within the object numbers readers accept
        var streamNumber = 0;
        var size = 0;
        if (changes.Count > 0)
        {
            var next = Math.Max(input.PreviousSize, changes[^1].Key.Number + 1L);
            var requiredSize = input.PreviousIsStream ? next + 1 : next;
            if (requiredSize > int.MaxValue)
            {
                throw new InvalidOperationException(
                    "The incremental update would need an object number or /Size past the largest integer; save the document in full instead.");
            }

            streamNumber = (int)next;
            size = (int)requiredSize;
        }

        using var pdf = new PdfOutput(output);
        var settings = new SerializerSettings(options.CompressStreams, null, options.TrackedObjects, input.Resolver);
        var serializer = new ObjectSerializer(pdf, settings);

        // The original bytes, exactly as they were
        var original = input.Original.Span;
        pdf.Write(original);
        var startOffset = pdf.Position;
        if (changes.Count == 0)
        {
            pdf.Flush();
            return new PdfSaveResult(pdf.Position, startOffset, 0, false, new Dictionary<PdfObjectId, long>(), new Dictionary<PdfObjectId, PdfObjectId>(), serializer.Positions);
        }

        // Separate the update from an original that does not end with a line break
        pdf.StartHash();
        if (original.Length > 0 && original[^1] is not ((byte)'\n' or (byte)'\r'))
        {
            pdf.WriteByte((byte)'\n');
        }

        // The changed objects in ascending number order, with offsets in the original's convention
        var entries = new List<(int Number, CrossReferenceEntry Entry)>(changes.Count);
        var offsets = new Dictionary<PdfObjectId, long>();
        foreach (var (id, value) in changes)
        {
            var offset = serializer.WriteIndirectObject(id, value);
            offsets[id] = offset;
            entries.Add((id.Number, CrossReferenceEntry.InUse(offset - input.OffsetBase, id.Generation)));
        }

        // The new section, numbered as checked above
        var digest = CombineDigest(pdf.GetHash(), input.Trailer);
        var trailer = TrailerBuilder.BuildIncremental(input.Trailer, size, input.PreviousSectionOffset - input.OffsetBase, digest);
        var xrefOffset = input.PreviousIsStream
            ? CrossReferenceWriter.WriteStream(serializer, streamNumber, entries, trailer, input.OffsetBase, options.CompressStreams, includeFreeListHead: false)
            : CrossReferenceWriter.WriteTable(serializer, entries, trailer, includeFreeListHead: false);
        if (input.PreviousIsStream)
        {
            offsets[new PdfObjectId(streamNumber, 0)] = xrefOffset;
        }

        CrossReferenceWriter.WriteEnd(pdf, xrefOffset - input.OffsetBase);
        pdf.Flush();

        var ids = changes.ToDictionary(change => change.Key, change => change.Key);
        return new PdfSaveResult(pdf.Position, startOffset, xrefOffset, true, offsets, ids, serializer.Positions);
    }

    /// <summary>
    ///     Checks the input and returns the changes sorted by object number.
    /// </summary>
    /// <param name="input">The input.</param>
    /// <returns>The changes in ascending number order.</returns>
    /// <exception cref="ArgumentException">Thrown when the input is inconsistent.</exception>
    private static List<KeyValuePair<PdfObjectId, PdfObject>> Validate(IncrementalSaveInput input)
    {
        if (input.Trailer is null || input.Changes is null || input.Resolver is null)
        {
            throw new ArgumentNullException(nameof(input), "The trailer, the changes, and the resolver must not be null.");
        }

        if (input.OffsetBase < 0 || input.PreviousSectionOffset < input.OffsetBase || input.PreviousSize < 0)
        {
            throw new ArgumentException("The previous section offset, offset base, and size must be consistent.", nameof(input));
        }

        // The offset base must lie within the preserved original, and the previous section must start inside it (strictly
        // before its end), or the new section's offsets and /Prev would point outside the file
        if (input.OffsetBase > input.Original.Length || input.PreviousSectionOffset >= input.Original.Length)
        {
            throw new ArgumentException(
                "The offset base must not exceed, and the previous section offset must be less than, the length of the original data.",
                nameof(input));
        }

        // Each object is written once; object 0 is the free-list head and never holds an object
        var sorted = input.Changes.OrderBy(change => change.Key.Number).ThenBy(change => change.Key.Generation).ToList();
        for (var i = 0; i < sorted.Count; i++)
        {
            if (sorted[i].Key.Number <= 0 || sorted[i].Value is null)
            {
                throw new ArgumentException("Every change must have a positive object number and a value.", nameof(input));
            }

            if (i > 0 && sorted[i].Key.Number == sorted[i - 1].Key.Number)
            {
                throw new ArgumentException($"Object {sorted[i].Key.Number} is changed more than once.", nameof(input));
            }
        }

        return sorted;
    }

    /// <summary>
    ///     Combines the digest of the update with the permanent identifier part, so the new changing part
    ///     depends on both the document and the update.
    /// </summary>
    /// <param name="updateDigest">The SHA-256 digest of the appended bytes.</param>
    /// <param name="trailer">The newest trailer, whose <c>/ID</c> supplies the permanent part when present.</param>
    /// <returns>The combined SHA-256 digest.</returns>
    private static byte[] CombineDigest(byte[] updateDigest, PdfDictionary trailer)
    {
        var permanent = trailer.Get(PdfNames.ID) is PdfArray { Count: > 0 } id && id[0] is PdfString text
            ? text.Bytes.ToArray()
            : [];
        return SHA256.HashData([.. updateDigest, .. permanent]);
    }
}
