using DemaConsulting.PdfKit.Fonts;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The simple-font part of <see cref="PdfDocumentFont"/>: the single-byte encoding and the width table of Type 1,
///     MMType1, TrueType, and Type 3 fonts.
/// </summary>
public sealed partial class PdfDocumentFont
{
    /// <summary>
    ///     The encoding of a simple font, or null for composite fonts.
    /// </summary>
    private SimpleFontEncoding? _simpleEncoding;

    /// <summary>
    ///     Reads the entries of a simple font: descriptor, encoding, and widths.
    /// </summary>
    private void LoadSimple()
    {
        Guard("font descriptor", () => LoadDescriptor(Dictionary));
        ApplyDescriptorName();
        IsSymbolic = Descriptor?.IsSymbolic ??
                     StandardFont is PdfStandardFontName.Symbol or PdfStandardFontName.ZapfDingbats;
        Guard("font program", LoadProgram);
        Guard("encoding", LoadSimpleEncoding);
        Guard("widths", LoadSimpleWidths);

        // An unreadable encoding still leaves the built-in default, so every simple font decodes its codes
        if (_simpleEncoding is null)
        {
            var warnings = new List<string>();
            _simpleEncoding = SimpleFontEncoding.Create(
                null, NoReferences.Instance, GetDefaultBaseEncoding(), IsZapfDingbats, _toUnicode is null, warnings);
            AddWarnings(warnings);
        }
    }

    /// <summary>
    ///     Gets a value indicating whether the font is ZapfDingbats, whose glyph names are its own.
    /// </summary>
    private bool IsZapfDingbats => StandardFont == PdfStandardFontName.ZapfDingbats;

    /// <summary>
    ///     Reads the <c>/Encoding</c> entry over the default base encoding.
    /// </summary>
    private void LoadSimpleEncoding()
    {
        var warnings = new List<string>();
        _simpleEncoding = SimpleFontEncoding.Create(
            Dictionary.Get("Encoding"), _resolver, GetDefaultBaseEncoding(), IsZapfDingbats, _toUnicode is null, warnings);
        foreach (var warning in warnings)
        {
            AddWarning(warning);
        }
    }

    /// <summary>
    ///     Selects the base encoding used when the font names none: the built-in encoding as far as PdfKit knows it.
    /// </summary>
    /// <remarks>
    ///     A font that embeds a Type 1 or name-keyed CFF program uses the program's built-in encoding (ISO 32000-2
    ///     §9.6.5.2, Table 112), whether symbolic or not. Otherwise Symbol and ZapfDingbats use their AFM encodings;
    ///     nonsymbolic TrueType fonts use WinAnsiEncoding, the encoding of the TrueType fonts of Windows; other
    ///     nonsymbolic fonts (Type 1, Type 3, unknown) use StandardEncoding, the built-in encoding of Latin text
    ///     fonts. Symbolic TrueType fonts select glyphs by their codes through the program's character map, and other
    ///     symbolic fonts without a readable program have no known encoding, so they have no base encoding.
    /// </remarks>
    /// <returns>The base encoding, or null.</returns>
    private StandardEncoding? GetDefaultBaseEncoding()
    {
        if (Kind != PdfDocumentFontKind.TrueType && GetProgramEncoding() is { } builtIn)
        {
            return builtIn;
        }

        if (StandardFont is PdfStandardFontName.Symbol or PdfStandardFontName.ZapfDingbats)
        {
            return PdfStandardFont.Get(StandardFont.Value).GetBuiltInEncoding();
        }

        if (IsSymbolic)
        {
            return null;
        }

        return Kind == PdfDocumentFontKind.TrueType ? StandardEncodings.WinAnsi : StandardEncodings.Standard;
    }
}
