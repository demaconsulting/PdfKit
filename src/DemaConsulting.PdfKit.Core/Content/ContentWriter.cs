using System.Buffers;
using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit.Content;

/// <summary>
///     Writes content-stream tokens (operands and operators) as PDF syntax into a growing byte buffer.
/// </summary>
/// <remarks>
///     <para>
///         The writer is the single place where content operands become bytes, so that every builder produces the
///         same deterministic syntax: one operator per line, tokens separated by single spaces, array brackets
///         without inner padding (<c>[(A) 70 (V)] TJ</c>). Numbers use the serializer's plain decimal form with a
///         trailing <c>.0</c> removed when the value fits a 32-bit integer (<c>72</c>, <c>0.5</c>, <c>-3</c>,
///         <c>3000000000.0</c>), names, strings, and dictionaries are
///         serialized by <see cref="ObjectSerializer"/>, so names get <c>#XX</c> escapes and literal strings escape
///         <c>\</c>, <c>(</c>, <c>)</c>, carriage return, and line feed exactly as in object syntax.
///     </para>
///     <para>
///         The writer checks nothing about operator order; the content builder does. Not thread-safe; one instance
///         serves one builder.
///     </para>
/// </remarks>
internal sealed class ContentWriter
{
    /// <summary>
    ///     The written bytes.
    /// </summary>
    private readonly ArrayBufferWriter<byte> _buffer = new();

    /// <summary>
    ///     A value indicating whether the next token needs a separating space: false at the start of a line and
    ///     after an opening bracket.
    /// </summary>
    private bool _needsSpace;

    /// <summary>
    ///     Gets the number of bytes written so far.
    /// </summary>
    public int Length => _buffer.WrittenCount;

    /// <summary>
    ///     Formats a number for a content stream: the serializer's plain decimal form, without a trailing <c>.0</c>
    ///     when the value fits an integer.
    /// </summary>
    /// <remarks>
    ///     Content streams accept integers and reals alike as operands, so whole values are written as integers,
    ///     which keeps the stream short and readable. A whole value outside the 32-bit integer range
    ///     (-2,147,483,648 to 2,147,483,647, the integer limit of PDF 1.7 Annex C, which readers may enforce) keeps
    ///     its <c>.0</c> and is written as a real, which has no such limit. The value is rounded to ten decimal
    ///     places, has no exponent, and uses the invariant culture; negative zero is written as <c>0</c>. Pure and
    ///     thread-safe.
    /// </remarks>
    /// <param name="value">The value; must be finite.</param>
    /// <returns>
    ///     The text of the value, for example <c>72</c>, <c>0.5</c>, <c>-0.3333333333</c>, or <c>3000000000.0</c>.
    /// </returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is not finite.</exception>
    public static string FormatNumber(double value)
    {
        // Drop the .0 of a whole value only when the result is an integer token that readers accept; the
        // formatted (rounded) text decides, so the check matches exactly what is written
        var text = ObjectSerializer.FormatReal(value);
        return text.EndsWith(".0", StringComparison.Ordinal) &&
               int.TryParse(text.AsSpan(0, text.Length - 2), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)
            ? text[..^2]
            : text;
    }

    /// <summary>
    ///     Gets the PDF name of a device color space.
    /// </summary>
    /// <param name="space">The color space.</param>
    /// <returns><c>/DeviceGray</c>, <c>/DeviceRGB</c>, or <c>/DeviceCMYK</c>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="space"/> is not defined.</exception>
    public static PdfName GetColorSpaceName(PdfColorSpace space) => space switch
    {
        PdfColorSpace.DeviceGray => new PdfName("DeviceGray"),
        PdfColorSpace.DeviceRgb => new PdfName("DeviceRGB"),
        PdfColorSpace.DeviceCmyk => new PdfName("DeviceCMYK"),
        _ => throw new ArgumentOutOfRangeException(nameof(space), space, "The color space is not defined."),
    };

