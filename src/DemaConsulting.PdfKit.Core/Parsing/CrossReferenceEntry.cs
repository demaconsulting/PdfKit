namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     The three kinds of cross-reference entry (ISO 32000-2 §7.5.4 and Table 18).
/// </summary>
internal enum CrossReferenceEntryType
{
    /// <summary>The object number is free (or the entry is of an undefined type): it holds no object.</summary>
    Free,

    /// <summary>The object is stored uncompressed at a byte offset in the file.</summary>
    InUse,

    /// <summary>The object is stored compressed inside an object stream.</summary>
    Compressed,
}

/// <summary>
///     One cross-reference entry: where an object number is stored, if anywhere.
/// </summary>
/// <remarks>
///     A small immutable value shared by classic tables, cross-reference streams, and repair. Only the members
///     that belong to its <see cref="Type"/> are meaningful. Offsets are physical offsets in the file data,
///     already corrected for any junk before the header. Instances are thread-safe.
/// </remarks>
/// <param name="Type">The entry type.</param>
/// <param name="Offset">For <see cref="CrossReferenceEntryType.InUse"/>, the byte offset of the object header.</param>
/// <param name="Generation">
///     For <see cref="CrossReferenceEntryType.InUse"/> and <see cref="CrossReferenceEntryType.Free"/>, the
///     generation number; always 0 for compressed objects.
/// </param>
/// <param name="StreamNumber">For <see cref="CrossReferenceEntryType.Compressed"/>, the object number of the object stream.</param>
/// <param name="StreamIndex">For <see cref="CrossReferenceEntryType.Compressed"/>, the index of the object within the object stream.</param>
internal readonly record struct CrossReferenceEntry(
    CrossReferenceEntryType Type,
    long Offset,
    int Generation,
    int StreamNumber,
    int StreamIndex)
{
    /// <summary>
    ///     Creates an entry for a free object number.
    /// </summary>
    /// <param name="generation">The generation number recorded for the free entry.</param>
    /// <returns>The entry.</returns>
    public static CrossReferenceEntry Free(int generation = 0) =>
        new(CrossReferenceEntryType.Free, 0, generation, 0, 0);

    /// <summary>
    ///     Creates an entry for an uncompressed object.
    /// </summary>
    /// <param name="offset">The byte offset of the object header in the file data.</param>
    /// <param name="generation">The generation number.</param>
    /// <returns>The entry.</returns>
    public static CrossReferenceEntry InUse(long offset, int generation) =>
        new(CrossReferenceEntryType.InUse, offset, generation, 0, 0);

    /// <summary>
    ///     Creates an entry for an object inside an object stream.
    /// </summary>
    /// <param name="streamNumber">The object number of the object stream.</param>
    /// <param name="streamIndex">The index of the object within the object stream.</param>
    /// <returns>The entry.</returns>
    public static CrossReferenceEntry Compressed(int streamNumber, int streamIndex) =>
        new(CrossReferenceEntryType.Compressed, 0, 0, streamNumber, streamIndex);
}
