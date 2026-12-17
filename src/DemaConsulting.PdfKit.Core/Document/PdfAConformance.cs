namespace DemaConsulting.PdfKit;

/// <summary>
///     The PDF/A-3 conformance levels (ISO 19005-3) that <see cref="PdfDocument.EnablePdfA(PdfAConformance)"/> writes
///     and <see cref="PdfAChecker"/> checks.
/// </summary>
/// <remarks>
///     The identification a saved file carries is read back with <see cref="PdfDocument.GetXmpInfo"/> as a
///     <see cref="PdfAIdentification"/> (<see cref="PdfXmpInfo.PdfA"/>): <see cref="A3a"/> is
///     <see cref="PdfAIdentification.Part"/> 3 with <see cref="PdfAIdentification.Conformance"/> <c>"A"</c>,
///     <see cref="A3b"/> is part 3 with <c>"B"</c>, and <see cref="A3u"/> is part 3 with <c>"U"</c>.
/// </remarks>
public enum PdfAConformance
{
    /// <summary>PDF/A-3a: level A conformance, which adds a tagged structure and Unicode text to level B.</summary>
    A3a,

    /// <summary>PDF/A-3b: level B conformance, which guarantees the visual appearance is reproducible.</summary>
    A3b,

    /// <summary>PDF/A-3u: level U conformance, which adds Unicode mapping of all text to level B.</summary>
    A3u,
}
