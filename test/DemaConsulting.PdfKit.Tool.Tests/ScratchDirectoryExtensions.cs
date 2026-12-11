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
///     Helpers that write a fixture into a <see cref="ScratchDirectory"/> and return its full path.
/// </summary>
internal static class ScratchDirectoryExtensions
{
    /// <summary>
    ///     Writes a file in the folder, creating the folders on its way.
    /// </summary>
    /// <param name="workspace">The scratch folder.</param>
    /// <param name="relative">The relative path of the file.</param>
    /// <param name="content">The bytes of the file.</param>
    /// <returns>The full path of the file.</returns>
    public static string Write(this ScratchDirectory workspace, string relative, byte[] content)
    {
        workspace.Scope.WriteFile(relative, content);
        return workspace.PathOf(relative);
    }

    /// <summary>
    ///     Writes a text file in the folder as UTF-8 without a byte order mark, creating the folders on its way.
    /// </summary>
    /// <param name="workspace">The scratch folder.</param>
    /// <param name="relative">The relative path of the file.</param>
    /// <param name="text">The text of the file.</param>
    /// <returns>The full path of the file.</returns>
    public static string Write(this ScratchDirectory workspace, string relative, string text)
    {
        workspace.Scope.WriteAllText(relative, text);
        return workspace.PathOf(relative);
    }
}
