namespace DemaConsulting.PdfKit;

/// <summary>
///     Why a <see cref="PdfFunction"/> could not be loaded (<see cref="PdfFunction.TryLoad"/>) or evaluated
///     (<see cref="PdfFunction.TryEvaluate"/>).
/// </summary>
/// <remarks>
///     The values separate the cases a consumer reports differently: a feature PdfKit does not read (a function the
///     file is right to contain) from damage in the file from a limit PdfKit refuses to go beyond. The matching
///     catalog codes of <see cref="PdfErrorCodes"/> are <see cref="PdfErrorCodes.FeatureUnsupported"/>,
///     <see cref="PdfErrorCodes.FormatMalformed"/>, and <see cref="PdfErrorCodes.LimitExceeded"/>.
/// </remarks>
public enum PdfFunctionFailure
{
    /// <summary>
    ///     There was no failure.
    /// </summary>
    None = 0,

    /// <summary>
    ///     The function is of a kind PdfKit does not support: a <c>/FunctionType</c> other than 0, 2, 3, and 4, or a
    ///     sampled function whose <c>/BitsPerSample</c> is not one the standard allows, or whose data uses an image
    ///     compression filter or a filter PdfKit does not know.
    /// </summary>
    Unsupported = 1,

    /// <summary>
    ///     The function is damaged: the object is missing or not a function, an entry is missing or has the wrong type
    ///     or length, a function contains itself, a stream or program cannot be read, or (when evaluating) the program
    ///     divides by zero, underflows its stack, leaves a boolean as its result, or gives a result that is NaN or
    ///     infinite.
    /// </summary>
    Malformed = 2,

    /// <summary>
    ///     A limit was exceeded: too many inputs or outputs, too many samples or too large sample data, stitching nested
    ///     too deep or more than 1,024 functions in all, a PostScript program too large or nested too deeply (when
    ///     loading), or an evaluation that runs out of its instruction budget or operand stack.
    /// </summary>
    LimitExceeded = 3,
}
