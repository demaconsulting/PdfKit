using System.Text.RegularExpressions;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Reads the source folders of a library as a dependency graph between folders, so that a test can check the layering
///     of the internal structure.
/// </summary>
/// <remarks>
///     <para>
///         The graph is built from the source text, not from the compiled assembly, because only the source knows the
///         folder of a type. The top-level types of every file are collected (a declaration that starts in column 0 of a
///         file-scoped namespace); a folder depends on another when one of its files names a type that the other folder
///         declares, outside comments and string literals. A type name that two folders declare is ignored, as is a name
///         that the file declares itself at any depth (a nested type with the name of another folder's type). The check is
///         cheap and needs no compiler, at the price of a false edge when a file uses a type name for another meaning; the
///         message of a failing test names the file and the type, so such an edge is easy to judge.
///     </para>
///     <para>
///         Not thread-safe; instances are used by one test.
///     </para>
/// </remarks>
internal sealed partial class FolderDependencyGraph
{
    /// <summary>
    ///     The label of the files that are directly in the source directory.
    /// </summary>
    public const string RootFolder = "(root)";

    /// <summary>
    ///     The top-level declaration of a type: no indentation, then the modifiers and the keyword.
    /// </summary>
    [GeneratedRegex(@"^(?:[a-z]+\s+)*(?:class|struct|enum|interface|record)\s+(?:struct\s+|class\s+)?([A-Za-z_]\w*)", RegexOptions.Multiline)]
    private static partial Regex TopLevelDeclaration();

    /// <summary>
    ///     A declaration of a type at any depth.
    /// </summary>
    [GeneratedRegex(@"\b(?:class|struct|enum|interface|record)\s+(?:struct\s+|class\s+)?([A-Za-z_]\w*)")]
    private static partial Regex AnyDeclaration();

    /// <summary>
    ///     An identifier.
    /// </summary>
    [GeneratedRegex(@"\b[A-Za-z_]\w*\b")]
    private static partial Regex Identifier();

    /// <summary>
    ///     The edges: from folder, then to folder, then the "file -> type" references that make the edge.
    /// </summary>
    private readonly Dictionary<string, Dictionary<string, SortedSet<string>>> _edges = new(StringComparer.Ordinal);

