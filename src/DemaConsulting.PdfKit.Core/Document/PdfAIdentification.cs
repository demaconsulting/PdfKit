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
    ///     Maps the claim to the PDF/A level it names, when it names one that <see cref="PdfAConformance"/> lists.
    /// </summary>
    /// <remarks>
    ///     The claim must be a valid level of its part: part 1 and 2 with the conformance <c>A</c> or <c>B</c> (and
    ///     <c>U</c> for part 2), part 3 with <c>A</c>, <c>B</c>, or <c>U</c>, and part 4 with no conformance, <c>E</c>,
    ///     or <c>F</c> and <see cref="Revision"/> 2020. The conformance letter is compared as written (upper case).
    ///     That the claim maps to a member does not mean the document conforms, and does not mean that this version of
    ///     <see cref="PdfAChecker"/> checks the level: check the document and look for
    ///     <see cref="PdfAIssueKind.UnsupportedConformance"/>. Use it to relate a claim that was read to
    ///     <see cref="PdfAChecker.Check(PdfDocument, PdfAConformance?)"/> with an explicit level.
    /// </remarks>
    /// <param name="conformance">Receives the level when the method returns <see langword="true"/>; otherwise the default value.</param>
    /// <returns><see langword="true"/> when the claim is a valid level of one of the parts 1 to 4.</returns>
    public bool TryGetConformance(out PdfAConformance conformance)
    {
        var resolution = PdfAProfile.Resolve(this);
        if (resolution is { Profile: { } profile, Problem: null })
        {
            conformance = profile.Level;
            return true;
        }

        conformance = default;
        return false;
    }

    /// <summary>
    ///     Gets the short name of the claim, such as <c>PDF/A-2b</c> (the conformance level in lowercase).
    /// </summary>
    /// <returns>The name; for a claim without a conformance level, such as <c>PDF/A-4</c>.</returns>
    public override string ToString() =>
        $"PDF/A-{Part.ToString(System.Globalization.CultureInfo.InvariantCulture)}{Conformance?.ToLowerInvariant()}";
}
