using System.Globalization;
using System.Text;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     A CMap read from a document: the codespace ranges that split a string into character codes, the mappings
///     from codes to CIDs, and the mappings from codes to Unicode text.
/// </summary>
/// <remarks>
///     <para>
///         One class serves both uses of CMaps in PDF: the <c>/Encoding</c> CMap of a Type 0 font, which splits
///         strings into codes and maps codes to CIDs (<c>cidchar</c>, <c>cidrange</c>, <c>notdefchar</c>,
///         <c>notdefrange</c>), and the <c>/ToUnicode</c> CMap of any font, which maps codes to text
///         (<c>bfchar</c>, <c>bfrange</c>). A CMap built by <see cref="CMapParser"/> is filled once and then only
///         read; <see cref="CreateIdentity"/> and <see cref="CreateUnknownPredefined"/> build the predefined CMaps
///         PdfKit supports without data.
///     </para>
///     <para>
///         Codes are looked up by value: <c>&lt;20&gt;</c> and <c>&lt;0020&gt;</c> are the same code. A CMap
///         that uses another (<c>usecmap</c>) has it as its <see cref="Parent"/>; its own mappings win and the
///         parent's mappings and codespace ranges apply where it has none. Four-byte codes above 0x7FFFFFFF are
///         represented as negative <see cref="int"/> values, the same way everywhere, so they still match.
///     </para>
///     <para>
///         At most <see cref="MaxMappings"/> mappings (each code of a range counted) are kept per CMap, a
///         range may span at most <see cref="MaxRangeSpan"/> codes, and a code maps to at most
///         <see cref="MaxUnicodeLength"/> UTF-16 code units of text, so a hostile CMap cannot exhaust memory or
///         time. A CMap is not thread-safe while it is being built; once its loading is complete it is immutable
///         and safe for concurrent reads.
///     </para>
/// </remarks>
internal sealed class CMap
{
    /// <summary>
    ///     The largest number of mappings a CMap keeps; further mappings are dropped with a warning.
    /// </summary>
    public const int MaxMappings = 1_048_576;

    /// <summary>
    ///     The largest number of codes one range may span; larger ranges are dropped with a warning.
    /// </summary>
    public const int MaxRangeSpan = 65_536;

    /// <summary>
    ///     The largest number of UTF-16 code units of Unicode text one code maps to; longer destinations are cut to
    ///     this length with a warning, so that every glyph's text stays small however often it is shown.
    /// </summary>
    public const int MaxUnicodeLength = 256;

    /// <summary>
    ///     The end of the warning of a predefined CMap that no provider has, which the font reports with the code
    ///     <see cref="PdfErrorCodes.FontCMapUnavailable"/>.
    /// </summary>
    internal const string UnavailableTail = " is not supported; codes are read as two bytes and are not mapped to CIDs.";

    /// <summary>
    ///     The largest number of warnings a CMap records; later defects are not described.
    /// </summary>
    private const int MaxWarnings = 100;

    /// <summary>
    ///     The CMap's own codespace ranges.
    /// </summary>
    private readonly List<CodespaceRange> _ownRanges = [];

    /// <summary>
    ///     The single-code CID mappings (<c>cidchar</c>).
    /// </summary>
    private readonly Dictionary<int, int> _cidChars = [];

    /// <summary>
    ///     The CID range mappings (<c>cidrange</c>), in the order read.
    /// </summary>
    private readonly List<MappedRange> _cidRanges = [];

    /// <summary>
    ///     The notdef mappings (<c>notdefchar</c> and <c>notdefrange</c>), in the order read.
    /// </summary>
    private readonly List<MappedRange> _notdefRanges = [];

    /// <summary>
    ///     The single-code Unicode mappings (<c>bfchar</c>, and <c>bfrange</c> entries with destination arrays).
    /// </summary>
    private readonly Dictionary<int, string> _unicodeChars = [];

    /// <summary>
    ///     The Unicode range mappings whose destination is incremented across the range, in the order read.
    /// </summary>
    private readonly List<UnicodeRange> _unicodeRanges = [];

