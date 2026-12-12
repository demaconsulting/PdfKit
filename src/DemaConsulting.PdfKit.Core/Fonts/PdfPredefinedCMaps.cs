using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using DemaConsulting.PdfKit.Fonts;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The registry of predefined CMap providers: how fonts that name a predefined CMap other than Identity-H and
///     Identity-V (the CJK CMaps) and CJK fonts without a ToUnicode map get their codes mapped to CIDs and Unicode text.
/// </summary>
/// <remarks>
///     <para>
///         Core builds in only the Identity CMaps. For any other predefined name, and for the CID to Unicode map of an
///         Adobe CJK character collection (<c>Adobe-Japan1-UCS2</c>, <c>Adobe-GB1-UCS2</c>, <c>Adobe-CNS1-UCS2</c>,
///         <c>Adobe-Korea1-UCS2</c>, <c>Adobe-KR-UCS2</c>), the registered <see cref="IPdfPredefinedCMapProvider"/>
///         instances are consulted in the order they were registered, and the first that has the name wins. Without
///         one, such a font maps no codes to CIDs or Unicode, and its unmapped glyphs are reported with the reason
///         <c>reference DemaConsulting.PdfKit.CJK</c>.
///     </para>
///     <para>
///         <b>Discovery.</b> Referencing the <c>DemaConsulting.PdfKit.CJK</c> package is enough: the first time a name
///         is needed that no registered provider has, PdfKit tries once to load the assembly
///         <c>DemaConsulting.PdfKit.CJK</c> and to call its <c>PdfKitCjk.Register()</c> method, and does nothing when
///         the assembly is absent. A trimmed or ahead-of-time compiled application can lose the assembly (nothing
///         references it statically), so it should call <c>PdfKitCjk.Register()</c> itself at startup; that works
///         everywhere and registering twice is harmless. A custom provider is registered with
///         <see cref="Register"/>.
///     </para>
///     <para>
///         The registry is static, thread-safe, and process-wide. The parsed CMaps are immutable and shared by all
///         documents; changing the registration drops them so that the next use parses them again.
///     </para>
/// </remarks>
public static class PdfPredefinedCMaps
{
    /// <summary>
    ///     The name of the assembly of the optional CJK package, which discovery loads.
    /// </summary>
    internal const string CjkAssemblyName = "DemaConsulting.PdfKit.CJK";

    /// <summary>
    ///     The full name of the type of the CJK package that registers its provider.
    /// </summary>
    internal const string CjkRegistrationType = "DemaConsulting.PdfKit.CJK.PdfKitCjk";

    /// <summary>
    ///     The largest nesting of <c>usecmap</c> parents followed when parsing a predefined CMap.
    /// </summary>
    private const int MaxUseCMapDepth = 8;

    /// <summary>
    ///     Guards registration and discovery.
    /// </summary>
#if NET9_0_OR_GREATER
    private static readonly Lock Gate = new();
#else
    private static readonly object Gate = new();
#endif

    /// <summary>
    ///     The registered providers and the CMaps parsed from them, as one immutable-by-replacement snapshot: every
    ///     change of the registration publishes a new snapshot with an empty cache, so a CMap parsed from an older
    ///     provider list can never be served after the change.
    /// </summary>
    private static Registry _registry = new([]);

    /// <summary>
    ///     Whether the one-time discovery of the CJK package has run.
    /// </summary>
    private static bool _discoveryDone;

    /// <summary>
    ///     Registers a provider of predefined CMaps.
    /// </summary>
    /// <remarks>
    ///     Registering an instance that is already registered does nothing, so a package can register itself from
    ///     several places. The call is thread-safe.
    /// </remarks>
    /// <param name="provider">The provider; must not be null.</param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="provider"/> is null.</exception>
    public static void Register(IPdfPredefinedCMapProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        lock (Gate)
        {
            var providers = _registry.Providers;
            if (Array.IndexOf(providers, provider) >= 0)
            {
                return;
            }

            Volatile.Write(ref _registry, new Registry([.. providers, provider]));
        }
    }

    /// <summary>
    ///     Removes a provider that was registered.
    /// </summary>
    /// <param name="provider">The provider; must not be null.</param>
    /// <returns><see langword="true"/> when the provider was registered; otherwise <see langword="false"/>.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="provider"/> is null.</exception>
    public static bool Unregister(IPdfPredefinedCMapProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);

