package PdfKitCore_PdfFunction {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfArray::*;
    private import PdfKitCore_PdfStream::*;

    part def PdfFunction {
        doc /* The public PDF function model: loads a function object (function dictionary or stream, direct or by reference, or an array of functions as a shading holds them) into a typed function of type 0 (sampled, multilinear interpolation with Encode, Decode, and 1 to 32 bits per sample), 2 (exponential interpolation), 3 (stitching, with cycle detection and depth and count limits), or 4 (through the PostScript unit), throwing from Load and LoadAll, and reporting a failure result from TryLoad and TryLoadAll, for anything damaged or beyond a limit; evaluates a function with domain clipping of inputs and range clipping of outputs, no allocation, and a result that says whether the function failed at run time; reports the stitching Breakpoints, an EstimatedCost, and the reason (unsupported, malformed, limit exceeded) a function could not be loaded or evaluated. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Functions/PdfFunction.cs",
                "src/DemaConsulting.PdfKit.Core/Functions/PdfFunctionFailure.cs",
                "src/DemaConsulting.PdfKit.Core/Functions/FunctionLoader.cs",
                "src/DemaConsulting.PdfKit.Core/Functions/PdfSampledFunction.cs",
                "src/DemaConsulting.PdfKit.Core/Functions/PdfExponentialFunction.cs",
                "src/DemaConsulting.PdfKit.Core/Functions/PdfStitchingFunction.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Functions/PdfFunctionTests.cs");
            designFiles = ("docs/design/pdfkit-core/functions/pdf-function.md");
            verificationFiles = ("docs/verification/pdfkit-core/functions/pdf-function.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/functions/pdf-function.yaml");
        }
    }

    // Reads function dictionaries, streams, and arrays, and decodes the samples of a sampled function through the
    // filters of its stream with a limit on the output
    dependency PdfFunction to PdfObject;
    dependency PdfFunction to PdfDictionary;
    dependency PdfFunction to PdfArray;
    dependency PdfFunction to PdfStream;

    // Compiles and runs the program of a type 4 function
    dependency PdfFunction to PdfKitCore_PostScriptFunction::PostScriptFunction;
}
