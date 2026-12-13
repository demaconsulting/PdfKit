package PdfKitCore_FunctionsSubsystem {
    public import PdfKitCore_PdfFunction::*;
    public import PdfKitCore_PostScriptFunction::*;
    private import SoftwareItemMetadata::*;

    part def FunctionsSubsystem {
        doc /* Reads PDF functions (ISO 32000-2 §7.10: sampled, exponential interpolation, stitching, and PostScript calculator) into a typed, immutable model and evaluates them with domain and range clipping and no allocation, with bounded loading (sample tables, stitching depth, and PostScript programs) and failures at run time reported without exceptions. Component values only: no pixels and no color management. */

        metadata info : SoftwareInfo {
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Functions/FunctionsSubsystemTests.cs");
            designFiles = ("docs/design/pdfkit-core/functions.md");
            verificationFiles = ("docs/verification/pdfkit-core/functions.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/functions.yaml");
        }

        part pdfFunction : PdfFunction;
        part postScriptFunction : PostScriptFunction;
    }
}
