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

namespace DemaConsulting.PdfKit.Tool.Tests;

/// <summary>
///     Creates links for the tests that check how the tool handles them.
/// </summary>
/// <remarks>
///     FileScope ships no link helpers (it documents these few lines for each test project to keep): hard links and
///     junctions need no privilege on Windows, symbolic links need Developer Mode or elevation there. Every method
///     reports whether the link could be created, so that a test can skip when the platform or user cannot.
/// </remarks>
internal static class LinkHelper
{
    /// <summary>
    ///     The name of the <c>cmd</c> built-in that creates hard links and junctions, which need no privilege.
    /// </summary>
    private const string WindowsLinkCommand = "mk" + "link";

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
