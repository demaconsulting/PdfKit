// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.FileScope;

#pragma warning disable RS0030 // Banned API: no FileScope equivalent yet (see the remarks of FileScopeGaps)

namespace DemaConsulting.PdfKit.Tool.Cli;

/// <summary>
///     The one place where the tool uses the System.IO file-system types that <c>BannedSymbols.txt</c> bans, for the
///     operations FileScope does not offer yet.
/// </summary>
/// <remarks>
///     <para>
///         Until FileScope offers them, this unit provides: a streaming atomic writer (<see cref="WriteAtomic"/>), a
///         log stream that truncates only when the open succeeds (<see cref="OpenLog"/>), and a scratch folder with
///         tree deletion (<see cref="CreateScratchFolder"/> and <see cref="DeleteTree"/>). It holds the only RS0030
///         suppression of the tool. Paths are still resolved by the <see cref="Scope"/> the caller gives, temporary
///         files are created and removed through that scope, and only the final replace, the folder creation, and the
///         scratch-folder handling use System.IO. Remove each method when FileScope ships the matching feature (see
///         the FileScope design in <c>docs/design/shared/file-scope.md</c>). Stateless and thread-safe.
///     </para>
/// </remarks>
internal static class FileScopeGaps
{
    /// <summary>
    ///     Writes an output file by streaming into a temporary file next to it and then replacing the destination.
    /// </summary>
    /// <param name="files">The file scope that resolves <paramref name="output"/> and creates the temporary file.</param>
    /// <param name="output">The destination path as the user wrote it; the folder is created when it is missing.</param>
    /// <param name="write">Writes the content to the stream it is given.</param>
    /// <remarks>
    ///     The temporary file is created exclusively through <see cref="Scope.CreateNew"/> in the folder of the
    ///     destination and moved over the destination in one step, so the content is never held in memory, a reader
    ///     sees the old or the new file, a failure leaves the destination untouched, and an output that is a symbolic
    ///     or hard link is replaced and never written through. The temporary file is deleted through the scope when
    ///     anything fails.
    /// </remarks>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    public static void WriteAtomic(Scope files, string output, Action<Stream> write)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(write);

        var destination = files.Resolve(output);
        var folder = Path.GetDirectoryName(destination);
        var temporary = folder == null
            ? destination + ".tmp"
            : FsPath.Join(folder, $".{Path.GetFileName(destination)}.{Guid.NewGuid():N}.tmp");
        var created = false;
        try
        {
            using (var stream = files.CreateNew(temporary))
            {
                created = true;
                write(stream);
            }

            File.Move(temporary, destination, overwrite: true);
        }
        catch
        {
            // Never leave the temporary file behind; the failure itself is reported by the caller
            if (created)
            {
                _ = files.TryDelete(temporary, out _);
            }

            throw;
        }
    }

    /// <summary>
    ///     Opens a log file for writing, creating its folder; an existing file is truncated only when the open succeeds.
    /// </summary>
    /// <param name="files">The file scope that resolves <paramref name="logFile"/>.</param>
    /// <param name="logFile">The log file path as the user wrote it.</param>
    /// <returns>The write stream; the caller disposes it.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="IOException">Thrown when the folder cannot be created or the file cannot be opened.</exception>
    public static Stream OpenLog(Scope files, string logFile)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(logFile);

        var path = files.Resolve(logFile);
        var folder = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(folder))
        {
            Directory.CreateDirectory(folder);
        }

        return new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.Read);
    }

    /// <summary>
    ///     Creates a new, uniquely named scratch folder under the system temporary folder.
    /// </summary>
    /// <param name="prefix">The start of the folder name.</param>
    /// <returns>The full path of the folder.</returns>
    public static string CreateScratchFolder(string prefix) =>
        Directory.CreateTempSubdirectory(prefix).FullName;

    /// <summary>
    ///     Deletes a folder and everything in it; a link inside is removed as a link and never entered.
    /// </summary>
    /// <param name="folder">The full path of the folder.</param>
    public static void DeleteTree(string folder)
    {
        if (!Directory.Exists(folder))
        {
            return;
        }

        // Directory.Delete(folder, true) fails on a Windows junction, so remove the entries one by one: a link is
        // removed as a link (a folder link by the non-recursive delete) and its target is never entered
        foreach (var entry in new DirectoryInfo(folder).EnumerateFileSystemInfos())
        {
            if (entry is DirectoryInfo directory && directory.LinkTarget == null &&
                !directory.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                DeleteTree(directory.FullName);
            }
            else if (entry is DirectoryInfo link)
            {
                Directory.Delete(link.FullName);
            }
            else
            {
                File.Delete(entry.FullName);
            }
        }

        Directory.Delete(folder);
    }
}
#pragma warning restore RS0030
