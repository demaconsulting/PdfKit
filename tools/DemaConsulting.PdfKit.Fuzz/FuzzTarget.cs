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

using System.Text;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Where the seed inputs come from: the test fixtures of the repository, and documents built in code.
/// </summary>
internal sealed class SeedContext
{
    private readonly string _repositoryRoot;

    /// <summary>
    ///     Initializes a new instance of the <see cref="SeedContext"/> class.
    /// </summary>
    /// <param name="repositoryRoot">The repository root, or empty to search upward from the program folder.</param>
    public SeedContext(string repositoryRoot)
    {
        _repositoryRoot = repositoryRoot.Length > 0 ? repositoryRoot : FindRoot();
    }

    /// <summary>
    ///     Reads the fixture files whose names match a pattern, below the test folder of the repository.
    /// </summary>
    /// <param name="pattern">A file name pattern such as <c>*.pdf</c>.</param>
    /// <returns>The file contents.</returns>
    public IEnumerable<byte[]> Fixtures(string pattern)
    {
        var test = Path.Combine(_repositoryRoot, "test");
        if (!Directory.Exists(test))
        {
            yield break;
        }

        foreach (var file in Directory.EnumerateFiles(test, pattern, SearchOption.AllDirectories)
                     .Where(f => !f.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}") && !f.Contains($"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}"))
                     .OrderBy(f => f, StringComparer.Ordinal))
        {
            yield return File.ReadAllBytes(file);
        }
    }

    /// <summary>
    ///     Reads one fixture file by name.
    /// </summary>
    /// <param name="name">The file name.</param>
    /// <returns>The contents, or null when the file was not found.</returns>
    public byte[]? Fixture(string name) => Fixtures(name).FirstOrDefault();

    /// <summary>
    ///     Reads the image files of the Samples tool, which are small and have no license restriction.
    /// </summary>
    /// <param name="pattern">A file name pattern such as <c>*.jpg</c>.</param>
    /// <returns>The file contents.</returns>
    public IEnumerable<byte[]> SampleAssets(string pattern)
    {
        var folder = Path.Combine(_repositoryRoot, "tools", "DemaConsulting.PdfKit.Samples", "Assets");
        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, pattern).OrderBy(f => f, StringComparer.Ordinal).Select(File.ReadAllBytes)
            : [];
    }

    /// <summary>
    ///     Reads the PDF/A and PDF/UA sample files that the Samples tool of the repository writes to a folder (see the
    ///     README of the harness); the folder is <c>%TEMP%\pdfkit-fuzz-samples</c>, or the folder that the environment
    ///     variable <c>PDFKIT_FUZZ_SAMPLES</c> names. Without the folder there are no sample seeds.
    /// </summary>
    /// <returns>The file contents.</returns>
    public static IEnumerable<byte[]> SamplePdfs()
    {
        var folder = Environment.GetEnvironmentVariable("PDFKIT_FUZZ_SAMPLES");
        if (string.IsNullOrEmpty(folder))
        {
            folder = Path.Combine(Path.GetTempPath(), "pdfkit-fuzz-samples");
        }

        return Directory.Exists(folder)
            ? Directory.EnumerateFiles(folder, "*.pdf").OrderBy(f => f, StringComparer.Ordinal).Select(File.ReadAllBytes)
            : [];
    }

    private static string FindRoot()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null)
        {
            if (File.Exists(Path.Combine(folder.FullName, "AGENTS.md")))
            {
                return folder.FullName;
            }

            folder = folder.Parent;
        }

        return string.Empty;
    }
}

/// <summary>
///     One fuzzing target: a way to feed an input to a group of parsers and check what comes out.
/// </summary>
internal abstract class FuzzTarget
{
    /// <summary>Gets the name of the target on the command line.</summary>
    public abstract string Name { get; }

    /// <summary>Gets a one-line description.</summary>
    public abstract string Description { get; }

    /// <summary>Gets a value indicating whether inputs are PDF files, which enables the PDF-aware mutations.</summary>
    public virtual bool PdfAware => false;

    /// <summary>Gets the largest input to produce.</summary>
    public virtual int MaxInputBytes => 256 * 1024;

    /// <summary>Gets tokens that mutations may insert.</summary>
    public virtual IReadOnlyList<byte[]> Tokens => PdfTokens.Common;

    /// <summary>
    ///     Loads what the target needs from the repository (fixtures it embeds into inputs, certificates), from the
    ///     same place as the seeds; called once before the first input.
    /// </summary>
    /// <param name="context">The seed sources, for the configured repository root.</param>
    public virtual void Prepare(SeedContext context)
    {
    }

    /// <summary>
    ///     Produces the seed inputs.
    /// </summary>
    /// <param name="context">The seed sources.</param>
    /// <returns>The seeds.</returns>
    public abstract IEnumerable<byte[]> Seeds(SeedContext context);

    /// <summary>
    ///     Runs one input. Contract violations are reported through <see cref="Guard"/>.
    /// </summary>
    /// <param name="input">The input.</param>
    public abstract void Run(byte[] input);
}

/// <summary>
///     Token lists for the mutator.
/// </summary>
internal static class PdfTokens
{
    /// <summary>Gets tokens of the PDF syntax.</summary>
    public static IReadOnlyList<byte[]> Common { get; } = new[]
    {
        "<<", ">>", "[", "]", "(", ")", "<", ">", "/", "%", "obj", "endobj", "stream\n", "\nendstream", "xref", "trailer",
        "startxref", " R", "null", "true", "false", "/Length", "/Filter", "/FlateDecode", "/DecodeParms", "/Predictor",
        "/Kids", "/Parent", "/Type", "/Pages", "/Page", "/Count", "/Prev", "/XRef", "/ObjStm", "/Encrypt", "/Root",
        "/Resources", "/Contents", "/Font", "/XObject", "/Outlines", "/Names", "/Nums", "/Limits", "/K", "/StructTreeRoot",
        "BT", "ET", "Tj", "TJ", "Tf", "Td", "Tm", "q", "Q", "cm", "re", "f", "S", "Do", "BI", "ID", "EI", "gs", "sh",
        "d0", "d1", "BDC", "EMC", "BMC", "W", "n", "1 0 0 1 0 0 cm", "\r\n", "\n", " 0 obj\n", "0 0 R", "9999999999 0 R",
        "-2147483648", "2147483647", "99999999999999999999", "1e400", "0.00000000000001",
    }.Select(Encoding.Latin1.GetBytes).ToArray();
}

/// <summary>
///     The registry of the targets.
/// </summary>
internal static class Targets
{
    /// <summary>
    ///     Gets all targets.
    /// </summary>
    public static IReadOnlyList<FuzzTarget> All { get; } =
    [
        new OpenTarget(),
        new TreesTarget(),
        new FiltersTarget(),
        new FontsTarget(),
        new ImagesTarget(),
        new InterpretTarget(),
        new ScanTarget(),
        new PdfATarget(),
        new InspectTarget(),
        new SigningTarget(),
        new FunctionsTarget(),
    ];

    /// <summary>
    ///     Finds a target by name.
    /// </summary>
    /// <param name="name">The name.</param>
    /// <returns>The target.</returns>
    public static FuzzTarget Find(string name) =>
        All.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new ArgumentException($"Unknown target '{name}'. Use 'list' to see the targets.");
}
