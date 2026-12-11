### FileScopeGaps

![Cli Structure](CliView.svg)

#### Purpose

`FileScopeGaps` is the one place where the tool uses the System.IO file-system types that `BannedSymbols.txt` bans
(rule RS0030), for the three operations that the Shared Package FileScope does not offer yet: a streaming atomic
writer, a log stream that overwrites an existing file, and a scratch folder with tree deletion. It holds the only RS0030
suppression of the tool, so every other unit goes through a FileScope scope and the exceptions are visible in one
small file. Each method is a stop-gap: when FileScope ships the matching feature, the method is deleted and its callers
use the feature (see *FileScope*, the Shared Package integration design).

#### Data Model

`FileScopeGaps` holds no state. The class is `internal static` and thread-safe.

#### Key Methods

**WriteAtomic**: Writes an output file by streaming into a temporary file next to it and then replacing the
destination in one step.

- *Parameters*: `Scope files` — the file scope that resolves the output and creates the temporary file;
  `string output` — the destination path as the user wrote it; `Action<Stream> write` — writes the content.
- *Returns*: `void`.
- *Preconditions*: No argument is null.
- *Postconditions*: The destination holds exactly what `write` wrote and its folder exists; or, when anything failed,
  the destination is unchanged and no temporary file remains.

The destination is resolved with `Scope.Resolve`. The temporary file has a unique name (`.{name}.{guid}.tmp`) in the
folder of the destination and is created exclusively through `Scope.CreateNew`, which also creates the missing folders.
`write` streams the content into it, the stream is closed, and `File.Move` with overwrite replaces the destination in
one step. The destination is never opened for writing, so a symbolic or hard link at the destination is replaced and the
file it pointed to is never changed, and the content is never buffered in memory as a whole. When `write`, the close, or
the move fails, the temporary file is removed through `Scope.TryDelete` (only when it was created) and the exception
propagates.

**OpenLog**: Opens a log file for writing, creating its folder.

- *Parameters*: `Scope files` — the file scope that resolves the path; `string logFile` — the path as the user wrote it.
- *Returns*: `Stream` — a write stream, opened with `FileMode.Create` and `FileShare.Read`; the caller disposes it.
- *Preconditions*: No argument is null.
- *Postconditions*: The folder exists and the file is empty and open; the content of an existing file was discarded only
  because the open succeeded.

The path is resolved with `Scope.Resolve`, the folder is created with `Directory.CreateDirectory`, and the file is
opened with truncation at the moment of opening, so a failure to open leaves the previous log untouched. As before
FileScope was adopted, a link at the path is written through.

**CreateScratchFolder**: Creates a new, uniquely named folder under the system temporary folder with
`Directory.CreateTempSubdirectory` (private to the user on the platforms that support it) and returns its full path.

- *Parameters*: `string prefix` — the start of the folder name.
- *Returns*: `string` — the full path of the folder.

**DeleteTree**: Deletes a folder and everything in it.

- *Parameters*: `string folder` — the full path; nothing happens when it does not exist.
- *Returns*: `void`.

The entries are removed one by one: a sub-folder that is not a link is deleted recursively, a folder link (a symbolic
link or a Windows junction) is removed as a link with a non-recursive delete, and a file is deleted. A link is therefore
never entered and its target is never touched; `Directory.Delete(folder, true)` fails on a Windows junction, which is
why it is not used.

#### Error Handling

`WriteAtomic` and `OpenLog` throw `ArgumentNullException` for a null argument. File-system failures (`IOException`,
`UnauthorizedAccessException`) and FileScope refusals (`PathException`, `PathAccessException`) propagate to the caller,
which reports them: `Context` wraps them into `InvalidOperationException`, `PdfFile` leaves them to `CommandDispatcher`,
and `Validation` handles them in its `TemporaryDirectory`. `WriteAtomic` removes its temporary file before it rethrows;
the removal itself never throws (`Scope.TryDelete`).

#### Dependencies

- **FileScope** (Shared Package) — `Scope.Resolve`, `CreateNew`, and `TryDelete`, and `FsPath.Join`.
- **.NET BCL** — `File.Move`, `Directory.CreateDirectory`, `Directory.CreateTempSubdirectory`, `Directory.Delete`,
  `File.Delete`, `DirectoryInfo`, and `FileStream`, the banned types that the suppression covers.

#### Callers

- **PdfFile** — `Save` calls `WriteAtomic`.
- **Context** — `OpenLogFile` calls `OpenLog`.
- **Validation** — its `TemporaryDirectory` calls `CreateScratchFolder` and `DeleteTree`.
