using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Functions;

/// <summary>
///     Unit tests for the PostScriptFunction unit of the Functions subsystem: PostScript calculator functions (type 4)
///     through <see cref="PdfFunction"/>, with the operators of ISO 32000-2 §7.10.5, the run-time failures, and the
///     limits of the compiler.
/// </summary>
/// <remarks>
///     The functions are built in memory from a stream object (<see cref="PdfStream"/>) with a wide domain and range
///     of −1,000 to 1,000 for each input and output unless a test says otherwise, so that the clipping does not hide
///     the result of the operators; the programs are written in the PostScript calculator language of the standard.
/// </remarks>
public class PostScriptFunctionTests
{
    /// <summary>
    ///     The number of decimal places the results are compared to.
    /// </summary>
    private const int Precision = 6;

    /// <summary>
    ///     Proves that the arithmetic, rounding, conversion, and analysis operators compute what the standard says,
    ///     with the integer and real rules of the operators.
    /// </summary>
    [Theory]
    [InlineData("{ 2 mul }", "0.25", "0.5")]
    [InlineData("{ 3 add }", "0.5", "3.5")]
    [InlineData("{ 3 sub }", "0.5", "-2.5")]
    [InlineData("{ 2 div }", "1", "0.5")]
    [InlineData("{ pop 7 2 idiv }", "0", "3")]
    [InlineData("{ pop -7 2 idiv }", "0", "-3")]
    [InlineData("{ pop 7 3 mod }", "0", "1")]
    [InlineData("{ pop -7 3 mod }", "0", "-1")]
    [InlineData("{ neg }", "2.5", "-2.5")]
    [InlineData("{ abs }", "-2.5", "2.5")]
    [InlineData("{ ceiling }", "2.5", "3")]
    [InlineData("{ floor }", "-2.5", "-3")]
    [InlineData("{ round }", "2.5", "3")]
    [InlineData("{ round }", "-2.5", "-2")]
    [InlineData("{ round }", "2.4", "2")]
    [InlineData("{ truncate }", "-2.7", "-2")]
    [InlineData("{ cvi }", "2.7", "2")]
    [InlineData("{ cvi }", "-2.7", "-2")]
    [InlineData("{ cvi cvr 0.5 add }", "2.7", "2.5")]
    [InlineData("{ sqrt }", "9", "3")]
    [InlineData("{ ln }", "1", "0")]
    [InlineData("{ log }", "100", "2")]
    [InlineData("{ sin }", "30", "0.5")]
    [InlineData("{ cos }", "60", "0.5")]
    [InlineData("{ 1 atan }", "1", "45")]
    [InlineData("{ -1 atan }", "1", "135")]
    [InlineData("{ 0 atan }", "-1", "270")]
    [InlineData("{ 3 exp }", "2", "8")]
    [InlineData("{ 0.5 exp }", "16", "4")]
    [InlineData("{ 1e2 mul }", "0.5", "50")]
    [InlineData("{ -.5 add }", "1", "0.5")]
    [InlineData("{ +2 mul }", "3", "6")]
    [InlineData("{ pop -2147483648 -2147483647 idiv }", "0", "1")]
    [InlineData("{ pop 1 31 bitshift -2147483647 idiv }", "0", "1")]
    [InlineData("{ pop -2147483648 abs 2147483648 sub }", "0", "0")]
    [InlineData("{ pop -2147483648 neg 2147483648 sub }", "0", "0")]
    [InlineData("{ pop -2147483648 -1 idiv 2147483648 sub }", "0", "0")]
    [InlineData("{ pop -2147483648 -1 mod }", "0", "0")]
    public void PostScriptFunction_Evaluate_ArithmeticAndAnalysisOperators_ComputeTheStandardResult(string program, string input, string expected)
    {
        // Arrange: the function of the program
        var function = Load(program, Numbers(input).Length, Numbers(expected).Length);

        // Act: evaluate at the input
        var (succeeded, output) = Run(function, Numbers(input));

        // Assert: the result of the standard
        Assert.True(succeeded);
        Assert.Equal(Numbers(expected).Length, output.Length);
        for (var index = 0; index < output.Length; index++)
        {
            Assert.Equal(Numbers(expected)[index], output[index], Precision);
        }
    }

