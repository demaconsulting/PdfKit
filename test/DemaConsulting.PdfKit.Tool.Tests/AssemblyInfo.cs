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

namespace DemaConsulting.PdfKit.Tool.Tests;

/// <summary>
///     Defines the Sequential test collection, the one collection for every test class that touches
///     process-wide state.
/// </summary>
/// <remarks>
///     A test class that replaces <c>Console.Out</c>, <c>Console.Error</c>, or <c>Console.In</c>, sets
///     <c>Environment.ExitCode</c>, changes the current directory or an environment variable, or uses a
///     fixed relative path must join this collection with <c>[Collection("Sequential")]</c>. Tests in it
///     do not run in parallel with each other or with any other test.
/// </remarks>
[CollectionDefinition("Sequential", DisableParallelization = true)]
public sealed class SequentialCollection { }
