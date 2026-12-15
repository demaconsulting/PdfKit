using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Writing;

/// <summary>
///     Builds the trailer dictionaries of full saves and incremental updates, including the file identifier.
/// </summary>
/// <remarks>
///     <para>
///         The trailer (ISO 32000-2 §7.5.5) tells a reader where the catalog and document information are, how
///         many object numbers exist, and, for an update, where the previous section is. The file identifier
///         <c>/ID</c> (§14.4) is two byte strings: the first is permanent and identifies the document across
///         versions, the second changes with every save. The permanent part is kept when the source has one;
///         every new part is the first 16 bytes of a SHA-256 digest of the written content, which is
///         deterministic and content-dependent. Both parts are written as hexadecimal strings.
///     </para>
///     <para>
///         A full-save trailer holds only <c>/Size</c>, <c>/Root</c>, <c>/Info</c>, and <c>/ID</c>: everything
///         else in a source trailer is structural and rebuilt. An update trailer keeps the newest trailer's
///         entries (for example <c>/Root</c>, <c>/Info</c>, <c>/Encrypt</c>, and private keys) except the
///         structural ones, and sets <c>/Size</c>, <c>/Prev</c>, and <c>/ID</c>. The class is stateless and
///         thread-safe; it never changes the dictionaries passed in.
///     </para>
/// </remarks>
internal static class TrailerBuilder
{
    /// <summary>
    ///     The number of digest bytes used for each part of a file identifier.
    /// </summary>
    public const int IdentifierLength = 16;

    /// <summary>
    ///     The trailer and cross-reference stream keys that describe one section rather than the document, and
    ///     are therefore not carried from the newest trailer into an update trailer.
    /// </summary>
    private static readonly PdfName[] StructuralKeys =
    [
        PdfNames.Prev, PdfNames.XRefStm, PdfNames.Size, PdfNames.ID, PdfNames.Type, PdfNames.W, PdfNames.Index,
        PdfNames.Length, PdfNames.Filter, PdfNames.DecodeParms, new("DL"),
    ];

    /// <summary>
    ///     Builds the trailer of a full save.
    /// </summary>
    /// <param name="root">The catalog, normally a reference; must not be null.</param>
    /// <param name="info">The document information, normally a reference; <see langword="null"/> to omit <c>/Info</c>.</param>
    /// <param name="size">One more than the highest object number written; positive.</param>
    /// <param name="existingId">
    ///     The source document's <c>/ID</c>, whose first string is kept when it is an array of two strings;
    ///     <see langword="null"/> or any other value to generate both parts.
    /// </param>
    /// <param name="digest">The digest of the written content; at least <see cref="IdentifierLength"/> bytes.</param>
    /// <returns>A new dictionary with <c>/Size</c>, <c>/Root</c>, optional <c>/Info</c>, and <c>/ID</c>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="root"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="size"/> is not positive.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="digest"/> is too short.</exception>
    public static PdfDictionary BuildFull(
        PdfObject root,
        PdfObject? info,
        int size,
        PdfArray? existingId,
        ReadOnlySpan<byte> digest)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);

        // Only the entries a reader needs to find the document
        var trailer = new PdfDictionary
        {
            { PdfNames.Size, new PdfInteger(size) },
            { PdfNames.Root, root },
        };
        if (info is not null)
        {
            trailer.Add(PdfNames.Info, info);
        }

        trailer.Add(PdfNames.ID, BuildIdentifier(existingId, digest));
        return trailer;
    }

    /// <summary>
    ///     Builds the trailer of an incremental update.
    /// </summary>
    /// <param name="newest">
    ///     The trailer of the newest revision as held in memory (including any edits, such as a new
    ///     <c>/Info</c>); its non-structural entries are carried over and its <c>/ID</c> supplies the permanent
    ///     part.
    /// </param>
    /// <param name="size">The new <c>/Size</c>: one more than the highest object number in any revision; positive.</param>
    /// <param name="previousOffset">The offset of the previous section, as it must appear in <c>/Prev</c>; not negative.</param>
    /// <param name="digest">The digest of the update; at least <see cref="IdentifierLength"/> bytes.</param>
    /// <returns>A new dictionary.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="newest"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">
    ///     Thrown when <paramref name="size"/> is not positive or <paramref name="previousOffset"/> is negative.
    /// </exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="digest"/> is too short.</exception>
    public static PdfDictionary BuildIncremental(
        PdfDictionary newest,
        int size,
        long previousOffset,
        ReadOnlySpan<byte> digest)
    {
        ArgumentNullException.ThrowIfNull(newest);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(size);
        ArgumentOutOfRangeException.ThrowIfNegative(previousOffset);

        // The new section's own entries come first, then the document entries carried from the newest trailer
        var trailer = new PdfDictionary
        {
            { PdfNames.Size, new PdfInteger(size) },
            { PdfNames.Prev, new PdfInteger(previousOffset) },
        };
        foreach (var (key, value) in newest)
        {
            if (!StructuralKeys.Contains(key))
            {
                trailer.Add(key, value);
            }
        }

        trailer.Add(PdfNames.ID, BuildIdentifier(newest.Get(PdfNames.ID) as PdfArray, digest));
        return trailer;
    }

    /// <summary>
    ///     Builds a file identifier: the permanent part kept or generated, and a new changing part.
    /// </summary>
    /// <param name="existingId">The existing identifier, or <see langword="null"/>.</param>
    /// <param name="digest">The digest; at least <see cref="IdentifierLength"/> bytes.</param>
    /// <returns>A new two-element array of hexadecimal strings.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="digest"/> is too short.</exception>
    private static PdfArray BuildIdentifier(PdfArray? existingId, ReadOnlySpan<byte> digest)
    {
        if (digest.Length < IdentifierLength)
        {
            throw new ArgumentException(
                $"The digest must have at least {IdentifierLength} bytes.",
                nameof(digest));
        }

        // The changing part is always new; the permanent part survives when the source has a valid identifier
        var changing = new PdfString(digest[..IdentifierLength].ToArray(), PdfStringFormat.Hexadecimal);
        var permanent = existingId is { Count: 2 } && existingId[0] is PdfString first && existingId[1] is PdfString
            ? new PdfString(first.Bytes, PdfStringFormat.Hexadecimal)
            : changing;
        return [permanent, changing];
    }
}
