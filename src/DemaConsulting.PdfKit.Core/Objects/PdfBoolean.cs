namespace DemaConsulting.PdfKit.Objects;

/// <summary>
///     A PDF boolean object (<c>true</c> or <c>false</c>).
/// </summary>
/// <remarks>
///     Only the two shared instances <see cref="True"/> and <see cref="False"/> exist, so booleans never
///     allocate. The instances are immutable and thread-safe.
/// </remarks>
public sealed class PdfBoolean : PdfObject
{
    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfBoolean"/> class.
    /// </summary>
    /// <param name="value">The boolean value.</param>
    /// <remarks>
    ///     Private so that <see cref="True"/> and <see cref="False"/> are the only instances.
    /// </remarks>
    private PdfBoolean(bool value)
    {
        Value = value;
    }

    /// <summary>
    ///     Gets the shared <c>true</c> object.
    /// </summary>
    public static PdfBoolean True { get; } = new(true);

    /// <summary>
    ///     Gets the shared <c>false</c> object.
    /// </summary>
    public static PdfBoolean False { get; } = new(false);

    /// <summary>
    ///     Gets the boolean value.
    /// </summary>
    public bool Value { get; }

    /// <summary>
    ///     Returns the shared boolean object for a .NET boolean.
    /// </summary>
    /// <param name="value">The boolean value.</param>
    /// <returns><see cref="True"/> when <paramref name="value"/> is true; otherwise <see cref="False"/>.</returns>
    public static PdfBoolean FromValue(bool value) => value ? True : False;

    /// <summary>
    ///     Returns the PDF keyword for the value.
    /// </summary>
    /// <returns>The text <c>true</c> or <c>false</c>.</returns>
    public override string ToString() => Value ? "true" : "false";
}
