namespace DemaConsulting.PdfKit;

/// <summary>
///     The PDF/A-3 conformance levels (ISO 19005-3) that <see cref="PdfDocument.EnablePdfA(PdfAConformance)"/> writes
///     and <see cref="PdfAChecker"/> checks.
/// </summary>
public enum PdfAConformance
{
    /// <summary>PDF/A-3a: level A conformance, which adds a tagged structure and Unicode text to level B.</summary>
    A3a,

    /// <summary>PDF/A-3b: level B conformance, which guarantees the visual appearance is reproducible.</summary>
    A3b,

    /// <summary>PDF/A-3u: level U conformance, which adds Unicode mapping of all text to level B.</summary>
    A3u,
}
