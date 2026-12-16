namespace DemaConsulting.PdfKit.Filters;

/// <summary>
///     What <see cref="FlateFilter.Inspect"/> found in a zlib stream whose output went to a sink.
/// </summary>
/// <param name="HasHeader">
///     <see langword="true"/> when the data starts with a valid two-byte zlib header without a preset dictionary.
/// </param>
/// <param name="IsComplete">
///     <see langword="true"/> when the header is valid and the deflate data ends with its final block, without
///     truncation or corruption.
/// </param>
/// <param name="Checksum">
///     The Adler-32 checksum stored after the deflate data; meaningful only when <paramref name="HasChecksum"/> is
///     <see langword="true"/>.
/// </param>
/// <param name="HasChecksum">
///     <see langword="true"/> when the four checksum bytes are present after the deflate data.
/// </param>
/// <param name="TrailingBytes">The number of bytes after the checksum; zero for a stream that ends where it should.</param>
/// <param name="Length">The number of bytes the deflate data inflated to.</param>
internal readonly record struct FlateInspection(
    bool HasHeader,
    bool IsComplete,
    uint Checksum,
    bool HasChecksum,
    int TrailingBytes,
    long Length);
