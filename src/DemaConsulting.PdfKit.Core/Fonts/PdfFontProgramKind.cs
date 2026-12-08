namespace DemaConsulting.PdfKit;

/// <summary>
///     Names the format of a font program embedded in a document, from the font descriptor entry that holds it and,
///     for <c>/FontFile3</c>, the stream's <c>/Subtype</c> (ISO 32000-2 §9.9, Table 124).
/// </summary>
public enum PdfFontProgramKind
{
    /// <summary>A Type 1 font program (<c>/FontFile</c>).</summary>
    Type1,

    /// <summary>A TrueType font program (<c>/FontFile2</c>).</summary>
    TrueType,

    /// <summary>A Type 1 compact font (CFF) program (<c>/FontFile3</c> with <c>/Subtype /Type1C</c>).</summary>
    Type1C,

    /// <summary>A CID-keyed compact font (CFF) program (<c>/FontFile3</c> with <c>/Subtype /CIDFontType0C</c>).</summary>
    CidFontType0C,

    /// <summary>An OpenType font program (<c>/FontFile3</c> with <c>/Subtype /OpenType</c>).</summary>
    OpenType,

    /// <summary>A <c>/FontFile3</c> program whose <c>/Subtype</c> is missing or not one of the above.</summary>
    Unknown,
}
