using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Functions;

/// <summary>
///     Subsystem tests for the Functions subsystem: the function model and the PostScript calculator working together
///     on the function objects of a whole document.
/// </summary>
/// <remarks>
///     The documents are hand-written with the independent <see cref="PdfTestFileBuilder"/> and opened by the Document
///     subsystem, so the functions are loaded through references, streams with filters, and arrays, as a shading and a
///     color space hold them. These are the subsystem's documented dependencies (the Objects, Filters, and Document
///     subsystems).
/// </remarks>
public class FunctionsSubsystemTests
{
    /// <summary>
    ///     Proves that the four function types of a document, one of them stitching the others and a PostScript
    ///     calculator one reading its program from a compressed stream, load through references and evaluate a
    ///     gradient with the clipping of the standard.
    /// </summary>
    [Fact]
    public void FunctionsSubsystem_AllFunctionTypes_LoadedFromDocumentAndEvaluated()
    {
        // Arrange: a stitching function (10) of an exponential piece (11) and a sampled piece (12, compressed) and a
        // calculator function (13, compressed) that inverts its input
        using var document = ExtractionTestFile.Open(
            string.Empty,
            objects: builder => builder
                .Object(10, "<< /FunctionType 3 /Domain [0 1] /Functions [11 0 R 12 0 R] /Bounds [0.5] /Encode [0 1 0 1] >>")
                .Object(11, "<< /FunctionType 2 /Domain [0 1] /C0 [0 0] /C1 [1 0.5] /N 1 >>")
                .Stream(12, "/FunctionType 0 /Domain [0 1] /Size [2] /BitsPerSample 8 /Range [0 1 0 1] /Filter /FlateDecode", TestEncoders.ZlibCompress([255, 0, 0, 255]))
                .Stream(13, "/FunctionType 4 /Domain [0 1] /Range [0 1] /Filter /FlateDecode", TestEncoders.ZlibCompress(PdfTestFileBuilder.Latin1("{ 1 exch sub }"))));

        // Act: load each and evaluate the stitching function in both pieces and beyond its domain
        var stitching = PdfFunction.Load(document, new PdfReference(new PdfObjectId(10, 0)));
        var calculator = PdfFunction.Load(document, new PdfReference(new PdfObjectId(13, 0)));
        var low = new double[2];
        var high = new double[2];
        var beyond = new double[2];
        var inverted = new double[1];
        var results = (
            stitching.Evaluate([0.25], low),
            stitching.Evaluate([0.75], high),
            stitching.Evaluate([4.0], beyond),
            calculator.Evaluate([0.25], inverted));

        // Assert: the first piece blends to its end, the second reads the samples (255, 0) to (0, 255) halfway
        Assert.Equal((true, true, true, true), results);
        Assert.Equal((3, 4), (stitching.FunctionType, calculator.FunctionType));
        Assert.Equal([0.5, 0.25], low);
        Assert.Equal(0.5, high[0], 6);
        Assert.Equal(0.5, high[1], 6);
        Assert.Equal([0.0, 1.0], beyond);
        Assert.Equal([0.75], inverted);
    }

    /// <summary>
    ///     Proves that a shading's function array and a document of damaged and hostile functions give null or a failed
    ///     evaluation and never an exception.
    /// </summary>
    [Fact]
    public void FunctionsSubsystem_ArraysAndHostileFunctions_NullOrFailedWithoutThrowing()
    {
        // Arrange: a shading-style array of three one-output functions, a function that is its own piece, a sampled
        // function whose table is too short, a program with a division by zero, and one that never ends its block
        using var document = ExtractionTestFile.Open(
            string.Empty,
            objects: builder => builder
                .Object(10, "[11 0 R 11 0 R 11 0 R]")
                .Object(11, "<< /FunctionType 2 /Domain [0 1] /C0 [0] /C1 [1] /N 1 >>")
                .Object(12, "<< /FunctionType 3 /Domain [0 1] /Functions [12 0 R] /Bounds [] /Encode [0 1] >>")
                .Stream(13, "/FunctionType 0 /Domain [0 1] /Size [10] /BitsPerSample 8 /Range [0 1]", [0, 1])
                .Stream(14, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ 0 div }"))
                .Stream(15, "/FunctionType 4 /Domain [0 1] /Range [0 1]", PdfTestFileBuilder.Latin1("{ true { 1 }")));

        // Act: load them all
        var array = PdfFunction.LoadAll(document, new PdfReference(new PdfObjectId(10, 0)));
        var isCyclicLoaded = PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(12, 0)), out _, out _);
        var isTruncatedLoaded = PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(13, 0)), out _, out _);
        var dividing = PdfFunction.Load(document, new PdfReference(new PdfObjectId(14, 0)));
        var isUnclosedLoaded = PdfFunction.TryLoad(document, new PdfReference(new PdfObjectId(15, 0)), out _, out _);
        var output = new double[1];

        // Assert: the array loads, the damaged ones do not, and the run-time failure is a result
        Assert.Equal(3, array.Count);
        Assert.False(isCyclicLoaded);
        Assert.False(isTruncatedLoaded);
        Assert.False(isUnclosedLoaded);
        Assert.NotNull(dividing);
        Assert.False(dividing.Evaluate([0.5], output));
        Assert.Equal([0.0], output);
    }
}
