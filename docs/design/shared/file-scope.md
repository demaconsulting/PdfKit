## FileScope

This document describes the integration and usage design for the `FileScope` Shared Package (the
`DemaConsulting.FileScope` NuGet package). FileScope is produced by another repository of the same program, so this
document records the advertised features that the `pdfkit` tool relies on and how the tool consumes them, not the design
of the package.

### Advertised Features Consumed

Each feature has one requirement in `docs/reqstream/shared/file-scope.yaml`.

- **Paths against an explicit base folder** (`PdfKit-Shared-FileScope-BaseFolder`) — `Scope.Trusted(baseFolder)` creates
  a scope that follows links and enforces no roots, and `Scope.Resolve` and every read or write resolve a relative path
  against that base folder, never against the working directory of the process.
- **Whole-file reads** (`PdfKit-Shared-FileScope-ReadFile`) — `Scope.ReadAllBytes` and `Scope.ReadAllText` read a
  regular file; a missing file is a `FileNotFoundException` and a path that is not a file is refused.
- **Atomic output writes** (`PdfKit-Shared-FileScope-AtomicWrite`) — `Scope.WriteAllText` (and `WriteFile`) write a
  temporary file in the folder of the destination and rename it over the destination in one step, create the missing
  folders, replace a symbolic link or hard link at the destination instead of writing through it, and leave no partial
  or temporary file when the write fails. The tool uses them for text outputs (the `--results` and `--xmp-out` files).
  They take the whole content as an argument, so a saved PDF file does not use them (see *Exclusive creation* and
  *Gaps*).
- **Exclusive creation and deletion** (`PdfKit-Shared-FileScope-ExclusiveCreate`) — `Scope.CreateNew` creates a file
  exclusively (creating the missing folders) and returns a write stream; `Scope.TryDelete` removes a file without
  throwing. The tool creates the temporary file of a saved PDF file with `CreateNew` and removes it with `TryDelete`
  when the write fails.
- **Real-path reporting** (`PdfKit-Shared-FileScope-RealPath`) — `Scope.TryGetInfo` reports `FinalPath`, the real path
  of an existing entry with symbolic links, junctions, and the on-disk letter case resolved, and `PathIdentity.Comparer`
  compares paths with the rules of the platform.
- **Path joins** (`PdfKit-Shared-FileScope-JoinPaths`) — `FsPath.Join` joins path text and refuses a rooted later
  segment, where `Path.Combine` would drop the base.
- **Exception contract** (`PdfKit-Shared-FileScope-ErrorContract`) — `PathException` derives from `ArgumentException`,
  `PathAccessException` derives from `UnauthorizedAccessException`, and a missing file is a `FileNotFoundException`.

### Integration Pattern

- **One scope per run.** `Context` creates one trusted scope over the working directory at the time the context is
  created (`Scope.Trusted(Environment.CurrentDirectory)`), exposes it as `Context.Files`, and disposes it with the
  context. Creating the scope reads the working directory once; every later path is resolved by the scope, so the tool
  never depends on hidden process state. The commands receive the scope through the context and pass it to `PdfFile`.
- **Units that use the package.** `Context` owns the scope and passes it to `FileScopeGaps.OpenLog`, which resolves and
  opens the log file. `PdfFile` reads inputs (`ReadAllBytes`, `ReadAllText`), writes text outputs (`WriteAllText`),
  saves PDF files through `FileScopeGaps.WriteAtomic`, tells files from folders (`TryGetInfo` with `EntryKind`), and
  refuses an output that is an input by comparing real paths (`Resolve`, `TryGetInfo`, `PathIdentity.Comparer`,
  `FsPath.Join`). `Validation` writes the results file (`WriteAllText`) and reads and writes the files of its scratch
  folder through a scope of its own, building their paths with `FsPath.Join`. `MergeCommand`, `PagesCommand`, and
  `VerifyCommand` pass the scope on and use `PdfFile.IsFile` or `PdfFile.ReadAllBytes` for the range split and the
  `--trust` certificate files. `FileScopeGaps` resolves paths (`Resolve`) and creates and removes the temporary file
  (`CreateNew`, `TryDelete`).
- **Gaps.** FileScope offers no streaming atomic writer (the replace step of `WriteFile` takes the whole content), no
  overwrite stream, and no scratch folder or folder-tree deletion. The `FileScopeGaps` unit of the Cli subsystem
  provides these three, and each method is removed when FileScope ships the feature.
- **The banned-API rule.** `src/DemaConsulting.PdfKit.Tool/BannedSymbols.txt` bans `File`, `Directory`, `FileInfo`,
  `DirectoryInfo`, `FileStream`, `Path.Combine`, `Path.Join`, `Path.GetFullPath`, `Path.GetTempPath`,
  `Path.GetTempFileName`, and the `StreamReader` and `StreamWriter` constructors that take a path, through the
  Microsoft.CodeAnalysis.BannedApiAnalyzers package (rule RS0030). The only suppression is in `FileScopeGaps`, the one
  unit that uses those types for the gaps above; every other file and path operation goes through a scope.
- **Test helper.** The tests of the tool use `TempWorkspace` (`test/DemaConsulting.PdfKit.Tool.Tests/TempWorkspace.cs`),
  a uniquely named temporary folder with a trusted scope over it and helpers that create links. It mirrors the planned
  testing package of FileScope, so that it can be replaced by that package.
- **Framework and prerelease.** FileScope targets `net10.0` and `net11.0` only, the same as the tool, and has no runtime
  dependencies. It is a prerelease package, so the tool is a prerelease version (see *PdfKitTool*, Dependencies).
- **Package references.** The tool project and the tool test project reference the package directly. The libraries do
  not.

### Assumptions

- A trusted scope follows symbolic links and junctions and enforces no roots; that is how the tool behaves for the
  person who runs it, who is allowed to read and write what the account can.
- `TryGetInfo` reports `FinalPath` for any existing file or folder reachable through a link, and `PathIdentity.Comparer`
  treats two real paths as equal exactly when the platform treats them as the same entry (ignoring letter case on
  Windows and macOS, ordinal elsewhere).
- `WriteFile` and `WriteAllText` replace the destination with one rename, so a link or hard link at the destination is
  replaced and the file it pointed to is never changed. A hard link to an input cannot be detected by name, so the tool
  relies on this guarantee for it. The streaming writer of `FileScopeGaps` makes the same guarantee for a saved PDF file
  by moving its temporary file over the destination.
- `CreateNew` fails when the name exists, which is why the temporary file of a saved PDF file has a unique name, and
  creates the missing folders; `TryDelete` never throws, so the cleanup of a failed write cannot hide its error.
- Path failures derive from the base exception types that the tool reports as expected failures (see
  `Program.IsExpectedError`), so no code of the tool catches the package types by name.
- The package does not use the working directory of the process after the scope was created, and a disposed scope is
  not used again.
