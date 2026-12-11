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

namespace DemaConsulting.PdfKit.Tool.Tests;

/// <summary>
///     Creates the links of a test in its scratch folder, skipping the test (with the reason) when the machine cannot
///     create the kind, and failing it when the run requires the kind (<c>FILESCOPE_REQUIRE_LINKS=1</c>, as in CI).
/// </summary>
internal static class LinkGate
{
    /// <summary>
    ///     Gets the kind of folder link that needs no privilege: a junction on Windows, a symbolic link elsewhere.
    /// </summary>
    public static LinkKind FolderKind => OperatingSystem.IsWindows() ? LinkKind.Junction : LinkKind.SymbolicLinkFolder;

    /// <summary>
    ///     Creates a link below the scratch folder, or skips or fails the test when the kind cannot be created.
    /// </summary>
    /// <param name="workspace">The scratch folder.</param>
    /// <param name="kind">The kind of link.</param>
    /// <param name="link">The path of the link, relative to the scratch folder.</param>
    /// <param name="target">The path of the target, relative to the scratch folder.</param>
    /// <returns>The full path of the link.</returns>
    public static string Create(ScratchDirectory workspace, LinkKind kind, string link, string target)
    {
        if (!workspace.CanCreateLink(kind, out var reason))
        {
            // CI promises the capability, so a missing one is a defect; a developer machine without the right skips
            if (ScratchDirectory.IsLinkRequired(kind))
            {
                Assert.Fail(reason);
            }

            Assert.Skip(reason);
        }

        Assert.True(workspace.TryCreateLink(kind, link, target, out var fullPath, out reason), reason);
        return fullPath;
    }
}
