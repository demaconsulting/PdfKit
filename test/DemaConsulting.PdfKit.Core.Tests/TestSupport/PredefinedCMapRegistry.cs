namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     The name of the test collection of every test that depends on or changes the process-wide registry of predefined
///     CMap providers, so that those tests never run at the same time.
/// </summary>
internal static class PredefinedCMapRegistry
{
    /// <summary>
    ///     The collection name.
    /// </summary>
    public const string CollectionName = "PredefinedCMapRegistry";
}
