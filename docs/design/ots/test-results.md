## TestResults

This document describes the integration and usage design for the `TestResults` OTS software item
(the `DemaConsulting.TestResults` NuGet package).

### Purpose

TestResults provides the in-memory test-result model and the TRX and JUnit serializers that the tool
uses to write its self-validation results (`--validate --results <file>`) as a machine-readable file
that CI systems and ReqStream consume. Like the other DEMA Consulting packages that this repository
uses, it is produced by another repository and is treated as an OTS item.

### Features Used

- **`TestResults`**, **`TestResult`**, and **`TestOutcome`** — collect the name, duration, and outcome
  of each self-validation test.
- **`TrxSerializer.Serialize`** — writes the results as a TRX file for a `.trx` results path.
- **`JUnitSerializer.Serialize`** — writes the results as JUnit XML for a `.xml` results path.

### Integration Pattern

`Validation` is the only unit that uses the package. It builds a `TestResults` collection while the
self-validation tests run, serializes it in the format selected by the extension of the results path,
and writes the text to that path. No TestResults type appears in any public signature. The package
version is a plain (minimum) version in the project files of the tool and of the OTS integration tests
(`test/OtsSoftwareTests/`), kept at the same version by Dependabot; upgrading it requires re-running the tests and
a review of this design.