    /// <summary>
    ///     Proves that the bitwise operators work on integers, the relational and boolean operators and the
    ///     conditional blocks choose the branch of the standard, and the integer operators accept a real without a
    ///     fraction.
    /// </summary>
    [Theory]
    [InlineData("{ cvi 3 and cvr }", "7", "3")]
    [InlineData("{ cvi 8 or cvr }", "7", "15")]
    [InlineData("{ cvi 5 xor cvr }", "7", "2")]
    [InlineData("{ cvi not cvr }", "5", "-6")]
    [InlineData("{ cvi 2 bitshift cvr }", "3", "12")]
    [InlineData("{ 3 and }", "7", "3")]
    [InlineData("{ 3 or }", "8", "11")]
    [InlineData("{ 3 xor }", "5", "6")]
    [InlineData("{ not }", "5", "-6")]
    [InlineData("{ 2 bitshift }", "3", "12")]
    [InlineData("{ -1 bitshift }", "8", "4")]
    [InlineData("{ 1 exch bitshift }", "3", "8")]
    [InlineData("{ pop 1.0 3 and }", "0", "1")]
    [InlineData("{ cvi -1 bitshift cvr }", "8", "4")]
    [InlineData("{ cvi 40 bitshift cvr }", "8", "0")]
    [InlineData("{ 2 mod }", "5", "1")]
    [InlineData("{ dup 0.5 gt { pop 1 } { pop 0 } ifelse }", "0.7", "1")]
    [InlineData("{ dup 0.5 gt { pop 1 } { pop 0 } ifelse }", "0.2", "0")]
    [InlineData("{ dup 0.5 lt { 2 mul } if }", "0.25", "0.5")]
    [InlineData("{ dup 0.5 lt { 2 mul } if }", "0.75", "0.75")]
    [InlineData("{ 0.5 ge { 1 } { 0 } ifelse }", "0.5", "1")]
    [InlineData("{ 0.5 le { 1 } { 0 } ifelse }", "0.6", "0")]
    [InlineData("{ 0.5 eq { 1 } { 0 } ifelse }", "0.5", "1")]
    [InlineData("{ 0.5 ne { 1 } { 0 } ifelse }", "0.5", "0")]
    [InlineData("{ 1 eq { 1 } { 0 } ifelse }", "1", "1")]
    [InlineData("{ dup 0.2 gt exch 0.8 lt and { 1 } { 0 } ifelse }", "0.5", "1")]
    [InlineData("{ dup 0.2 lt exch 0.8 gt or { 1 } { 0 } ifelse }", "0.5", "0")]
    [InlineData("{ dup 0.2 gt exch 0.8 gt xor { 1 } { 0 } ifelse }", "0.5", "1")]
    [InlineData("{ 0.5 gt not { 1 } { 0 } ifelse }", "0.3", "1")]
    [InlineData("{ pop true { 1 } { 0 } ifelse }", "0", "1")]
    [InlineData("{ pop false { 1 } { 0 } ifelse }", "0", "0")]
    [InlineData("{ pop true false eq { 1 } { 0 } ifelse }", "0", "0")]
    [InlineData("{ pop true 1 eq { 1 } { 0 } ifelse }", "0", "0")]
    [InlineData("{ dup 0.5 lt { 0.25 lt { 10 } { 20 } ifelse } { pop 30 } ifelse }", "0.1", "10")]
    [InlineData("{ dup 0.5 lt { 0.25 lt { 10 } { 20 } ifelse } { pop 30 } ifelse }", "0.4", "20")]
    [InlineData("{ dup 0.5 lt { 0.25 lt { 10 } { 20 } ifelse } { pop 30 } ifelse }", "0.9", "30")]
    public void PostScriptFunction_Evaluate_BitwiseRelationalAndConditionalOperators_ChooseTheStandardResult(string program, string input, string expected)
    {
        // Arrange: the function of the program
        var function = Load(program, 1, 1);

        // Act: evaluate at the input
        var (succeeded, output) = Run(function, Numbers(input));

        // Assert: the result of the standard
        Assert.True(succeeded);
        Assert.Equal(Numbers(expected)[0], output[0], Precision);
    }

