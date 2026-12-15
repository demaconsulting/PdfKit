## FileScope

This document describes the integration and usage design for the `FileScope` Shared Package (the
`DemaConsulting.FileScope` NuGet package). FileScope is produced by another repository of the same program, so this
document records the advertised features that the `pdfkit` tool relies on and how the tool consumes them, not the design
of the package.

### Advertised Features Consumed

Each feature, except the banned-API list, has one requirement in `docs/reqstream/shared/file-scope.yaml`.

- **Trusted scope** (`PdfKit-Shared-FileScope-TrustedScope`, FS-FEAT-019) — `Scope.Trusted()` creates a scope that
  follows links, enforces no roots, and takes the working directory at that moment as its base folder.
- **Paths against an explicit base folder** (`PdfKit-Shared-FileScope-BaseFolder`) — `Scope.Resolve` and every read or
  write resolve a relative path against the base folder of the scope, never against the working directory of the
  process after the scope was created.
- **Whole-file reads** (`PdfKit-Shared-FileScope-ReadFile`) — `Scope.ReadAllBytes` and `Scope.ReadAllText` read a
  regular file; a missing file is a `FileNotFoundException` and a path that is not a file is refused.
- **Atomic output writes** (`PdfKit-Shared-FileScope-AtomicWrite`, FS-FEAT-005) — `Scope.WriteAllText`,
  `Scope.WriteFile`, and `Scope.Write(path, Action<Stream>)` write a temporary file in the folder of the destination and
  rename it over the destination in one step, create the missing folders, replace a symbolic link or hard link at the
  destination instead of writing through it, and leave no partial or temporary file when the write fails. The streaming
  form hands the callback the stream of the temporary file, so no content is buffered: the tool saves a PDF file with it
  and writes its text outputs (the `--results` and `--xmp-out` files) with the text form.

- **Existence checks** (`PdfKit-Shared-FileScope-ExistenceCheck`, FS-FEAT-020 and FS-FEAT-028) — `Scope.FileExists` and
  `Scope.Exists` tell whether a path names an existing file or entry; a path that the scope refuses raises a
  `PathException` or `PathAccessException`. `Scope.TryFileExists` (FS-FEAT-028) answers `false` with the fault instead
  of
  throwing, and is the form the tool uses.
- **Crash-safe log stream** (`PdfKit-Shared-FileScope-CrashSafeLog`, FS-FEAT-027) — `Scope.CreateOrReplace` replaces the
  destination with a new, empty file when it is opened, creates the missing folders, keeps the previous file when the
  open fails, replaces a symbolic link or hard link at the destination as a name and never writes through it, and
  returns an ordinary write stream, so that entries flushed one by one survive a crash. On Windows the handle holds
  delete access, so another process can read the file while it is open only when its share mode includes
  `FileShare.Delete` as well as read and write; that is a platform note, and the tool reads the log only after it was
  closed.
- **Real-path reporting** (`PdfKit-Shared-FileScope-RealPath`, FS-FEAT-017) — `Scope.TryGetRealPath` reports the real
  path of an existing entry, or of a missing entry below an existing folder, with symbolic links, junctions, and the
  on-disk letter case resolved, and `PathIdentity.Comparer` compares paths with the rules of the platform.
- **File identity** (`PdfKit-Shared-FileScope-FileIdentity`, FS-FEAT-018) — `Scope.TryIsSameFile` tells whether two
  existing paths name one file by the identity of the file, which also recognizes two hard links of it.
- **Path joins** (`PdfKit-Shared-FileScope-JoinPaths`) — `FsPath.Join` joins path text and refuses a rooted later
  segment, where `Path.Combine` would drop the base.
- **Scratch workspaces** (`PdfKit-Shared-FileScope-ScratchWorkspace`, FS-FEAT-015 and FS-FEAT-016) —
  `ScratchDirectory.Create(prefix)` creates a uniquely named folder with a trusted scope over it (`Path`, `Scope`, and
  `PathOf`) and deletes it with everything in it when it is disposed, through a link-safe tree deletion that never
  enters a link or touches its target.
- **Scratch fixture helpers** (`PdfKit-Shared-FileScope-ScratchFixtures`, FS-FEAT-029, tests only) —
  `ScratchDirectory.Write` (bytes), `WriteText`, and `CreateFolder` create a fixture or folder below the scratch
  workspace, creating the missing folders, and return the full path.
- **Native scratch paths** (`PdfKit-Shared-FileScope-NativePath`, FS-FEAT-030, tests only) —
  `ScratchDirectory.NativePathOf` resolves a path under the naming rules of the platform, where `PathOf` applies the
  portable rules; `Write` and `CreateFolder` use the native rules, so the merge tests can create a file or folder with a
  colon in its name on Linux and macOS.
- **Link creation** (`PdfKit-Shared-FileScope-LinkCreation`, FS-FEAT-031) — `LinkKind` (`HardLink`, `Junction`,
  `SymbolicLinkFile`, `SymbolicLinkFolder`), `ScratchDirectory.TryCreateLink`, and `ScratchDirectory.CanCreateLink`
  create a link inside the scratch workspace with operating-system calls and answer a refusal with a reason instead of
  throwing. The tests use them through `LinkGate`, and the self-validation uses `TryCreateLink` for a hard link, which
  needs no privilege.
- **Required links** (`PdfKit-Shared-FileScope-RequiredLinks`, FS-FEAT-032, tests only) — with the environment
  variable `FILESCOPE_REQUIRE_LINKS=1`, `ScratchDirectory.IsLinkRequired(kind)` is true for each kind the operating
  system can create, so a test fails instead of skipping on a machine that lacks it. The CI test step sets the
  variable on every operating system.