    /// <summary>
    ///     Initializes a new instance of the <see cref="FolderDependencyGraph"/> class.
    /// </summary>
    /// <param name="sourceDirectory">The directory of the library; its sub folders are the nodes.</param>
    public FolderDependencyGraph(string sourceDirectory)
    {
        // Read every file with its folder and the text without comments and string literals
        var files = new List<(string Path, string Folder, string Text, HashSet<string> Own)>();
        foreach (var path in Directory.EnumerateFiles(sourceDirectory, "*.cs", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(sourceDirectory, path).Replace('\\', '/');
            if (relative.StartsWith("obj/", StringComparison.Ordinal) || relative.StartsWith("bin/", StringComparison.Ordinal))
            {
                continue;
            }

            var slash = relative.IndexOf('/', StringComparison.Ordinal);
            var folder = slash < 0 ? RootFolder : relative[..slash];
            var text = StripCommentsAndStrings(File.ReadAllText(path));
            var own = AnyDeclaration().Matches(text).Select(match => match.Groups[1].Value).ToHashSet(StringComparer.Ordinal);
            files.Add((relative, folder, text, own));
        }

        Folders = files.Select(file => file.Folder).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();

        // The folder that declares each top-level type, when exactly one does
        var declaringFolders = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        foreach (var file in files)
        {
            foreach (Match match in TopLevelDeclaration().Matches(file.Text))
            {
                if (!declaringFolders.TryGetValue(match.Groups[1].Value, out var set))
                {
                    set = new HashSet<string>(StringComparer.Ordinal);
                    declaringFolders.Add(match.Groups[1].Value, set);
                }

                set.Add(file.Folder);
            }
        }

        var owner = declaringFolders.Where(pair => pair.Value.Count == 1).ToDictionary(pair => pair.Key, pair => pair.Value.Single(), StringComparer.Ordinal);

        // A file depends on the folder of every foreign type it names
        foreach (var file in files)
        {
            foreach (var name in Identifier().Matches(file.Text).Select(match => match.Value).Distinct(StringComparer.Ordinal))
            {
                if (owner.TryGetValue(name, out var target) && target != file.Folder && !file.Own.Contains(name))
                {
                    AddEdge(file.Folder, target, $"{file.Path} -> {name}");
                }
            }
        }
    }

    /// <summary>
    ///     Gets the folders (the nodes), ordered by name.
    /// </summary>
    public IReadOnlyList<string> Folders { get; }

    /// <summary>
    ///     Gets the references that make up the edge between two folders.
    /// </summary>
    /// <param name="from">The folder that depends.</param>
    /// <param name="to">The folder that is depended on.</param>
    /// <returns>The "file -> type" references; empty when there is no edge.</returns>
    public IReadOnlyCollection<string> GetReferences(string from, string to) =>
        _edges.TryGetValue(from, out var targets) && targets.TryGetValue(to, out var references) ? references : [];

    /// <summary>
    ///     Gets the edges that go to a higher layer.
    /// </summary>
    /// <param name="layers">The layer of every folder; a lower number is lower in the stack.</param>
    /// <returns>The edges as <c>From-&gt;To</c>, ordered.</returns>
    public IReadOnlyList<string> GetUpwardEdges(IReadOnlyDictionary<string, int> layers) =>
        _edges
            .SelectMany(from => from.Value.Keys.Select(to => (From: from.Key, To: to)))
            .Where(edge => layers[edge.To] > layers[edge.From])
            .Select(edge => $"{edge.From}->{edge.To}")
            .Order(StringComparer.Ordinal)
            .ToList();

    /// <summary>
    ///     Gets the groups of folders that depend on each other, ignoring the edges that go to a higher layer.
    /// </summary>
    /// <param name="layers">The layer of every folder; a lower number is lower in the stack.</param>
    /// <returns>
    ///     The strongly connected groups of more than one folder, each as its sorted folder names joined with a comma,
    ///     ordered.
    /// </returns>
    public IReadOnlyList<string> GetCycles(IReadOnlyDictionary<string, int> layers)
    {
        var successors = Folders.ToDictionary(
            folder => folder,
            folder => _edges.TryGetValue(folder, out var targets)
                ? targets.Keys.Where(to => layers[to] <= layers[folder]).ToList()
                : [],
            StringComparer.Ordinal);

        // Find the strongly connected groups with one depth-first search
        var index = new Dictionary<string, int>(StringComparer.Ordinal);
        var low = new Dictionary<string, int>(StringComparer.Ordinal);
        var stack = new Stack<string>();
        var onStack = new HashSet<string>(StringComparer.Ordinal);
        var groups = new List<string>();
        var counter = 0;

        void Visit(string node)
        {
            index[node] = low[node] = counter++;
            stack.Push(node);
            onStack.Add(node);
            foreach (var next in successors[node])
            {
                if (!index.TryGetValue(next, out var nextIndex))
                {
                    Visit(next);
                    low[node] = Math.Min(low[node], low[next]);
                }
                else if (onStack.Contains(next))
                {
                    low[node] = Math.Min(low[node], nextIndex);
                }
            }

            if (low[node] == index[node])
            {
                var group = new List<string>();
                string member;
                do
                {
                    member = stack.Pop();
                    onStack.Remove(member);
                    group.Add(member);
                }
                while (member != node);

                if (group.Count > 1)
                {
                    groups.Add(string.Join(",", group.Order(StringComparer.Ordinal)));
                }
            }
        }

        foreach (var folder in Folders.Where(folder => !index.ContainsKey(folder)))
        {
            Visit(folder);
        }

        return groups.Order(StringComparer.Ordinal).ToList();
    }

    /// <summary>
    ///     Removes the comments and the string literals of C# source, so that their words are not read as type names.
    /// </summary>
    /// <param name="source">The source text.</param>
    /// <returns>The text with each comment and literal replaced by a blank or an empty literal.</returns>
    internal static string StripCommentsAndStrings(string source)
    {
        var text = BlockComment().Replace(source, " ");
        text = LineComment().Replace(text, " ");
        text = VerbatimString().Replace(text, "\"\"");
        return RegularString().Replace(text, "\"\"");
    }

    /// <summary>
    ///     A block comment.
    /// </summary>
    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex BlockComment();

    /// <summary>
    ///     A line comment, which includes the documentation comments.
    /// </summary>
    [GeneratedRegex(@"//[^\n]*")]
    private static partial Regex LineComment();

    /// <summary>
    ///     A verbatim string literal.
    /// </summary>
    [GeneratedRegex("@\"(?:[^\"]|\"\")*\"")]
    private static partial Regex VerbatimString();

    /// <summary>
    ///     A regular string literal.
    /// </summary>
    [GeneratedRegex("\"(?:[^\"\\\\\\n]|\\\\.)*\"")]
    private static partial Regex RegularString();

    /// <summary>
    ///     Records one reference between two folders.
    /// </summary>
    /// <param name="from">The folder that depends.</param>
    /// <param name="to">The folder that is depended on.</param>
    /// <param name="reference">The "file -> type" text.</param>
    private void AddEdge(string from, string to, string reference)
    {
        if (!_edges.TryGetValue(from, out var targets))
        {
            targets = new Dictionary<string, SortedSet<string>>(StringComparer.Ordinal);
            _edges.Add(from, targets);
        }

        if (!targets.TryGetValue(to, out var references))
        {
            references = new SortedSet<string>(StringComparer.Ordinal);
            targets.Add(to, references);
        }

        references.Add(reference);
    }
}
