namespace DemaConsulting.PdfKit;

/// <summary>
///     A complete image file that <see cref="PdfPageImage.TryExportFile(out PdfExportedImage?, out string?, CancellationToken)">PdfPageImage.TryExportFile</see>
///     returns in its <c>out</c> parameter <c>file</c>, made from an embedded image without decoding its pixels.
/// </summary>
/// <remarks>
///     The compressed image data of the PDF is inside the file unchanged; only the container around it (headers,
///     dictionaries, and chunks) was written. Immutable and thread-safe; <see cref="Data"/> may share memory with the
///     document's stream data, so do not modify it.
/// </remarks>
/// <param name="Data">The complete file.</param>
/// <param name="MediaType">
///     The media type: <c>image/jpeg</c>, <c>image/jp2</c>, <c>image/x-jp2-codestream</c>, <c>image/png</c>, or
///     <c>image/tiff</c>.
/// </param>
/// <param name="Extension">
///     The suggested file extension with its dot, lower case: <c>.jpg</c>, <c>.jp2</c>, <c>.j2k</c>, <c>.png</c>, or
///     <c>.tif</c>.
/// </param>
public sealed record PdfExportedImage(ReadOnlyMemory<byte> Data, string MediaType, string Extension);
