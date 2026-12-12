using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Parsing;

namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     Reads the CMaps embedded in documents: Type 0 font encodings and ToUnicode maps.
/// </summary>
/// <remarks>
///     <para>
///         A CMap is a PostScript program (Adobe Technical Note #5014, ISO 32000-2 §9.7.5 and §9.10.3), but the data
///         that matters is in a few fixed operator blocks, so the parser reads the CMap's tokens with the PDF
///         <see cref="Lexer"/> and interprets only these: <c>begincodespacerange</c>, <c>begincidchar</c>,
///         <c>begincidrange</c>, <c>beginnotdefchar</c>, <c>beginnotdefrange</c>, <c>beginbfchar</c>, and
///         <c>beginbfrange</c> blocks, the <c>usecmap</c> operator, and the <c>/CMapName</c> and <c>/WMode</c>
///         definitions. All other PostScript (<c>/CIDInit /ProcSet findresource begin</c>, <c>dict</c>,
///         <c>defineresource</c>, and so on) is skipped.
///     </para>
///     <para>
///         <c>bfchar</c> destinations are UTF-16BE strings (one or more characters, including surrogate pairs and
///         ligature letters) or glyph names; <c>bfrange</c> destinations are a string incremented across the range
///         or an array of strings, one per code. The block counts are not trusted: a block runs to its
///         <c>end…</c> keyword, or to the next other keyword. Each entry is read as soon as its operands are, and
///         only those operands are kept, so a block of any length is read in constant memory; once the CMap is full,
///         the rest of a block is read and dropped.
///     </para>
///     <para>
///         The parser never throws for malformed CMap data: lexical errors skip one byte (an unterminated literal
///         string ends the CMap), entries of the wrong types, codes longer than four bytes, reversed or overlong
///         ranges, and mappings beyond the limits of <see cref="CMap"/> are skipped, and each defect is recorded in
///         the CMap's warnings. Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class CMapParser
{
    /// <summary>
    ///     The warning recorded when the CMap reaches its limits and the rest of its mappings are dropped.
    /// </summary>
    private const string TooManyMappingsWarning = "The CMap holds too many mappings; the remaining ones are ignored.";

    /// <summary>
    ///     The largest number of elements read from one destination array.
    /// </summary>
    private const int MaxArrayElements = CMap.MaxRangeSpan;

    /// <summary>
    ///     Parses CMap data.
    /// </summary>
    /// <param name="data">The decoded CMap stream data.</param>
    /// <returns>The CMap; never null, possibly without mappings, with any defects in its warnings.</returns>
    public static CMap Parse(ReadOnlyMemory<byte> data)
    {
        var cmap = new CMap();
        var lexer = new Lexer(data);
        Operand previous = default;
        Operand beforePrevious = default;

        // Read tokens until the end; keywords start blocks or complete definitions, other tokens are operands
        while (TryNextToken(lexer, cmap, out var token))
        {
            if (token.Kind != TokenKind.Keyword)
            {
                beforePrevious = previous;
                previous = ReadOperand(lexer, token, cmap);
                continue;
            }

            HandleKeyword(lexer, cmap, token.Text!, beforePrevious, previous);
            beforePrevious = default;
            previous = default;
        }

        return cmap;
    }

    /// <summary>
    ///     Interprets one keyword outside a block.
    /// </summary>
    /// <param name="lexer">The lexer, positioned after the keyword.</param>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="keyword">The keyword.</param>
    /// <param name="beforePrevious">The operand before <paramref name="previous"/>.</param>
    /// <param name="previous">The operand just before the keyword.</param>
    private static void HandleKeyword(Lexer lexer, CMap cmap, string keyword, Operand beforePrevious, Operand previous)
    {
        switch (keyword)
        {
            case "begincodespacerange":
                ReadBlock(lexer, cmap, "endcodespacerange", 2, ReadCodespaceRange, "codespace range");
                break;

            case "begincidchar":
                ReadBlock(lexer, cmap, "endcidchar", 2, static (c, o) => ReadCidChar(c, o, notdef: false), "CID mapping");
                break;

            case "begincidrange":
                ReadBlock(lexer, cmap, "endcidrange", 3, static (c, o) => ReadCidRange(c, o, notdef: false), "CID range");
                break;

            case "beginnotdefchar":
                ReadBlock(lexer, cmap, "endnotdefchar", 2, static (c, o) => ReadCidChar(c, o, notdef: true), "CID mapping");
                break;

            case "beginnotdefrange":
                ReadBlock(lexer, cmap, "endnotdefrange", 3, static (c, o) => ReadCidRange(c, o, notdef: true), "CID range");
                break;

            case "beginbfchar":
                ReadBlock(lexer, cmap, "endbfchar", 2, ReadBfChar, "bfchar mapping");
                break;

            case "beginbfrange":
                ReadBlock(lexer, cmap, "endbfrange", 3, ReadBfRange, "bfrange mapping");
                break;

            case "usecmap" when previous.Kind == OperandKind.Name:
                cmap.UseCMapName = previous.Name;
                break;

            case "def":
                ReadDefinition(cmap, beforePrevious, previous);
                break;

            default:
                // PostScript resource handling and dictionary operators carry no mapping data
                break;
        }
    }

    /// <summary>
    ///     Interprets a <c>def</c> of the CMap's name or writing mode.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="key">The operand naming the definition.</param>
    /// <param name="value">The defined value.</param>
    private static void ReadDefinition(CMap cmap, Operand key, Operand value)
    {
        if (key.Kind != OperandKind.Name)
        {
            return;
        }

        if (key.Name == "WMode" && value.Kind == OperandKind.Integer)
        {
            cmap.SetWritingMode((int)Math.Clamp(value.Integer, int.MinValue, int.MaxValue));
        }
        else if (key.Name == "CMapName" && value.Kind == OperandKind.Name)
        {
            cmap.Name = value.Name;
        }
    }

    /// <summary>
    ///     Reads a block up to its end keyword, reading each entry as soon as its operands are read.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         Only the operands of the entry being read are kept (at most <paramref name="arity"/>), so a block of any
    ///         length is read in constant memory. When an entry is malformed, the reader skips one operand (or two) and
    ///         tries again from the next, so a well-formed entry after damage is still found. Once the CMap holds
    ///         <see cref="CMap.MaxMappings"/> mappings, the rest of the block is read to its end keyword and dropped.
    ///     </para>
    ///     <para>
    ///         A different keyword also ends the block (with a warning), because the block is then malformed and the
    ///         keyword more likely starts the next construct than belongs to this one; that keyword is consumed.
    ///         Operands left over at the end that do not form a complete entry are reported.
    ///     </para>
    /// </remarks>
    /// <param name="lexer">The lexer, positioned after the block's begin keyword.</param>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="endKeyword">The keyword that ends the block.</param>
    /// <param name="arity">The number of operands of one entry: 2 or 3.</param>
    /// <param name="readEntry">Reads one entry from the first <paramref name="arity"/> operands.</param>
    /// <param name="entry">The name of the block's entries, for the message about left-over operands.</param>
    private static void ReadBlock(Lexer lexer, CMap cmap, string endKeyword, int arity, EntryReader readEntry, string entry)
    {
        var operands = new Operand[arity];
        var count = 0;
        var full = false;
        while (TryNextToken(lexer, cmap, out var token))
        {
            if (token.Kind == TokenKind.Keyword)
            {
                if (token.Text != endKeyword)
                {
                    cmap.AddWarning($"The keyword {token.Text} ended a block that {endKeyword} should end.");
                }

                WarnLeftOver(cmap, full ? 0 : count, entry);
                return;
            }

            // Every operand is read, so that the lexer reaches the end keyword, but a full CMap keeps none
            var operand = ReadOperand(lexer, token, cmap);
            if (full)
            {
                continue;
            }

            operands[count++] = operand;
            if (count < arity)
            {
                continue;
            }

            // Read the entry, then keep the operands it did not use for the next one
            full = ReadCompleteEntry(cmap, operands, ref count, arity, readEntry);
        }

        cmap.AddWarning($"The CMap ended inside a block that {endKeyword} should end.");
        WarnLeftOver(cmap, full ? 0 : count, entry);
    }

    /// <summary>
    ///     Reads one entry from a full set of operands and moves the operands it did not use to the front.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The operands of the block; the first <paramref name="arity"/> hold the entry.</param>
    /// <param name="count">Receives the number of operands kept for the next entry.</param>
    /// <param name="arity">The number of operands of one entry: 2 or 3.</param>
    /// <param name="readEntry">Reads one entry from the first <paramref name="arity"/> operands.</param>
    /// <returns><see langword="true"/> when the CMap is full and the rest of the block is to be dropped.</returns>
    private static bool ReadCompleteEntry(CMap cmap, Operand[] operands, ref int count, int arity, EntryReader readEntry)
    {
        var used = readEntry(cmap, operands);
        if (used == 0)
        {
            count = 0;
            return true;
        }

        count = arity - used;
        for (var index = 0; index < count; index++)
        {
            operands[index] = operands[index + used];
        }

        return false;
    }

    /// <summary>
    ///     Reads one codespace range of a <c>begincodespacerange</c> block.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The operands: a low and a high code.</param>
    /// <returns>The number of operands used, or 0 when the CMap is full.</returns>
    private static int ReadCodespaceRange(CMap cmap, ReadOnlySpan<Operand> operands)
    {
        if (!TryGetRange(operands[0], operands[1], out var low, out var high, out var length))
        {
            cmap.AddWarning("A codespace range is not two codes of the same length, from one to four bytes.");
            return 1;
        }

        if (!cmap.AddCodespaceRange(new CodespaceRange(length, low, high)))
        {
            cmap.AddWarning(TooManyMappingsWarning);
            return 0;
        }

        return 2;
    }

    /// <summary>
    ///     Reads one mapping of a <c>begincidchar</c> or <c>beginnotdefchar</c> block.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The operands: a code and a CID.</param>
    /// <param name="notdef">Whether the block maps codes to notdef CIDs.</param>
    /// <returns>The number of operands used, or 0 when the CMap is full.</returns>
    private static int ReadCidChar(CMap cmap, ReadOnlySpan<Operand> operands, bool notdef)
    {
        var code = operands[0];
        var cid = operands[1];
        if (!IsCode(code) || !IsCid(cid))
        {
            cmap.AddWarning("A CID mapping is not a code of one to four bytes and a CID.");
            return 1;
        }

        var value = (uint)CMap.CodeValue(code.Bytes);
        var added = notdef
            ? cmap.AddCidRange(value, value, (int)cid.Integer, notdef: true)
            : cmap.AddCidChar((int)value, (int)cid.Integer);
        if (!added)
        {
            cmap.AddWarning(TooManyMappingsWarning);
            return 0;
        }

        return 2;
    }

    /// <summary>
    ///     Reads one mapping of a <c>begincidrange</c> or <c>beginnotdefrange</c> block.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The operands: a low code, a high code, and a CID.</param>
    /// <param name="notdef">Whether the block maps codes to notdef CIDs.</param>
    /// <returns>The number of operands used, or 0 when the CMap is full.</returns>
    private static int ReadCidRange(CMap cmap, ReadOnlySpan<Operand> operands, bool notdef)
    {
        if (!TryGetRange(operands[0], operands[1], out var low, out var high, out _) || !IsCid(operands[2]))
        {
            cmap.AddWarning("A CID range is not two codes of the same length and a CID.");
            return 1;
        }

        if (!cmap.AddCidRange(low, high, (int)operands[2].Integer, notdef) && !ReportRangeRefusal(cmap, low, high))
        {
            return 0;
        }

        return 3;
    }

    /// <summary>
    ///     Reads one mapping of a <c>beginbfchar</c> block.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The operands: a code and a string or glyph name.</param>
    /// <returns>The number of operands used, or 0 when the CMap is full.</returns>
    private static int ReadBfChar(CMap cmap, ReadOnlySpan<Operand> operands)
    {
        var code = operands[0];
        var destination = operands[1];
        var text = destination.Kind switch
        {
            OperandKind.String => CMap.DecodeDestination(destination.Bytes),
            OperandKind.Name => GlyphNames.ToUnicode(destination.Name!, zapfDingbats: false, producerConventions: false),
            _ => null,
        };
        if (!IsCode(code) || text is null)
        {
            // A code with an unknown glyph name is a complete entry; anything else may be out of step
            cmap.AddWarning("A bfchar mapping is not a code and a string or known glyph name.");
            return IsCode(code) && destination.Kind == OperandKind.Name ? 2 : 1;
        }

        if (!cmap.AddUnicodeChar(CMap.CodeValue(code.Bytes), text))
        {
            cmap.AddWarning(TooManyMappingsWarning);
            return 0;
        }

        return 2;
    }

    /// <summary>
    ///     Reads one mapping of a <c>beginbfrange</c> block.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The operands: a low code, a high code, and a string or array.</param>
    /// <returns>The number of operands used, or 0 when the CMap is full.</returns>
    private static int ReadBfRange(CMap cmap, ReadOnlySpan<Operand> operands)
    {
        var destination = operands[2];
        if (!TryGetRange(operands[0], operands[1], out var low, out var high, out _) ||
            destination.Kind is not (OperandKind.String or OperandKind.Array))
        {
            cmap.AddWarning("A bfrange mapping is not two codes of the same length and a string or array.");
            return 1;
        }

        // Arrays are also how CMaps state other things (such as the numbers of /XUID), so the elements that cannot be
        // destinations are reported where an array is used as one
        if (destination is { Kind: OperandKind.Array, Skipped: true })
        {
            cmap.AddWarning("A destination array holds elements that are not strings, or too many; they are ignored.");
        }

        var kept = destination.Kind == OperandKind.String
            ? cmap.AddUnicodeRange(low, high, CMap.DecodeDestination(destination.Bytes))
            : AddArrayRange(cmap, low, high, destination.Items!);
        return kept || ReportRangeRefusal(cmap, low, high) ? 3 : 0;
    }

    /// <summary>
    ///     Adds a <c>bfrange</c> mapping whose destination is an array of strings, one per code.
    /// </summary>
    /// <remarks>
    ///     Codes beyond the end of the array, and array elements beyond the end of the range, are not mapped.
    /// </remarks>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="low">The first code.</param>
    /// <param name="high">The last code.</param>
    /// <param name="items">The destination strings.</param>
    /// <returns><see langword="true"/> when the range was accepted.</returns>
    private static bool AddArrayRange(CMap cmap, uint low, uint high, List<byte[]> items)
    {
        // A reversed or oversized range is refused, so that the caller reports it as for a string destination
        if (high < low || (long)high - low + 1 > CMap.MaxRangeSpan)
        {
            return false;
        }

        var count = (int)Math.Min((long)high - low + 1, items.Count);
        for (var offset = 0; offset < count; offset++)
        {
            if (!cmap.AddUnicodeChar(unchecked((int)(low + (uint)offset)), CMap.DecodeDestination(items[offset])))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    ///     Records why a range was not kept and tells whether reading may continue.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="low">The first code of the range.</param>
    /// <param name="high">The last code of the range.</param>
    /// <returns>
    ///     <see langword="true"/> when the range was too large and the next entries can still be read;
    ///     <see langword="false"/> when the mapping limit is reached.
    /// </returns>
    private static bool ReportRangeRefusal(CMap cmap, uint low, uint high)
    {
        var span = (long)high - low + 1;
        if (span is < 1 or > CMap.MaxRangeSpan)
        {
            cmap.AddWarning(string.Create(
                CultureInfo.InvariantCulture,
                $"A range from {low:X} to {high:X} is reversed or spans more than {CMap.MaxRangeSpan} codes and is ignored."));
            return true;
        }

        cmap.AddWarning(TooManyMappingsWarning);
        return false;
    }

    /// <summary>
    ///     Records the operands left over at the end of a block, which do not form a complete entry.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="count">The number of left-over operands.</param>
    /// <param name="entry">The name of the block's entries, for the message.</param>
    private static void WarnLeftOver(CMap cmap, int count, string entry)
    {
        if (count > 0)
        {
            cmap.AddWarning($"An incomplete {entry} at the end of a block is ignored.");
        }
    }

    /// <summary>
    ///     Reads the low and high codes of a range.
    /// </summary>
    /// <param name="first">The low code operand.</param>
    /// <param name="second">The high code operand.</param>
    /// <param name="low">The low code value.</param>
    /// <param name="high">The high code value.</param>
    /// <param name="length">The byte length of both codes.</param>
    /// <returns><see langword="true"/> when both are codes of the same length.</returns>
    private static bool TryGetRange(Operand first, Operand second, out uint low, out uint high, out int length)
    {
        low = high = 0;
        length = 0;
        if (!IsCode(first) || !IsCode(second) || first.Bytes.Length != second.Bytes.Length)
        {
            return false;
        }

        low = (uint)CMap.CodeValue(first.Bytes);
        high = (uint)CMap.CodeValue(second.Bytes);
        length = first.Bytes.Length;
        return true;
    }

    /// <summary>
    ///     Determines whether an operand is a code: a string of one to four bytes.
    /// </summary>
    /// <param name="operand">The operand.</param>
    /// <returns><see langword="true"/> for a code.</returns>
    private static bool IsCode(Operand operand) => operand.Kind == OperandKind.String && operand.Bytes.Length is >= 1 and <= 4;

    /// <summary>
    ///     Determines whether an operand is a CID: an integer from 0 to 2,147,483,647.
    /// </summary>
    /// <param name="operand">The operand.</param>
    /// <returns><see langword="true"/> for a CID.</returns>
    private static bool IsCid(Operand operand) => operand.Kind == OperandKind.Integer && operand.Integer is >= 0 and <= int.MaxValue;

    /// <summary>
    ///     Reads the next token, skipping over lexical errors.
    /// </summary>
    /// <remarks>
    ///     A lexical error skips the byte where it was found; an unterminated literal string ends the CMap, since
    ///     nothing after it can be read reliably and scanning it again from every later byte would take quadratic time.
    /// </remarks>
    /// <param name="lexer">The lexer.</param>
    /// <param name="cmap">The CMap being built, for warnings.</param>
    /// <param name="token">The token read.</param>
    /// <returns><see langword="false"/> at the end of the data.</returns>
    private static bool TryNextToken(Lexer lexer, CMap cmap, out Token token)
    {
        while (true)
        {
            var start = lexer.Position;
            try
            {
                token = lexer.NextToken();
                return token.Kind != TokenKind.EndOfInput;
            }
            catch (PdfFormatException exception)
            {
                var offset = (int)Math.Clamp(exception.Offset ?? start, start, lexer.Length);
                cmap.AddWarning(string.Create(
                    CultureInfo.InvariantCulture,
                    $"The CMap data is malformed at byte {offset}: {exception.Message}"));
                if (offset >= lexer.Length || lexer.Data.Span[offset] == (byte)'(')
                {
                    token = default;
                    return false;
                }

                lexer.Position = Math.Max(offset, start) + 1;
            }
        }
    }

    /// <summary>
    ///     Converts a token into an operand, reading a whole array for an array start.
    /// </summary>
    /// <param name="lexer">The lexer, positioned after the token.</param>
    /// <param name="token">The token; not a keyword.</param>
    /// <param name="cmap">The CMap being built, for warnings.</param>
    /// <returns>The operand.</returns>
    private static Operand ReadOperand(Lexer lexer, Token token, CMap cmap) => token.Kind switch
    {
        TokenKind.HexString or TokenKind.LiteralString => new Operand(OperandKind.String, token.Bytes!, 0, null, null),
        TokenKind.Integer => new Operand(OperandKind.Integer, [], token.IntegerValue, null, null),
        TokenKind.Name => new Operand(OperandKind.Name, [], 0, Encoding.Latin1.GetString(token.Bytes!), null),
        TokenKind.ArrayStart => ReadArray(lexer, cmap),
        _ => default,
    };

    /// <summary>
    ///     Reads the strings of an array operand up to its closing bracket.
    /// </summary>
    /// <remarks>
    ///     Only strings are kept; other elements (including nested arrays, which ISO 32000-2 does not allow in a
    ///     <c>bfrange</c> destination) are skipped, and the operand records that, so that the use as a destination
    ///     can warn (a CMap's <c>/XUID</c> array of numbers is not a destination). A keyword ends the array early and is consumed.
    /// </remarks>
    /// <param name="lexer">The lexer, positioned after the opening bracket.</param>
    /// <param name="cmap">The CMap being built, for warnings.</param>
    /// <returns>The array operand.</returns>
    private static Operand ReadArray(Lexer lexer, CMap cmap)
    {
        var items = new List<byte[]>();
        var skipped = false;
        while (TryNextToken(lexer, cmap, out var token) && token.Kind is not (TokenKind.ArrayEnd or TokenKind.Keyword))
        {
            if (token.Kind is TokenKind.HexString or TokenKind.LiteralString && items.Count < MaxArrayElements)
            {
                items.Add(token.Bytes!);
            }
            else
            {
                skipped = true;
            }
        }

        return new Operand(OperandKind.Array, [], 0, null, items, skipped);
    }

    /// <summary>
    ///     Reads one entry of a block from its first operands.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The operands read, as many as one entry has.</param>
    /// <returns>
    ///     The number of operands used: all for an entry read, fewer for a malformed entry (the rest are tried as the
    ///     start of the next entry), or 0 when the CMap holds no more mappings.
    /// </returns>
    private delegate int EntryReader(CMap cmap, ReadOnlySpan<Operand> operands);

    /// <summary>
    ///     The kind of a CMap operand.
    /// </summary>
    private enum OperandKind
    {
        /// <summary>No operand, or one the parser does not use (such as a real number or dictionary delimiter).</summary>
        None,

        /// <summary>A literal or hexadecimal string.</summary>
        String,

        /// <summary>An integer.</summary>
        Integer,

        /// <summary>A name.</summary>
        Name,

        /// <summary>An array of strings.</summary>
        Array,
    }

    /// <summary>
    ///     One operand read from a CMap.
    /// </summary>
    /// <param name="Kind">The kind of operand.</param>
    /// <param name="Bytes">The string bytes, for a string.</param>
    /// <param name="Integer">The value, for an integer.</param>
    /// <param name="Name">The name text, for a name.</param>
    /// <param name="Items">The string elements, for an array.</param>
    /// <param name="Skipped">Whether an array held elements that were not kept (not strings, or too many).</param>
    private readonly record struct Operand(OperandKind Kind, byte[] Bytes, long Integer, string? Name, List<byte[]>? Items, bool Skipped = false);
}