    /// <summary>
    ///     Proves that the stack operators <c>copy dup exch index pop roll</c> arrange the stack as the standard says,
    ///     with the outputs taken from the top of the stack, the lowest of them first.
    /// </summary>
    [Theory]
    [InlineData("{ dup }", "5", "5 5")]
    [InlineData("{ pop 1 2 exch }", "0", "2 1")]
    [InlineData("{ pop 1 2 2 copy }", "0", "1 2 1 2")]
    [InlineData("{ pop 1 2 0 copy }", "0", "1 2")]
    [InlineData("{ pop 10 20 30 2 index }", "0", "10 20 30 10")]
    [InlineData("{ pop 10 20 30 0 index }", "0", "10 20 30 30")]
    [InlineData("{ pop 1 2 3 3 1 roll }", "0", "3 1 2")]
    [InlineData("{ pop 1 2 3 3 -1 roll }", "0", "2 3 1")]
    [InlineData("{ pop 1 2 3 3 4 roll }", "0", "3 1 2")]
    [InlineData("{ pop 1 2 3 2 1 roll }", "0", "1 3 2")]
    [InlineData("{ pop 1 2 3 0 1 roll }", "0", "1 2 3")]
    [InlineData("{ pop 1 2 3 1 5 roll }", "0", "1 2 3")]
    [InlineData("{ pop 1 2 3 pop }", "0", "1 2")]
    [InlineData("{ 1 2 3 4 }", "0", "1 2 3 4")]
    public void PostScriptFunction_Evaluate_StackOperators_ArrangeTheStack(string program, string input, string expected)
    {
        // Arrange: the function of the program, with as many outputs as expected values
        var function = Load(program, 1, Numbers(expected).Length);

        // Act: evaluate at the input
        var (succeeded, output) = Run(function, Numbers(input));

        // Assert: the values on the top of the stack
        Assert.True(succeeded);
        Assert.Equal(Numbers(expected), output.Select(value => Math.Round(value, Precision)));
    }

    /// <summary>
    ///     Proves that comments and any white space are skipped, an empty program passes its inputs through, and the
    ///     inputs are clipped to the domain and the outputs to the range.
    /// </summary>
    [Fact]
    public void PostScriptFunction_Evaluate_CommentsDomainAndRange_ClippedAndSkipped()
    {
        // Arrange: a program with comments and odd white space, a pass-through of a domain [0, 1], and a program whose
        // result is beyond a range of [0, 1]
        var commented = Load("{ % double it\r\n\t2 \f mul % done\n}", 1, 1);
        var passThrough = Load("{ }", 1, 1, "0 1", "0 1");
        var ranged = Load("{ 10 mul }", 1, 1, "0 1", "0 1");

        // Act
        var doubled = Run(commented, [0.25]);
        var clippedInput = Run(passThrough, [5.0]);
        var clippedOutput = Run(ranged, [0.5]);

        // Assert
        Assert.Equal([0.5], doubled.Output);
        Assert.Equal([1.0], clippedInput.Output);
        Assert.Equal([1.0], clippedOutput.Output);
        Assert.Equal((4, 1, 1), (commented.FunctionType, commented.InputCount, commented.OutputCount));
    }

    /// <summary>
    ///     Proves that a function of several inputs and outputs takes its inputs in order and gives its outputs in order,
    ///     like the CMYK to RGB tint transform of a DeviceN color space.
    /// </summary>
    [Fact]
    public void PostScriptFunction_Evaluate_SeveralInputsAndOutputs_InOrder()
    {
        // Arrange: a transform of (c, m) to (1 - c, 1 - m, 0.5)
        var function = Load("{ 1 exch sub exch 1 exch sub exch 0.5 }", 2, 3, "0 1 0 1", "0 1 0 1 0 1");

        // Act
        var (succeeded, output) = Run(function, [0.25, 0.75]);

        // Assert
        Assert.True(succeeded);
        Assert.Equal([0.75, 0.25, 0.5], output);
    }