    /// <summary>
    ///     The defects found while reading the CMap.
    /// </summary>
    private readonly List<string> _warnings = [];

    /// <summary>
    ///     The binary-search index of <see cref="_cidRanges"/>, built on first use for CMaps with many ranges.
    /// </summary>
    private RangeIndex? _cidIndex;

    /// <summary>
    ///     The binary-search index of <see cref="_notdefRanges"/>, built on first use for CMaps with many ranges.
    /// </summary>
    private RangeIndex? _notdefIndex;

    /// <summary>
    ///     The binary-search index of <see cref="_unicodeRanges"/>, built on first use for CMaps with many ranges.
    /// </summary>
    private RangeIndex? _unicodeIndex;

    /// <summary>
    ///     The codespace ranges in effect: the CMap's own followed by its parent's.
    /// </summary>
    private List<CodespaceRange> _allRanges = [];

    /// <summary>
    ///     Whether the CMap set its writing mode itself, rather than inheriting its parent's.
    /// </summary>
    private bool _writingModeSet;

    /// <summary>
    ///     Gets or sets the CMap's name (<c>/CMapName</c>), or null when it states none.
    /// </summary>
    public string? Name { get; set; }

    /// <summary>
    ///     Gets the writing mode: 0 for horizontal, 1 for vertical.
    /// </summary>
    public int WritingMode { get; private set; }

    /// <summary>
    ///     Gets a value indicating whether the writing mode is vertical.
    /// </summary>
    public bool IsVertical => WritingMode == 1;

    /// <summary>
    ///     Gets or sets the name of the CMap this one uses (the operand of <c>usecmap</c>), or null.
    /// </summary>
    public string? UseCMapName { get; set; }

    /// <summary>
    ///     Gets a value indicating whether the CMap is a predefined Identity CMap, whose CIDs equal its two-byte codes.
    /// </summary>
    public bool IsIdentity { get; private init; }

    /// <summary>
    ///     Gets a value indicating whether the CMap is a predefined CMap that PdfKit does not have, which can split
    ///     codes but maps none of them.
    /// </summary>
    public bool IsUnknownPredefined { get; private init; }

    /// <summary>
    ///     Gets the CMap this one uses, or null.
    /// </summary>
    public CMap? Parent { get; private set; }

    /// <summary>
    ///     Gets the codespace ranges in effect: the CMap's own followed by those of its parent chain.
    /// </summary>
    public IReadOnlyList<CodespaceRange> CodespaceRanges => _allRanges;

    /// <summary>
    ///     Gets the number of mappings kept, each code of a range counted.
    /// </summary>
    public int MappingCount { get; private set; }

    /// <summary>
    ///     Gets the defects found while reading the CMap, in the order found.
    /// </summary>
    public IReadOnlyList<string> Warnings => _warnings;

    /// <summary>
    ///     Gets a value indicating whether the CMap maps any code to a CID, itself or through its parent.
    /// </summary>
    public bool HasCidMappings =>
        IsIdentity || _cidChars.Count > 0 || _cidRanges.Count > 0 || (Parent?.HasCidMappings ?? false);

    /// <summary>
    ///     Gets a value indicating whether the CMap states any Unicode mapping, itself or through its parent, including
    ///     a mapping with an empty destination, which explicitly gives its code no text.
    /// </summary>
    public bool HasUnicodeMappings =>
        _unicodeChars.Count > 0 || _unicodeRanges.Count > 0 || (Parent?.HasUnicodeMappings ?? false);

    /// <summary>
    ///     Gets a value indicating whether the CMap maps at least one code to non-empty Unicode text, itself or through
    ///     its parent.
    /// </summary>
    /// <remarks>
    ///     Unlike <see cref="HasUnicodeMappings"/>, mappings with an empty destination (which explicitly give their
    ///     code no text) do not count: a CMap that has only those states no Unicode text for any code, so it is no
    ///     use as a text source. Scans every mapping, so callers that need the answer repeatedly keep it.
    /// </remarks>
    public bool HasUnicodeText =>
        _unicodeChars.Values.Any(text => text.Length > 0) ||
        _unicodeRanges.Any(range => range.Start.Length > 0) ||
        (Parent?.HasUnicodeText ?? false);

