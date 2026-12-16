namespace DemaConsulting.PdfKit;

/// <summary>
///     The outcome of checking the zlib data of a PNG-predicted image (<see cref="PngDataValidator"/>).
/// </summary>
internal enum PngDataVerdict
{
    /// <summary>
    ///     The stream is complete, its checksum is right, and it holds exactly the rows of the image.
    /// </summary>
    Valid,

    /// <summary>
    ///     The stream is truncated, damaged, or fails its checksum, or a row has an invalid filter-type byte.
    /// </summary>
    Corrupt,

    /// <summary>
    ///     The stream is intact but does not hold the number of bytes the rows of the image need.
    /// </summary>
    LengthMismatch,
}
