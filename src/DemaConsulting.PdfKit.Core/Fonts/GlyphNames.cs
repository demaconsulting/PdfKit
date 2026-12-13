using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Maps glyph names to the Unicode text they stand for, and Unicode characters back to glyph names.
/// </summary>
/// <remarks>
///     <para>
///         <see cref="ToUnicode"/> follows the Adobe Glyph List Specification: the name is cut at its first period
///         (so <c>a.sc</c> is <c>a</c>), split into components at underscores (so <c>f_f_i</c> is the three letters
///         of the ligature), and each component maps through the ITC Zapf Dingbats Glyph List (for the ZapfDingbats
///         font only), the Adobe Glyph List (including its entries for character sequences), <c>uniXXXX…</c> (one
///         or more groups of exactly four uppercase hexadecimal digits, none a surrogate), or <c>uXXXX</c> to
///         <c>uXXXXXX</c> (four to six uppercase hexadecimal digits naming a Unicode scalar value). Components that
///         map to nothing are dropped.
///     </para>
///     <para>
///         Two producer conventions are also recognized when the caller allows them, because simple fonts without
///         a ToUnicode map often name their glyphs by code: <c>gXX</c> or <c>GXX</c> (exactly two hexadecimal
///         digits) and <c>cDD</c>, <c>CDD</c>, or <c>cidDD</c> (two or three decimal digits), which stand for the
///         character U+00XX when its value is from 0x20 to 0xFF. Longer names of these forms (such as <c>g1234</c>,
///         a glyph index) map to nothing. The class is stateless apart from tables built once; it is thread-safe.
///     </para>
/// </remarks>
internal static class GlyphNames
{
    /// <summary>
    ///     The longest glyph name examined; longer names map to nothing, which bounds the work per name.
    /// </summary>
    private const int MaxNameLength = 256;

    /// <summary>
    ///     The first glyph name (in ordinal order) of each Unicode character in the Adobe Glyph List, built on first use.
    /// </summary>
    private static readonly Lazy<Dictionary<int, string>> NamesByCodePoint = new(CreateNamesByCodePoint);

    /// <summary>
    ///     Glyph names, not in the Adobe Glyph List, of Unicode space characters that fonts name after the Unicode
    ///     character name (for example <c>thinspace</c> for U+2009).
    /// </summary>
    /// <remarks>
    ///     The entries are first party: they are the Unicode Character Database names of the characters, lowercased
    ///     with their spaces and hyphens removed, written by hand (facts, not a copy of a third-party list). They are
    ///     consulted after the Adobe Glyph List and its sequences, so they can never change a name the list defines,
    ///     and only for mapping a name to Unicode: <see cref="GetName"/> is unchanged, so glyph names written by the
    ///     library stay stable.
    /// </remarks>
    private static readonly Dictionary<string, int> SupplementalNames = new(StringComparer.Ordinal)
    {
        ["enquad"] = 0x2000,
        ["emquad"] = 0x2001,
        ["emspace"] = 0x2003,
        ["threeperemspace"] = 0x2004,
        ["fourperemspace"] = 0x2005,
        ["sixperemspace"] = 0x2006,
        ["figurespace"] = 0x2007,
        ["punctuationspace"] = 0x2008,
        ["thinspace"] = 0x2009,
        ["hairspace"] = 0x200A,
        ["narrownobreakspace"] = 0x202F,
        ["mediummathematicalspace"] = 0x205F,
    };

    /// <summary>
    ///     Maps a glyph name to the Unicode text it stands for.
    /// </summary>
    /// <param name="glyphName">The glyph name, without the slash; must not be null.</param>
    /// <param name="zapfDingbats">Whether the name belongs to the ZapfDingbats font, whose names <c>a1</c> … are its own.</param>
    /// <param name="producerConventions">Whether the <c>gXX</c> and <c>cDD</c> producer conventions apply.</param>
    /// <returns>The text, never empty; or null when the name maps to nothing.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="glyphName"/> is null.</exception>
    public static string? ToUnicode(string glyphName, bool zapfDingbats, bool producerConventions)
    {
        ArgumentNullException.ThrowIfNull(glyphName);
        if (glyphName.Length > MaxNameLength)
        {
            return null;
        }

        // Drop the suffix after the first period, then map each underscore-separated component. A plain scan keeps
        // the common single-component name (and every glyph name of a font program is mapped) free of the arrays,
        // delegates, and iterators that Split and LINQ would allocate for each name
        var period = glyphName.IndexOf('.', StringComparison.Ordinal);
        var stem = period >= 0 ? glyphName[..period] : glyphName;
        string? result = null;
        StringBuilder? text = null;
        var start = 0;
        while (start <= stem.Length)
        {
            var end = stem.IndexOf('_', start);
            end = end < 0 ? stem.Length : end;
            if (end > start)
            {
                var component = start == 0 && end == stem.Length ? stem : stem[start..end];
                if (MapComponent(component, zapfDingbats, producerConventions) is { Length: > 0 } mapped)
                {
                    (result, text) = Append(result, text, mapped);
                }
            }

            start = end + 1;
        }

        return text?.ToString() ?? result;
    }

