namespace DemaConsulting.PdfKit.Fonts;

/// <summary>
///     The glyph-name tables of MacRomanEncoding and MacExpertEncoding, two of the base encodings a simple font
///     dictionary can name.
/// </summary>
/// <remarks>
///     <para>
///         Each table lists the glyph names of the codes 0x20 to 0xFF in order, separated by single spaces;
///         <c>-</c> marks a code the encoding leaves undefined. Codes below 0x20 are undefined in both encodings.
///         The tables are data only: <see cref="StandardEncodings"/> places them into 256-entry encodings.
///     </para>
///     <para>
///         <b>MacRomanEncoding</b> is transcribed from ISO 32000-2 Annex D (Table D.2, the Latin character set and
///         encodings, MAC column), with <c>space</c> also at 0xCA as the table's footnote states. It also carries
///         the 14 Mac OS Roman characters the Latin table does not list because they belong to the Symbol
///         character set (<c>notequal</c> 0xAD, <c>infinity</c> 0xB0, <c>lessequal</c> 0xB2, <c>greaterequal</c>
///         0xB3, <c>partialdiff</c> 0xB6, <c>summation</c> 0xB7, <c>product</c> 0xB8, <c>pi</c> 0xB9,
///         <c>integral</c> 0xBA, <c>Omega</c> 0xBD, <c>radical</c> 0xC3, <c>approxequal</c> 0xC5, <c>Delta</c>
///         0xC6, and <c>lozenge</c> 0xD7), which mainstream readers include so that text written with them on the
///         Mac OS decodes; the Apple logo at 0xF0 has no Unicode value and stays undefined.
///     </para>
///     <para>
///         <b>MacExpertEncoding</b> is transcribed from ISO 32000-2 Annex D (Table D.4, the expert set character
///         set and encoding, MacExpertEncoding column): small capitals, old-style and superior or inferior
///         figures, fractions, and the <c>f</c> ligatures.
///     </para>
/// </remarks>
internal static class BaseEncodingTables
{
    /// <summary>
    ///     The glyph names of MacRomanEncoding from 0x20 to 0xFF; <c>-</c> marks an undefined code.
    /// </summary>
    public const string MacRomanGlyphNames =
        "space exclam quotedbl numbersign dollar percent ampersand quotesingle parenleft parenright asterisk " +
        "plus comma hyphen period slash zero one two three four five six seven eight nine colon semicolon " +
        "less equal greater question at A B C D E F G H I J K L M N O P Q R S T U V W X Y Z bracketleft " +
        "backslash bracketright asciicircum underscore grave a b c d e f g h i j k l m n o p q r s t u v w x " +
        "y z braceleft bar braceright asciitilde - Adieresis Aring Ccedilla Eacute Ntilde Odieresis Udieresis " +
        "aacute agrave acircumflex adieresis atilde aring ccedilla eacute egrave ecircumflex edieresis iacute " +
        "igrave icircumflex idieresis ntilde oacute ograve ocircumflex odieresis otilde uacute ugrave " +
        "ucircumflex udieresis dagger degree cent sterling section bullet paragraph germandbls registered " +
        "copyright trademark acute dieresis notequal AE Oslash infinity plusminus lessequal greaterequal yen " +
        "mu partialdiff summation product pi integral ordfeminine ordmasculine Omega ae oslash questiondown " +
        "exclamdown logicalnot radical florin approxequal Delta guillemotleft guillemotright ellipsis space " +
        "Agrave Atilde Otilde OE oe endash emdash quotedblleft quotedblright quoteleft quoteright divide " +
        "lozenge ydieresis Ydieresis fraction currency guilsinglleft guilsinglright fi fl daggerdbl " +
        "periodcentered quotesinglbase quotedblbase perthousand Acircumflex Ecircumflex Aacute Edieresis " +
        "Egrave Iacute Icircumflex Idieresis Igrave Oacute Ocircumflex - Ograve Uacute Ucircumflex Ugrave " +
        "dotlessi circumflex tilde macron breve dotaccent ring cedilla hungarumlaut ogonek caron";

    /// <summary>
    ///     The glyph names of MacExpertEncoding from 0x20 to 0xFF; <c>-</c> marks an undefined code.
    /// </summary>
    public const string MacExpertGlyphNames =
        "space exclamsmall Hungarumlautsmall centoldstyle dollaroldstyle dollarsuperior ampersandsmall " +
        "Acutesmall parenleftsuperior parenrightsuperior twodotenleader onedotenleader comma hyphen period " +
        "fraction zerooldstyle oneoldstyle twooldstyle threeoldstyle fouroldstyle fiveoldstyle sixoldstyle " +
        "sevenoldstyle eightoldstyle nineoldstyle colon semicolon - threequartersemdash - questionsmall " +
        "- - - - Ethsmall - - onequarter onehalf threequarters oneeighth threeeighths fiveeighths seveneighths " +
        "onethird twothirds - - - - - - ff fi fl ffi ffl parenleftinferior - parenrightinferior " +
        "Circumflexsmall hypheninferior Gravesmall Asmall Bsmall Csmall Dsmall Esmall Fsmall Gsmall Hsmall " +
        "Ismall Jsmall Ksmall Lsmall Msmall Nsmall Osmall Psmall Qsmall Rsmall Ssmall Tsmall Usmall Vsmall " +
        "Wsmall Xsmall Ysmall Zsmall colonmonetary onefitted rupiah Tildesmall - - asuperior centsuperior " +
        "- - - - Aacutesmall Agravesmall Acircumflexsmall Adieresissmall Atildesmall Aringsmall Ccedillasmall " +
        "Eacutesmall Egravesmall Ecircumflexsmall Edieresissmall Iacutesmall Igravesmall Icircumflexsmall " +
        "Idieresissmall Ntildesmall Oacutesmall Ogravesmall Ocircumflexsmall Odieresissmall Otildesmall " +
        "Uacutesmall Ugravesmall Ucircumflexsmall Udieresissmall - eightsuperior fourinferior threeinferior " +
        "sixinferior eightinferior seveninferior Scaronsmall - centinferior twoinferior - Dieresissmall - " +
        "Caronsmall osuperior fiveinferior - commainferior periodinferior Yacutesmall - dollarinferior - - " +
        "Thornsmall - nineinferior zeroinferior Zcaronsmall AEsmall Oslashsmall questiondownsmall oneinferior " +
        "Lslashsmall - - - - - - Cedillasmall - - - - - OEsmall figuredash hyphensuperior - - - - " +
        "exclamdownsmall - Ydieresissmall - onesuperior twosuperior threesuperior foursuperior fivesuperior " +
        "sixsuperior sevensuperior ninesuperior zerosuperior - esuperior rsuperior tsuperior - - isuperior " +
        "ssuperior dsuperior - - - - - lsuperior Ogoneksmall Brevesmall Macronsmall bsuperior nsuperior " +
        "msuperior commasuperior periodsuperior Dotaccentsmall Ringsmall - - - -";
}
