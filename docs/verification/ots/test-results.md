## TestResults Verification

This document provides the verification evidence for the TestResults OTS software item.
Requirements for this OTS item are defined in the TestResults OTS Software Requirements document.

### Required Functionality

TestResults (`PdfKit-OTS-TestResults-Trx` and `PdfKit-OTS-TestResults-JUnit`) shall serialize
the self-validation results of the tool to TRX and JUnit XML files.

### Verification Approach

TestResults is a runtime library with no self-validation mode, so it is verified by integration tests
in `test/OtsSoftwareTests/TestResultsTests.cs`, the repository-level project for runtime OTS
evidence. The project references the package directly, at the version that the tool references, and not
through the tool, so the evidence stays separate from the tests of PdfKitTool. The tests fill a
result collection the way the self-validation of the tool does (a name, class name, code base,
outcome, duration, and error message per test), serialize it with the real package, and check the
XML both as a document and by reading it back through the package. The package is not mocked.

The tests of PdfKitTool separately verify that `--validate --results` writes these files; they are
evidence for the PdfKitTool requirements, not for this item.

### Test Scenarios

**TRX Results**: A collection of one passed and one failed test serializes to a TRX `TestRun`
with one `UnitTestResult` per test that keeps its name and outcome, and the names and outcomes
survive a round trip. This scenario is tested by
`TestResults_TrxSerializer_PassedAndFailedResults_WritesValidTrx`.

**JUnit Results**: The same collection serializes to a JUnit document with one `testcase` per test
and a `failure` element only for the failed test, and the names and outcomes survive a round trip.
This scenario is tested by `TestResults_JUnitSerializer_PassedAndFailedResults_WritesValidJUnit`.
