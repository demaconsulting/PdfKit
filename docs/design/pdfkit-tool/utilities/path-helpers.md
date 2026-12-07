### PathHelpers

![Utilities Structure](UtilitiesView.svg)

#### Purpose

`PathHelpers` is a static utility class for file paths. Its responsibility is to prepare paths
safely: it combines two path segments while verifying that the result does not escape the base
directory, protecting callers from string-level path-traversal attacks, and it creates the
missing folder of an output file before the file is written.

#### Data Model

`PathHelpers` holds no instance state. The class is `internal static` with no fields or
properties. `SafePathCombine` performs no file-system I/O; `CreateParentDirectory` creates
folders on the file system.

#### Key Methods

**SafePathCombine**: Safely combines a base path and a relative path.

- *Parameters*: `string basePath` — the base directory path; `string relativePath` — the
  relative path to append.
- *Returns*: `string` — the pre-resolved combined path (preserves the caller's
  relative/absolute style).
- *Preconditions*: Both `basePath` and `relativePath` are non-null.
- *Postconditions*: The returned path, when resolved to absolute form, is contained within
  `basePath`.

Validation steps: (1) reject null inputs via `ArgumentNullException.ThrowIfNull`; (2) reject a
rooted `relativePath` (`Path.IsPathRooted`); (3) call `Path.Join(basePath, relativePath)` to
produce the candidate path; (4) resolve both `basePath` and the candidate to absolute form with
`Path.GetFullPath`; (5) accept the candidate only when it equals the absolute base or starts with
the absolute base followed by a directory separator (ordinal comparison on every platform); (6)
return the pre-resolved `combinedPath` from step 3.

`Path.Join` is used rather than `Path.Combine` because `Path.Combine` silently discards the base
when a later segment is rooted; rooted components are rejected explicitly in step 2 instead. The
separator-terminated prefix in step 5 keeps a sibling that only shares the name prefix (for
example `project2` next to `project`) from passing as a child, and a name that merely starts with
double dots (for example `"..data"`) stays inside the base and is accepted. The comparison is
ordinal because case sensitivity is a property of the volume, not of the operating system (macOS
and Windows both support case-sensitive folders); both sides derive from the same base, so only a
caller-supplied case variant of a base folder name is rejected, which is the safe outcome.

**CreateParentDirectory**: Creates the folder that will hold an output file.

- *Parameters*: `string filePath` — path of the output file, absolute or relative to the
  current directory.
- *Returns*: `void`.
- *Preconditions*: `filePath` is non-null and not empty or blank.
- *Postconditions*: The folder of `filePath` exists; the file itself is not created.

Steps: (1) reject a null, empty, or blank path via `ArgumentException.ThrowIfNullOrWhiteSpace`;
(2) resolve the path
with `Path.GetFullPath` and take its folder with `Path.GetDirectoryName`, returning when there
is none (a root path); (3) call `Directory.CreateDirectory`, which creates every missing folder
and leaves an existing folder unchanged. Every output path the tool writes passes through this
method, so a missing output folder is handled in one place.

#### Error Handling

`SafePathCombine` throws `ArgumentNullException` for null inputs. It throws `ArgumentException`
(`"Invalid path component: {relativePath}"`) when `relativePath` is rooted or the combined path
escapes the base directory. `NotSupportedException` and `PathTooLongException` may propagate from
underlying BCL path operations (`Path.Join`, `Path.GetFullPath`). No logging or error accumulation is
performed; callers receive exceptions directly.

`CreateParentDirectory` throws `ArgumentNullException` for a null path and `ArgumentException`
for an empty or blank path, and propagates
`ArgumentException` (a malformed path, such as one with a NUL character), `NotSupportedException`
(an unsupported path format), `IOException` (for example, a file has the folder's name, or
`PathTooLongException`), and `UnauthorizedAccessException` from the BCL. It does not report errors
itself; callers turn these exceptions into an `Error:` message and exit code 1.

#### Dependencies

- **.NET BCL** — `Path`, `Directory`, `ArgumentNullException`, and related types are the only
  dependencies. No other tool units or subsystems are used.

#### Callers

- **Validation** — calls `PathHelpers.CreateParentDirectory` before writing the results file.
  Its log and temporary directory paths join fixed, known-relative names with `Path.Join`, so
  they do not need `SafePathCombine`.
- **Context** — calls `PathHelpers.CreateParentDirectory` before opening the log file.
