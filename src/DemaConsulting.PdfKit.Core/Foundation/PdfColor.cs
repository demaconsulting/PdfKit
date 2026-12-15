using System.Globalization;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The device color spaces that page content can paint with.
/// </summary>
public enum PdfDeviceColorSpace
{
    /// <summary>
    ///     DeviceGray: one component, 0 (black) to 1 (white).
    /// </summary>
    DeviceGray,

    /// <summary>
    ///     DeviceRGB: red, green, and blue components, each 0 to 1.
    /// </summary>
    DeviceRgb,

    /// <summary>
    ///     DeviceCMYK: cyan, magenta, yellow, and black components, each 0 to 1.
    /// </summary>
    DeviceCmyk,
}

/// <summary>
///     A color in one of the device color spaces, used to set the fill or stroke color of page content.
/// </summary>
/// <remarks>
///     <para>
///         The content builder writes a gray color with <c>g</c>/<c>G</c>, an RGB color with <c>rg</c>/<c>RG</c>, and
///         a CMYK color with <c>k</c>/<c>K</c> (ISO 32000-2 §8.6.8). Components are checked to lie between 0 and 1
///         when the color is created, so an invalid color never reaches a content stream.
///     </para>
///     <para>
///         The type is an immutable value with value equality and is thread-safe; <see cref="Components"/> returns
///         a new list on every call. The default value is black in DeviceGray, the same as <see cref="Black"/>.
///     </para>
/// </remarks>
public readonly record struct PdfColor
{
    /// <summary>
    ///     The first component: gray, red, or cyan.
    /// </summary>
    private readonly double _c0;

    /// <summary>
    ///     The second component: green or magenta; zero for gray.
    /// </summary>
    private readonly double _c1;

    /// <summary>
    ///     The third component: blue or yellow; zero for gray.
    /// </summary>
    private readonly double _c2;

    /// <summary>
    ///     The fourth component: black; zero for gray and RGB.
    /// </summary>
    private readonly double _c3;

    /// <summary>
    ///     Initializes a new instance of the <see cref="PdfColor"/> struct with checked components.
    /// </summary>
    /// <param name="space">The color space.</param>
    /// <param name="c0">The first component.</param>
    /// <param name="c1">The second component, or zero.</param>
    /// <param name="c2">The third component, or zero.</param>
    /// <param name="c3">The fourth component, or zero.</param>
    private PdfColor(PdfDeviceColorSpace space, double c0, double c1, double c2, double c3)
    {
        Space = space;
        _c0 = c0;
        _c1 = c1;
        _c2 = c2;
        _c3 = c3;
    }

    /// <summary>
    ///     Gets black in DeviceGray.
    /// </summary>
    public static PdfColor Black => FromGray(0);

    /// <summary>
    ///     Gets white in DeviceGray.
    /// </summary>
    public static PdfColor White => FromGray(1);

    /// <summary>
    ///     Gets the color space of the color.
    /// </summary>
    public PdfDeviceColorSpace Space { get; }

    /// <summary>
    ///     Gets the components of the color: one for gray, three for RGB, four for CMYK, each between 0 and 1.
    /// </summary>
    public IReadOnlyList<double> Components => Space switch
    {
        PdfDeviceColorSpace.DeviceRgb => [_c0, _c1, _c2],
        PdfDeviceColorSpace.DeviceCmyk => [_c0, _c1, _c2, _c3],
        _ => [_c0],
    };

    /// <summary>
    ///     Creates a DeviceGray color.
    /// </summary>
    /// <param name="gray">The gray level, 0 (black) to 1 (white).</param>
    /// <returns>The color.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the level is outside 0 to 1 or not a number.</exception>
    public static PdfColor FromGray(double gray) =>
        new(PdfDeviceColorSpace.DeviceGray, Check(gray, nameof(gray)), 0, 0, 0);

    /// <summary>
    ///     Creates a DeviceRGB color from components between 0 and 1.
    /// </summary>
    /// <param name="r">The red component, 0 to 1.</param>
    /// <param name="g">The green component, 0 to 1.</param>
    /// <param name="b">The blue component, 0 to 1.</param>
    /// <returns>The color.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is outside 0 to 1 or not a number.</exception>
    public static PdfColor FromRgb(double r, double g, double b) =>
        new(PdfDeviceColorSpace.DeviceRgb, Check(r, nameof(r)), Check(g, nameof(g)), Check(b, nameof(b)), 0);

    /// <summary>
    ///     Creates a DeviceRGB color from 8-bit components, as image and drawing libraries store them.
    /// </summary>
    /// <remarks>
    ///     A separate name rather than an overload of <see cref="FromRgb(double, double, double)"/>, so that a call
    ///     with integer literals such as <c>FromRgb(1, 0, 0)</c> is never read as 8-bit values.
    /// </remarks>
    /// <param name="r">The red component, 0 to 255.</param>
    /// <param name="g">The green component, 0 to 255.</param>
    /// <param name="b">The blue component, 0 to 255.</param>
    /// <returns>The color, each component divided by 255.</returns>
    public static PdfColor FromRgbBytes(byte r, byte g, byte b) =>
        new(PdfDeviceColorSpace.DeviceRgb, r / 255.0, g / 255.0, b / 255.0, 0);

    /// <summary>
    ///     Creates a DeviceCMYK color.
    /// </summary>
    /// <param name="c">The cyan component, 0 to 1.</param>
    /// <param name="m">The magenta component, 0 to 1.</param>
    /// <param name="y">The yellow component, 0 to 1.</param>
    /// <param name="k">The black component, 0 to 1.</param>
    /// <returns>The color.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when a component is outside 0 to 1 or not a number.</exception>
    public static PdfColor FromCmyk(double c, double m, double y, double k) =>
        new(PdfDeviceColorSpace.DeviceCmyk, Check(c, nameof(c)), Check(m, nameof(m)), Check(y, nameof(y)), Check(k, nameof(k)));

    /// <summary>
    ///     Returns the color space and components, for diagnostics.
    /// </summary>
    /// <returns>For example <c>DeviceRgb(1 0.5 0)</c>.</returns>
    public override string ToString() =>
        $"{Space}({string.Join(' ', Components.Select(value => value.ToString(CultureInfo.InvariantCulture)))})";

    /// <summary>
    ///     Returns a component after checking that it lies between 0 and 1.
    /// </summary>
    /// <param name="value">The component.</param>
    /// <param name="name">The parameter name reported for an invalid component.</param>
    /// <returns>The component.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the component is outside 0 to 1 or not a number.</exception>
    private static double Check(double value, string name) =>
        value is >= 0 and <= 1
            ? value
            : throw new ArgumentOutOfRangeException(name, value, "A color component must be between 0 and 1.");
}