    /// <summary>
    ///     Adds a mapped component to the text built so far, creating the builder only when a second component
    ///     arrives.
    /// </summary>
    /// <param name="result">The first component's text, or null when none has been mapped yet.</param>
    /// <param name="text">The builder holding two or more components, or null while there are fewer.</param>
    /// <param name="mapped">The component's text; not empty.</param>
    /// <returns>The updated first text and builder.</returns>
    private static (string? Result, StringBuilder? Text) Append(string? result, StringBuilder? text, string mapped)
    {
        if (result is null)
        {
            return (mapped, null);
        }

        text ??= new StringBuilder(result);
        text.Append(mapped);
        return (result, text);
    }

    /// <summary>
    ///     Gets the glyph name of a Unicode character.
    /// </summary>
    /// <remarks>
    ///     The name is the Adobe Glyph List name of the character that comes first in ordinal order (the list is
    ///     sorted by name, so this is its first name), or
    ///     <c>uniXXXX</c> (<c>uXXXXX</c> beyond the Basic Multilingual Plane) when the list has none, so that every
    ///     name maps back to the character through <see cref="ToUnicode"/>.
    /// </remarks>
    /// <param name="codePoint">The Unicode scalar value.</param>
    /// <returns>The glyph name.</returns>
    public static string GetName(int codePoint)
    {
        if (NamesByCodePoint.Value.TryGetValue(codePoint, out var name))
        {
            return name;
        }

        return codePoint <= 0xFFFF
            ? string.Create(CultureInfo.InvariantCulture, $"uni{codePoint:X4}")
            : string.Create(CultureInfo.InvariantCulture, $"u{codePoint:X}");
    }

    /// <summary>
    ///     Maps one component of a glyph name.
    /// </summary>
    /// <param name="component">The component; not empty.</param>
    /// <param name="zapfDingbats">Whether the ZapfDingbats list applies.</param>
    /// <param name="producerConventions">Whether the producer conventions apply.</param>
    /// <returns>The text, or null when the component maps to nothing.</returns>
    private static string? MapComponent(string component, bool zapfDingbats, bool producerConventions)
    {
        if (zapfDingbats && StandardEncodings.ZapfDingbatsGlyphList.TryGetValue(component, out var dingbat))
        {
            return char.ConvertFromUtf32(dingbat);
        }

        if (StandardEncodings.AdobeGlyphList.TryGetValue(component, out var codePoint))
        {
            return char.ConvertFromUtf32(codePoint);
        }

        if (StandardEncodings.AdobeGlyphListSequences.TryGetValue(component, out var sequence))
        {
            return sequence;
        }

        // Names of Unicode spaces that the Adobe Glyph List lacks (first-party; see SupplementalNames)
        if (SupplementalNames.TryGetValue(component, out var supplemental))
        {
            return char.ConvertFromUtf32(supplemental);
        }

        return ParseUniName(component) ?? ParseUName(component) ??
               (producerConventions ? ParseProducerName(component) : null);
    }

    /// <summary>
    ///     Parses a <c>uniXXXX…</c> name: groups of four uppercase hexadecimal digits, none a surrogate.
    /// </summary>
    /// <param name="component">The name component.</param>
    /// <returns>The characters, or null when the component does not have this form.</returns>
    private static string? ParseUniName(string component)
    {
        if (!component.StartsWith("uni", StringComparison.Ordinal) || component.Length < 7 || (component.Length - 3) % 4 != 0)
        {
            return null;
        }

        var text = new StringBuilder();
        for (var index = 3; index < component.Length; index += 4)
        {
            if (!TryParseUppercaseHex(component.AsSpan(index, 4), out var value) || value is >= 0xD800 and <= 0xDFFF)
            {
                return null;
            }

            text.Append((char)value);
        }

        return text.ToString();
    }

