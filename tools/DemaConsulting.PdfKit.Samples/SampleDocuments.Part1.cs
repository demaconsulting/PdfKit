// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Samples;

/// <summary>
///     The samples of PDF/A-1: PDF/A-1b and PDF/A-1a documents, which PdfKit does not write itself, and their negative
///     controls.
/// </summary>
/// <remarks>
///     Like the samples of PDF/A-2, each sample is the PDF/A-3 document that <see cref="PdfDocument.EnablePdfA"/> writes,
///     made for PDF 1.4 (PDF 1.4 header, no review annotations, no image with a soft mask), with the identification of
///     PDF/A-1 and a <c>/CIDSet</c> in each CID font descriptor (see <see cref="SamplePdfARetargeting"/>). Each negative
///     control adds one construct that PDF/A-1 forbids, so that the report of veraPDF names that rule. The constructs
///     that only PdfKit rejects (a JPEG 2000 image and object streams, which veraPDF 1.30 does not report for PDF/A-1)
///     are not samples; the tests of the checker cover them.
/// </remarks>
internal static partial class SampleDocuments
{
    /// <summary>
    ///     The number of literal codes after which the LZW encoder of the samples writes a clear-table code, which keeps
    ///     every code at nine bits.
    /// </summary>
    private const int LzwRunLength = 200;

    /// <summary>
    ///     Creates the untagged PDF/A-1b sample: text in a TrueType and a CFF font, a JPEG, a PNG, and an opaque pixel
    ///     image, a link, an outline, and page labels. It has no transparency and no attachment.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1b() => BuildPdfA1("B", "PdfKit PDF/A-1b sample", null, null, null);

    /// <summary>
    ///     Creates the tagged PDF/A-1a sample, the document of <see cref="CreateTaggedPdfA3aUa1"/> without the review
    ///     annotations, the soft mask, the attachment, and the PDF/UA identification.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateTaggedPdfA1a() =>
        SamplePdfARetargeting.Apply(BuildTagged("PdfKit PDF/A-1a sample", false, true), 1, "A");

    /// <summary>
    ///     Creates the negative control for level A of PDF/A-1: an untagged document that claims PDF/A-1a.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreateUntaggedPdfA1a() => BuildPdfA1("A", "PdfKit PDF/A-1a negative control: untagged", null, null, null);

    /// <summary>
    ///     Creates the negative control for the soft mask rule of PDF/A-1: an image with a soft mask.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1WithSoftMask() =>
        BuildPdfA1(
            "B",
            "PdfKit PDF/A-1b negative control: soft mask",
            document => document.Pages[0].BeginContent().DrawImage(SampleAssets.CreatePixelImage(true), 420, 620, 64, 64).Finish(),
            null,
            null);

    /// <summary>
    ///     Creates the negative control for the blend mode and alpha rules of PDF/A-1: a graphics state with the blend
    ///     mode Multiply and the constant alpha 0.5.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1WithAlpha() =>
        BuildPdfA1(
            "B",
            "PdfKit PDF/A-1b negative control: blend mode and alpha",
            document => document.Pages[0].BeginContent()
                .SetGraphicsState(new PdfExtGState { FillAlpha = 0.5, StrokeAlpha = 0.5, BlendMode = PdfBlendMode.Multiply })
                .Finish(),
            null,
            null);

    /// <summary>
    ///     Creates the negative control for the transparency group rule of PDF/A-1: a page with a transparency group.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1WithTransparencyGroup() =>
        BuildPdfA1(
            "B",
            "PdfKit PDF/A-1b negative control: transparency group",
            null,
            document => document.Pages[0].Dictionary["Group"] = new PdfDictionary
            {
                ["S"] = new PdfName("Transparency"),
                ["CS"] = new PdfName("DeviceRGB"),
            },
            null);

    /// <summary>
    ///     Creates the negative control for the optional content rule of PDF/A-1: a catalog with <c>/OCProperties</c>.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1WithOptionalContent() =>
        BuildPdfA1(
            "B",
            "PdfKit PDF/A-1b negative control: optional content",
            null,
            document =>
            {
                var layer = document.AddObject(new PdfDictionary { ["Type"] = new PdfName("OCG"), ["Name"] = PdfString.FromText("Layer 1") });
                document.Catalog["OCProperties"] = new PdfDictionary
                {
                    ["OCGs"] = new PdfArray([layer]),
                    ["D"] = new PdfDictionary { ["Order"] = new PdfArray([layer]) },
                };
            },
            null);

    /// <summary>
    ///     Creates the negative control for the embedded file rule of PDF/A-1: a document with the Markdown source
    ///     attached.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1WithAttachment() =>
        SamplePdfARetargeting.Apply(
            BuildUntagged(PdfAConformance.A3b, false, true, "PdfKit PDF/A-1b negative control: attachment", null, true),
            1,
            "B");

    /// <summary>
    ///     Creates the negative control for the information dictionary rule of PDF/A-1: a document whose information
    ///     title differs from the XMP title.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1WithInformationMismatch() =>
        BuildPdfA1("B", "PdfKit PDF/A-1b negative control: information", null, document => document.Info.Title = "A title that the XMP metadata does not have", null);

    /// <summary>
    ///     Creates the negative control for the cross-reference stream rule of PDF/A-1: a document saved with a
    ///     cross-reference stream.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1WithCrossReferenceStream() =>
        BuildPdfA1("B", "PdfKit PDF/A-1b negative control: cross-reference stream", null, null, new PdfSaveOptions { CrossReferenceFormat = PdfCrossReferenceFormat.Stream });

