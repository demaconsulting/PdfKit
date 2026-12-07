// Views rendered into docs/design/generated/ for the Design document.
// Per SysML2Tools syntax, 'expose' is only valid inside a named 'view' usage
// (not a 'view def' definition), and it - not 'render' - is what scopes the
// rendered diagram content.
package PdfKitDesignViews {
    private import StandardViewDefinitions::*;
    private import PdfKitCore::*;

    view SoftwareStructureView : InterconnectionView {
        expose PdfKitCore::PdfKitCoreSystem;
    }

    view PdfKitCoreView {
        expose PdfKitCoreSystem;
    }

    view ToolchainView : InterconnectionView {
        expose OtsTools::Toolchain;
        filter not (@SysML::Documentation);
    }
}
