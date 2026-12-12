namespace DemaConsulting.PdfKit;

/// <summary>
///     The PDF/A conformance a document's XMP metadata claims (the <c>pdfaid:</c> properties of ISO 19005).
/// </summary>
/// <remarks>
///     The values are claims made by the metadata, not the result of checking the document against the standard.
///     Instances are immutable.
/// </remarks>
/// <param name="Part">The part of the standard (<c>pdfaid:part</c>): 1, 2, 3, or 4.</param>
/// <param name="Conformance">The conformance level (<c>pdfaid:conformance</c>), such as <c>B</c>, <c>A</c>, or <c>U</c>; null when not given.</param>
/// <param name="Revision">The revision year of the part (<c>pdfaid:rev</c>), such as 2020 for PDF/A-4; null when not given.</param>
/// <param name="Amendment">The amendment (<c>pdfaid:amd</c>); null when not given.</param>
public sealed record PdfAIdentification(int Part, string? Conformance, int? Revision, string? Amendment)
{
    /// <summary>
    ///     Gets the short name of the claim, such as <c>PDF/A-2b</c> (the conformance level in lowercase).
    /// </summary>
    /// <returns>The name; for a claim without a conformance level, such as <c>PDF/A-4</c>.</returns>
    public override string ToString() =>
        $"PDF/A-{Part.ToString(System.Globalization.CultureInfo.InvariantCulture)}{Conformance?.ToLowerInvariant()}";
}
