## Utilities

![Utilities Structure](UtilitiesView.svg)

### Overview

The `Utilities` subsystem provides shared utility functions for the PdfKit Tool. It
supplies reusable, independently testable helpers consumed by other subsystems. Its primary
responsibility is safe file-path manipulation, protecting callers from path-traversal
vulnerabilities when constructing paths from caller-supplied inputs. The `Utilities` subsystem
contains one unit: `PathHelpers`.

### Interfaces

**PathHelpers.SafePathCombine**: Combines a base path and a relative path, rejecting any result
that escapes the base directory.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts `string basePath` and `string relativePath`. Returns the combined path
  produced by `Path.Join(basePath, relativePath)` after verifying that the resolved result
  remains within `basePath`. Preserves the caller's relative/absolute style in the return value.
- *Constraints*: Throws `ArgumentNullException` for null inputs; throws `ArgumentException`
  when `relativePath` is rooted or the combined path escapes the base directory; may propagate
  `NotSupportedException` or `PathTooLongException` from underlying BCL path operations.

**PathHelpers.CreateParentDirectory**: Creates the folder that will hold an output file.

- *Type*: In-process .NET static method.
- *Role*: Provider.
- *Contract*: Accepts `string filePath`. Creates every missing folder of the file's path; an
  existing folder is left unchanged. Does not create the file.
- *Constraints*: Throws `ArgumentNullException` for a null path and `ArgumentException` for an
  empty, blank, or invalid path; propagates `IOException` and `UnauthorizedAccessException` when a
  folder cannot be created. Callers report these as errors.

### Design

The `Utilities` subsystem contains only the `PathHelpers` unit. It has no dependencies on other
tool units or subsystems; it uses only .NET BCL types (`Path`, `Directory`,
`ArgumentNullException`).

`PathHelpers.SafePathCombine` is a pure utility method: it performs no file-system I/O, holds
no state, and throws immediately on invalid input. It is the helper for joining a caller-supplied
path component under a base directory; code that joins fixed, known-relative names (such as the
`SelfTest` subsystem's log and temporary directory paths) uses `Path.Join` directly.

`PathHelpers.CreateParentDirectory` is the one place that prepares an output file path: every
output file the tool writes (the `--log` file opened by `Context` and the `--results` file
written by `Validation`) passes through it first, so a missing folder is created the same way
everywhere.
