using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.TestSupport;

/// <summary>
///     Builds and reads the documents that the subsystem and system tests of the page import and removal features use:
///     a document with an outline, a form, and tagged structure on three pages, and a document with a signed signature
///     field.
/// </summary>
/// <remarks>
///     The documents are built with the public API; the readers walk the saved dictionaries directly, so the tests
///     check what a file holds without relying on the readers of the Structure subsystem.
/// </remarks>
internal static class ImportFeatureFixture
{
    /// <summary>
    ///     Builds a three-page document. Page <c>n</c> (counting from 1) shows the tagged text "Page n" as a P element of
    ///     one Document element, and has the text field "Name", "Other", or "Third". The outline is <c>Ch1</c> (page 1)
    ///     with the child <c>S1</c> (page 2), and <c>Ch2</c> (page 3).
    /// </summary>
    /// <returns>The document.</returns>
    public static PdfDocument Build()
    {
        var document = PdfDocument.Create();
        var builder = document.StructureBuilder;
        var fields = new List<PdfObject>();
        string[] names = ["Name", "Other", "Third"];
        using (var root = builder.BeginElement(PdfStandardStructureType.Document))
        {
            for (var index = 0; index < 3; index++)
            {
                var page = document.AddPage(PdfPageSize.A4);
                var content = page.BeginContent();
                using (var paragraph = builder.BeginElement(PdfStandardStructureType.P, root))
                {
                    using (content.Tag(paragraph))
                    {
                        content.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 700).ShowText($"Page {index + 1}").EndText();
                    }
                }

                content.Finish();
                var widget = document.AddObject(new PdfDictionary
                {
                    ["Type"] = new PdfName("Annot"),
                    ["Subtype"] = new PdfName("Widget"),
                    ["FT"] = new PdfName("Tx"),
                    ["T"] = PdfString.FromText(names[index]),
                    ["Rect"] = new PdfArray([new PdfInteger(50), new PdfInteger(600), new PdfInteger(150), new PdfInteger(620)]),
                    ["P"] = new PdfReference(page.ObjectId!.Value),
                });
                page.Dictionary["Annots"] = new PdfArray([widget]);
                fields.Add(widget);
            }
        }