    /// <summary>
    ///     Creates the predefined Identity-H or Identity-V CMap.
    /// </summary>
    /// <remarks>
    ///     Identity-H and Identity-V (ISO 32000-2 §9.7.5.2) split strings into two-byte codes over the whole range
    ///     0000 to FFFF and map each code to the CID of the same value; Identity-V writes vertically.
    /// </remarks>
    /// <param name="vertical"><see langword="true"/> for Identity-V; <see langword="false"/> for Identity-H.</param>
    /// <returns>A new, complete CMap.</returns>
    public static CMap CreateIdentity(bool vertical)
    {
        var cmap = new CMap { IsIdentity = true, Name = vertical ? "Identity-V" : "Identity-H" };
        cmap.AddCodespaceRange(new CodespaceRange(2, 0x0000, 0xFFFF));
        cmap.SetWritingMode(vertical ? 1 : 0);
        return cmap;
    }

    /// <summary>
    ///     Creates the stand-in for a predefined CMap that no registered provider has (such as a CJK CMap without the
    ///     optional CJK package).
    /// </summary>
    /// <remarks>
    ///     Without the data, such a font's strings are split into two-byte codes
    ///     (the common case) and no code maps to a CID; Unicode text then comes from the font's ToUnicode CMap only.
    ///     A name ending in <c>-V</c> selects the vertical writing mode, as the predefined vertical CMaps do.
    /// </remarks>
    /// <param name="name">The predefined CMap's name; must not be null.</param>
    /// <returns>A new, complete CMap with a warning that names the unsupported CMap.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    public static CMap CreateUnknownPredefined(string name)
    {
        ArgumentNullException.ThrowIfNull(name);

        var cmap = new CMap { IsUnknownPredefined = true, Name = name };
        cmap.AddCodespaceRange(new CodespaceRange(2, 0x0000, 0xFFFF));
        cmap.SetWritingMode(name.EndsWith("-V", StringComparison.Ordinal) ? 1 : 0);
        cmap.AddWarning($"The predefined CMap {name}{UnavailableTail}");
        return cmap;
    }

    /// <summary>
    ///     Reads one character code from the start of a string, as ISO 32000-2 §9.7.6.2 and §9.7.6.3 describe.
    /// </summary>
    /// <remarks>
    ///     Bytes are taken one at a time; after each byte the code so far is compared with the codespace ranges of
    ///     that length, and the first range that contains it ends the code. When no range contains the bytes, the
    ///     code is as long as the shortest codespace range whose first byte matches (or the shortest range at all
    ///     when none does), and is reported as unmatched, which maps it to CID 0. Without codespace ranges the code
    ///     is two bytes long. The code never extends past the end of <paramref name="bytes"/>.
    /// </remarks>
    /// <param name="bytes">The string bytes; must not be empty.</param>
    /// <param name="length">The number of bytes of the code, from 1 to 4.</param>
    /// <param name="matched">Whether a codespace range contains the code.</param>
    /// <returns>The code value, big-endian.</returns>
    /// <exception cref="ArgumentException">Thrown when <paramref name="bytes"/> is empty.</exception>
    public int ReadCode(ReadOnlySpan<byte> bytes, out int length, out bool matched)
    {
        if (bytes.IsEmpty)
        {
            throw new ArgumentException("A code needs at least one byte.", nameof(bytes));
        }

        // Without codespace ranges, fall back to the two-byte codes most CMaps use
        if (_allRanges.Count == 0)
        {
            length = Math.Min(2, bytes.Length);
            matched = false;
            return CodeValue(bytes[..length]);
        }

        // Grow the code one byte at a time until a codespace range of that length contains it
        for (var count = 1; count <= 4 && count <= bytes.Length; count++)
        {
            foreach (var range in _allRanges)
            {
                if (range.Length == count && range.Contains(bytes))
                {
                    length = count;
                    matched = true;
                    return CodeValue(bytes[..count]);
                }
            }
        }

        // No range matches: take the length of the shortest range whose first byte matches, else the shortest range
        var partial = int.MaxValue;
        var shortest = int.MaxValue;
        foreach (var range in _allRanges)
        {
            shortest = Math.Min(shortest, range.Length);
            if (range.ContainsFirstByte(bytes[0]))
            {
                partial = Math.Min(partial, range.Length);
            }
        }

        length = Math.Min(partial == int.MaxValue ? shortest : partial, bytes.Length);
        matched = false;
        return CodeValue(bytes[..length]);
    }