        lock (Gate)
        {
            var providers = _registry.Providers;
            var index = Array.IndexOf(providers, provider);
            if (index < 0)
            {
                return false;
            }

            Volatile.Write(ref _registry, new Registry([.. providers[..index], .. providers[(index + 1)..]]));
            return true;
        }
    }

    /// <summary>
    ///     Determines whether a predefined CMap can be had, which includes trying the one-time discovery of the CJK
    ///     package when it has not run.
    /// </summary>
    /// <param name="name">The CMap's name, such as <c>UniJIS-UCS2-H</c> or <c>Adobe-Japan1-UCS2</c>.</param>
    /// <returns>
    ///     <see langword="true"/> when the name is Identity-H or Identity-V or a registered provider has it, and its
    ///     used CMaps, and it parses; otherwise <see langword="false"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="name"/> is null.</exception>
    public static bool IsAvailable(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return TryGetCMap(name, out _);
    }

    /// <summary>
    ///     Gets a predefined CMap by name: the Identity CMaps, or one a registered provider has.
    /// </summary>
    /// <remarks>
    ///     The result is parsed once and shared; it is complete (its <c>usecmap</c> parents attached) and immutable.
    ///     A name no provider has, or whose used CMap is missing, is not available.
    /// </remarks>
    /// <param name="name">The CMap's name; must not be null.</param>
    /// <param name="cmap">The CMap when available; otherwise null.</param>
    /// <returns><see langword="true"/> when the CMap is available.</returns>
    internal static bool TryGetCMap(string name, [NotNullWhen(true)] out CMap? cmap) => TryGetCMap(name, 0, out cmap);

    /// <summary>
    ///     Gets a value indicating whether any provider is registered, after the one-time discovery.
    /// </summary>
    /// <remarks>
    ///     Used to decide whether a diagnostic should suggest referencing the CJK package.
    /// </remarks>
    /// <returns><see langword="true"/> when at least one provider is registered.</returns>
    internal static bool HasProvider()
    {
        EnsureDiscovered();
        return Volatile.Read(ref _registry).Providers.Length > 0;
    }

    /// <summary>
    ///     Forgets every registration, the parsed CMaps, and that discovery ran, so a test can start from the state
    ///     of a new process.
    /// </summary>
    internal static void Reset()
    {
        lock (Gate)
        {
            Volatile.Write(ref _registry, new Registry([]));
            _discoveryDone = false;
        }
    }

    /// <summary>
    ///     Gets a predefined CMap by name, following <c>usecmap</c> parents.
    /// </summary>
    /// <param name="name">The CMap's name.</param>
    /// <param name="depth">The number of CMaps above this one.</param>
    /// <param name="cmap">The CMap when available; otherwise null.</param>
    /// <returns><see langword="true"/> when the CMap is available.</returns>
    private static bool TryGetCMap(string name, int depth, [NotNullWhen(true)] out CMap? cmap)
    {
        // The Identity CMaps are built in and need no data
        switch (name)
        {
            case "Identity-H":
                cmap = CMap.CreateIdentity(vertical: false);
                return true;
            case "Identity-V":
                cmap = CMap.CreateIdentity(vertical: true);
                return true;
        }

        // One snapshot serves the whole lookup, so the providers asked and the cache written are those of one
        // registration
        var registry = Volatile.Read(ref _registry);
        if (registry.Parsed.TryGetValue(name, out cmap))
        {
            return true;
        }

        if (depth > MaxUseCMapDepth)
        {
            cmap = null;
            return false;
        }

        if (TryParse(registry, name, depth, out cmap))
        {
            return true;
        }

        // Only the first miss runs discovery; later misses cannot be helped by it. When discovery registered the
        // package, the snapshot changed and the name is asked for again from the new one
        if (Volatile.Read(ref _discoveryDone))
        {
            return false;
        }

        EnsureDiscovered();
        var discovered = Volatile.Read(ref _registry);
        return !ReferenceEquals(discovered, registry) && TryParse(discovered, name, depth, out cmap);
    }

    /// <summary>
    ///     Asks the providers of a snapshot for a CMap and its used CMaps, parsing and caching it once.
    /// </summary>
    /// <remarks>
    ///     Parsing is serialized per snapshot and re-checks the cache under the lock, so concurrent first uses of a name
    ///     ask the providers and parse it once, and a CMap is only ever cached in the snapshot of the providers that
    ///     supplied it. The lock is reentrant, so parents are parsed under it too.
    /// </remarks>
    /// <param name="registry">The snapshot.</param>
    /// <param name="name">The CMap's name.</param>
    /// <param name="depth">The number of CMaps above this one.</param>
    /// <param name="cmap">The CMap when available; otherwise null.</param>
    /// <returns><see langword="true"/> when a provider has the CMap and its used CMap is available.</returns>
    private static bool TryParse(Registry registry, string name, int depth, [NotNullWhen(true)] out CMap? cmap)
    {
        lock (registry.ParseLock)
        {
            if (registry.Parsed.TryGetValue(name, out cmap))
            {
                return true;
            }

            if (!Ask(registry.Providers, name, out var data))
            {
                cmap = null;
                return false;
            }

            // Parse the resource and attach the CMap it uses; a missing parent makes the whole CMap unavailable,
            // because a vertical CMap without its horizontal one would map almost nothing
            var parsed = CMapParser.Parse(data);
            parsed.Name ??= name;
            if (parsed.UseCMapName is { } parentName)
            {
                if (!TryGetCMap(parentName, depth + 1, out var parent))
                {
                    cmap = null;
                    return false;
                }

                parsed.AttachParent(parent);
            }

            registry.Parsed[name] = parsed;
            cmap = parsed;
            return true;
        }
    }

    /// <summary>
    ///     Asks each provider in order.
    /// </summary>
    /// <param name="providers">The providers.</param>
    /// <param name="name">The CMap's name.</param>
    /// <param name="data">The resource bytes when found.</param>
    /// <returns><see langword="true"/> when a provider has the resource.</returns>
    private static bool Ask(IPdfPredefinedCMapProvider[] providers, string name, out ReadOnlyMemory<byte> data)
    {
        foreach (var provider in providers)
        {
            if (provider.TryGetCMap(name, out data) && !data.IsEmpty)
            {
                return true;
            }
        }

        data = default;
        return false;
    }

    /// <summary>
    ///     Tries once to load the CJK package and let it register its provider.
    /// </summary>
    /// <remarks>
    ///     Other threads that need discovery wait for the one that runs it, so no thread sees the result before the
    ///     package had its chance. Every failure to find or start the package is ignored: the package is optional.
    /// </remarks>
    private static void EnsureDiscovered()
    {
        if (Volatile.Read(ref _discoveryDone))
        {
            return;
        }

        lock (Gate)
        {
            if (_discoveryDone)
            {
                return;
            }

            try
            {
                var assembly = Assembly.Load(new AssemblyName(CjkAssemblyName));
                assembly.GetType(CjkRegistrationType)
                    ?.GetMethod("Register", BindingFlags.Public | BindingFlags.Static, Type.EmptyTypes)
                    ?.Invoke(null, null);
            }
            catch (Exception exception) when (exception is IOException or BadImageFormatException or
                TargetInvocationException or MethodAccessException or NotSupportedException or
                InvalidOperationException or ArgumentException)
            {
                // The package is not there, or not loadable here: its codes stay unmapped
            }

            Volatile.Write(ref _discoveryDone, true);
        }
    }

    /// <summary>
    ///     One registration of providers and the CMaps parsed from them.
    /// </summary>
    /// <param name="providers">The providers, in registration order.</param>
    private sealed class Registry(IPdfPredefinedCMapProvider[] providers)
    {
        /// <summary>
        ///     Gets the providers, in registration order.
        /// </summary>
        public IPdfPredefinedCMapProvider[] Providers { get; } = providers;

        /// <summary>
        ///     Gets the CMaps parsed from <see cref="Providers"/> by name.
        /// </summary>
        public ConcurrentDictionary<string, CMap> Parsed { get; } = new(StringComparer.Ordinal);

        /// <summary>
        ///     Gets the lock that serializes parsing, so each CMap is requested and parsed once.
        /// </summary>
        public object ParseLock { get; } = new();
    }
}
