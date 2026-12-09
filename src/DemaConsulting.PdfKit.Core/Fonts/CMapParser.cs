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
///         <c>end…</c> keyword, or to the next other keyword.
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
                ReadCodespaceRanges(cmap, ReadBlock(lexer, cmap, "endcodespacerange"));
                break;

            case "begincidchar":
                ReadCidChars(cmap, ReadBlock(lexer, cmap, "endcidchar"), notdef: false);
                break;

            case "begincidrange":
                ReadCidRanges(cmap, ReadBlock(lexer, cmap, "endcidrange"), notdef: false);
                break;

            case "beginnotdefchar":
                ReadCidChars(cmap, ReadBlock(lexer, cmap, "endnotdefchar"), notdef: true);
                break;

            case "beginnotdefrange":
                ReadCidRanges(cmap, ReadBlock(lexer, cmap, "endnotdefrange"), notdef: true);
                break;

            case "beginbfchar":
                ReadBfChars(cmap, ReadBlock(lexer, cmap, "endbfchar"));
                break;

            case "beginbfrange":
                ReadBfRanges(cmap, ReadBlock(lexer, cmap, "endbfrange"));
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
    ///     Reads the operands of a block up to its end keyword.
    /// </summary>
    /// <remarks>
    ///     A different keyword also ends the block (with a warning), because the block is then malformed and the
    ///     keyword more likely starts the next construct than belongs to this one; that keyword is consumed.
    /// </remarks>
    /// <param name="lexer">The lexer, positioned after the block's begin keyword.</param>
    /// <param name="cmap">The CMap being built, for warnings.</param>
    /// <param name="endKeyword">The keyword that ends the block.</param>
    /// <returns>The block's operands, in order.</returns>
    private static List<Operand> ReadBlock(Lexer lexer, CMap cmap, string endKeyword)
    {
        var operands = new List<Operand>();
        while (TryNextToken(lexer, cmap, out var token))
        {
            if (token.Kind == TokenKind.Keyword)
            {
                if (token.Text != endKeyword)
                {
                    cmap.AddWarning($"The keyword {token.Text} ended a block that {endKeyword} should end.");
                }

                return operands;
            }

            operands.Add(ReadOperand(lexer, token, cmap));
        }

        cmap.AddWarning($"The CMap ended inside a block that {endKeyword} should end.");
        return operands;
    }

    /// <summary>
    ///     Reads the codespace ranges of a <c>begincodespacerange</c> block.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The block's operands: pairs of low and high codes.</param>
    private static void ReadCodespaceRanges(CMap cmap, List<Operand> operands)
    {
        var index = 0;
        while (index + 1 < operands.Count)
        {
            if (!TryGetRange(operands[index], operands[index + 1], out var low, out var high, out var length))
            {
                cmap.AddWarning("A codespace range is not two codes of the same length, from one to four bytes.");
                index++;
                continue;
            }

            if (!cmap.AddCodespaceRange(new CodespaceRange(length, low, high)))
            {
                cmap.AddWarning("The CMap holds too many mappings; the remaining ones are ignored.");
                return;
            }

            index += 2;
        }

        WarnLeftOver(cmap, operands.Count - index, "codespace range");
    }

    /// <summary>
    ///     Reads the mappings of a <c>begincidchar</c> or <c>beginnotdefchar</c> block.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The block's operands: pairs of a code and a CID.</param>
    /// <param name="notdef">Whether the block maps codes to notdef CIDs.</param>
    private static void ReadCidChars(CMap cmap, List<Operand> operands, bool notdef)
    {
        var index = 0;
        while (index + 1 < operands.Count)
        {
            var code = operands[index];
            var cid = operands[index + 1];
            if (!IsCode(code) || !IsCid(cid))
            {
                cmap.AddWarning("A CID mapping is not a code of one to four bytes and a CID.");
                index++;
                continue;
            }

            var value = (uint)CMap.CodeValue(code.Bytes);
            var added = notdef
                ? cmap.AddCidRange(value, value, (int)cid.Integer, notdef: true)
                : cmap.AddCidChar((int)value, (int)cid.Integer);
            if (!added)
            {
                cmap.AddWarning("The CMap holds too many mappings; the remaining ones are ignored.");
                return;
            }

            index += 2;
        }

        WarnLeftOver(cmap, operands.Count - index, "CID mapping");
    }

    /// <summary>
    ///     Reads the mappings of a <c>begincidrange</c> or <c>beginnotdefrange</c> block.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The block's operands: triples of a low code, a high code, and a CID.</param>
    /// <param name="notdef">Whether the block maps codes to notdef CIDs.</param>
    private static void ReadCidRanges(CMap cmap, List<Operand> operands, bool notdef)
    {
        var index = 0;
        while (index + 2 < operands.Count)
        {
            if (!TryGetRange(operands[index], operands[index + 1], out var low, out var high, out _) ||
                !IsCid(operands[index + 2]))
            {
                cmap.AddWarning("A CID range is not two codes of the same length and a CID.");
                index++;
                continue;
            }

            if (!cmap.AddCidRange(low, high, (int)operands[index + 2].Integer, notdef) &&
                !ReportRangeRefusal(cmap, low, high))
            {
                return;
            }

            index += 3;
        }

        WarnLeftOver(cmap, operands.Count - index, "CID range");
    }

    /// <summary>
    ///     Reads the mappings of a <c>beginbfchar</c> block.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The block's operands: pairs of a code and a string or glyph name.</param>
    private static void ReadBfChars(CMap cmap, List<Operand> operands)
    {
        var index = 0;
        while (index + 1 < operands.Count)
        {
            var code = operands[index];
            var destination = operands[index + 1];
            var text = destination.Kind switch
            {
                OperandKind.String => CMap.DecodeDestination(destination.Bytes),
                OperandKind.Name => GlyphNames.ToUnicode(destination.Name!, zapfDingbats: false, producerConventions: false),
                _ => null,
            };
            if (!IsCode(code) || text is null)
            {
                cmap.AddWarning("A bfchar mapping is not a code and a string or known glyph name.");
                index += IsCode(code) && destination.Kind == OperandKind.Name ? 2 : 1;
                continue;
            }

            if (!cmap.AddUnicodeChar(CMap.CodeValue(code.Bytes), text))
            {
                cmap.AddWarning("The CMap holds too many mappings; the remaining ones are ignored.");
                return;
            }

            index += 2;
        }

        WarnLeftOver(cmap, operands.Count - index, "bfchar mapping");
    }

    /// <summary>
    ///     Reads the mappings of a <c>beginbfrange</c> block.
    /// </summary>
    /// <param name="cmap">The CMap being built.</param>
    /// <param name="operands">The block's operands: triples of a low code, a high code, and a string or array.</param>
    private static void ReadBfRanges(CMap cmap, List<Operand> operands)
    {
        var index = 0;
        while (index + 2 < operands.Count)
        {
            var destination = operands[index + 2];
            if (!TryGetRange(operands[index], operands[index + 1], out var low, out var high, out _) ||
                destination.Kind is not (OperandKind.String or OperandKind.Array))
            {
                cmap.AddWarning("A bfrange mapping is not two codes of the same length and a string or array.");
                index++;
                continue;
            }

            var kept = destination.Kind == OperandKind.String
                ? cmap.AddUnicodeRange(low, high, CMap.DecodeDestination(destination.Bytes))
                : AddArrayRange(cmap, low, high, destination.Items!);
            if (!kept && !ReportRangeRefusal(cmap, low, high))
            {
                return;
            }

            index += 3;
        }

        WarnLeftOver(cmap, operands.Count - index, "bfrange mapping");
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

        cmap.AddWarning("The CMap holds too many mappings; the remaining ones are ignored.");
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
    ///     <c>bfrange</c> destination) are skipped with a warning. A keyword ends the array early and is consumed.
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

        if (skipped)
        {
            cmap.AddWarning("A destination array holds elements that are not strings, or too many; they are ignored.");
        }

        return new Operand(OperandKind.Array, [], 0, null, items);
    }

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
    private readonly record struct Operand(OperandKind Kind, byte[] Bytes, long Integer, string? Name, List<byte[]>? Items);
}