    /// <summary>
    ///     Gets the CID of a code.
    /// </summary>
    /// <remarks>
    ///     The CID and range mappings of the CMap and then of its parent chain are consulted first; a code they do
    ///     not map takes the CID of a notdef mapping that covers it. The Identity CMaps map codes from 0 to 0xFFFF to
    ///     the same CID.
    /// </remarks>
    /// <param name="code">The code value.</param>
    /// <returns>The CID, or null when neither a mapping nor a notdef mapping covers the code.</returns>
    public int? GetCid(int code)
    {
        for (var cmap = this; cmap is not null; cmap = cmap.Parent)
        {
            if (cmap.TryGetMappedCid(code, out var cid))
            {
                return cid;
            }
        }

        for (var cmap = this; cmap is not null; cmap = cmap.Parent)
        {
            if (TryFindRange(cmap._notdefRanges, ref cmap._notdefIndex, code, out var range))
            {
                return range.Start;
            }
        }

        return null;
    }

    /// <summary>
    ///     Gets the Unicode text of a code.
    /// </summary>
    /// <remarks>
    ///     Single-code mappings are consulted before range mappings, and the CMap before its parent chain. A range
    ///     mapping adds the code's offset within the range to the last character of the range's destination, as
    ///     ISO 32000-2 §9.10.3 describes.
    /// </remarks>
    /// <param name="code">The code value.</param>
    /// <returns>
    ///     The text, never empty; or null when the CMap does not map the code or maps it explicitly to no text.
    /// </returns>
    public string? GetUnicode(int code) => TryGetUnicode(code, out var text) ? text : null;

    /// <summary>
    ///     Gets the Unicode text of a code, telling a code the CMap states nothing about from one it explicitly gives
    ///     no text (an empty destination such as <c>&lt;41&gt; &lt;&gt;</c>).
    /// </summary>
    /// <remarks>
    ///     The lookup order is that of <see cref="GetUnicode"/>. A range mapping whose incremented text is not a
    ///     valid Unicode text ends the lookup without a mapping.
    /// </remarks>
    /// <param name="code">The code value.</param>
    /// <param name="text">
    ///     The text, never empty; null when the CMap gives the code no text, whether it states an empty destination or
    ///     nothing.
    /// </param>
    /// <returns>
    ///     <see langword="true"/> when the CMap states a mapping for the code (with <paramref name="text"/> null for an
    ///     empty destination); <see langword="false"/> when it states none.
    /// </returns>
    public bool TryGetUnicode(int code, out string? text)
    {
        for (var cmap = this; cmap is not null; cmap = cmap.Parent)
        {
            if (cmap._unicodeChars.TryGetValue(code, out var stated))
            {
                text = stated.Length > 0 ? stated : null;
                return true;
            }

            var index = FindRange(cmap._unicodeRanges, ref cmap._unicodeIndex, code);
            if (index >= 0)
            {
                var range = cmap._unicodeRanges[index];
                if (range.Start.Length == 0)
                {
                    text = null;
                    return true;
                }

                text = Increment(range.Start, (long)(uint)code - range.Low);
                return text is not null;
            }
        }

        text = null;
        return false;
    }