    /// <summary>
    ///     Proves that a defect that only shows at run time fails the evaluation without throwing, with outputs of 0:
    ///     an empty stack, a division by zero, a number outside the domain of an operator, a wrong type, a result that is
    ///     not finite, a count that is out of range, and fewer values or a boolean where the outputs are.
    /// </summary>
    [Theory]
    [InlineData("{ pop pop }")]
    [InlineData("{ pop }")]
    [InlineData("{ 0 div }")]
    [InlineData("{ pop 1 0 idiv }")]
    [InlineData("{ pop 1 0 mod }")]
    [InlineData("{ pop -1 sqrt }")]
    [InlineData("{ pop 0 ln }")]
    [InlineData("{ pop -1 log }")]
    [InlineData("{ pop 0 0 atan }")]
    [InlineData("{ pop 1e300 1e300 mul }")]
    [InlineData("{ pop 10 400 exp }")]
    [InlineData("{ pop -8 0.5 exp }")]
    [InlineData("{ pop 99999999999 cvi }")]
    [InlineData("{ pop 1.5 2 mod }")]
    [InlineData("{ pop 1 true add }")]
    [InlineData("{ pop 1 true and }")]
    [InlineData("{ pop 1.5 not }")]
    [InlineData("{ pop 1.5 3 and }")]
    [InlineData("{ pop 3 1.5 or }")]
    [InlineData("{ pop 3 4294967296 xor }")]
    [InlineData("{ pop 1.5 1 bitshift }")]
    [InlineData("{ pop -2147483648 -1 idiv 0 and }")]
    [InlineData("{ pop -2147483648 -1 idiv not }")]
    [InlineData("{ pop -2147483648 -1 idiv 1 bitshift }")]
    [InlineData("{ pop -2147483648 -1 idiv cvi }")]
    [InlineData("{ pop 1 { 2 } if }")]
    [InlineData("{ pop 1 -1 index }")]
    [InlineData("{ pop 1 5 index }")]
    [InlineData("{ pop 1 2 5 copy }")]
    [InlineData("{ pop 1 -1 copy }")]
    [InlineData("{ pop 1 2 5 1 roll }")]
    [InlineData("{ pop 1 2 -1 1 roll }")]
    [InlineData("{ pop true }")]
    [InlineData("{ pop true pop }")]
    [InlineData("{ pop -2147483648 abs 2 idiv }")]
    [InlineData("{ pop -2147483648 neg 2 mod }")]
    [InlineData("{ pop -2147483649 2 idiv }")]
    public void PostScriptFunction_Evaluate_RuntimeDefects_FailWithZeroOutputs(string program)
    {
        // Arrange: a one-input, one-output function whose output range is 5 to 9 so that the zero is clipped into it
        var function = Load(program, 1, 1, "0 1", "5 9");
        Span<double> output = [7.0];

        // Act: evaluate; none may throw
        var succeeded = function.Evaluate([0.5], output);

        // Assert: a failure, with the zero clipped to the range
        Assert.False(succeeded);
        Assert.Equal(5.0, output[0]);
    }

    /// <summary>
    ///     Proves that a program that pushes more values than the stack holds (100) fails, and one that fills it
    ///     exactly does not.
    /// </summary>
    [Fact]
    public void PostScriptFunction_Evaluate_StackOfOneHundred_OverflowFails()
    {
        // Arrange: 99 duplications on the one input fill the stack of 100; one more overflows it
        var full = Load("{ " + string.Join(' ', Enumerable.Repeat("dup", 99)) + " }", 1, 1);
        var over = Load("{ " + string.Join(' ', Enumerable.Repeat("dup", 100)) + " }", 1, 1);

        // Act
        var filled = Run(full, [1.0]);
        var overflowed = Run(over, [1.0]);

        // Assert: the full stack is fine and its top is the output; the overflow is a failure
        Assert.True(filled.Succeeded);
        Assert.Equal([1.0], filled.Output);
        Assert.False(overflowed.Succeeded);
    }

