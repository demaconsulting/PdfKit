namespace DemaConsulting.PdfKit.CJK;

/// <summary>
///     The <see cref="DemaConsulting.PdfKit.CJK"/> namespace carries the predefined CMaps of the CJK character
///     collections, so that PdfKit decodes the text of Japanese, Chinese, and Korean fonts that name a predefined
///     encoding CMap or carry no ToUnicode map. <see cref="PdfKitCjk"/> registers the data with
///     <see cref="PdfPredefinedCMaps"/> in the Core package.
/// </summary>
/// <remarks>
///     <para>
///         Reference the package and nothing else is needed: the first time the Core package meets a predefined CMap
///         such as <c>UniJIS-UCS2-H</c> or a CJK font without ToUnicode, it loads this assembly and calls
///         <see cref="PdfKitCjk.Register"/>. A trimmed or ahead-of-time compiled application should call
///         <see cref="PdfKitCjk.Register"/> itself at startup. Without the package, CJK text is reported by the
///         text extraction as glyphs with no Unicode mapping, and the reason says to reference
///         <c>DemaConsulting.PdfKit.CJK</c>.
///     </para>
///     <para>
///         The data is Adobe's open source CMap resources (BSD-3-Clause, see the license files in the package):
///         the predefined CMaps PDF lists for CID-keyed fonts, which map character codes of the common Japanese
///         (Shift-JIS, EUC, UCS-2, UTF-16), Chinese (GB, GBK, Big Five, EUC, UCS-2, UTF-16), and Korean (KS C 5601,
///         UHC, UCS-2, UTF-16) encodings to CIDs, and the CID to Unicode maps of the collections. The package
///         depends only on the Core package.
///     </para>
/// </remarks>
/// <example>
///     Extract the text of a document with Japanese text; nothing but the package reference is needed (the explicit
///     registration shown first is for trimmed or ahead-of-time compiled applications):
///     <code language="csharp">
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.CJK;
///
///     PdfKitCjk.Register();
///
///     using var document = PdfDocument.Open("japanese.pdf");
///     var text = PdfTextExtractor.Extract(document.Pages[0]);
///     Console.WriteLine(text.Text);
///     </code>
/// </example>
internal static class NamespaceDoc
{
}