    /// <summary>
    ///     Makes another CMap the parent of this one, as its <c>usecmap</c> operator requests.
    /// </summary>
    /// <remarks>
    ///     The parent's codespace ranges are appended to this CMap's own, and its writing mode applies unless this
    ///     CMap set its own. Called while loading only.
    /// </remarks>
    /// <param name="parent">The CMap used; must not be null and must not be this CMap or one of its descendants.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="parent"/> is null.</exception>
    public void AttachParent(CMap parent)
    {
        ArgumentNullException.ThrowIfNull(parent);

        Parent = parent;
        _allRanges = [.. _ownRanges, .. parent.CodespaceRanges];
        if (!_writingModeSet)
        {
            WritingMode = parent.WritingMode;
        }
    }

    /// <summary>
    ///     Sets the writing mode stated by the CMap's <c>/WMode</c> entry.
    /// </summary>
    /// <param name="mode">The writing mode; 1 selects vertical writing, any other value horizontal.</param>
    public void SetWritingMode(int mode)
    {
        WritingMode = mode == 1 ? 1 : 0;
        _writingModeSet = true;
    }

    /// <summary>
    ///     Records a defect found while reading the CMap.
    /// </summary>
    /// <param name="message">The description of the defect.</param>
    public void AddWarning(string message)
    {
        if (_warnings.Count < MaxWarnings)
        {
            _warnings.Add(message);
        }
    }

    /// <summary>
    ///     Adds a codespace range.
    /// </summary>
    /// <param name="range">The range.</param>
    /// <returns><see langword="true"/> when added; <see langword="false"/> when the mapping limit is reached.</returns>
    public bool AddCodespaceRange(CodespaceRange range)
    {
        if (!TryReserve(1))
        {
            return false;
        }

        _ownRanges.Add(range);
        _allRanges.Add(range);
        return true;
    }

    /// <summary>
    ///     Adds a mapping from one code to a CID (<c>cidchar</c>); a code mapped before keeps its first CID.
    /// </summary>
    /// <param name="code">The code value.</param>
    /// <param name="cid">The CID.</param>
    /// <returns><see langword="true"/> when kept; <see langword="false"/> when the mapping limit is reached.</returns>
    public bool AddCidChar(int code, int cid)
    {
        if (!TryReserve(1))
        {
            return false;
        }

        _cidChars.TryAdd(code, cid);
        return true;
    }

    /// <summary>
    ///     Adds a mapping from a range of codes to consecutive CIDs (<c>cidrange</c>), or to one notdef CID
    ///     (<c>notdefchar</c>, <c>notdefrange</c>).
    /// </summary>
    /// <param name="low">The first code of the range.</param>
    /// <param name="high">The last code of the range; not below <paramref name="low"/>.</param>
    /// <param name="cid">The CID of the first code (or of every code, for a notdef mapping).</param>
    /// <param name="notdef">Whether the mapping is a notdef mapping.</param>
    /// <returns><see langword="true"/> when kept; <see langword="false"/> when the range is too large or the limit is reached.</returns>
    public bool AddCidRange(uint low, uint high, int cid, bool notdef)
    {
        if (!TryReserveRange(low, high))
        {
            return false;
        }

        (notdef ? _notdefRanges : _cidRanges).Add(new MappedRange(low, high, cid));
        return true;
    }

    /// <summary>
    ///     Adds a mapping from one code to Unicode text (<c>bfchar</c>); a code mapped before keeps its first text.
    /// </summary>
    /// <param name="code">The code value.</param>
    /// <param name="text">
    ///     The text; an empty text is kept as an explicit mapping to no text, and a text longer than
    ///     <see cref="MaxUnicodeLength"/> is cut to that length with a warning.
    /// </param>
    /// <returns><see langword="true"/> when kept; <see langword="false"/> when the mapping limit is reached.</returns>
    public bool AddUnicodeChar(int code, string text)
    {
        if (!TryReserve(1))
        {
            return false;
        }

        _unicodeChars.TryAdd(code, LimitUnicode(text, unchecked((uint)code)));
        return true;
    }

