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

using System.Diagnostics;
using System.Reflection;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     A call that broke the robustness contract of the library.
/// </summary>
/// <param name="Kind">The category: <c>exception</c>, <c>bad-code</c>, or <c>unexpected-pdf-exception</c>.</param>
/// <param name="Site">The call site that threw, as named by the target.</param>
/// <param name="Exception">The exception.</param>
internal sealed record Violation(string Kind, string Site, Exception Exception)
{
    /// <summary>
    ///     Gets the signature that identifies the root cause: the kind, the site, the exception type, and the
    ///     innermost frames.
    /// </summary>
    public string Signature
    {
        get
        {
            var ex = Exception;
            while (ex.InnerException != null)
            {
                ex = ex.InnerException;
            }

            var frames = new StackTrace(ex, false).GetFrames()
                .Select(f => f.GetMethod())
                .Where(m => m != null)
                .Take(3)
                .Select(m => $"{m!.DeclaringType?.Name}.{m.Name}");
            var code = ex is PdfException pdf ? ":" + pdf.Code : string.Empty;
            return $"{Kind}|{Site}|{ex.GetType().Name}{code}|{string.Join('<', frames)}";
        }
    }
}

/// <summary>
///     Checks the robustness contract of the library: which exceptions may leave a call and which may not.
/// </summary>
/// <remarks>
///     The contract is taken from the user guide: bad or hostile PDF data throws a <see cref="PdfException"/> with a
///     code that is a constant of <see cref="PdfErrorCodes"/>; the tolerant readers (content parser, interpreter,
///     extractors, decoded fonts, annotation readers, the checkers) never throw for damage; and a <c>Try*</c> method
///     never throws for data errors. Any other exception is a finding.
/// </remarks>
internal static class Guard
{
    private static readonly HashSet<string> KnownCodes = typeof(PdfErrorCodes)
        .GetFields(BindingFlags.Public | BindingFlags.Static)
        .Where(f => f.IsLiteral && f.FieldType == typeof(string))
        .Select(f => (string)f.GetRawConstantValue()!)
        .ToHashSet(StringComparer.Ordinal);

    private static readonly List<Violation> Violations = [];
    private static readonly List<string> SlowSites = [];

    [ThreadStatic]
    private static Func<bool>? t_isAbandoned;

    /// <summary>
    ///     Sets, for the calling thread, how to tell that its run was abandoned (timed out or over the heap limit),
    ///     after which nothing it records is kept.
    /// </summary>
    /// <param name="isAbandoned">Tells whether the run of the calling thread was abandoned.</param>
    public static void SetRunAbandonedCheck(Func<bool>? isAbandoned) => t_isAbandoned = isAbandoned;

    /// <summary>
    ///     Removes and returns the violations recorded since the last call.
    /// </summary>
    /// <returns>The violations.</returns>
    public static List<Violation> Take()
    {
        lock (Violations)
        {
            var result = new List<Violation>(Violations);
            Violations.Clear();
            return result;
        }
    }

    /// <summary>
    ///     Removes and returns the calls that took more than 100 ms since the last call, with their time.
    /// </summary>
    /// <returns>The descriptions.</returns>
    public static List<string> TakeSlowSites()
    {
        lock (SlowSites)
        {
            var result = new List<string>(SlowSites);
            SlowSites.Clear();
            return result;
        }
    }

    /// <summary>
    ///     Records an exception that escaped the target itself.
    /// </summary>
    /// <param name="site">The name of the target.</param>
    /// <param name="exception">The exception.</param>
    public static void ReportUnhandled(string site, Exception exception) => Add(new Violation("exception", site, exception));

    /// <summary>
    ///     Runs a call that may throw a <see cref="PdfException"/> for bad data and nothing else.
    /// </summary>
    /// <param name="site">The name of the call.</param>
    /// <param name="action">The call.</param>
    /// <returns><see langword="true"/> when the call completed without an exception.</returns>
    public static bool Strict(string site, Action action) => Invoke(site, true, action);

    /// <summary>
    ///     Runs a call that may throw a <see cref="PdfException"/> or the exceptions the user guide documents for the
    ///     call.
    /// </summary>
    /// <param name="site">The name of the call.</param>
    /// <param name="action">The call.</param>
    /// <param name="documented">Further exception types the documentation allows.</param>
    /// <returns><see langword="true"/> when the call completed without an exception.</returns>
    public static bool Strict(string site, Action action, params Type[] documented) => Invoke(site, true, action, documented);

