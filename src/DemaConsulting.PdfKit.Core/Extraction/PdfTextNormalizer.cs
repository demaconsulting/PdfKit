using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit;

/// <summary>
///     Normalizes extracted text: expands the ligature characters of the presentation forms, applies a Unicode
///     normalization form, and tells whether text holds private use characters.
/// </summary>
/// <remarks>
///     <para>
///         The text extraction (<see cref="PdfTextExtractionOptions.ExpandLigatures"/> and
///         <see cref="PdfTextExtractionOptions.UnicodeNormalization"/>) and the block text of PdfKitLayout use these
///         methods, and so can a caller that works on the text of letters. PdfKit never shapes text: normalization only
///         rewrites the characters the fonts mapped the glyphs to.
///     </para>
///     <para>
///         <b>Ligatures.</b> <see cref="ExpandLigatures"/> replaces the Latin ligatures U+FB00 to U+FB06 (ff, fi, fl,
///         ffi, ffl, and both st forms, the long s t of U+FB05 written as "st") and the Armenian ligatures U+FB13 to
///         U+FB17 by their letters. Other presentation forms are left to <see cref="PdfUnicodeNormalization.NFKC"/>.
///     </para>
///     <para>
///         Stateless and thread-safe.
///     </para>
/// </remarks>
public static class PdfTextNormalizer
{
    /// <summary>
    ///     The first character of the presentation forms that are expanded as ligatures.
    /// </summary>
    private const char FirstLigature = '\uFB00';

    /// <summary>
    ///     The last character of the presentation forms that are expanded as ligatures.
    /// </summary>
    private const char LastLigature = '\uFB17';

    /// <summary>
    ///     Returns the text with the ligature characters expanded and a normalization form applied.
    /// </summary>
    /// <remarks>
    ///     The ligatures are expanded first, then the form is applied. A text that is not valid Unicode (it holds an
    ///     unpaired surrogate) is returned without the normalization form, because it cannot be normalized. The same
    ///     instance is returned when nothing changes.
    /// </remarks>
    /// <param name="text">The text; must not be null.</param>
    /// <param name="expandLigatures">Whether the ligature characters are expanded (see <see cref="ExpandLigatures"/>).</param>
    /// <param name="normalization">The normalization form.</param>
    /// <returns>The normalized text.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="normalization"/> is not a defined value.</exception>
    public static string Normalize(string text, bool expandLigatures, PdfUnicodeNormalization normalization)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!Enum.IsDefined(normalization))
        {
            throw new ArgumentOutOfRangeException(nameof(normalization), normalization, "The normalization form is not defined.");
        }

        var expanded = expandLigatures ? ExpandLigatures(text) : text;
        return normalization switch
        {
            PdfUnicodeNormalization.NFC => ApplyForm(expanded, NormalizationForm.FormC),
            PdfUnicodeNormalization.NFKC => ApplyForm(expanded, NormalizationForm.FormKC),
            _ => expanded,
        };
    }

    /// <summary>
    ///     Replaces the ligature characters U+FB00 to U+FB06 and U+FB13 to U+FB17 by their letters.
    /// </summary>
    /// <param name="text">The text; must not be null.</param>
    /// <returns>The text with the ligatures expanded; the same instance when it holds none.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public static string ExpandLigatures(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var first = text.AsSpan().IndexOfAnyInRange(FirstLigature, LastLigature);
        if (first < 0)
        {
            return text;
        }

        var builder = new StringBuilder(text.Length + 4);
        builder.Append(text, 0, first);
        for (var index = first; index < text.Length; index++)
        {
            var expansion = ExpansionOf(text[index]);
            if (expansion is null)
            {
                builder.Append(text[index]);
            }
            else
            {
                builder.Append(expansion);
            }
        }

        return builder.ToString();
    }

    /// <summary>
    ///     Decides whether a text holds a private use character: a code point of U+E000 to U+F8FF or of the
    ///     supplementary private use planes (U+F0000 to U+FFFFD and U+100000 to U+10FFFD).
    /// </summary>
    /// <remarks>
    ///     Private use characters have no standard meaning: what they stand for depends on the font, so a reader who
    ///     has not got the font cannot read them. Fonts that have no better mapping give them to symbols and icons.
    /// </remarks>
    /// <param name="text">The text; must not be null.</param>
    /// <returns><see langword="true"/> when the text has at least one private use character.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="text"/> is null.</exception>
    public static bool ContainsPrivateUse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        // Private use code points are in the BMP range U+E000 to U+F8FF or are surrogate pairs; nothing else can match
        if (text.AsSpan().IndexOfAnyInRange('\uD800', '\uF8FF') < 0)
        {
            return false;
        }

        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.PrivateUse)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    ///     Gives the letters of a ligature character.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns>The letters, or null when the character is not a ligature that is expanded.</returns>
    private static string? ExpansionOf(char character) => character switch
    {
        '\uFB00' => "ff",
        '\uFB01' => "fi",
        '\uFB02' => "fl",
        '\uFB03' => "ffi",
        '\uFB04' => "ffl",
        '\uFB05' or '\uFB06' => "st",
        '\uFB13' => "\u0574\u0576",
        '\uFB14' => "\u0574\u0565",
        '\uFB15' => "\u0574\u056B",
        '\uFB16' => "\u057E\u0576",
        '\uFB17' => "\u0574\u056D",
        _ => null,
    };

    /// <summary>
    ///     Applies a normalization form, leaving text that is not valid Unicode as it is.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="form">The form.</param>
    /// <returns>The normalized text, or the text when it cannot be normalized.</returns>
    private static string ApplyForm(string text, NormalizationForm form)
    {
        try
        {
            return text.IsNormalized(form) ? text : text.Normalize(form);
        }
        catch (ArgumentException)
        {
            // An unpaired surrogate is not valid Unicode text and has no normalization
            return text;
        }
    }
}