    /// <summary>
    ///     Adds a mapping from a range of codes to Unicode text incremented across the range (<c>bfrange</c> with
    ///     a string destination).
    /// </summary>
    /// <param name="low">The first code of the range.</param>
    /// <param name="high">The last code of the range; not below <paramref name="low"/>.</param>
    /// <param name="start">
    ///     The text of the first code; an empty text is kept as an explicit mapping of every code of the range to no
    ///     text, and a text longer than <see cref="MaxUnicodeLength"/> is cut to that length with a warning.
    /// </param>
    /// <returns><see langword="true"/> when kept; <see langword="false"/> when the range is too large or the limit is reached.</returns>
    public bool AddUnicodeRange(uint low, uint high, string start)
    {
        if (!TryReserveRange(low, high))
        {
            return false;
        }

        _unicodeRanges.Add(new UnicodeRange(low, high, LimitUnicode(start, low)));
        return true;
    }

    /// <summary>
    ///     Cuts a mapping's text to <see cref="MaxUnicodeLength"/> UTF-16 code units, without splitting a surrogate
    ///     pair, recording a warning when it is cut.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="code">The (first) code mapped, for the warning.</param>
    /// <returns>The text, or its first part.</returns>
    private string LimitUnicode(string text, uint code)
    {
        if (text.Length <= MaxUnicodeLength)
        {
            return text;
        }

        AddWarning(string.Create(
            CultureInfo.InvariantCulture,
            $"The Unicode text of code {code:X} is {text.Length} UTF-16 code units long; only the first {MaxUnicodeLength} are kept."));
        var length = char.IsHighSurrogate(text[MaxUnicodeLength - 1]) ? MaxUnicodeLength - 1 : MaxUnicodeLength;
        return text[..length];
    }

    /// <summary>
    ///     Converts big-endian code bytes into the code value.
    /// </summary>
    /// <param name="bytes">The code bytes; at most four.</param>
    /// <returns>The code value; four-byte codes above 0x7FFFFFFF wrap to negative values.</returns>
    public static int CodeValue(ReadOnlySpan<byte> bytes)
    {
        var value = 0u;
        foreach (var b in bytes)
        {
            value = (value << 8) | b;
        }

        return unchecked((int)value);
    }

    /// <summary>
    ///     Decodes the destination bytes of a <c>bfchar</c> or <c>bfrange</c> mapping into text.
    /// </summary>
    /// <remarks>
    ///     Destinations are UTF-16BE (ISO 32000-2 §9.10.3), so one destination can hold a supplementary character
    ///     as a surrogate pair or several characters such as a ligature's letters. A single byte, which some
    ///     producers write for ASCII text, is taken as that character; the last byte of any other odd-length
    ///     destination is ignored. Unpaired surrogates become U+FFFD.
    /// </remarks>
    /// <param name="bytes">The destination bytes.</param>
    /// <returns>The text; empty for an empty destination.</returns>
    public static string DecodeDestination(ReadOnlySpan<byte> bytes) =>
        bytes.Length == 1
            ? ((char)bytes[0]).ToString()
            : Encoding.BigEndianUnicode.GetString(bytes[..(bytes.Length & ~1)]);

    /// <summary>
    ///     Adds an offset to the last character of a range destination.
    /// </summary>
    /// <param name="start">The destination of the range's first code.</param>
    /// <param name="offset">The code's offset within the range.</param>
    /// <returns>
    ///     The incremented text, or null when the result is not a Unicode scalar value or would be longer than
    ///     <see cref="MaxUnicodeLength"/> (a last character incremented into a surrogate pair).
    /// </returns>
    private static string? Increment(string start, long offset)
    {
        // Find the last character (a surrogate pair counts as one) and add the offset to its scalar value
        var lastIndex = start.Length > 1 && char.IsLowSurrogate(start[^1]) && char.IsHighSurrogate(start[^2])
            ? start.Length - 2
            : start.Length - 1;
        var value = char.ConvertToUtf32(start, lastIndex) + offset;
        var length = lastIndex + (value > 0xFFFF ? 2 : 1);
        return value <= 0x10FFFF && Rune.IsValid((int)value) && length <= MaxUnicodeLength
            ? string.Concat(start.AsSpan(0, lastIndex), new Rune((int)value).ToString())
            : null;
    }