    /// <summary>
    ///     Runs a call and returns its value, as <see cref="Strict(string, Action)"/>.
    /// </summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="site">The name of the call.</param>
    /// <param name="function">The call.</param>
    /// <returns>The value, or the default when the call threw.</returns>
    public static T? Strict<T>(string site, Func<T> function)
    {
        T? result = default;
        Invoke(site, true, () => result = function());
        return result;
    }

    /// <summary>
    ///     Runs a call and returns its value, as <see cref="Strict(string, Action, Type[])"/>.
    /// </summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="site">The name of the call.</param>
    /// <param name="function">The call.</param>
    /// <param name="documented">Further exception types the documentation allows.</param>
    /// <returns>The value, or the default when the call threw.</returns>
    public static T? Strict<T>(string site, Func<T> function, params Type[] documented)
    {
        T? result = default;
        Invoke(site, true, () => result = function(), documented);
        return result;
    }

    /// <summary>
    ///     Runs a call that must not throw for damaged data (a tolerant reader, a checker, or a <c>Try</c> method).
    /// </summary>
    /// <param name="site">The name of the call.</param>
    /// <param name="action">The call.</param>
    /// <returns><see langword="true"/> when the call completed without an exception.</returns>
    public static bool Tolerant(string site, Action action) => Invoke(site, false, action);

    /// <summary>
    ///     Runs a call that must not throw and returns its value.
    /// </summary>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="site">The name of the call.</param>
    /// <param name="function">The call.</param>
    /// <returns>The value, or the default when the call threw.</returns>
    public static T? Tolerant<T>(string site, Func<T> function)
    {
        T? result = default;
        Invoke(site, false, () => result = function());
        return result;
    }

    /// <summary>
    ///     Fully enumerates a sequence inside a tolerant call.
    /// </summary>
    /// <typeparam name="T">The element type.</typeparam>
    /// <param name="site">The name of the call.</param>
    /// <param name="sequence">The sequence.</param>
    /// <returns>The elements, or an empty list when the call threw.</returns>
    public static IReadOnlyList<T> TolerantList<T>(string site, Func<IEnumerable<T>> sequence) =>
        Tolerant(site, () => (IReadOnlyList<T>)sequence().ToList()) ?? [];

    /// <summary>
    ///     Records a violation of a check the target makes itself, such as a result that must have a property.
    /// </summary>
    /// <param name="condition">Whether the check holds.</param>
    /// <param name="site">The name of the check.</param>
    /// <param name="message">What was expected.</param>
    public static void Check(bool condition, string site, string message)
    {
        if (!condition)
        {
            Add(new Violation("check", site, new InvalidOperationException(message)));
        }
    }

    private static bool Invoke(string site, bool allowPdf, Action action, params Type[] documented)
    {
        var watch = System.Diagnostics.Stopwatch.StartNew();
        try
        {
            action();
            return true;
        }
        catch (PdfException ex)
        {
            if (!allowPdf)
            {
                Add(new Violation("unexpected-pdf-exception", site, ex));
            }
            else if (string.IsNullOrEmpty(ex.Code) || !KnownCodes.Contains(ex.Code))
            {
                Add(new Violation("bad-code", site, ex));
            }

            return false;
        }
        catch (Exception ex) when (documented.Any(t => t.IsInstanceOfType(ex)))
        {
            return false;
        }
        catch (Exception ex)
        {
            // Intentional catch-all: an exception type that is not documented is a violation the fuzzer records
            Add(new Violation("exception", site, ex));
            return false;
        }
        finally
        {
            if (watch.ElapsedMilliseconds > 100)
            {
                lock (SlowSites)
                {
                    if (t_isAbandoned?.Invoke() != true)
                    {
                        SlowSites.Add($"{site}: {watch.ElapsedMilliseconds} ms");
                    }
                }
            }
        }
    }

    private static void Add(Violation violation)
    {
        // The check is inside the lock, so that a run abandoned before the next Take cannot add after it
        lock (Violations)
        {
            if (t_isAbandoned?.Invoke() != true)
            {
                Violations.Add(violation);
            }
        }
    }
}
