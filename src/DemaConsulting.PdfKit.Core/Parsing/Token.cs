using System.Globalization;

namespace DemaConsulting.PdfKit.Parsing;

/// <summary>
///     The kinds of lexical token the <see cref="Lexer"/> produces.
/// </summary>
/// <remarks>
///     The kinds follow the lexical conventions of ISO 32000-2 §7.2 and §7.3. Integers and reals are
///     separate kinds because PDF distinguishes them (an object number must be an integer), and the two
///     string forms are separate so that the parsed string remembers how it was written.
/// </remarks>
internal enum TokenKind
{
    /// <summary>No more tokens remain in the input.</summary>
    EndOfInput,

    /// <summary>An integer, for example <c>12</c> or <c>-3</c>; the value is in <see cref="Token.IntegerValue"/>.</summary>
    Integer,

    /// <summary>A real number, for example <c>-3.5</c> or <c>.5</c>; the value is in <see cref="Token.RealValue"/>.</summary>
    Real,

    /// <summary>A literal string such as <c>(Hello)</c>; the decoded bytes are in <see cref="Token.Bytes"/>.</summary>
    LiteralString,

    /// <summary>A hexadecimal string such as <c>&lt;48656C6C6F&gt;</c>; the decoded bytes are in <see cref="Token.Bytes"/>.</summary>
    HexString,

    /// <summary>A name such as <c>/Type</c>; the decoded bytes, without the slash, are in <see cref="Token.Bytes"/>.</summary>
    Name,

    /// <summary>The array-opening delimiter <c>[</c>.</summary>
    ArrayStart,

    /// <summary>The array-closing delimiter <c>]</c>.</summary>
    ArrayEnd,

    /// <summary>The dictionary-opening delimiter <c>&lt;&lt;</c>.</summary>
    DictionaryStart,

    /// <summary>The dictionary-closing delimiter <c>&gt;&gt;</c>.</summary>
    DictionaryEnd,

    /// <summary>
    ///     A bare keyword such as <c>obj</c>, <c>R</c>, <c>true</c>, or <c>trailer</c>, or one of the braces
    ///     <c>{</c> and <c>}</c>; the text is in <see cref="Token.Text"/>.
    /// </summary>
    Keyword,
}

/// <summary>
///     One lexical token produced by the <see cref="Lexer"/>.
/// </summary>
/// <remarks>
///     A small immutable value: only the members that belong to its <see cref="Kind"/> are meaningful,
///     the others hold their defaults. The <see cref="Offset"/> of the first byte lets callers report the
///     position of a defect and rewind the lexer. Instances are thread-safe; the byte array in
///     <see cref="Bytes"/> is newly allocated for each token and owned by the receiver.
/// </remarks>
internal readonly struct Token
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="Token"/> struct.
    /// </summary>
    /// <param name="kind">The token kind.</param>
    /// <param name="offset">The zero-based offset of the token's first byte.</param>
    /// <param name="integerValue">The value of an <see cref="TokenKind.Integer"/> token.</param>
    /// <param name="realValue">The value of a <see cref="TokenKind.Real"/> token.</param>
    /// <param name="bytes">The decoded bytes of a string or name token.</param>
    /// <param name="text">The text of a keyword token.</param>
    private Token(TokenKind kind, int offset, long integerValue, double realValue, byte[]? bytes, string? text)
    {
        Kind = kind;
        Offset = offset;
        IntegerValue = integerValue;
        RealValue = realValue;
        Bytes = bytes;
        Text = text;
    }

    /// <summary>
    ///     Gets the token kind.
    /// </summary>
    public TokenKind Kind { get; }

    /// <summary>
    ///     Gets the zero-based offset of the token's first byte in the lexer's data.
    /// </summary>
    public int Offset { get; }

    /// <summary>
    ///     Gets the value of an <see cref="TokenKind.Integer"/> token; zero for other kinds.
    /// </summary>
    public long IntegerValue { get; }

    /// <summary>
    ///     Gets the value of a <see cref="TokenKind.Real"/> token; zero for other kinds.
    /// </summary>
    public double RealValue { get; }

    /// <summary>
    ///     Gets the decoded bytes of a <see cref="TokenKind.LiteralString"/>, <see cref="TokenKind.HexString"/>,
    ///     or <see cref="TokenKind.Name"/> token; <see langword="null"/> for other kinds.
    /// </summary>
    public byte[]? Bytes { get; }

    /// <summary>
    ///     Gets the text of a <see cref="TokenKind.Keyword"/> token; <see langword="null"/> for other kinds.
    /// </summary>
    public string? Text { get; }

    /// <summary>
    ///     Creates a token that carries no value (end of input and the delimiters).
    /// </summary>
    /// <param name="kind">The token kind.</param>
    /// <param name="offset">The offset of the token.</param>
    /// <returns>The token.</returns>
    public static Token Simple(TokenKind kind, int offset) => new(kind, offset, 0, 0, null, null);

    /// <summary>
    ///     Creates an integer token.
    /// </summary>
    /// <param name="value">The integer value.</param>
    /// <param name="offset">The offset of the token.</param>
    /// <returns>The token.</returns>
    public static Token Integer(long value, int offset) => new(TokenKind.Integer, offset, value, 0, null, null);

    /// <summary>
    ///     Creates a real-number token.
    /// </summary>
    /// <param name="value">The finite real value.</param>
    /// <param name="offset">The offset of the token.</param>
    /// <returns>The token.</returns>
    public static Token Real(double value, int offset) => new(TokenKind.Real, offset, 0, value, null, null);

    /// <summary>
    ///     Creates a token that carries decoded bytes (a string or a name).
    /// </summary>
    /// <param name="kind">
    ///     <see cref="TokenKind.LiteralString"/>, <see cref="TokenKind.HexString"/>, or <see cref="TokenKind.Name"/>.
    /// </param>
    /// <param name="bytes">The decoded bytes; ownership passes to the token.</param>
    /// <param name="offset">The offset of the token.</param>
    /// <returns>The token.</returns>
    public static Token WithBytes(TokenKind kind, byte[] bytes, int offset) => new(kind, offset, 0, 0, bytes, null);

    /// <summary>
    ///     Creates a keyword token.
    /// </summary>
    /// <param name="text">The keyword text.</param>
    /// <param name="offset">The offset of the token.</param>
    /// <returns>The token.</returns>
    public static Token Keyword(string text, int offset) => new(TokenKind.Keyword, offset, 0, 0, null, text);

    /// <summary>
    ///     Determines whether this token is the given keyword.
    /// </summary>
    /// <param name="keyword">The keyword text, for example <c>obj</c>.</param>
    /// <returns><see langword="true"/> when the token is a keyword with exactly that text.</returns>
    public bool IsKeyword(string keyword) =>
        Kind == TokenKind.Keyword && string.Equals(Text, keyword, StringComparison.Ordinal);

    /// <summary>
    ///     Returns a short description of the token for diagnostics and error messages.
    /// </summary>
    /// <returns>The value for numbers and keywords; otherwise the kind.</returns>
    public override string ToString() => Kind switch
    {
        TokenKind.Integer => IntegerValue.ToString(CultureInfo.InvariantCulture),
        TokenKind.Real => RealValue.ToString("R", CultureInfo.InvariantCulture),
        TokenKind.Keyword => Text ?? string.Empty,
        _ => Kind.ToString(),
    };
}
