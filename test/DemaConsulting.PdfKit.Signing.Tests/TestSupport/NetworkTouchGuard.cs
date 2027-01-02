using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace DemaConsulting.PdfKit.Signing.Tests.TestSupport;

/// <summary>
///     A loopback HTTP listener that counts every connection made to it, so that a test can prove that verification
///     did, or did not, reach for the network.
/// </summary>
/// <remarks>
///     <para>
///         The test certificates name this listener in their CRL distribution point and authority information access
///         extensions. A verification that must stay offline asserts that <see cref="Connections"/> is zero; a
///         verification that is allowed online access is the positive control, which proves that the guard does see a
///         touch (a guard that could never fire would make every offline assertion worthless). The listener binds the
///         loopback address only, serves bodies registered for an address, and answers everything else with 404.
///     </para>
///     <para>
///         Every instance uses its own port and a random path prefix, so that the platform's per-URL CRL cache (which
///         survives between runs) never answers for another test. Thread-safe.
///     </para>
/// </remarks>
internal sealed class NetworkTouchGuard : IDisposable
{
    /// <summary>
    ///     The bodies served, by request path.
    /// </summary>
    private readonly ConcurrentDictionary<string, byte[]> _bodies = new();

    /// <summary>
    ///     The listener.
    /// </summary>
    private readonly TcpListener _listener;

    /// <summary>
    ///     Stops the accept loop.
    /// </summary>
    private readonly CancellationTokenSource _stop = new();

    /// <summary>
    ///     The accept loop.
    /// </summary>
    private readonly Task _loop;

    /// <summary>
    ///     The random path prefix that makes the addresses of this instance unique.
    /// </summary>
    private readonly string _prefix = "/" + Guid.NewGuid().ToString("N");

    /// <summary>
    ///     The number of connections accepted.
    /// </summary>
    private int _connections;

    /// <summary>
    ///     Initializes a new instance of the <see cref="NetworkTouchGuard"/> class and starts listening on a free
    ///     loopback port.
    /// </summary>
    public NetworkTouchGuard()
    {
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _loop = Task.Run(AcceptAsync, _stop.Token);
    }

    /// <summary>
    ///     Gets the port the guard listens on.
    /// </summary>
    public int Port { get; }

    /// <summary>
    ///     Gets the number of connections made to the guard so far.
    /// </summary>
    public int Connections => Volatile.Read(ref _connections);

    /// <summary>
    ///     Gets the address of a resource of this guard.
    /// </summary>
    /// <param name="name">The resource name, such as <c>intermediate.crl</c>.</param>
    /// <returns>The absolute HTTP address.</returns>
    public Uri UrlFor(string name) => new($"http://127.0.0.1:{Port}{_prefix}/{name}");

    /// <summary>
    ///     Registers the body served for a resource.
    /// </summary>
    /// <param name="name">The resource name.</param>
    /// <param name="body">The body.</param>
    public void Serve(string name, byte[] body) => _bodies[$"{_prefix}/{name}"] = body;

    /// <inheritdoc />
    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        try
        {
            _loop.Wait(TimeSpan.FromSeconds(5), CancellationToken.None);
        }
        catch (AggregateException)
        {
            // The accept loop ends with a cancellation or a socket error while the listener stops
        }

        _stop.Dispose();
    }

    /// <summary>
    ///     Accepts connections until stopped.
    /// </summary>
    /// <returns>A task that completes when the listener is stopped.</returns>
    private async Task AcceptAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            Interlocked.Increment(ref _connections);
            _ = Task.Run(() => RespondAsync(client), _stop.Token);
        }
    }

    /// <summary>
    ///     Reads one request and answers it.
    /// </summary>
    /// <param name="client">The connection.</param>
    /// <returns>A task that completes when the answer was sent.</returns>
    private async Task RespondAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                var received = new StringBuilder();
                var buffer = new byte[4096];
                while (!received.ToString().Contains("\r\n\r\n", StringComparison.Ordinal))
                {
                    var read = await stream.ReadAsync(buffer, _stop.Token).ConfigureAwait(false);
                    if (read == 0)
                    {
                        return;
                    }

                    received.Append(Encoding.ASCII.GetString(buffer, 0, read));
                }

                // The request line is "GET /path HTTP/1.1"
                var parts = received.ToString().Split(' ', 3);
                byte[]? body = null;
                var found = parts.Length > 1 && _bodies.TryGetValue(parts[1], out body);
                var answer = found ? body! : [];
                var head = $"HTTP/1.1 {(found ? "200 OK" : "404 Not Found")}\r\nContent-Length: {answer.Length}\r\nConnection: close\r\n\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(head), _stop.Token).ConfigureAwait(false);
                await stream.WriteAsync(answer, _stop.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or ObjectDisposedException)
            {
                // The client went away or the guard is stopping; the connection was already counted
            }
        }
    }
}
