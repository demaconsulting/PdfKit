### PdfImportOptions

#### Verification Approach

The `PdfImportOptions` unit is verified with unit tests in `Document/PdfImportOptionsTests.cs`. The unit is a data
holder with no dependencies beyond an enumeration, so the tests use the real class; nothing is mocked. How the options
change an import is verified by the *PageFeatureEditor* and *PdfDocument* scenarios, which drive imports with them.

#### Test Environment

N/A - standard test environment.

#### Acceptance Criteria

- All unit tests pass with zero failures on every target framework.
- The defaults import outlines, form fields, and structure, without titles or a structure wrapper, and leave the
  document information alone; the shared default instance is one object.
- Initialized values are kept, and initializing a new instance does not change the shared default.

#### Test Scenarios

**PdfImportOptions_Default_ImportsFeaturesButNotInfo**: the default options import outlines, form fields, and
structure, have no outline title and no structure wrapper, and do not copy the document information; the `Default`
property returns the same instance every time. This scenario is tested by
`PdfImportOptions_Default_ImportsFeaturesButNotInfo`.

**PdfImportOptions_Init_ValuesSetAndImmutableDefaultUnchanged**: an instance initialized with every option off, a
title, a wrapper type, and the information copy reports those values, and the shared default still reports the default
values. This scenario is tested by `PdfImportOptions_Init_ValuesSetAndImmutableDefaultUnchanged`.
