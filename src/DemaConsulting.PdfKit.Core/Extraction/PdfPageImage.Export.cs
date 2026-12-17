using System.Diagnostics.CodeAnalysis;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

public sealed partial class PdfPageImage
{
    /// <summary>
    ///     Gets the document that resolves the references of the image dictionary.
    /// </summary>
    internal IPdfObjectResolver Resolver => _resolver;

    /// <summary>
    ///     Tries to make a complete image file from the image without decoding any pixel: the compressed image data is
    ///     written unchanged into the container of a JPEG, JPEG 2000, PNG, or TIFF file.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A file is made only when the stream needs no decoding; otherwise the result is <see langword="false"/>
    ///         and <paramref name="reason"/> is the <see cref="PdfErrorCodes"/> constant of the refusal, so the caller
    ///         can fall back to an imaging library. Only headers, dictionaries, and container chunks are written, so the
    ///         exported compressed data is byte-identical to the stream (after removing ASCII hexadecimal and ASCII 85
    ///         filters, which may precede the one image or Flate filter).
    ///     </para>
    ///     <list type="table">
    ///         <listheader>
    ///             <term>Image</term>
    ///             <description>File</description>
    ///         </listheader>
    ///         <item>
    ///             <term><c>DCTDecode</c></term>
    ///             <description>
    ///                 <c>image/jpeg</c>, <c>.jpg</c>: the stream unchanged. The <c>/Decode</c> array must be the
    ///                 default, or <c>[1 0 1 0 1 0 1 0]</c> for a four-component JPEG with an Adobe APP14 marker (the
    ///                 file has the same marker, so viewers apply the same inversion); the color space must be a device
    ///                 space or ICC-based with the JPEG's component count (an ICC profile is not added to the file);
    ///                 a <c>/ColorTransform</c> parameter must agree with what the JPEG data implies. Refused with
    ///                 <see cref="PdfErrorCodes.ExportDecodeArray"/>, <see cref="PdfErrorCodes.ExportUnsupportedColorSpace"/>,
    ///                 or <see cref="PdfErrorCodes.ExportParameterMismatch"/> otherwise.
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <term><c>JPXDecode</c></term>
    ///             <description>
    ///                 <c>image/jp2</c>, <c>.jp2</c> when the stream starts with the JP2 signature box, otherwise
    ///                 <c>image/x-jp2-codestream</c>, <c>.j2k</c> for a raw codestream: the stream unchanged. An alpha
    ///                 channel of the data (<see cref="SMaskInData"/>) stays in the file; PDF ignores <c>/Decode</c>
    ///                 for this filter, and so does the export.
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <term><c>FlateDecode</c> with <c>/Predictor</c> 10 to 15</term>
    ///             <description>
    ///                 <c>image/png</c>, <c>.png</c>: <c>IHDR</c>, an optional <c>iCCP</c> (an <c>ICCBased</c> profile
    ///                 with one or three components, decoded and compressed again), <c>PLTE</c> (<c>Indexed</c> over an
    ///                 8-bit DeviceGray or DeviceRGB base; a gray palette is written as RGB, and the palette extended with
    ///                 black to 2^depth entries), an optional <c>tRNS</c> (a color key <c>/Mask</c> with equal minimum
    ///                 and maximum for each gray or RGB component, or a range of palette indices), the stream as the
    ///                 <c>IDAT</c> data, and <c>IEND</c>. DeviceGray at 1, 2, 4, 8, or 16 bits, DeviceRGB at 8 or 16
    ///                 bits, and <c>Indexed</c> at 1, 2, 4, or 8 bits; <c>/Colors</c>, <c>/BitsPerComponent</c>, and
    ///                 <c>/Columns</c> must match the image, and <c>/Decode</c> must be the default.
    ///             </description>
    ///         </item>
    ///         <item>
    ///             <term><c>CCITTFaxDecode</c></term>
    ///             <description>
    ///                 <c>image/tiff</c>, <c>.tif</c>: a baseline little-endian TIFF with one strip holding the stream
    ///                 unchanged. <c>/K</c> below 0 is Compression 4; otherwise Compression 3 with <c>T4Options</c> bit
    ///                 0 for <c>/K</c> above 0 and bit 2 for <c>/EncodedByteAlign</c>. The photometric interpretation
    ///                 is 0 (white is zero) when <c>/BlackIs1</c> equals the inversion of <c>/Decode</c> (<c>[1 0]</c>)
    ///                 and 1 otherwise. The width is <c>/Columns</c> (which must equal <see cref="Width"/>), the length
    ///                 is <see cref="Height"/> or <c>/Rows</c> (refused with <see cref="PdfErrorCodes.ExportUnknownSize"/>
    ///                 when neither is known), and the resolution is the displayed size of an image that is drawn
    ///                 (<see cref="Placement"/>), 72 pixels per inch otherwise. Group 4 with byte-aligned rows and Group 3
    ///                 without end-of-line codes are refused with <see cref="PdfErrorCodes.ExportUnsupportedCcitt"/>.
    ///             </description>
    ///         </item>
    ///     </list>
    ///     <para>
    ///         Everything else is refused: stencil masks (<see cref="PdfErrorCodes.ExportImageMask"/>), soft masks and
    ///         <c>/SMaskInData</c> except for JPEG 2000 (<see cref="PdfErrorCodes.ExportSoftMask"/>), explicit masks and
    ///         color key masks the file cannot carry (<see cref="PdfErrorCodes.ExportMask"/>), another filter chain
    ///         (<see cref="PdfErrorCodes.ExportFilterChain"/>), data that needs decoding such as Flate without a PNG
    ///         predictor, LZW, run length, and JBIG2 (<see cref="PdfErrorCodes.ExportNeedsDecode"/>), other color
    ///         spaces such as CMYK, Lab, Separation, and DeviceN (<see cref="PdfErrorCodes.ExportUnsupportedColorSpace"/>),
    ///         unsupported bit depths (<see cref="PdfErrorCodes.ExportUnsupportedBitDepth"/>), and malformed data
    ///         (<see cref="PdfErrorCodes.ExportInvalidData"/>).
    ///     </para>
    ///     <para>
    ///         The data of a JPEG, JPEG 2000, or CCITT image is not inflated or decoded, so damage inside it is not
    ///         detected; viewers show such an image damaged. The Flate data of a PNG export is validated: it is
    ///         inflated once, without keeping the output and within the decoded-size limit, and the export is refused
    ///         with <see cref="PdfErrorCodes.ExportCorruptData"/> when the zlib stream is truncated, invalid, or fails
    ///         its Adler-32 checksum, has bytes after its end, or has a row whose filter-type byte is above 4, and with
    ///         <see cref="PdfErrorCodes.ExportLengthMismatch"/> when it inflates cleanly to a size other than
    ///         <c>Height × (1 + ceil(Width × Colors × BitsPerComponent / 8))</c>. A file that is made therefore holds
    ///         a PNG data stream a decoder can read to the end.
    ///     </para>
    /// </remarks>
    /// <example>
    ///     Export the images of a page that can be written as files without decoding, and say why the others cannot:
    ///     <code language="csharp">
    ///     using DemaConsulting.PdfKit;
    ///
    ///     using var document = PdfDocument.Open("report.pdf");
    ///     foreach (var image in PdfImageExtractor.Extract(document.Pages[0]))
    ///     {
    ///         // A JPEG, JPEG 2000, or CCITT image, and a Flate image that is a PNG in a PDF wrapper, is exported as it is: no pixels
    ///         // are decoded or encoded, so the file holds the same compressed data as the PDF
    ///         if (image.TryExportFile(out var file, out var reason))
    ///         {
    ///             File.WriteAllBytes($"page1-image{image.Mcid}{file.Extension}", file.Data.ToArray());
    ///             Console.WriteLine($"{image.Width} x {image.Height} {file.MediaType}, {file.Data.Length} bytes");
    ///             continue;
    ///         }
    ///
    ///         // Otherwise the reason is a stable PdfErrorCodes.Export* code. export.needs-decode means the stream holds raw or
    ///         // differently compressed pixels that only a decoder can turn into a file: hand the data and how to read it
    ///         // (Filters, DecodeParms, DecodeArray, ColorSpace, BitsPerComponent, and the masks) to a decoder of your own
    ///         Console.WriteLine($"{image.Width} x {image.Height} not exported ({reason}); filters {string.Join(" ", image.Filters)}");
    ///         if (reason == PdfErrorCodes.ExportNeedsDecode)
    ///         {
    ///             var encoded = image.EncodedData; // the stream's bytes as stored, still compressed
    ///             Console.WriteLine($"  {encoded.Length} encoded bytes, {image.BitsPerComponent} bits, {image.ComponentCount} components, {image.ColorSpace?.Family}");
    ///         }
    ///     }
    ///     </code>
    /// </example>
    /// <param name="file">The file; null when the method returns <see langword="false"/>.</param>
    /// <param name="reason">
    ///     The stable <see cref="PdfErrorCodes"/> constant (<c>export.*</c>) that says why no file was made; null when
    ///     the method returns <see langword="true"/>.
    /// </param>
    /// <param name="cancellationToken">
    ///     A token that stops the validation of Flate data, which inflates the whole stream; it is checked at least once
    ///     for every megabyte of inflated data. The other containers are made without reading the data, so they finish
    ///     at once.
    /// </param>
    /// <returns><see langword="true"/> when a file was made; <see langword="false"/> when the image needs a decoder.</returns>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed and a reference must be resolved.</exception>
    /// <exception cref="OperationCanceledException">
    ///     Thrown when <paramref name="cancellationToken"/> is canceled: like every other method that takes a token, this
    ///     <c>Try</c> method reports cancellation by throwing, never by returning <see langword="false"/> (which only
    ///     means that the image needs a decoder), so a canceled call sets neither a file nor a reason.
    /// </exception>
    public bool TryExportFile(
        [NotNullWhen(true)] out PdfExportedImage? file,
        [NotNullWhen(false)] out string? reason,
        CancellationToken cancellationToken = default) =>
        ImageFileExporter.TryExport(this, out file, out reason, cancellationToken);
}
