using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Describes content operations as typed text, so tests can compare operation lists value by value with readable
///     failure messages.
/// </summary>
/// <remarks>
///     Object model types compare by reference, except names and references, so operations parsed at different times
///     need a value comparison. The description keeps every distinction the round trip must preserve: the operator,
///     each operand's type and value (integer or real, literal or hexadecimal string), the order of dictionary
///     entries, and inline image parameters and data. Reals are written with ten decimal places, the precision the
///     content writer keeps. Pure and thread-safe.
/// </remarks>
internal static class ContentOperationText
{
    /// <summary>
    ///     Describes each operation of a list.
    /// </summary>
    /// <param name="operations">The operations.</param>
    /// <returns>One description per operation, in order.</returns>
    public static List<string> Describe(IEnumerable<PdfContentOperation> operations) =>
        operations.Select(Describe).ToList();

    /// <summary>
    ///     Describes one operation.
    /// </summary>
    /// <param name="operation">The operation.</param>
    /// <returns>The operator followed by its typed operands, or the inline image parameters and data in hexadecimal.</returns>
    public static string Describe(PdfContentOperation operation)
    {
        var text = new StringBuilder(operation.Operator);
        if (operation.InlineImageParameters is { } parameters)
        {
            text.Append(' ').Append(Describe(parameters)).Append(" data:").Append(Convert.ToHexString(operation.InlineImageData.Span));
            return text.ToString();
        }

        foreach (var operand in operation.Operands)
        {
            text.Append(' ').Append(Describe(operand));
        }

        return text.ToString();
    }

    /// <summary>
    ///     Describes one object with its type.
    /// </summary>
    /// <param name="value">The object.</param>
    /// <returns>The typed text, for example <c>int:1</c>, <c>real:2.5000000000</c>, or <c>hex:48</c>.</returns>
    public static string Describe(PdfObject value) => value switch
    {
        PdfInteger integer => "int:" + integer.Value.ToString(CultureInfo.InvariantCulture),
        PdfReal real => "real:" + Math.Round(real.Value, 10).ToString("F10", CultureInfo.InvariantCulture),
        PdfString { Format: PdfStringFormat.Hexadecimal } hex => "hex:" + Convert.ToHexString(hex.Bytes.Span),
        PdfString literal => "lit:" + Convert.ToHexString(literal.Bytes.Span),
        PdfName name => "name:" + Convert.ToHexString(name.Bytes.Span),
        PdfBoolean boolean => boolean.Value ? "true" : "false",
        PdfNull => "null",
        PdfReference reference => "ref:" + reference.Id,
        PdfArray array => "[" + string.Join(' ', array.Select(Describe)) + "]",
        PdfDictionary dictionary => "<<" + string.Join(' ', dictionary.Select(entry => Describe(entry.Key) + " " + Describe(entry.Value))) + ">>",
        _ => value.GetType().Name,
    };
}
