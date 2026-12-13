package PdfKitCore_PdfContentDevice {
    private import SoftwareItemMetadata::*;
    private import PdfKitCore_PdfGraphicsState::*;
    private import PdfKitCore_PdfPath::*;
    private import PdfKitCore_PdfContentParser::*;
    private import PdfKitCore_PdfContentOperation::*;
    private import PdfKitCore_PdfMatrix::*;
    private import PdfKitCore_PdfDocumentFont::*;
    private import PdfKitCore_PdfPage::*;
    private import PdfKitCore_PdfObject::*;
    private import PdfKitCore_PdfName::*;
    private import PdfKitCore_PdfDictionary::*;
    private import PdfKitCore_PdfStream::*;
    private import PdfKitCore_PdfException::*;

    part def PdfContentDevice {
        doc /* The public device base class whose event methods do nothing unless overridden and which can ask the interpreter to stop the current run, the immutable event values for content runs, glyphs, paths, clips (with the glyphs of a text clip), images, shadings, marked content, operations, and graphics state saves and restores, and the scope chain (with the resources of each content run and a lookup of named resources that never throws or reports for a damaged document), location, and marked-content node that tell where each event comes from and what encloses it and whether it is in optional content that is off (a flag on the content-carrying events, sequences, and scopes). */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentDevice.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfGlyphEvent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfPathEvent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfClipEvent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfClipKind.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfImageEvent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfShadingEvent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfMarkedContentEvent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfOperationEvent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfStateEvent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfStateEventCause.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentScopeEvent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentScope.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentScopeKind.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfContentLocation.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/PdfMarkedContent.cs",
                "src/DemaConsulting.PdfKit.Core/Interpretation/ResourceLookup.cs"
            );
            testFiles = ("test/DemaConsulting.PdfKit.Core.Tests/Interpretation/PdfContentDeviceTests.cs");
            designFiles = ("docs/design/pdfkit-core/interpretation/pdf-content-device.md");
            verificationFiles = ("docs/verification/pdfkit-core/interpretation/pdf-content-device.md");
            requirementFiles = ("docs/reqstream/pdfkit-core/interpretation/pdf-content-device.yaml");
        }
    }

    // Every event carries the graphics state; path and clip events carry paths
    dependency PdfContentDevice to PdfGraphicsState;
    dependency PdfContentDevice to PdfPath;

    // Devices receive the issues of parsing and interpretation, and the operations of operation and inline image
    // events; events carry matrices
    dependency PdfContentDevice to PdfContentParser;
    dependency PdfContentDevice to PdfContentOperation;
    dependency PdfContentDevice to PdfMatrix;

    // Glyph events and Type 3 scopes carry the decoded font
    dependency PdfContentDevice to PdfDocumentFont;

    // Page scopes carry the page; events carry rectangles and quadrilaterals
    dependency PdfContentDevice to PdfPage;

    // Events carry names, property lists, image dictionaries, streams, and shadings
    dependency PdfContentDevice to PdfObject;
    dependency PdfContentDevice to PdfName;
    dependency PdfContentDevice to PdfDictionary;
    dependency PdfContentDevice to PdfStream;

    // The resource lookup of a scope catches the exceptions of resolving damaged objects
    dependency PdfContentDevice to PdfException;

    // An image event describes its image as a page image of the extractor, read by the extractor's image describer
    // (the qualified name avoids a cyclic import: the extractor is itself a device)
    dependency PdfContentDevice to PdfKitCore_PdfImageExtractor::PdfImageExtractor;
}
