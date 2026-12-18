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

using System.Collections;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Reads every public property of a result object graph, so that lazily computed members are exercised and any
///     exception they throw is checked against the contract.
/// </summary>
internal static class Touch
{
    private const string LibraryPrefix = "DemaConsulting.PdfKit";

    /// <summary>
    ///     Reads the properties of an object and, breadth first, of the library objects they return, with the elements
    ///     of the collections.
    /// </summary>
    /// <param name="root">The object to start from.</param>
    /// <param name="site">The name of the call that produced it.</param>
    /// <param name="allowPdf">Whether a <see cref="PdfException"/> from a property counts as documented behavior.</param>
    /// <param name="budget">The most objects to visit.</param>
    public static void All(object? root, string site, bool allowPdf, int budget = 1500)
    {
        if (root == null)
        {
            return;
        }

        var seen = new HashSet<object>(ReferenceEqualityComparer.Instance);
        var queue = new Queue<(object Value, string Path, int Depth)>();
        queue.Enqueue((root, site, 0));
        while (queue.Count > 0 && budget-- > 0)
        {
            var (value, path, depth) = queue.Dequeue();
            if (!seen.Add(value))
            {
                continue;
            }

            if (value is IEnumerable sequence && value is not string && value is not PdfObject)
            {
                var items = Enumerate(sequence, path, allowPdf);
                foreach (var item in items.Take(40).Where(item => item != null && Interesting(item)))
                {
                    queue.Enqueue((item!, path + "[]", depth + 1));
                }
            }

            if (depth > 12)
            {
                continue;
            }

            foreach (var property in value.GetType().GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (property.GetIndexParameters().Length != 0 || !property.CanRead || property.GetMethod is null)
                {
                    continue;
                }

                object? result = null;
                var name = $"{path}.{property.DeclaringType?.Name}.{property.Name}";
                Action read = () =>
                {
                    try
                    {
                        result = property.GetValue(value);
                    }
                    catch (TargetInvocationException ex) when (ex.InnerException is not null)
                    {
                        // Reflection wraps what the getter threw; classify the real exception, with its own stack
                        ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
                    }
                };
                var ok = allowPdf ? Guard.Strict(name, read) : Guard.Tolerant(name, read);
                if (ok && result != null && Interesting(result))
                {
                    queue.Enqueue((result, path, depth + 1));
                }
            }
        }
    }

    private static List<object?> Enumerate(IEnumerable sequence, string path, bool allowPdf)
    {
        var items = new List<object?>();
        Action walk = () =>
        {
            foreach (var item in sequence)
            {
                items.Add(item);
                if (items.Count >= 40)
                {
                    break;
                }
            }
        };
        if (allowPdf)
        {
            Guard.Strict(path + ".Enumerate", walk);
        }
        else
        {
            Guard.Tolerant(path + ".Enumerate", walk);
        }

        return items;
    }

    private static bool Interesting(object value)
    {
        var type = value.GetType();
        if (type.IsPrimitive || type.IsEnum || value is string || value is PdfObject || value is IPdfObjectResolver || value is Stream)
        {
            return false;
        }

        // Structs of the library (rectangles, matrices) have no lazy members worth the time.
        return !type.IsValueType && (type.Namespace?.StartsWith(LibraryPrefix, StringComparison.Ordinal) ?? false) || value is IEnumerable;
    }
}