- **Exception contract** (`PdfKit-Shared-FileScope-ErrorContract`) — `PathException` derives from `ArgumentException`,
  `PathAccessException` derives from `UnauthorizedAccessException`, and a missing file is a `FileNotFoundException`.
- **Banned-API list** (FS-FEAT-023) — the package ships `BannedSymbols.FileScope.txt` in its build-transitive assets;
  the project property `FileScopeBannedApis` enables it for the Roslyn banned-API analyzer. It has no requirement of its
  own, because it has no behavior to test: the build fails (rule RS0030) when the tool uses a banned API.

### Integration Pattern

- **One scope per run.** `Context` creates one trusted scope over the working directory at the time the context is
  created (`Scope.Trusted()`, the one place the tool reads the working directory), exposes it as `Context.Files`, and
  disposes it with the context. Every later path is resolved by the scope, so the tool never depends on hidden process
  state. The commands receive the scope through the context and pass it to `PdfFile`.
- **Units that use the package.** `Context` owns the scope and resolves the log path with it (`Resolve`). `PdfFile`
  reads inputs (`ReadAllBytes`, `ReadAllText`), writes text outputs (`WriteAllText`), saves PDF files (`Write` with a
  stream callback), tells files from folders and missing paths (`FileExists`), and refuses an output that is an input by
  comparing real paths (`TryGetRealPath`, `Resolve`, `PathIdentity.Comparer`) and file identity (`TryIsSameFile`).
  `Validation` writes the results file (`WriteAllText`) and creates a `ScratchDirectory` for each self-test, building
  paths with `PathOf` and `FsPath.Join`; the hard-link self-test creates its link with `TryCreateLink`. `MergeCommand`,
  `PagesCommand`, and `VerifyCommand` pass the scope on and use `PdfFile.IsFile` or `PdfFile.ReadAllBytes` for the range
  split and the `--trust` certificate files.
- **The log file.** `Context.OpenLogFile` opens the log with `Scope.CreateOrReplace` (FS-FEAT-027) and wraps the stream
  in a `StreamWriter` with `AutoFlush`. The destination is replaced when the stream is opened, so the previous log is
  kept when the open fails, the missing folder is created, and a link or hard link at the log path is replaced as a name
  and never written through (the file it points to is not changed). Every flushed entry survives a crash. The tool needs
  no stream of its own and no suppression of the banned-API rule for the log. On Windows the open log cannot be read by
  another process that does not share delete access, because the handle holds delete access; the tool reads the log only
  after it was closed.
- **The banned-API rule.** The tool project sets `<FileScopeBannedApis>true</FileScopeBannedApis>`, which adds the list
  that FileScope ships (`BannedSymbols.FileScope.txt`) to the Microsoft.CodeAnalysis.BannedApiAnalyzers package (rule
  RS0030, an error in the build). The list bans the System.IO file-system access that bypasses a scope, so the tool
  keeps no list of its own and has no extra entries and no suppression: every file and path operation goes through a
  scope.
- **Test helpers.** The tests of the tool and of the Core library use `ScratchDirectory.Create("pdfkit_test_")` for
  their temporary folders and its `Write`, `WriteText`, and `CreateFolder` helpers for fixtures. The tool tests add one
  small helper, `LinkGate` (`test/DemaConsulting.PdfKit.Tool.Tests/LinkGate.cs`), which asks
  `ScratchDirectory.RequireLink` whether the machine can create the kind and then creates the link with
  `ScratchDirectory.TryCreateLink`. `RequireLink` fails the test when the run requires the kind (CI sets
  `FILESCOPE_REQUIRE_LINKS=1`) and throws `LinkUnavailableException` otherwise, which the helper maps to a skip with
  the reason of FileScope. The tests that back a requirement through a hard link need no privilege and run everywhere;
  the symbolic link and junction tests are additional evidence. The Core test project references FileScope for the
  scratch workspace only; the shipped libraries do not.
- **Framework and prerelease.** FileScope targets `net10.0` and `net11.0` only, the same as the tool, and has no runtime
  dependencies. The version in use is 0.1.0-beta.5, a prerelease package, so the tool is a prerelease version (see
  *PdfKitTool*, Dependencies).
- **Package references.** The tool project, the tool test project, and the Core test project reference the package
  directly. The shipped libraries do not.

### Assumptions

- A trusted scope follows symbolic links and junctions and enforces no roots; that is how the tool behaves for the
  person who runs it, who is allowed to read and write what the account can.
- `TryGetRealPath` reports the real path for any existing file or folder reachable through a link, and
  `PathIdentity.Comparer` treats two real paths as equal exactly when the platform treats them as the same entry
  (ignoring letter case on Windows and macOS, ordinal elsewhere).
- `TryIsSameFile` compares the identity of two existing files, so two hard links of one file are the same file, and an
  output that is a hard link to an input is refused before any work is done.
- `Write`, `WriteFile`, and `WriteAllText` replace the destination with one rename, so a link or hard link at the
  destination is replaced and the file it pointed to is never changed, and a failed write leaves the destination and
  no temporary file. `CreateOrReplace` does the same when the stream is opened.

- Path failures derive from the base exception types that the tool reports as expected failures (see
  `Program.IsExpectedError`), so no code of the tool catches the package types by name. `PdfFile.IsFile` needs no
  handler either, because `TryFileExists` answers "not a file" for a path that the scope refuses.
- The package does not use the working directory of the process after the scope was created, and a disposed scope is
  not used again.
