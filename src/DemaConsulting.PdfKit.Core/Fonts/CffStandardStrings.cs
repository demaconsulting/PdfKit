namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The 391 standard strings of the Compact Font Format: the glyph names and font-naming words that every CFF font
///     program shares, numbered by string ID (SID) 0 to 390.
/// </summary>
/// <remarks>
///     <para>
///         A CFF program names its glyphs and fonts by SID (Adobe Technical Note #5176, The Compact Font Format
///         Specification, section 10 and Appendix A): SIDs 0 to 390 are these standard strings, and higher SIDs
///         index the program's own String INDEX at SID − 391. The charset of a CFF program gives each glyph's SID,
///         so these names are what lets a decoded font find a glyph by the name its encoding gives a code.
///     </para>
///     <para>
///         Ported from the <c>StandardStrings</c> table of the CanvasNet <c>CffTable</c> (DEMA Consulting, MIT
///         license), itself transcribed from Appendix A of Adobe Technical Note #5176. The table is data only:
///         <see cref="Names"/> lists the strings in SID order, separated by single spaces, and
///         <see cref="Get"/> splits them once on first use. Immutable and thread-safe.
///     </para>
/// </remarks>
internal static class CffStandardStrings
{
    /// <summary>
    ///     The number of standard strings; SIDs from this value upward index the program's own String INDEX.
    /// </summary>
    public const int Count = 391;

    /// <summary>
    ///     The standard strings in SID order, from SID 0 (<c>.notdef</c>) to SID 390 (<c>Semibold</c>), separated by
    ///     single spaces.
    /// </summary>
    public const string Names =
        ".notdef space exclam quotedbl numbersign dollar percent ampersand quoteright parenleft parenright " +
        "asterisk plus comma hyphen period slash zero one two three four five six seven eight nine colon " +
        "semicolon less equal greater question at A B C D E F G H I J K L M N O P Q R S T U V W X Y Z " +
        "bracketleft backslash bracketright asciicircum underscore quoteleft a b c d e f g h i j k l m n o p " +
        "q r s t u v w x y z braceleft bar braceright asciitilde exclamdown cent sterling fraction yen " +
        "florin section currency quotesingle quotedblleft guillemotleft guilsinglleft guilsinglright fi fl " +
        "endash dagger daggerdbl periodcentered paragraph bullet quotesinglbase quotedblbase quotedblright " +
        "guillemotright ellipsis perthousand questiondown grave acute circumflex tilde macron breve " +
        "dotaccent dieresis ring cedilla hungarumlaut ogonek caron emdash AE ordfeminine Lslash Oslash OE " +
        "ordmasculine ae dotlessi lslash oslash oe germandbls onesuperior logicalnot mu trademark Eth " +
        "onehalf plusminus Thorn onequarter divide brokenbar degree thorn threequarters twosuperior " +
        "registered minus eth multiply threesuperior copyright Aacute Acircumflex Adieresis Agrave Aring " +
        "Atilde Ccedilla Eacute Ecircumflex Edieresis Egrave Iacute Icircumflex Idieresis Igrave Ntilde " +
        "Oacute Ocircumflex Odieresis Ograve Otilde Scaron Uacute Ucircumflex Udieresis Ugrave Yacute " +
        "Ydieresis Zcaron aacute acircumflex adieresis agrave aring atilde ccedilla eacute ecircumflex " +
        "edieresis egrave iacute icircumflex idieresis igrave ntilde oacute ocircumflex odieresis ograve " +
        "otilde scaron uacute ucircumflex udieresis ugrave yacute ydieresis zcaron exclamsmall " +
        "Hungarumlautsmall dollaroldstyle dollarsuperior ampersandsmall Acutesmall parenleftsuperior " +
        "parenrightsuperior twodotenleader onedotenleader zerooldstyle oneoldstyle twooldstyle threeoldstyle " +
        "fouroldstyle fiveoldstyle sixoldstyle sevenoldstyle eightoldstyle nineoldstyle commasuperior " +
        "threequartersemdash periodsuperior questionsmall asuperior bsuperior centsuperior dsuperior " +
        "esuperior isuperior lsuperior msuperior nsuperior osuperior rsuperior ssuperior tsuperior ff ffi " +
        "ffl parenleftinferior parenrightinferior Circumflexsmall hyphensuperior Gravesmall Asmall Bsmall " +
        "Csmall Dsmall Esmall Fsmall Gsmall Hsmall Ismall Jsmall Ksmall Lsmall Msmall Nsmall Osmall Psmall " +
        "Qsmall Rsmall Ssmall Tsmall Usmall Vsmall Wsmall Xsmall Ysmall Zsmall colonmonetary onefitted " +
        "rupiah Tildesmall exclamdownsmall centoldstyle Lslashsmall Scaronsmall Zcaronsmall Dieresissmall " +
        "Brevesmall Caronsmall Dotaccentsmall Macronsmall figuredash hypheninferior Ogoneksmall Ringsmall " +
        "Cedillasmall questiondownsmall oneeighth threeeighths fiveeighths seveneighths onethird twothirds " +
        "zerosuperior foursuperior fivesuperior sixsuperior sevensuperior eightsuperior ninesuperior " +
        "zeroinferior oneinferior twoinferior threeinferior fourinferior fiveinferior sixinferior " +
        "seveninferior eightinferior nineinferior centinferior dollarinferior periodinferior commainferior " +
        "Agravesmall Aacutesmall Acircumflexsmall Atildesmall Adieresissmall Aringsmall AEsmall " +
        "Ccedillasmall Egravesmall Eacutesmall Ecircumflexsmall Edieresissmall Igravesmall Iacutesmall " +
        "Icircumflexsmall Idieresissmall Ethsmall Ntildesmall Ogravesmall Oacutesmall Ocircumflexsmall " +
        "Otildesmall Odieresissmall OEsmall Oslashsmall Ugravesmall Uacutesmall Ucircumflexsmall " +
        "Udieresissmall Yacutesmall Thornsmall Ydieresissmall 001.000 001.001 001.002 001.003 Black Bold " +
        "Book Light Medium Regular Roman Semibold";

    /// <summary>
    ///     The standard strings split into an array indexed by SID, built on first use.
    /// </summary>
    private static readonly Lazy<string[]> Strings = new(() => Names.Split(' '));

    /// <summary>
    ///     Gets the standard string of a SID.
    /// </summary>
    /// <param name="sid">The string ID.</param>
    /// <returns>The string, or null when the SID is not a standard string (negative or 391 and above).</returns>
    public static string? Get(int sid) => sid is >= 0 and < Count ? Strings.Value[sid] : null;
}