    /// <summary>
    ///     Parses a <c>uXXXX</c> to <c>uXXXXXX</c> name: four to six uppercase hexadecimal digits naming a Unicode
    ///     scalar value.
    /// </summary>
    /// <param name="component">The name component.</param>
    /// <returns>The character, or null when the component does not have this form.</returns>
    private static string? ParseUName(string component) =>
        component.Length is >= 5 and <= 7 && component[0] == 'u' &&
        TryParseUppercaseHex(component.AsSpan(1), out var value) && Rune.IsValid(value)
            ? char.ConvertFromUtf32(value)
            : null;

    /// <summary>
    ///     Parses the producer conventions <c>gXX</c>, <c>GXX</c>, <c>cDD</c>, <c>CDD</c>, and <c>cidDD</c>.
    /// </summary>
    /// <param name="component">The name component.</param>
    /// <returns>The character U+00XX, or null when the component does not have one of these forms or is below 0x20.</returns>
    private static string? ParseProducerName(string component)
    {
        if (!TryParseProducerValue(component, out var value))
        {
            return null;
        }

        return value is >= 0x20 and <= 0xFF ? ((char)value).ToString() : null;
    }

    /// <summary>
    ///     Reads the number of a producer convention name: two hexadecimal digits after <c>g</c> or <c>G</c>, or two or
    ///     three decimal digits after <c>c</c>, <c>C</c>, or <c>cid</c>.
    /// </summary>
    /// <param name="component">The name component, not empty.</param>
    /// <param name="value">The number; 0 when the component does not have one of these forms.</param>
    /// <returns><see langword="true"/> when the component has one of these forms.</returns>
    private static bool TryParseProducerValue(string component, out int value)
    {
        // gXX and GXX carry two hexadecimal digits
        if (component.Length == 3 && component[0] is 'g' or 'G')
        {
            return int.TryParse(component.AsSpan(1), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out value);
        }

        // cDD, CDD, and cidDD carry decimal digits
        var digits = ReadOnlySpan<char>.Empty;
        if (component.StartsWith("cid", StringComparison.Ordinal))
        {
            digits = component.AsSpan(3);
        }
        else if (component[0] is 'c' or 'C')
        {
            digits = component.AsSpan(1);
        }

        if (digits.Length is < 2 or > 3 || !IsDecimal(digits))
        {
            value = 0;
            return false;
        }

        return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    ///     Determines whether every character is a decimal digit.
    /// </summary>
    /// <param name="digits">The characters.</param>
    /// <returns><see langword="true"/> when all are 0 to 9.</returns>
    private static bool IsDecimal(ReadOnlySpan<char> digits)
    {
        foreach (var digit in digits)
        {
            if (digit is < '0' or > '9')
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Parses uppercase hexadecimal digits, refusing lowercase ones as the Adobe Glyph List Specification does.
    /// </summary>
    /// <param name="digits">The digits; at most six.</param>
    /// <param name="value">The value; 0 when the digits are not valid.</param>
    /// <returns><see langword="true"/> when every character is 0 to 9 or A to F.</returns>
    private static bool TryParseUppercaseHex(ReadOnlySpan<char> digits, out int value)
    {
        value = 0;
        if (digits.IsEmpty || digits.Length > 6)
        {
            return false;
        }

        foreach (var digit in digits)
        {
            var nibble = digit switch
            {
                >= '0' and <= '9' => digit - '0',
                >= 'A' and <= 'F' => digit - 'A' + 10,
                _ => -1,
            };
            if (nibble < 0)
            {
                value = 0;
                return false;
            }

            value = (value << 4) | nibble;
        }

        return true;
    }

    /// <summary>
    ///     Builds the reverse Adobe Glyph List: the name of each character that comes first in ordinal order.
    /// </summary>
    /// <remarks>
    ///     Choosing the first name in ordinal order makes the result independent of dictionary order; since the list is
    ///     sorted by name, it is also the first name the list gives.
    /// </remarks>
    /// <returns>The map from Unicode scalar value to glyph name.</returns>
    private static Dictionary<int, string> CreateNamesByCodePoint()
    {
        var names = new Dictionary<int, string>();
        foreach (var (name, codePoint) in StandardEncodings.AdobeGlyphList)
        {
            if (!names.TryGetValue(codePoint, out var existing) || string.CompareOrdinal(name, existing) < 0)
            {
                names[codePoint] = name;
            }
        }

        return names;
    }
}