    /// <summary>
    ///     Finds the first range that contains a code.
    /// </summary>
    /// <param name="ranges">The ranges, in the order read.</param>
    /// <param name="index">The lazily built index of <paramref name="ranges"/>.</param>
    /// <param name="code">The code value.</param>
    /// <param name="range">The range found; default when none.</param>
    /// <returns><see langword="true"/> when a range contains the code.</returns>
    private static bool TryFindRange(List<MappedRange> ranges, ref RangeIndex? index, int code, out MappedRange range)
    {
        var found = FindRange(ranges, ref index, code);
        range = found >= 0 ? ranges[found] : default;
        return found >= 0;
    }

    /// <summary>
    ///     Finds the position of the first range that contains a code.
    /// </summary>
    /// <remarks>
    ///     Predefined CJK CMaps have tens of thousands of ranges that are looked up once per glyph, so a CMap with
    ///     many ranges searches a sorted index instead of scanning the list. The index is only used when the ranges
    ///     do not overlap, which makes the range that contains a code unique and so the same one a scan finds first;
    ///     otherwise, and for short lists, the list is scanned in order. The index is built on the first lookup of a
    ///     CMap whose loading is complete; concurrent first lookups build it once under a lock and publish it
    ///     atomically.
    /// </remarks>
    /// <param name="ranges">The ranges, in the order read.</param>
    /// <param name="index">The lazily built index of <paramref name="ranges"/>.</param>
    /// <param name="code">The code value.</param>
    /// <returns>The position in <paramref name="ranges"/>, or -1 when no range contains the code.</returns>
    private static int FindRange<T>(List<T> ranges, ref RangeIndex? index, int code)
        where T : struct, IRange
    {
        if (ranges.Count < RangeIndex.MinimumRanges)
        {
            return ranges.FindIndex(candidate => candidate.Contains(code));
        }

        // Build the index on first use, and again when ranges were added since (only while loading); concurrent first
        // lookups build it once under a lock and publish it with a release write, so a reader sees a complete index
        var current = Volatile.Read(ref index);
        if (current is null || current.Count != ranges.Count)
        {
            lock (ranges)
            {
                current = Volatile.Read(ref index);
                if (current is null || current.Count != ranges.Count)
                {
                    current = RangeIndex.Build(ranges);
                    Volatile.Write(ref index, current);
                }
            }
        }

        if (!current.IsSorted)
        {
            return ranges.FindIndex(candidate => candidate.Contains(code));
        }

        // Binary search for the last range starting at or below the code
        var value = (uint)code;
        var lows = current.Lows;
        int low = 0, high = lows.Length - 1, last = -1;
        while (low <= high)
        {
            var middle = low + ((high - low) / 2);
            if (lows[middle] <= value)
            {
                last = middle;
                low = middle + 1;
            }
            else
            {
                high = middle - 1;
            }
        }

        if (last < 0)
        {
            return -1;
        }

        var position = current.Order[last];
        return value <= ranges[position].High ? position : -1;
    }

    /// <summary>
    ///     Looks a code up in this CMap's own CID mappings (not its parent's).
    /// </summary>
    /// <param name="code">The code value.</param>
    /// <param name="cid">The CID found; 0 when none.</param>
    /// <returns><see langword="true"/> when the CMap maps the code.</returns>
    private bool TryGetMappedCid(int code, out int cid)
    {
        if (IsIdentity)
        {
            cid = code;
            return code is >= 0 and <= 0xFFFF;
        }

        if (_cidChars.TryGetValue(code, out cid))
        {
            return true;
        }

        if (TryFindRange(_cidRanges, ref _cidIndex, code, out var range))
        {
            cid = (int)Math.Min(int.MaxValue, range.Start + ((long)(uint)code - range.Low));
            return true;
        }

        cid = 0;
        return false;
    }