    /// <summary>
    ///     Proves that programs that are not in the language of the standard are not loaded: no braces, text after the
    ///     program, an unknown operator or a string, a block that no <c>if</c> or <c>ifelse</c> uses, the wrong number
    ///     of blocks, and an unclosed block.
    /// </summary>
    [Theory]
    [InlineData("2 mul")]
    [InlineData("{ 2 mul } 3")]
    [InlineData("{ 2 mul } }")]
    [InlineData("{ 2 mul")]
    [InlineData("{ foo }")]
    [InlineData("{ (abc) pop }")]
    [InlineData("{ /name pop }")]
    [InlineData("{ 16#FF pop }")]
    [InlineData("{ { 1 } }")]
    [InlineData("{ { 1 } pop }")]
    [InlineData("{ true if }")]
    [InlineData("{ true { 1 } ifelse }")]
    [InlineData("{ true { 1 } { 2 } if }")]
    [InlineData("{ true { 1 } { 2 } { 3 } ifelse }")]
    [InlineData("{ true { 1 if }")]
    [InlineData("{ 1e999 pop }")]
    [InlineData("{ 2 loop }")]
    [InlineData("")]
    public void PostScriptFunction_Load_MalformedPrograms_Null(string program)
    {
        // Arrange / Act: load the program as a function of one input and one output
        var function = Create(program, 1, 1, "0 1", "0 1");

        // Assert: not loaded
        Assert.Null(function);
    }

    /// <summary>
    ///     Proves that the limits of the compiler hold: blocks nest at most 16 deep, a program has at most 8,192
    ///     instructions, and its source is at most 256 KiB.
    /// </summary>
    [Fact]
    public void PostScriptFunction_Load_BeyondTheLimits_Null()
    {
        // Arrange: programs that nest 16 and 17 deep, have 8,192 and 8,193 instructions, and are just above 256 KiB
        var nested16 = Create(Nested(16), 1, 1, "0 1", "0 1");
        var nested17 = Create(Nested(17), 1, 1, "0 1", "0 1");
        var atLimit = Create("{ " + string.Concat(Enumerable.Repeat("0 pop ", 4096)) + "}", 1, 1, "0 1", "0 1");
        var overLimit = Create("{ " + string.Concat(Enumerable.Repeat("0 pop ", 4096)) + "0 }", 1, 1, "0 1", "0 1");
        var tooLarge = Create("{ " + new string(' ', 256 * 1024) + " }", 1, 1, "0 1", "0 1");

        // Assert: the limits are inclusive
        Assert.NotNull(nested16);
        Assert.Null(nested17);
        Assert.NotNull(atLimit);
        Assert.Null(overLimit);
        Assert.Null(tooLarge);
    }

    /// <summary>
    ///     Proves that a type 4 function needs a stream, a domain, and a range, and that the domain may have at most 32
    ///     inputs, the range 32 outputs.
    /// </summary>
    [Fact]
    public void PostScriptFunction_Load_DictionaryWithoutRangeOrManyInputs_Null()
    {
        // Arrange: a function that is a dictionary, one without a range, with 33 inputs, and with 33 outputs
        var resolver = new TestObjectResolver();
        var dictionary = Dictionary(1, 1, "0 1", "0 1");
        var withoutRange = Dictionary(1, 1, "0 1", "0 1");
        withoutRange.Remove("Range");

        // Act / Assert
        Assert.False(PdfFunction.TryLoad(resolver, dictionary, out _, out _));
        Assert.False(PdfFunction.TryLoad(resolver, new PdfStream(withoutRange, PdfTestFileBuilder.Latin1("{ }")), out _, out _));
        Assert.Null(Create("{ }", 33, 1, string.Join(' ', Enumerable.Repeat("0 1", 33)), "0 1"));
        Assert.Null(Create("{ }", 1, 33, "0 1", string.Join(' ', Enumerable.Repeat("0 1", 33))));
        Assert.NotNull(Create("{ }", 32, 32, string.Join(' ', Enumerable.Repeat("0 1", 32)), string.Join(' ', Enumerable.Repeat("0 1", 32))));
    }

