using System.Runtime.CompilerServices;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Runs code where stack space is scarce, to prove that recursive walks refuse to go deeper instead of
///     overflowing the stack.
/// </summary>
/// <remarks>
///     A stack overflow terminates the test process, so a test that uses these helpers fails by crashing when the
///     code under test is not stack-safe. Both helpers return the exception the code threw, or
///     <see langword="null"/>, so tests can assert that only the documented exception types escape.
/// </remarks>
internal static class StackTestRunner
{
    /// <summary>
    ///     The stack size of the small-stack threads: 256 KB, a quarter of the common 1 MB default and the size
    ///     of many explicitly sized and host-created threads.
    /// </summary>
    public const int SmallStackSize = 256 * 1024;

    /// <summary>
    ///     The longest time a small-stack thread may run before the test fails as hung.
    /// </summary>
    private static readonly TimeSpan ThreadTimeout = TimeSpan.FromMinutes(2);

    /// <summary>
    ///     Runs an action on a new thread with a <see cref="SmallStackSize"/> stack.
    /// </summary>
    /// <param name="action">The action to run; must not be null.</param>
    /// <returns>The exception the action threw, or <see langword="null"/> when it completed.</returns>
    /// <exception cref="TimeoutException">Thrown when the action does not complete within two minutes.</exception>
    public static Exception? RunOnSmallStack(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);

        // Capture the outcome on the thread, because an exception escaping a thread terminates the process
        Exception? failure = null;
        var thread = new Thread(
            () =>
            {
                try
                {
                    action();
                }
                catch (Exception exception)
                {
                    // Intentional catch-all: the outcome is handed to the caller, because an exception escaping a thread ends the process
                    failure = exception;
                }
            },
            SmallStackSize);
        thread.Start();
        return thread.Join(ThreadTimeout) ? failure : throw new TimeoutException("The small-stack thread did not complete.");
    }

    /// <summary>
    ///     Runs an action at the point where the runtime first reports the calling thread's stack as insufficient.
    /// </summary>
    /// <remarks>
    ///     The helper recurses until <see cref="RuntimeHelpers.TryEnsureSufficientExecutionStack"/> returns
    ///     <see langword="false"/> and then runs the action, so the action starts with only the runtime's safety
    ///     margin of stack left, whatever the thread's stack size.
    /// </remarks>
    /// <param name="action">The action to run; must not be null.</param>
    /// <returns>The exception the action threw, or <see langword="null"/> when it completed.</returns>
    public static Exception? RunWithStackExhausted(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        return Descend(action);
    }

    /// <summary>
    ///     Recurses until the stack is reported as insufficient, then runs the action.
    /// </summary>
    /// <param name="action">The action to run.</param>
    /// <returns>The exception the action threw, or <see langword="null"/> when it completed.</returns>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Exception? Descend(Action action)
    {
        // At the limit, run the action and capture its outcome
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            try
            {
                action();
                return null;
            }
            catch (Exception exception)
            {
                // Intentional catch-all: the harness returns whatever the action threw to the caller's assertion
                return exception;
            }
        }

        // Use stack space in every frame so the limit is reached quickly; the buffer is read after the call,
        // which also keeps the call from being turned into a tail call that would not use any stack
        Span<byte> padding = stackalloc byte[1024];
        padding[0] = 1;
        var result = Descend(action);
        return padding[0] == 1 ? result : null;
    }
}