    /// <summary>
    ///     Reserves room for a number of mappings within <see cref="MaxMappings"/>.
    /// </summary>
    /// <param name="count">The number of mappings.</param>
    /// <returns><see langword="true"/> when there is room.</returns>
    private bool TryReserve(long count)
    {
        if (MappingCount + count > MaxMappings)
        {
            return false;
        }

        MappingCount += (int)count;
        return true;
    }

    /// <summary>
    ///     Reserves room for the codes of a range, refusing ranges larger than <see cref="MaxRangeSpan"/>.
    /// </summary>
    /// <param name="low">The first code.</param>
    /// <param name="high">The last code.</param>
    /// <returns><see langword="true"/> when the range is accepted.</returns>
    private bool TryReserveRange(uint low, uint high)
    {
        var span = (long)high - low + 1;
        return span is >= 1 and <= MaxRangeSpan && TryReserve(span);
    }

    /// <summary>
    ///     A range of codes, as far as the range index needs to know it.
    /// </summary>
    private interface IRange
    {
        /// <summary>
        ///     Gets the first code, as an unsigned value.
        /// </summary>
        uint Low { get; }

        /// <summary>
        ///     Gets the last code, as an unsigned value.
        /// </summary>
        uint High { get; }

        /// <summary>
        ///     Determines whether the range contains a code.
        /// </summary>
        /// <param name="code">The code value.</param>
        /// <returns><see langword="true"/> when the code lies in the range.</returns>
        bool Contains(int code) => (uint)code >= Low && (uint)code <= High;
    }

    /// <summary>
    ///     The ranges of a list sorted by first code, for a binary search.
    /// </summary>
    private sealed class RangeIndex
    {
        /// <summary>
        ///     The number of ranges below which a scan is as fast as a search and no index is built.
        /// </summary>
        public const int MinimumRanges = 32;

        /// <summary>
        ///     Gets the number of ranges the index was built from.
        /// </summary>
        public int Count { get; private init; }

        /// <summary>
        ///     Gets a value indicating whether the ranges do not overlap, so that the index may be searched.
        /// </summary>
        public bool IsSorted { get; private init; }

        /// <summary>
        ///     Gets the first code of each range in ascending order.
        /// </summary>
        public uint[] Lows { get; private init; } = [];

        /// <summary>
        ///     Gets the position in the list of each range in ascending order.
        /// </summary>
        public int[] Order { get; private init; } = [];

        /// <summary>
        ///     Builds the index of a list of ranges.
        /// </summary>
        /// <param name="ranges">The ranges.</param>
        /// <returns>The index; marked as not sorted when two ranges overlap.</returns>
        public static RangeIndex Build<T>(List<T> ranges)
            where T : struct, IRange
        {
            var order = new int[ranges.Count];
            var lows = new uint[ranges.Count];
            for (var i = 0; i < order.Length; i++)
            {
                order[i] = i;
                lows[i] = ranges[i].Low;
            }

            // Ties by position keep the order read, which matters only when the ranges overlap
            Array.Sort(lows, order);
            var sorted = true;
            for (var i = 1; i < order.Length && sorted; i++)
            {
                sorted = ranges[order[i - 1]].High < lows[i];
            }

            return new RangeIndex { Count = ranges.Count, IsSorted = sorted, Lows = lows, Order = order };
        }
    }

    /// <summary>
    ///     A range of codes mapped to a CID.
    /// </summary>
    /// <param name="Low">The first code, as an unsigned value.</param>
    /// <param name="High">The last code, as an unsigned value.</param>
    /// <param name="Start">The CID of the first code.</param>
    private readonly record struct MappedRange(uint Low, uint High, int Start) : IRange
    { }

    /// <summary>
    ///     A range of codes mapped to incremented Unicode text.
    /// </summary>
    /// <param name="Low">The first code, as an unsigned value.</param>
    /// <param name="High">The last code, as an unsigned value.</param>
    /// <param name="Start">The text of the first code.</param>
    private readonly record struct UnicodeRange(uint Low, uint High, string Start) : IRange
    { }
}
