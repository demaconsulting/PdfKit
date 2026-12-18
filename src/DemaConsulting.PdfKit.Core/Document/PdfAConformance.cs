namespace DemaConsulting.PdfKit;

/// <summary>
///     The PDF/A conformance levels (ISO 19005-1 to 19005-4) that <see cref="PdfAChecker"/> can be asked to check;
///     <see cref="PdfDocument.EnablePdfA(PdfAConformance)"/> writes the PDF/A-3 levels (<see cref="A3a"/>,
///     <see cref="A3b"/>, and <see cref="A3u"/>) only.
/// </summary>
/// <remarks>
///     <para>
///         The identification a saved file carries is read back with <see cref="PdfDocument.GetXmpInfo"/> as a
///         <see cref="PdfAIdentification"/> (<see cref="PdfXmpInfo.PdfA"/>): <see cref="A3a"/> is
///         <see cref="PdfAIdentification.Part"/> 3 with <see cref="PdfAIdentification.Conformance"/> <c>"A"</c>,
///         <see cref="A3b"/> is part 3 with <c>"B"</c>, and <see cref="A3u"/> is part 3 with <c>"U"</c>; the levels of
///         the other parts follow the same pattern. <see cref="A4"/>, <see cref="A4e"/>, and <see cref="A4f"/> are
///         part 4 with no conformance letter, <c>"E"</c>, and <c>"F"</c>, and part 4 also states
///         <see cref="PdfAIdentification.Revision"/> 2020.
///         <see cref="PdfAIdentification.TryGetConformance(out PdfAConformance)"/> maps a claim to a member.
///     </para>
///     <para>
///         The members of the parts 1, 2, and 4 are checked, not written: <see cref="PdfDocument.EnablePdfA(PdfAConformance)"/>
///         throws <see cref="ArgumentOutOfRangeException"/> for them, and <see cref="PdfDocument.PdfA"/> is always one
///         of the PDF/A-3 members. The values of the PDF/A-3 members are fixed; the other members are added after them.
///         A member that <see cref="PdfAChecker"/> does not check in this version gives a
///         <see cref="PdfAIssueKind.UnsupportedConformance"/> issue, never an empty result; the user guide lists which
///         levels this version checks.
///     </para>
/// </remarks>
public enum PdfAConformance
{
    /// <summary>PDF/A-3a: level A conformance, which adds a tagged structure and Unicode text to level B.</summary>
    A3a,

    /// <summary>PDF/A-3b: level B conformance, which guarantees the visual appearance is reproducible.</summary>
    A3b,

    /// <summary>PDF/A-3u: level U conformance, which adds Unicode mapping of all text to level B.</summary>
    A3u,

    /// <summary>PDF/A-1a (ISO 19005-1): level A conformance, which adds a tagged structure and Unicode text to level B; checked, not written.</summary>
    A1a,

    /// <summary>PDF/A-1b (ISO 19005-1): level B conformance, which guarantees the visual appearance is reproducible; checked, not written.</summary>
    A1b,

    /// <summary>PDF/A-2a (ISO 19005-2): level A conformance, which adds a tagged structure and Unicode text to level B; checked, not written.</summary>
    A2a,

    /// <summary>PDF/A-2b (ISO 19005-2): level B conformance, which guarantees the visual appearance is reproducible; checked, not written.</summary>
    A2b,

    /// <summary>PDF/A-2u (ISO 19005-2): level U conformance, which adds Unicode mapping of all text to level B; checked, not written.</summary>
    A2u,

    /// <summary>PDF/A-4 (ISO 19005-4): the base level, based on PDF 2.0 and without a conformance letter; checked, not written.</summary>
    A4,

    /// <summary>PDF/A-4e (ISO 19005-4): the engineering level, which allows 3D and rich media content; checked, not written.</summary>
    A4e,

    /// <summary>PDF/A-4f (ISO 19005-4): the level that allows embedded files of any format; checked, not written.</summary>
    A4f,
}
