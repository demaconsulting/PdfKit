package PdfKitCore_CffFontReader {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_StandardEncodings::*;
    private import PdfKitCore_PdfException::*;

    part def CffFontReader {
        doc /* Reads the parts of an embedded CFF font program that map codes, glyph names, and CIDs to glyph IDs: the header and the Name, Top DICT, and String INDEXes, the Top DICT's ROS, FontMatrix, charset, Encoding, and CharStrings entries, the charset (ISOAdobe or formats 0 to 2; names from the 391 CFF standard strings or CIDs for CID-keyed programs), and the built-in encoding (Standard or formats 0 and 1 with supplements), bounded and tolerant, without interpreting charstrings. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Fonts/CffFontReader.cs",
                "src/DemaConsulting.PdfKit.Core/Fonts/CffStandardStrings.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Fonts/CffFontReaderTests.cs");
            designFiles = ("docs/design/pdfkit-core/fonts/cff-font-reader.md");
            verificationFiles = ("docs/verification/pdfkit-core/fonts/cff-font-reader.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/fonts/cff-font-reader.yaml");
        }
    }

    // Names the codes of the predefined Standard encoding and holds the built-in encoding as a StandardEncoding
    dependency CffFontReader to StandardEncodings;

    // Reports structural defects internally and catches them as warnings
    dependency CffFontReader to PdfException;
}