    /// <summary>
    ///     Creates the negative control for the LZW rule of PDF/A-1: a document with an image that uses the LZWDecode
    ///     filter.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA1WithLzw() =>
        BuildPdfA1(
            "B",
            "PdfKit PDF/A-1b negative control: LZW",
            null,
            document =>
            {
                var image = new PdfStream(
                    new PdfDictionary
                    {
                        ["Type"] = new PdfName("XObject"),
                        ["Subtype"] = new PdfName("Image"),
                        ["Width"] = new PdfInteger(1),
                        ["Height"] = new PdfInteger(1),
                        ["ColorSpace"] = new PdfName("DeviceGray"),
                        ["BitsPerComponent"] = new PdfInteger(8),
                        ["Filter"] = new PdfName("LZWDecode"),
                    },
                    LzwEncode([0x80]));
                var resources = document.Pages[0].Resources;
                var images = document.Resolve(resources.Get("XObject")) as PdfDictionary ?? [];
                images["PdfKitLzw"] = document.AddObject(image);
                resources["XObject"] = images;
            },
            null);

    /// <summary>
    ///     Creates a PDF/A-2b sample that has a PDF/A-1b document attached, which PDF/A-2 allows.
    /// </summary>
    /// <returns>The bytes of the document.</returns>
    public static byte[] CreatePdfA2WithPdfA1Attachment()
    {
        var attachment = CreatePdfA1b();
        var bytes = BuildUntagged(PdfAConformance.A3b, false, false, "PdfKit PDF/A-2b sample with a PDF/A-1b attachment", document =>
            document.EmbeddedFileBuilder.Add(
                "attached-pdfa-1b.pdf",
                attachment,
                new PdfEmbeddedFileOptions
                {
                    MediaType = "application/pdf",
                    Description = "A PDF/A-1b document",
                    ModificationDate = FixedDate,
                    Relationship = PdfAssociatedFileRelationship.Alternative,
                }));
        return SamplePdfARetargeting.Apply(bytes, 2, "B");
    }

    /// <summary>
    ///     Builds an untagged PDF/A-1 sample.
    /// </summary>
    /// <param name="letter">The conformance letter to claim: <c>A</c> or <c>B</c>.</param>
    /// <param name="title">The document title.</param>
    /// <param name="configure">Changes the created document before it is saved, or null.</param>
    /// <param name="change">Changes the reopened document before it is saved again, or null.</param>
    /// <param name="options">The options of the final save, or null for the defaults.</param>
    /// <returns>The bytes of the document.</returns>
    private static byte[] BuildPdfA1(string letter, string title, Action<PdfDocument>? configure, Action<PdfDocument>? change, PdfSaveOptions? options) =>
        SamplePdfARetargeting.Apply(BuildUntagged(PdfAConformance.A3b, false, false, title, configure, true), 1, letter, change, options);

    /// <summary>
    ///     Encodes data as an LZW stream (the PDF variant, 9-bit codes, early change) that holds only literal codes and
    ///     a clear-table code after each run of <see cref="LzwRunLength"/> codes, so that every code has nine bits. It is
    ///     a valid stream that any decoder reads; it exists so that a sample can use the forbidden filter.
    /// </summary>
    /// <param name="data">The data to encode.</param>
    /// <returns>The encoded data.</returns>
    private static byte[] LzwEncode(byte[] data)
    {
        const int clearCode = 256;
        const int endCode = 257;
        var writer = new LzwBitWriter();
        var run = 0;

        writer.Write(clearCode);
        foreach (var value in data)
        {
            if (run == LzwRunLength)
            {
                writer.Write(clearCode);
                run = 0;
            }

            writer.Write(value);
            run++;
        }

        writer.Write(endCode);
        return writer.Flush();
    }

    /// <summary>
    ///     Packs nine-bit codes into bytes, most significant bit first.
    /// </summary>
    private sealed class LzwBitWriter
    {
        /// <summary>
        ///     The width of every code in bits.
        /// </summary>
        private const int CodeWidth = 9;

        /// <summary>
        ///     The bytes that are complete.
        /// </summary>
        private readonly List<byte> _bytes = [];

        /// <summary>
        ///     The bits that do not fill a byte yet, in the low bits.
        /// </summary>
        private int _accumulator;

        /// <summary>
        ///     The number of bits in the accumulator.
        /// </summary>
        private int _bits;

        /// <summary>
        ///     Appends a code.
        /// </summary>
        /// <param name="code">The code, of at most nine bits.</param>
        public void Write(int code)
        {
            _accumulator = (_accumulator << CodeWidth) | code;
            _bits += CodeWidth;
            while (_bits >= 8)
            {
                _bytes.Add((byte)((_accumulator >> (_bits - 8)) & 0xFF));
                _bits -= 8;
            }

            _accumulator &= (1 << _bits) - 1;
        }

        /// <summary>
        ///     Pads the last byte with zero bits and returns all bytes.
        /// </summary>
        /// <returns>The packed bytes.</returns>
        public byte[] Flush()
        {
            if (_bits > 0)
            {
                _bytes.Add((byte)((_accumulator << (8 - _bits)) & 0xFF));
            }

            return [.. _bytes];
        }
    }
}
