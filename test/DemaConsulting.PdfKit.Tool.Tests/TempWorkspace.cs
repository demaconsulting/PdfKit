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

using System.ComponentModel;
using System.Diagnostics;
using DemaConsulting.FileScope;

namespace DemaConsulting.PdfKit.Tool.Tests;

/// <summary>
///     A temporary folder for one test, with a trusted file scope over it and helpers that create links.
/// </summary>
/// <remarks>
///     This class deliberately mirrors the API of the <c>TempWorkspace</c> that is planned for the
///     <c>DemaConsulting.FileScope.Testing</c> package, so that it can be replaced by that package without touching
///     the tests. Every instance owns a new, uniquely named folder, so tests that use it can run in parallel, and no
///     instance ever changes the working directory of the process.
/// </remarks>
internal sealed class TempWorkspace : IDisposable
{
    /// <summary>
    ///     The name of the <c>cmd</c> built-in that creates hard links and junctions, which need no privilege.
    /// </summary>
    private const string WindowsLinkCommand = "mk" + "link";

    /// <summary>
    ///     Initializes a new instance of the <see cref="TempWorkspace"/> class.
    /// </summary>
    /// <param name="root">The full path of the folder, which exists already.</param>
    private TempWorkspace(string root)
    {
        Root = root;
        Files = Scope.Trusted(root);
    }

    /// <summary>
    ///     Gets the full path of the temporary folder.
    /// </summary>
    public string Root { get; }

    /// <summary>
    ///     Gets a trusted file scope over <see cref="Root"/>, for creating and reading fixtures.
    /// </summary>
    public Scope Files { get; }

    /// <summary>
    ///     Creates a workspace in a new, uniquely named temporary folder.
    /// </summary>
    /// <returns>The workspace; the caller disposes it.</returns>
    public static TempWorkspace Create() =>
        new(Directory.CreateTempSubdirectory("pdfkit_test_").FullName);

    /// <summary>
    ///     Gets the full path of a path relative to the folder, without creating anything.
    /// </summary>
    /// <param name="relative">The relative path, which may name nested folders.</param>
    /// <returns>The full path.</returns>
    public string PathOf(string relative) => FsPath.Join(Root, relative);

    /// <summary>
    ///     Writes a file in the folder, creating the folders on its way.
    /// </summary>
    /// <param name="relative">The relative path of the file.</param>
    /// <param name="content">The bytes of the file.</param>
    /// <returns>The full path of the file.</returns>
    public string Write(string relative, byte[] content)
    {
        Files.WriteFile(relative, content);
        return PathOf(relative);
    }

    /// <summary>
    ///     Writes a text file in the folder as UTF-8 without a byte order mark, creating the folders on its way.
    /// </summary>
    /// <param name="relative">The relative path of the file.</param>
    /// <param name="text">The text of the file.</param>
    /// <returns>The full path of the file.</returns>
    public string Write(string relative, string text)
    {
        Files.WriteAllText(relative, text);
        return PathOf(relative);
    }

    /// <summary>
    ///     Tries to create a directory link that needs no privilege on Windows (a junction) and a symbolic link
    ///     elsewhere.
    /// </summary>
    /// <param name="link">The full path of the link to create.</param>
    /// <param name="target">The full path of the existing folder the link points to.</param>
    /// <returns><see langword="true"/> when the link was created; <see langword="false"/> when the platform or user cannot.</returns>
    public static bool TryCreateJunction(string link, string target)
    {
        if (OperatingSystem.IsWindows() && TryRun("cmd", ["/c", WindowsLinkCommand, "/J", link, target]))
        {
            return true;
        }

        return TryCreateSymbolicLink(link, target);
    }

    /// <summary>
    ///     Tries to create a symbolic link to a file or a folder.
    /// </summary>
    /// <param name="link">The full path of the link to create.</param>
    /// <param name="target">The full path of the existing file or folder the link points to.</param>
    /// <returns><see langword="true"/> when the link was created; <see langword="false"/> when the platform or user cannot.</returns>
    public static bool TryCreateSymbolicLink(string link, string target)
    {
        try
        {
            if (Directory.Exists(target))
            {
                Directory.CreateSymbolicLink(link, target);
            }
            else
            {
                File.CreateSymbolicLink(link, target);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or PlatformNotSupportedException)
        {
            return false;
        }
    }

    /// <summary>
    ///     Tries to create a hard link to an existing file.
    /// </summary>
    /// <param name="link">The full path of the link to create.</param>
    /// <param name="existing">The full path of the existing file.</param>
    /// <returns><see langword="true"/> when the link was created; <see langword="false"/> when the platform or user cannot.</returns>
    public static bool TryCreateHardLink(string link, string existing) =>
        OperatingSystem.IsWindows()
            ? TryRun("cmd", ["/c", WindowsLinkCommand, "/H", link, existing])
            : TryRun("ln", [existing, link]);

    /// <summary>
    ///     Deletes the folder and everything in it, without following links, and never throws.
    /// </summary>
    public void Dispose()
    {
        Files.Dispose();
        try
        {
            DeleteTree(new DirectoryInfo(Root));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A temporary folder that cannot be removed must not fail the test that used it
        }
    }

    /// <summary>
    ///     Deletes a folder tree, deleting each link itself and never entering it.
    /// </summary>
    /// <param name="folder">The folder to delete.</param>
    private static void DeleteTree(DirectoryInfo folder)
    {
        foreach (var entry in folder.EnumerateFileSystemInfos())
        {
            if (entry.Attributes.HasFlag(FileAttributes.ReparsePoint) || entry.LinkTarget != null)
            {
                // A link: remove the link, never its target
                if (entry is DirectoryInfo)
                {
                    Directory.Delete(entry.FullName, false);
                }
                else
                {
                    File.Delete(entry.FullName);
                }
            }
            else if (entry is DirectoryInfo subFolder)
            {
                DeleteTree(subFolder);
            }
            else
            {
                File.SetAttributes(entry.FullName, FileAttributes.Normal);
                File.Delete(entry.FullName);
            }
        }

        folder.Delete(false);
    }

    /// <summary>
    ///     Runs a helper program without a window and reports whether it succeeded.
    /// </summary>
    /// <param name="program">The program.</param>
    /// <param name="arguments">Its arguments.</param>
    /// <returns><see langword="true"/> when the program ran and exited with 0.</returns>
    private static bool TryRun(string program, string[] arguments)
    {
        var startInfo = new ProcessStartInfo(program)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        try
        {
            using var process = Process.Start(startInfo)!;
            process.StandardOutput.ReadToEnd();
            process.StandardError.ReadToEnd();
            process.WaitForExit();
            return process.ExitCode == 0;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }
}
