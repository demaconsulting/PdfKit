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

using System.Reflection;
using System.Runtime.InteropServices;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     In-process edge coverage, read from assemblies that SharpFuzz instrumented.
/// </summary>
/// <remarks>
///     The SharpFuzz tool rewrites an assembly so that every branch writes into <c>SharpFuzz.Common.Trace.SharedMem</c>,
///     a 64 KiB map that AFL normally supplies through shared memory. The harness supplies its own buffer instead,
///     clears it before each input, and keeps the inputs that set a map entry (or a hit-count bucket) that no earlier
///     input set. Without instrumented assemblies the map stays empty and the run is blind (it mutates the seeds only).
/// </remarks>
internal static unsafe class Coverage
{
    private const int MapSize = 65536;

    private static byte* s_map;
    private static byte[]? s_virgin;
    private static FieldInfo? s_prevLocation;

    /// <summary>
    ///     Gets a value indicating whether instrumented assemblies were found and coverage is collected.
    /// </summary>
    public static bool Enabled { get; private set; }

    /// <summary>
    ///     Gets the number of map entries that any input has set.
    /// </summary>
    public static int Edges { get; private set; }

    /// <summary>
    ///     Looks for the SharpFuzz trace class and connects it to a private map.
    /// </summary>
    public static void Initialize()
    {
        var trace = Type.GetType("SharpFuzz.Common.Trace, SharpFuzz.Common", throwOnError: false);
        if (trace == null)
        {
            return;
        }

        var shared = trace.GetField("SharedMem", BindingFlags.Public | BindingFlags.Static);
        s_prevLocation = trace.GetField("PrevLocation", BindingFlags.Public | BindingFlags.Static);
        if (shared == null)
        {
            return;
        }

        s_map = (byte*)NativeMemory.AllocZeroed(MapSize);
        s_virgin = new byte[MapSize];
        shared.SetValue(null, Pointer.Box(s_map, typeof(byte*)));
        Enabled = true;
    }

    /// <summary>
    ///     Clears the map before an input.
    /// </summary>
    public static void Reset()
    {
        if (!Enabled)
        {
            return;
        }

        new Span<byte>(s_map, MapSize).Clear();
        s_prevLocation?.SetValue(null, 0);
    }

    /// <summary>
    ///     Compares the map of the input that ran with everything seen before and records it.
    /// </summary>
    /// <returns><see langword="true"/> when the input reached a new edge or hit count.</returns>
    public static bool HasNewCoverage()
    {
        if (!Enabled)
        {
            return false;
        }

        var found = false;
        var virgin = s_virgin!;
        for (var i = 0; i < MapSize; i++)
        {
            var hits = s_map[i];
            if (hits == 0)
            {
                continue;
            }

            var bucket = Bucket(hits);
            if ((virgin[i] & bucket) != 0)
            {
                continue;
            }

            if (virgin[i] == 0)
            {
                Edges++;
            }

            virgin[i] |= bucket;
            found = true;
        }

        return found;
    }

    /// <summary>
    ///     Classifies a hit count the way AFL does, so that a loop that runs more often counts as new behavior.
    /// </summary>
    /// <param name="hits">The hit count.</param>
    /// <returns>A single-bit bucket.</returns>
    private static byte Bucket(byte hits) => hits switch
    {
        1 => 1,
        2 => 2,
        3 => 4,
        <= 7 => 8,
        <= 15 => 16,
        <= 31 => 32,
        <= 127 => 64,
        _ => 128,
    };
}
