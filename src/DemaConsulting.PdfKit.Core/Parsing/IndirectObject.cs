using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     An indirect object as parsed from the file, with its identity and position.
/// </summary>
/// <remarks>
///     Produced by <see cref="ObjectParser.ParseIndirectObject"/>. The value is exactly as written in the
///     file: if the document is encrypted, its strings and stream data are still encrypted, and the caller
///     (the object store) decrypts them with the key derived from <see cref="Id"/>. Instances are immutable;
///     the value itself is a mutable object graph owned by the caller.
/// </remarks>
/// <param name="Id">The object number and generation number from the object header.</param>
/// <param name="Value">The parsed value; a <see cref="PdfStream"/> when the object is a stream.</param>
/// <param name="Offset">The zero-based offset of the object header (the object number).</param>
/// <param name="EndOffset">The zero-based offset just past the object (after <c>endobj</c> when present).</param>
/// <param name="IsStreamLengthRepaired">
///     <see langword="true"/> when the object is a stream whose <c>/Length</c> was missing or wrong, so the
///     data was delimited by searching for <c>endstream</c> instead.
/// </param>
/// <param name="WrittenGeneration">
///     The generation number as written in the header when it was out of range and read as 0 (parsing with the
///     lenient generation option only); <see langword="null"/> when the generation was read as written.
/// </param>
internal readonly record struct IndirectObject(
    PdfObjectId Id,
    PdfObject Value,
    int Offset,
    int EndOffset,
    bool IsStreamLengthRepaired,
    string? WrittenGeneration = null)
{
    /// <summary>
    ///     Gets a value indicating whether the header's generation number was out of range and was read as 0.
    /// </summary>
    public bool IsGenerationClamped => WrittenGeneration is not null;
}
