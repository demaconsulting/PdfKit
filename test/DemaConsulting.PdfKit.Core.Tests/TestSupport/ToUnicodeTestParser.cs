using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     An independent parser of the code-to-text mappings of ToUnicode CMaps, used to verify the CMaps PdfKit writes.
/// </summary>
/// <remarks>
///     The parser shares no code with the library. It reads every <c>bfchar</c> entry
///     (<c>&lt;code&gt; &lt;text&gt;</c>) and every <c>bfrange</c> entry, in both the incrementing form
///     (<c>&lt;low&gt; &lt;high&gt; &lt;text&gt;</c>) and the array form (<c>&lt;low&gt; &lt;high&gt; [...]</c>),
///     decoding destinations as UTF-16BE. It is stateless and thread-safe.
/// </remarks>
internal static partial class ToUnicodeTestParser
{
    /// <summary>
    ///     Parses the mappings of a ToUnicode CMap.
    /// </summary>
    /// <param name="cmap">The CMap stream data (ASCII).</param>
    /// <returns>The text of each code.</returns>
    public static Dictionary<int, string> Parse(byte[] cmap)
    {
        var text = Encoding.ASCII.GetString(cmap);
        var map = new Dictionary<int, string>();

        // Single-code entries
        foreach (Match block in BfCharBlock().Matches(text))
        {
            foreach (Match entry in BfCharEntry().Matches(block.Groups[1].Value))
            {
                map[ParseHex(entry.Groups[1].Value)] = DecodeUtf16(entry.Groups[2].Value);
            }
        }

        // Range entries: an incrementing destination, or one destination per code
        foreach (Match block in BfRangeBlock().Matches(text))
        {
            foreach (Match entry in BfRangeEntry().Matches(block.Groups[1].Value))
            {
                var low = ParseHex(entry.Groups[1].Value);
                var high = ParseHex(entry.Groups[2].Value);
                if (entry.Groups[3].Success)
                {
                    var first = DecodeUtf16(entry.Groups[3].Value);
                    for (var code = low; code <= high; code++)
                    {
                        map[code] = first[..^1] + (char)(first[^1] + (code - low));
                    }
                }
                else
                {
                    var targets = HexString().Matches(entry.Groups[4].Value);
                    for (var code = low; code <= high; code++)
                    {
                        map[code] = DecodeUtf16(targets[code - low].Groups[1].Value);
                    }
                }
            }
        }

        return map;
    }

    /// <summary>
    ///     Parses a hexadecimal code.
    /// </summary>
    /// <param name="hex">The hexadecimal digits.</param>
    /// <returns>The code.</returns>
    private static int ParseHex(string hex) => int.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);

    /// <summary>
    ///     Decodes hexadecimal UTF-16BE text.
    /// </summary>
    /// <param name="hex">The hexadecimal digits, four per code unit.</param>
    /// <returns>The text.</returns>
    private static string DecodeUtf16(string hex) => Encoding.BigEndianUnicode.GetString(Convert.FromHexString(hex));

    /// <summary>Matches a <c>bfchar</c> block and captures its body.</summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"beginbfchar(.*?)endbfchar", RegexOptions.Singleline)]
    private static partial Regex BfCharBlock();

    /// <summary>Matches one <c>bfchar</c> entry and captures the code and the destination.</summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]*)>")]
    private static partial Regex BfCharEntry();

    /// <summary>Matches a <c>bfrange</c> block and captures its body.</summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"beginbfrange(.*?)endbfrange", RegexOptions.Singleline)]
    private static partial Regex BfRangeBlock();

    /// <summary>Matches one <c>bfrange</c> entry and captures the range and the destination or destination array.</summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"<([0-9A-Fa-f]+)>\s*<([0-9A-Fa-f]+)>\s*(?:<([0-9A-Fa-f]*)>|\[(.*?)\])", RegexOptions.Singleline)]
    private static partial Regex BfRangeEntry();

    /// <summary>Matches a hexadecimal string and captures its digits.</summary>
    /// <returns>The regular expression.</returns>
    [GeneratedRegex(@"<([0-9A-Fa-f]*)>")]
    private static partial Regex HexString();
}
