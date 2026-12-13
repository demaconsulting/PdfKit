package PdfKitCore_PostScriptFunction {
    private import SoftwareItemMetadata::*;

    part def PostScriptFunction {
        doc /* The PostScript calculator function (type 4, ISO 32000-2 §7.10.5): compiles the loop-free program once into instructions (if and ifelse blocks become forward jumps; at most 256 KiB, 8,192 instructions, and 16 blocks deep), and evaluates it many times on an operand stack of 100 values with every operator of the standard (arithmetic, relational, boolean, bitwise, conditional, and stack operators), at most 65,536 instructions per evaluation, and every run-time defect (stack underflow or overflow, wrong types, division by zero, results that are not finite, counts out of range) reported as a failed evaluation without an exception. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Functions/PostScriptFunction.cs",
                "src/DemaConsulting.PdfKit.Core/Functions/PostScriptCompiler.cs",
                "src/DemaConsulting.PdfKit.Core/Functions/PostScriptInstruction.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Functions/PostScriptFunctionTests.cs");
            designFiles = ("docs/design/pdfkit-core/functions/post-script-function.md");
            verificationFiles = ("docs/verification/pdfkit-core/functions/post-script-function.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/functions/post-script-function.yaml");
        }
    }
}