    /// <summary>
    ///     Writes a number operand.
    /// </summary>
    /// <param name="value">The value; must be finite.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="value"/> is not finite.</exception>
    public void Number(double value) => Token(FormatNumber(value));

    /// <summary>
    ///     Writes several number operands in order.
    /// </summary>
    /// <param name="values">The values; each must be finite.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a value is not finite.</exception>
    public void Numbers(params ReadOnlySpan<double> values)
    {
        foreach (var value in values)
        {
            Number(value);
        }
    }

    /// <summary>
    ///     Writes an integer operand.
    /// </summary>
    /// <param name="value">The value.</param>
    public void Integer(long value) => Token(value.ToString(System.Globalization.CultureInfo.InvariantCulture));

    /// <summary>
    ///     Writes the six elements of a matrix as operands.
    /// </summary>
    /// <param name="matrix">The matrix.</param>
    public void Matrix(PdfMatrix matrix) => Numbers(matrix.A, matrix.B, matrix.C, matrix.D, matrix.E, matrix.F);

    /// <summary>
    ///     Writes a name operand, such as a resource name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <exception cref="InvalidOperationException">Thrown when the name holds a NUL byte, which PDF cannot write.</exception>
    public void Name(PdfName name) => Value(name);

    /// <summary>
    ///     Writes a literal string operand holding the given bytes (font codes for text operators).
    /// </summary>
    /// <param name="bytes">The string bytes; any value, special characters are escaped.</param>
    public void String(ReadOnlySpan<byte> bytes) => Value(new PdfString(bytes.ToArray()));

    /// <summary>
    ///     Writes a direct object operand (for example a marked-content property list) in object syntax.
    /// </summary>
    /// <param name="value">The object; must be a direct value, not a stream.</param>
    /// <exception cref="InvalidOperationException">Thrown when the value cannot be serialized (a cycle, deep nesting, or a NUL in a name).</exception>
    public void Value(PdfObject value) => Token(ObjectSerializer.ToBytes(value, SerializerSettings.Plain));

    /// <summary>
    ///     Writes an operand that has already been serialized, for example a property list serialized before
    ///     anything else of its operator was written.
    /// </summary>
    /// <param name="bytes">The operand bytes in PDF syntax.</param>
    public void Raw(ReadOnlySpan<byte> bytes) => Token(bytes);

    /// <summary>
    ///     Starts an array operand: writes <c>[</c> with no space after it.
    /// </summary>
    public void BeginArray()
    {
        Token("["u8);
        _needsSpace = false;
    }

    /// <summary>
    ///     Ends an array operand: writes <c>]</c> directly after the last element.
    /// </summary>
    public void EndArray()
    {
        Write("]"u8);
        _needsSpace = true;
    }

    /// <summary>
    ///     Writes an operator and ends the line.
    /// </summary>
    /// <param name="name">The operator, for example <c>re</c> or <c>Tj</c>.</param>
    public void Operator(string name)
    {
        Token(name);
        Write("\n"u8);
        _needsSpace = false;
    }

    /// <summary>
    ///     Returns a copy of everything written.
    /// </summary>
    /// <returns>A new array holding the content-stream bytes.</returns>
    public byte[] ToArray() => _buffer.WrittenSpan.ToArray();

    /// <summary>
    ///     Writes an ASCII token, preceded by a space when needed.
    /// </summary>
    /// <param name="text">The token text; ASCII only.</param>
    private void Token(string text) => Token(Encoding.ASCII.GetBytes(text));

    /// <summary>
    ///     Writes a token, preceded by a space when needed.
    /// </summary>
    /// <param name="bytes">The token bytes.</param>
    private void Token(ReadOnlySpan<byte> bytes)
    {
        if (_needsSpace)
        {
            Write(" "u8);
        }

        Write(bytes);
        _needsSpace = true;
    }

    /// <summary>
    ///     Appends bytes to the buffer.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    private void Write(ReadOnlySpan<byte> bytes) => _buffer.Write(bytes);
}
