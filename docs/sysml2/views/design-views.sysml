// Views rendered into docs/design/generated/ for the Design document.
// Per SysML2Tools syntax, 'expose' is only valid inside a named 'view' usage
// (not a 'view def' definition), and it - not 'render' - is what scopes the
// rendered diagram content.
package PdfKitDesignViews {
    private import StandardViewDefinitions::*;
    private import PdfKitCore::*;
    private import PdfKitLayout::*;
    private import PdfKitSigning::*;
    private import PdfKitCjk::*;
    private import PdfKitTool::*;

    // Five systems, so the overview exposes each system's part def: every system draws as a
    // frame with its direct subsystem and unit usages nested inside. Documentation and comments
    // are filtered out so the overview stays readable.
    view SoftwareStructureView : InterconnectionView {
        expose PdfKitCore::PdfKitCoreSystem;
        expose PdfKitLayout::PdfKitLayoutSystem;
        expose PdfKitSigning::PdfKitSigningSystem;
        expose PdfKitCjk::PdfKitCjkSystem;
        expose PdfKitTool::PdfKitToolSystem;
        filter not (@SysML::Documentation);
        filter not (@SysML::Comment);
    }

    view PdfKitCoreView {
        expose PdfKitCoreSystem;
    }

    view PdfKitLayoutView {
        expose PdfKitLayoutSystem;
    }

    view PdfKitSigningView {
        expose PdfKitSigningSystem;
    }

    view PdfKitCjkView {
        expose PdfKitCjkSystem;
    }

    view PdfKitToolView {
        expose PdfKitToolSystem;
    }

    view ObjectsView {
        expose ObjectsSubsystem;
    }

    view FiltersView {
        expose FiltersSubsystem;
    }

    view ParsingView {
        expose ParsingSubsystem;
    }

    view SecurityView {
        expose SecuritySubsystem;
    }

    view FunctionsView {
        expose FunctionsSubsystem;
    }

    view DocumentView {
        expose DocumentSubsystem;
    }

    view WritingView {
        expose WritingSubsystem;
    }

    view FontsView {
        expose FontsSubsystem;
    }

    view ImagesView {
        expose ImagesSubsystem;
    }

    view ContentView {
        expose ContentSubsystem;
    }

    view InterpretationView {
        expose InterpretationSubsystem;
    }

    view ExtractionView {
        expose ExtractionSubsystem;
    }

    view StructureView {
        expose StructureSubsystem;
    }

    view StructureWritingView {
        expose StructureWritingSubsystem;
    }

    view CliView {
        expose CliSubsystem;
    }

    view SelfTestView {
        expose SelfTestSubsystem;
    }

    view CommandsView {
        expose CommandsSubsystem;
    }

    view ToolchainView : InterconnectionView {
        expose OtsTools::Toolchain;
        filter not (@SysML::Documentation);
    }
}