        document.Catalog["AcroForm"] = new PdfDictionary
        {
            ["Fields"] = new PdfArray(fields),
            ["DA"] = PdfString.FromText("/Helv 10 Tf 0 g"),
        };
        AddOutline(document);
        return document;
    }

    /// <summary>
    ///     Builds a one-page document whose form has one signed signature field (with a value and an appearance) and one
    ///     text field.
    /// </summary>
    /// <returns>The document.</returns>
    public static PdfDocument BuildSigned()
    {
        var document = PdfDocument.Create();
        var page = document.AddPage(PdfPageSize.A4);
        var pageReference = new PdfReference(page.ObjectId!.Value);
        var appearance = document.AddObject(PdfStream.Create(
            "q Q"u8,
            null,
            new PdfDictionary
            {
                ["Type"] = new PdfName("XObject"),
                ["Subtype"] = new PdfName("Form"),
                ["BBox"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(100), new PdfInteger(20)]),
            }));
        PdfArray Rect(int y) => new([new PdfInteger(50), new PdfInteger(y), new PdfInteger(150), new PdfInteger(y + 20)]);
        var signature = document.AddObject(new PdfDictionary
        {
            ["Type"] = new PdfName("Annot"),
            ["Subtype"] = new PdfName("Widget"),
            ["FT"] = new PdfName("Sig"),
            ["T"] = PdfString.FromText("Sign"),
            ["Rect"] = Rect(600),
            ["P"] = pageReference,
            ["V"] = new PdfDictionary { ["Type"] = new PdfName("Sig"), ["Filter"] = new PdfName("Adobe.PPKLite"), ["Contents"] = PdfString.FromText("sig") },
            ["AP"] = new PdfDictionary { ["N"] = appearance },
        });
        var text = document.AddObject(new PdfDictionary
        {
            ["Type"] = new PdfName("Annot"),
            ["Subtype"] = new PdfName("Widget"),
            ["FT"] = new PdfName("Tx"),
            ["T"] = PdfString.FromText("Name"),
            ["V"] = PdfString.FromText("Ada"),
            ["Rect"] = Rect(650),
            ["P"] = pageReference,
        });
        page.Dictionary["Annots"] = new PdfArray([signature, text]);
        document.Catalog["AcroForm"] = new PdfDictionary
        {
            ["Fields"] = new PdfArray([signature, text]),
            ["SigFlags"] = new PdfInteger(3),
        };
        return document;
    }

    /// <summary>
    ///     Lists the outline items of a document, depth first, as the path of titles with the position of the page the
    ///     item leads to after an at sign (nothing when the item has no page destination), for example
    ///     <c>Ch1/S1@1</c>.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The items.</returns>
    public static List<string> Outline(PdfDocument document)
    {
        var result = new List<string>();
        if (document.Resolve(document.Catalog.Get("Outlines")) is PdfDictionary root)
        {
            Walk(document, root, string.Empty, result);
        }

        return result;
    }

    /// <summary>
    ///     Lists the partial names of the top-level fields of a document's form.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The names.</returns>
    public static List<string> FieldNames(PdfDocument document) =>
        document.Resolve(document.Catalog.Get("AcroForm")) is PdfDictionary form && document.Resolve(form.Get("Fields")) is PdfArray fields
            ? [.. fields.Select(field => ((PdfString)((PdfDictionary)document.Resolve(field))["T"]).ToText())]
            : [];

    /// <summary>
    ///     Gets a top-level field of a document's form by its partial name.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="name">The partial name.</param>
    /// <returns>The field dictionary.</returns>
    public static PdfDictionary Field(PdfDocument document, string name)
    {
        var form = (PdfDictionary)document.Resolve(document.Catalog.Get("AcroForm"));
        return ((PdfArray)document.Resolve(form.Get("Fields")))
            .Select(field => (PdfDictionary)document.Resolve(field))
            .Single(field => ((PdfString)field["T"]).ToText() == name);
    }

    /// <summary>
    ///     Counts the structure elements below the structure tree root of a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The number of elements; 0 without a structure tree.</returns>
    public static int StructureElementCount(PdfDocument document) =>
        document.Resolve(document.Catalog.Get("StructTreeRoot")) is PdfDictionary root ? CountElements(document, root.Get("K")) : 0;

    /// <summary>
    ///     Counts the entries of the parent tree of a document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The number of pairs; 0 without a structure tree.</returns>
    public static int ParentTreeEntryCount(PdfDocument document) =>
        document.Resolve(document.Catalog.Get("StructTreeRoot")) is PdfDictionary root
            ? NumberTreeReader.ReadAll(root.Get("ParentTree"), document, out _).Count
            : 0;

    /// <summary>
    ///     Adds the outline of <see cref="Build"/>.
    /// </summary>
    /// <param name="document">The document.</param>
    private static void AddOutline(PdfDocument document)
    {
        PdfArray Destination(int page) => new([new PdfReference(document.Pages[page].ObjectId!.Value), new PdfName("Fit")]);
        var root = new PdfDictionary { ["Type"] = new PdfName("Outlines") };
        var rootReference = document.AddObject(root);
        var chapter1 = new PdfDictionary { ["Title"] = PdfString.FromText("Ch1"), ["Dest"] = Destination(0), ["Parent"] = rootReference };
        var chapter2 = new PdfDictionary { ["Title"] = PdfString.FromText("Ch2"), ["Dest"] = Destination(2), ["Parent"] = rootReference };
        var chapter1Reference = document.AddObject(chapter1);
        var chapter2Reference = document.AddObject(chapter2);
        var section = new PdfDictionary { ["Title"] = PdfString.FromText("S1"), ["Dest"] = Destination(1), ["Parent"] = chapter1Reference };
        var sectionReference = document.AddObject(section);
        chapter1["First"] = sectionReference;
        chapter1["Last"] = sectionReference;
        chapter1["Count"] = new PdfInteger(1);
        chapter1["Next"] = chapter2Reference;
        chapter2["Prev"] = chapter1Reference;
        root["First"] = chapter1Reference;
        root["Last"] = chapter2Reference;
        root["Count"] = new PdfInteger(3);
        document.Catalog["Outlines"] = rootReference;
    }

    /// <summary>
    ///     Lists the items below an outline parent.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="parent">The parent item or the root.</param>
    /// <param name="prefix">The path of the parent, with a trailing slash.</param>
    /// <param name="result">The list to add to.</param>
    private static void Walk(PdfDocument document, PdfDictionary parent, string prefix, List<string> result)
    {
        var item = document.Resolve(parent.Get("First")) as PdfDictionary;
        while (item is not null)
        {
            var path = prefix + ((PdfString)item["Title"]).ToText();
            var page = DestinationPage(document, item);
            result.Add(page is { } position ? $"{path}@{position}" : path);
            Walk(document, item, path + "/", result);
            item = document.Resolve(item.Get("Next")) as PdfDictionary;
        }
    }

    /// <summary>
    ///     Finds the position of the page an outline item leads to with an explicit destination.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="item">The item.</param>
    /// <returns>The position, or null when the item has no such destination.</returns>
    private static int? DestinationPage(PdfDocument document, PdfDictionary item)
    {
        if (document.Resolve(item.Get("Dest")) is not PdfArray { Count: > 0 } destination || destination[0] is not PdfReference reference)
        {
            return null;
        }

        for (var index = 0; index < document.Pages.Count; index++)
        {
            if (document.Pages[index].ObjectId == reference.Id)
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>
    ///     Counts the structure elements in a <c>/K</c> value.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="value">The value.</param>
    /// <returns>The number of elements, with their descendants.</returns>
    private static int CountElements(PdfDocument document, PdfObject? value) =>
        document.Resolve(value) switch
        {
            PdfArray array => array.Sum(item => CountElements(document, item)),
            PdfDictionary element when element.ContainsKey("S") => 1 + CountElements(document, element.Get("K")),
            _ => 0,
        };
}
