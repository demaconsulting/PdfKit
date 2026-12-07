## TestResults Verification

This document provides the verification evidence for the TestResults OTS software item.
Requirements for this OTS item are defined in the TestResults OTS Software Requirements document.

### Required Functionality

TestResults (`PdfKit-OTS-TestResults-Trx` and `PdfKit-OTS-TestResults-JUnit`) shall serialize
the self-validation results of the tool to TRX and JUnit XML files.

### Verification Approach

TestResults is a runtime library with no self-validation mode, so it is verified by integration test
evidence from the tests of the tool, which run the real self-validation with the real package and
check the files it writes, in-process and through the built tool. The package is not mocked.

### Test Scenarios

**TRX Results**: A self-validation run with a `.trx` results path writes a TRX test run. This
scenario is tested by `Validation_Run_WithTrxResultsFile_WritesTrxFile` and
`PdfKitTool_ValidateWithTrxResults_Requested_GeneratesTrxFile`.

**JUnit Results**: A self-validation run with a `.xml` results path writes a JUnit document. This
scenario is tested by `Validation_Run_WithXmlResultsFile_WritesXmlFile` and
`PdfKitTool_ValidateWithXmlResults_Requested_GeneratesJUnitFile`.
