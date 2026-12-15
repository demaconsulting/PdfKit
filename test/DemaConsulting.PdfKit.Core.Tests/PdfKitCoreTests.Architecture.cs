using DemaConsulting.PdfKit.Core.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the structure of the library: the layering of its internal folders and its flat public
///     namespaces.
/// </summary>
/// <remarks>
///     The layering test reads the source of the library (see <see cref="FolderDependencyGraph"/>), the namespace test
///     reads the compiled assembly through reflection. Both are cheap and need no compiler.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     The layer of every source folder of the library: a folder depends on its own layer and the layers below it. The
    ///     foundation is the lowest layer; the readers that sit on top of the document model are the highest.
    /// </summary>
    private static readonly IReadOnlyDictionary<string, int> FolderLayers = new Dictionary<string, int>(StringComparer.Ordinal)
    {
        // Layer 0, the foundation: exceptions and codes, geometry, colors, and the issue model; the COS objects and the
        // filters that decode their streams
        [FolderDependencyGraph.RootFolder] = 0,
        ["Foundation"] = 0,
        ["Objects"] = 0,
        ["Filters"] = 0,

        // Layer 1: the codecs and resources that are built from objects
        ["Parsing"] = 1,
        ["Security"] = 1,
        ["Functions"] = 1,
        ["Images"] = 1,
        ["Writing"] = 1,
        ["Fonts"] = 1,

        // Layer 2: the document model with the content that it writes and interprets
        ["Content"] = 2,
        ["Document"] = 2,
        ["StructureWriting"] = 2,
        ["Interpretation"] = 2,

        // Layer 3: the readers that sit on top of the document model
        ["Extraction"] = 3,
        ["Structure"] = 3,
    };

    /// <summary>
    ///     The dependencies that go to a higher layer, each of which is a decision recorded here. A new one fails the
    ///     test, and one that is gone must be deleted from this list.
    /// </summary>
    private static readonly string[] AcceptedUpwardEdges =
    [
        // The text under an annotation's quadrilaterals is the extracted text of the page (PdfLinkAnnotation, PdfTextMarkupAnnotation)
        "Document->Extraction",

        // The PDF/A checker reads the structure tree, and the importer maps the structure role map
        "Document->Structure",

        // PdfIssue.Location is a PdfContentLocation, a public type of the interpreter
        "Foundation->Interpretation",

        // PdfImageEvent.GetImage returns the PdfPageImage that the image extractor describes
        "Interpretation->Extraction",

        // The PDF/UA checker reads the logical structure tree of the document it checks
        "StructureWriting->Structure",
    ];

    /// <summary>
    ///     The groups of folders that depend on each other within a layer. Every other folder has no cycle.
    /// </summary>
    private static readonly string[] AcceptedCycles =
    [
        // A stream decodes through its filters, which read objects; the exceptions and the issue model are used by both
        "(root),Filters,Foundation,Objects",

        // A page builds its content, interprets an appearance, and is the owner of the structure it tags
        "Content,Document,Interpretation,StructureWriting",
    ];

    /// <summary>
    ///     Proves that the source folders of the library depend on each other in layers: every folder has a layer, no
    ///     folder depends on a higher layer except in the accepted cases, and the folders that depend on each other are
    ///     the accepted groups.
    /// </summary>
    [Fact]
    public void PdfKitCore_Architecture_SourceFolders_DependOnLowerLayersOnly()
    {
        // Arrange: the dependencies of the source folders of the library
        var graph = new FolderDependencyGraph(FindLibrarySourceDirectory("DemaConsulting.PdfKit.Core"));

        // Act: compare them with the layers
        var unassigned = graph.Folders.Where(folder => !FolderLayers.ContainsKey(folder)).ToList();
        var upward = graph.GetUpwardEdges(FolderLayers);
        var cycles = graph.GetCycles(FolderLayers);

        // Assert: every folder has a layer, and the exceptions and cycles are exactly the accepted ones
        Assert.True(unassigned.Count == 0, $"Assign a layer to the new folder(s): {string.Join(", ", unassigned)}");
        var newEdges = upward.Except(AcceptedUpwardEdges, StringComparer.Ordinal).ToList();
        Assert.True(
            newEdges.Count == 0,
            "A folder depends on a higher layer: " + string.Join("; ", newEdges.Select(edge => DescribeEdge(graph, edge))));
        Assert.True(
            upward.Count == AcceptedUpwardEdges.Length,
            "An accepted upward dependency is gone; delete it from the list: " + string.Join(", ", AcceptedUpwardEdges.Except(upward, StringComparer.Ordinal)));
        Assert.Equal(AcceptedCycles.Order(StringComparer.Ordinal), cycles);
    }

    /// <summary>
    ///     Proves that the layering check sees a dependency on a higher layer and a cycle between folders that are
    ///     allowed none, on a small tree of source files.
    /// </summary>
    [Fact]
    public void PdfKitCore_Architecture_Checker_ReportsBackEdgeAndCycle()
    {
        // Arrange: Low (layer 0) names a type of High (layer 1), and High names a type of Low: a back edge; Left and
        // Right (both layer 1) name each other: a cycle. Words in comments and strings are not references.
        var directory = Path.Combine(Path.GetTempPath(), "pdfkit_architecture_" + Guid.NewGuid().ToString("N"));
        try
        {
            WriteSource(directory, "Low/LowType.cs", "namespace X;\npublic class LowType { HighType value; }\n");
            WriteSource(directory, "High/HighType.cs", "namespace X;\n// LeftType is only in a comment\npublic class HighType { LowType value; string s = \"RightType\"; }\n");
            WriteSource(directory, "Left/LeftType.cs", "namespace X;\npublic class LeftType { RightType value; }\n");
            WriteSource(directory, "Right/RightType.cs", "namespace X;\npublic class RightType { LeftType value; class HighType { } }\n");
            var layers = new Dictionary<string, int>(StringComparer.Ordinal) { ["Low"] = 0, ["High"] = 1, ["Left"] = 1, ["Right"] = 1 };

            // Act
            var graph = new FolderDependencyGraph(directory);

            // Assert: the back edge, the cycle, and nothing for the words in a comment, a string, or a nested type
            Assert.Equal(["Low->High"], graph.GetUpwardEdges(layers));
            Assert.Equal(["Left,Right"], graph.GetCycles(layers));
            Assert.Empty(graph.GetReferences("High", "Left"));
            Assert.Empty(graph.GetReferences("High", "Right"));
            Assert.Empty(graph.GetReferences("Right", "High"));
            Assert.Equal(["Low/LowType.cs -> HighType"], graph.GetReferences("Low", "High"));
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    /// <summary>
    ///     Proves that the public types of the library are in the two public namespaces, and that the namespaces of the
    ///     source folders contain no public type.
    /// </summary>
    [Fact]
    public void PdfKitCore_PublicNamespaces_FolderNamespaces_ContainOnlyInternalTypes()
    {
        // Arrange: the public types of the library
        var publicNamespaces = new HashSet<string>(StringComparer.Ordinal) { "DemaConsulting.PdfKit", "DemaConsulting.PdfKit.Objects" };

        // Act: find those that are in another namespace
        var misplaced = typeof(PdfDocument).Assembly.GetExportedTypes()
            .Where(type => !publicNamespaces.Contains(type.Namespace ?? string.Empty))
            .Select(type => type.FullName)
            .Order(StringComparer.Ordinal)
            .ToList();

        // Assert: the public API is flat
        Assert.True(misplaced.Count == 0, "Public types outside the public namespaces: " + string.Join(", ", misplaced));
        Assert.Contains(typeof(PdfDocument).Assembly.GetExportedTypes(), type => type.Namespace == "DemaConsulting.PdfKit.Objects");
    }

    /// <summary>
    ///     Proves that the low-level access members and types of the public API carry the experimental diagnostic
    ///     <c>PDFKIT0001</c>, so that a caller who depends on them knows they may change before 1.0.
    /// </summary>
    [Fact]
    public void PdfKitCore_ExperimentalSeams_LowLevelMembers_CarryTheDiagnosticId()
    {
        // Arrange: the seams the standard names, as types and as members
        System.Reflection.MemberInfo[] seams =
        [
            typeof(PdfByteRange),
            typeof(PdfRevision),
            typeof(PdfSaveResult),
            typeof(PdfDocument).GetProperty(nameof(PdfDocument.Catalog))!,
            typeof(PdfDocument).GetProperty(nameof(PdfDocument.Trailer))!,
            typeof(PdfDocument).GetMethod(nameof(PdfDocument.GetObject))!,
            typeof(PdfDocument).GetMethod(nameof(PdfDocument.SetObject))!,
            typeof(PdfDocument).GetMethod(nameof(PdfDocument.AddObject))!,
            typeof(PdfSaveOptions).GetProperty(nameof(PdfSaveOptions.TrackedObjects))!,
            typeof(PdfContentOperation).GetMethod(nameof(PdfContentOperation.Serialize))!,
        ];

        // Act: read the attribute ids
        var ids = seams.Select(seam => seam.GetCustomAttributes(typeof(System.Diagnostics.CodeAnalysis.ExperimentalAttribute), false)
            .Cast<System.Diagnostics.CodeAnalysis.ExperimentalAttribute>().SingleOrDefault()?.DiagnosticId);

        // Assert: every seam names the one diagnostic
        Assert.All(ids, id => Assert.Equal("PDFKIT0001", id));
    }

    /// <summary>
    ///     Finds the source directory of a library by walking up from the test assembly to the repository root.
    /// </summary>
    /// <param name="project">The name of the library project.</param>
    /// <returns>The directory of the library.</returns>
    private static string FindLibrarySourceDirectory(string project)
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var candidate = Path.Combine(directory.FullName, "src", project);
            if (Directory.Exists(candidate))
            {
                return candidate;
            }
        }

        throw new DirectoryNotFoundException($"The source directory of {project} was not found above {AppContext.BaseDirectory}.");
    }

    /// <summary>
    ///     Describes an upward edge with the references that make it, for the message of a failed assertion.
    /// </summary>
    /// <param name="graph">The graph.</param>
    /// <param name="edge">The edge as <c>From-&gt;To</c>.</param>
    /// <returns>The edge and its references.</returns>
    private static string DescribeEdge(FolderDependencyGraph graph, string edge)
    {
        var parts = edge.Split("->", StringSplitOptions.None);
        return $"{edge} ({string.Join(", ", graph.GetReferences(parts[0], parts[1]))})";
    }

    /// <summary>
    ///     Writes a source file below a directory, creating the folders.
    /// </summary>
    /// <param name="directory">The root directory.</param>
    /// <param name="relativePath">The path of the file below it.</param>
    /// <param name="text">The text.</param>
    private static void WriteSource(string directory, string relativePath, string text)
    {
        var path = Path.Combine(directory, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }
}