    /// <summary>
    ///     Loads a PostScript calculator function, asserting that there is one.
    /// </summary>
    /// <param name="program">The program.</param>
    /// <param name="inputs">The number of inputs.</param>
    /// <param name="outputs">The number of outputs.</param>
    /// <param name="domain">The domain, or null for −1,000 to 1,000 for each input.</param>
    /// <param name="range">The range, or null for −1,000 to 1,000 for each output.</param>
    /// <returns>The function.</returns>
    private static PdfFunction Load(string program, int inputs, int outputs, string? domain = null, string? range = null)
    {
        var function = Create(program, inputs, outputs, domain, range);
        Assert.NotNull(function);
        return function;
    }

    /// <summary>
    ///     Loads a PostScript calculator function.
    /// </summary>
    /// <param name="program">The program.</param>
    /// <param name="inputs">The number of inputs.</param>
    /// <param name="outputs">The number of outputs.</param>
    /// <param name="domain">The domain, or null for −1,000 to 1,000 for each input.</param>
    /// <param name="range">The range, or null for −1,000 to 1,000 for each output.</param>
    /// <returns>The function; null when it cannot be loaded.</returns>
    private static PdfFunction? Create(string program, int inputs, int outputs, string? domain = null, string? range = null) =>
        PdfFunction.TryLoad(
            new TestObjectResolver(),
            new PdfStream(Dictionary(inputs, outputs, domain, range), PdfTestFileBuilder.Latin1(program)),
            out var function,
            out _)
            ? function
            : null;

    /// <summary>
    ///     Makes the dictionary of a type 4 function.
    /// </summary>
    /// <param name="inputs">The number of inputs.</param>
    /// <param name="outputs">The number of outputs.</param>
    /// <param name="domain">The domain, or null for −1,000 to 1,000 for each input.</param>
    /// <param name="range">The range, or null for −1,000 to 1,000 for each output.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary Dictionary(int inputs, int outputs, string? domain, string? range) => new()
    {
        ["FunctionType"] = new PdfInteger(4),
        ["Domain"] = new PdfArray(Numbers(domain ?? string.Join(' ', Enumerable.Repeat("-1000 1000", inputs))).Select(value => (PdfObject)new PdfReal(value))),
        ["Range"] = new PdfArray(Numbers(range ?? string.Join(' ', Enumerable.Repeat("-1000 1000", outputs))).Select(value => (PdfObject)new PdfReal(value))),
    };

    /// <summary>
    ///     Evaluates a function.
    /// </summary>
    /// <param name="function">The function.</param>
    /// <param name="input">The inputs.</param>
    /// <returns>Whether the evaluation succeeded, and the outputs.</returns>
    private static (bool Succeeded, double[] Output) Run(PdfFunction function, double[] input)
    {
        var output = new double[function.OutputCount];
        var succeeded = function.Evaluate(input, output);
        return (succeeded, output);
    }

    /// <summary>
    ///     Reads numbers from text.
    /// </summary>
    /// <param name="text">The numbers separated by spaces; may be empty.</param>
    /// <returns>The numbers.</returns>
    private static double[] Numbers(string text) =>
        [.. text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(item => double.Parse(item, System.Globalization.CultureInfo.InvariantCulture))];

    /// <summary>
    ///     Writes a program whose blocks nest to a depth, the program itself counting as the first.
    /// </summary>
    /// <param name="depth">The depth, at least 1.</param>
    /// <returns>The program text.</returns>
    private static string Nested(int depth)
    {
        var body = "pop 1";
        for (var level = 1; level < depth; level++)
        {
            body = "true { " + body + " } if";
        }

        return "{ " + body + " }";
    }
}
