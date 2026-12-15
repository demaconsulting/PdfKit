using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfAnnotation unit: <see cref="PdfAnnotation"/>, <see cref="PdfLinkAnnotation"/>,
///     <see cref="PdfTextMarkupAnnotation"/>, <see cref="PdfPopupAnnotation"/>, <see cref="PdfAnnotationFlags"/>, and
///     <see cref="PdfIssue"/> of kind <see cref="PdfIssueKind.AnnotationDefect"/>.
/// </summary>
/// <remarks>
///     Annotations are written as low-level objects into pages of a created document (PdfKit writes no annotations),
///     so the tests control every entry, including malformed ones.
/// </remarks>
public class PdfAnnotationTests
{
    /// <summary>
    ///     Proves that the entries common to all annotations, and the markup entries, are read.
    /// </summary>
    [Fact]
    public void PdfAnnotation_CommonEntries_Read()
    {
        // Arrange: a text note with every common and markup entry
        using var document = AnnotationTestFile.CreateDocument(1);
        var note = AnnotationTestFile.Annotation("Text");
        note["Contents"] = PdfString.FromText("Check this – please");
        note["NM"] = PdfString.FromText("note-1");
        note["M"] = PdfString.FromText("D:20240102030405Z");
        note["F"] = new PdfInteger(4 | 128);
        note["T"] = PdfString.FromText("Reviewer");
        note["Subj"] = PdfString.FromText("Comment");
        var reference = AnnotationTestFile.Add(document, document.Pages[0], note);

        // Act: read the annotations
        var annotation = AnnotationTestFile.SingleAnnotation(document);

        // Assert: the base class with every value
        Assert.IsType<PdfTextAnnotation>(annotation);
        Assert.Equal(new PdfName("Text"), annotation.Subtype);
        Assert.Same(note, annotation.Dictionary);
        Assert.Equal(reference.Id, annotation.ObjectId);
        Assert.Equal(0, annotation.Index);
        Assert.Equal(new PdfRectangle(100, 600, 200, 620), annotation.Rectangle);
        Assert.Equal("Check this – please", annotation.Contents);
        Assert.Equal("note-1", annotation.Name);
        Assert.Equal("D:20240102030405Z", annotation.RawModificationDate);
        Assert.Equal(new DateTimeOffset(2024, 1, 2, 3, 4, 5, TimeSpan.Zero), annotation.ModificationDate);
        Assert.Equal(PdfAnnotationFlags.Print | PdfAnnotationFlags.Locked, annotation.Flags);
        Assert.True(annotation.IsMarkup);
        Assert.Equal("Reviewer", annotation.Title);
        Assert.Equal("Comment", annotation.Subject);
        Assert.Null(annotation.PopupId);
        Assert.Null(annotation.InReplyToId);
        Assert.Contains("/Text annotation", annotation.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a missing or free-text modification date keeps the raw text without a parsed date, and that
    ///     entries of the wrong type read as null.
    /// </summary>
    [Fact]
    public void PdfAnnotation_InvalidEntryTypes_ReadAsNull()
    {
        // Arrange: a square annotation with a free-text date and entries of the wrong type
        using var document = AnnotationTestFile.CreateDocument(1);
        var square = AnnotationTestFile.Annotation("Square");
        square["M"] = PdfString.FromText("yesterday");
        square["Contents"] = new PdfInteger(5);
        square["F"] = PdfString.FromText("4");
        square["T"] = new PdfName("Author");
        AnnotationTestFile.Add(document, document.Pages[0], square);

        // Act: read the annotation
        var annotation = AnnotationTestFile.SingleAnnotation(document);

        // Assert: the raw date only, and nulls and no flags for the wrong types
        Assert.Equal("yesterday", annotation.RawModificationDate);
        Assert.Null(annotation.ModificationDate);
        Assert.Null(annotation.Contents);
        Assert.Null(annotation.Title);
        Assert.Equal(PdfAnnotationFlags.None, annotation.Flags);
    }

    /// <summary>
    ///     Proves that flags keep undefined bits and accept unsigned 32-bit values, and that out-of-range values read as none.
    /// </summary>
    /// <param name="value">The /F value written.</param>
    /// <param name="expected">The flags expected, as an integer.</param>
    [Theory]
    [InlineData(2L, 2)]
    [InlineData(1L << 12, 1 << 12)]
    [InlineData((long)uint.MaxValue, -1)]
    [InlineData(1L << 40, 0)]
    public void PdfAnnotation_Flags_UndefinedBitsKept(long value, int expected)
    {
        // Arrange: an annotation with the flags
        using var document = AnnotationTestFile.CreateDocument(1);
        var annotation = AnnotationTestFile.Annotation("Square");
        annotation["F"] = new PdfInteger(value);
        AnnotationTestFile.Add(document, document.Pages[0], annotation);

        // Act: read the flags
        var flags = AnnotationTestFile.SingleAnnotation(document).Flags;

        // Assert: the bits as written
        Assert.Equal((PdfAnnotationFlags)expected, flags);
    }

    /// <summary>
    ///     Proves that the display rectangle follows the crop box and rotation of the page, as for extracted letters.
    /// </summary>
    /// <param name="rotation">The page rotation.</param>
    /// <param name="x">The expected display x.</param>
    /// <param name="y">The expected display y.</param>
    /// <param name="width">The expected display width.</param>
    /// <param name="height">The expected display height.</param>
    [Theory]
    [InlineData(0, 90, 100, 100, 20)]
    [InlineData(90, 580, 90, 20, 100)]
    [InlineData(180, 310, 580, 100, 20)]
    [InlineData(270, 100, 310, 20, 100)]
    public void PdfAnnotation_DisplayRectangle_RotatedCroppedPage_TopLeftOrigin(int rotation, double x, double y, double width, double height)
    {
        // Arrange: a page cropped to (10, 20)-(510, 720) and rotated, with an annotation at (100, 600)-(200, 620)
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        page.CropBox = new PdfRectangle(10, 20, 510, 720);
        page.Rotation = rotation;
        AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("Square"));

        // Act: read the annotation
        var annotation = Assert.Single(page.GetAnnotations());

        // Assert: the page-space rectangle as written, and its image in display space
        Assert.Equal(new PdfRectangle(100, 600, 200, 620), annotation.Rectangle);
        Assert.Equal(new PdfDisplayRectangle(x, y, width, height), annotation.DisplayRectangle);
        Assert.Equal(page.ToDisplay(annotation.Rectangle), annotation.DisplayRectangle);
    }

    /// <summary>
    ///     Proves that a rectangle written with its corners swapped is normalized.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Rectangle_SwappedCorners_Normalized()
    {
        // Arrange: /Rect written upper right first
        using var document = AnnotationTestFile.CreateDocument(1);
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.Annotation("Square", 200, 620, 100, 600));

        // Act: read the annotation
        var annotation = AnnotationTestFile.SingleAnnotation(document);

        // Assert: the normalized rectangle
        Assert.Equal(new PdfRectangle(100, 600, 200, 620), annotation.Rectangle);
    }

    /// <summary>
    ///     Proves that the four text markup subtypes are read as text markup annotations with their quadrilaterals.
    /// </summary>
    /// <param name="subtype">The subtype.</param>
    [Theory]
    [InlineData("Highlight")]
    [InlineData("Underline")]
    [InlineData("Squiggly")]
    [InlineData("StrikeOut")]
    public void PdfAnnotation_TextMarkup_Subtypes_QuadPointsRead(string subtype)
    {
        // Arrange: a markup annotation over one line, in the common "Z" order
        using var document = AnnotationTestFile.CreateDocument(1);
        var markup = AnnotationTestFile.Annotation(subtype);
        markup["QuadPoints"] = AnnotationTestFile.Numbers(100, 620, 200, 620, 100, 600, 200, 600);
        AnnotationTestFile.Add(document, document.Pages[0], markup);

        // Act: read the annotation
        var annotation = Assert.IsType<PdfTextMarkupAnnotation>(AnnotationTestFile.SingleAnnotation(document));

        // Assert: the subtype, a markup annotation, and the oriented quadrilateral
        Assert.Equal(new PdfName(subtype), annotation.Subtype);
        Assert.True(annotation.IsMarkup);
        var quad = Assert.Single(annotation.QuadPoints);
        Assert.Equal(new PdfPoint(100.0, 600.0), quad.BottomLeft);
        Assert.Equal(new PdfPoint(200.0, 600.0), quad.BottomRight);
        Assert.Equal(new PdfPoint(200.0, 620.0), quad.TopRight);
        Assert.Equal(new PdfPoint(100.0, 620.0), quad.TopLeft);
    }

    /// <summary>
    ///     Proves that QuadPoints in the standard's counterclockwise order, in "Z" order, and for rotated text all give
    ///     corners along the text with the top above the baseline, and that malformed groups are skipped.
    /// </summary>
    [Fact]
    public void PdfAnnotation_QuadPoints_BothOrdersAndMalformedGroups()
    {
        // Arrange: counterclockwise, "Z" order, vertical text running up (rotated 90), a group with a name, and a
        // trailing partial group
        using var document = AnnotationTestFile.CreateDocument(1);
        var highlight = AnnotationTestFile.Annotation("Highlight");
        var values = AnnotationTestFile.Numbers(
            10, 20, 60, 20, 60, 30, 10, 30,
            10, 50, 60, 50, 10, 40, 60, 40,
            300, 100, 300, 150, 290, 100, 290, 150,
            1, 2, 3, 4, 5, 6, 7, 8,
            1, 2, 3);
        values[24] = new PdfName("x");
        highlight["QuadPoints"] = values;
        AnnotationTestFile.Add(document, document.Pages[0], highlight);

        // Act: read the quadrilaterals
        var quads = Assert.IsType<PdfTextMarkupAnnotation>(AnnotationTestFile.SingleAnnotation(document)).QuadPoints;

        // Assert: three oriented quadrilaterals; the malformed and partial groups are gone
        Assert.Equal(3, quads.Count);
        Assert.Equal(new PdfQuadrilateral((10, 20), (60, 20), (60, 30), (10, 30)), quads[0]);
        Assert.Equal(new PdfQuadrilateral((10, 40), (60, 40), (60, 50), (10, 50)), quads[1]);
        Assert.Equal(new PdfQuadrilateral((300, 100), (300, 150), (290, 150), (290, 100)), quads[2]);
    }

    /// <summary>
    ///     Proves that QuadPoints whose first two points coincide are taken in the written order.
    /// </summary>
    [Fact]
    public void PdfAnnotation_QuadPoints_NoTextDirection_WrittenOrder()
    {
        // Arrange: a degenerate group
        using var document = AnnotationTestFile.CreateDocument(1);
        var highlight = AnnotationTestFile.Annotation("Highlight");
        highlight["QuadPoints"] = AnnotationTestFile.Numbers(5, 5, 5, 5, 9, 9, 1, 1);
        AnnotationTestFile.Add(document, document.Pages[0], highlight);

        // Act: read the quadrilateral
        var quad = Assert.Single(Assert.IsType<PdfTextMarkupAnnotation>(AnnotationTestFile.SingleAnnotation(document)).QuadPoints);

        // Assert: the points as written
        Assert.Equal(new PdfQuadrilateral((5, 5), (5, 5), (9, 9), (1, 1)), quad);
    }

    /// <summary>
    ///     Proves that a link exposes its action, destination, and quadrilaterals.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Link_ActionDestinationAndQuadPoints()
    {
        // Arrange: a link with a URI action, a destination on page 2, and one quadrilateral
        using var document = AnnotationTestFile.CreateDocument(2);
        var action = AnnotationTestFile.Action("URI");
        action["URI"] = PdfString.FromText("https://example.com/");
        var link = AnnotationTestFile.LinkWithAction(action);
        link[PdfNames.Dest] = new PdfArray([AnnotationTestFile.PageReference(document, 1), new PdfName("Fit")]);
        link["QuadPoints"] = AnnotationTestFile.Numbers(100, 620, 200, 620, 100, 600, 200, 600);
        AnnotationTestFile.Add(document, document.Pages[0], link);

        // Act: read the link
        var annotation = Assert.IsType<PdfLinkAnnotation>(AnnotationTestFile.SingleAnnotation(document));

        // Assert: not markup; the action, the resolved destination, and the area
        Assert.False(annotation.IsMarkup);
        Assert.Equal("https://example.com/", Assert.IsType<PdfUriAction>(annotation.Action).Uri);
        Assert.Equal(1, annotation.Destination!.PageIndex);
        Assert.Single(annotation.QuadPoints);
    }

    /// <summary>
    ///     Proves that a link without action or destination has neither, and that a non-dictionary action is ignored.
    /// </summary>
    [Fact]
    public void PdfAnnotation_Link_NoTarget_NullActionAndDestination()
    {
        // Arrange: one link without targets and one whose /A is a string
        using var document = AnnotationTestFile.CreateDocument(1);
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.Annotation("Link"));
        var broken = AnnotationTestFile.Annotation("Link");
        broken[PdfNames.A] = PdfString.FromText("not an action");
        AnnotationTestFile.Add(document, document.Pages[0], broken);

        // Act: read the links
        var links = document.Pages[0].GetAnnotations().Cast<PdfLinkAnnotation>().ToList();

        // Assert: no action, destination, or quadrilaterals on either
        Assert.All(links, link =>
        {
            Assert.Null(link.Action);
            Assert.Null(link.Destination);
            Assert.Empty(link.QuadPoints);
        });
    }

    /// <summary>
    ///     Proves that popups, their parents, and replies are linked among the annotations of the page.
    /// </summary>
    [Fact]
    public void PdfAnnotation_PopupAndReply_RelationshipsLinked()
    {
        // Arrange: a note with a popup, the popup naming the note as parent, and a reply to the note
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var note = AnnotationTestFile.Annotation("Text");
        var noteReference = AnnotationTestFile.Add(document, page, note);
        var popup = AnnotationTestFile.Annotation("Popup", 220, 500, 400, 620);
        popup[PdfNames.Parent] = noteReference;
        popup["Open"] = PdfBoolean.True;
        note["Popup"] = AnnotationTestFile.Add(document, page, popup);
        var reply = AnnotationTestFile.Annotation("Text");
        reply["IRT"] = noteReference;
        reply["RT"] = new PdfName("R");
        AnnotationTestFile.Add(document, page, reply);

        // Act: read the annotations
        var annotations = page.GetAnnotations();

        // Assert: the note's popup, the popup's parent and open flag, and the reply's target
        var popupAnnotation = Assert.IsType<PdfPopupAnnotation>(annotations[1]);
        Assert.Same(popupAnnotation, annotations[0].Popup);
        Assert.Equal(annotations[1].ObjectId, annotations[0].PopupId);
        Assert.Same(annotations[0], popupAnnotation.Parent);
        Assert.Equal(noteReference.Id, popupAnnotation.ParentId);
        Assert.True(popupAnnotation.IsOpen);
        Assert.False(popupAnnotation.IsMarkup);
        Assert.Same(annotations[0], annotations[2].InReplyTo);
        Assert.Equal(new PdfName("R"), annotations[2].ReplyType);
    }

    /// <summary>
    ///     Proves that relationships to annotations on other pages, or to the annotation itself, keep only the
    ///     identifiers.
    /// </summary>
    [Fact]
    public void PdfAnnotation_RelationshipsOffPageOrSelf_IdentifiersOnly()
    {
        // Arrange: a reply to a note on page 2, a popup that is its own parent, and a note whose popup is not a popup
        using var document = AnnotationTestFile.CreateDocument(2);
        var otherNote = AnnotationTestFile.Add(document, document.Pages[1], AnnotationTestFile.Annotation("Text"));
        var reply = AnnotationTestFile.Annotation("Text");
        reply["IRT"] = otherNote;
        AnnotationTestFile.Add(document, document.Pages[0], reply);
        var popup = AnnotationTestFile.Annotation("Popup");
        var popupReference = AnnotationTestFile.Add(document, document.Pages[0], popup);
        popup[PdfNames.Parent] = popupReference;
        var note = AnnotationTestFile.Annotation("Text");
        note["Popup"] = otherNote;
        AnnotationTestFile.Add(document, document.Pages[0], note);

        // Act: read the first page
        var annotations = document.Pages[0].GetAnnotations();

        // Assert: identifiers kept, objects not linked
        Assert.Equal(otherNote.Id, annotations[0].InReplyToId);
        Assert.Null(annotations[0].InReplyTo);
        Assert.Equal(popupReference.Id, ((PdfPopupAnnotation)annotations[1]).ParentId);
        Assert.Null(((PdfPopupAnnotation)annotations[1]).Parent);
        Assert.Equal(otherNote.Id, annotations[2].PopupId);
        Assert.Null(annotations[2].Popup);
    }

    /// <summary>
    ///     Proves that annotations of unknown and missing subtypes are exposed generically with their dictionary.
    /// </summary>
    [Fact]
    public void PdfAnnotation_UnknownSubtype_ExposedGenerically()
    {
        // Arrange: a vendor-specific subtype and an annotation without a subtype, written directly in /Annots
        using var document = AnnotationTestFile.CreateDocument(1);
        var custom = AnnotationTestFile.Annotation("VendorThing");
        custom["VendorData"] = new PdfInteger(42);
        AnnotationTestFile.AddEntry(document.Pages[0], custom);
        var untyped = AnnotationTestFile.Annotation("Square");
        untyped.Remove(PdfNames.Subtype);
        AnnotationTestFile.AddEntry(document.Pages[0], untyped);

        // Act: read the annotations
        var (annotations, issues) = document.Pages[0].ReadAnnotations();

        // Assert: two base annotations, direct (no identifier), with their entries; no issue
        Assert.Equal(2, annotations.Count);
        Assert.Equal(typeof(PdfAnnotation), annotations[0].GetType());
        Assert.Equal(new PdfName("VendorThing"), annotations[0].Subtype);
        Assert.False(annotations[0].IsMarkup);
        Assert.Null(annotations[0].ObjectId);
        Assert.Equal(42L, ((PdfInteger)annotations[0].Dictionary["VendorData"]).Value);
        Assert.Null(annotations[1].Subtype);
        Assert.Contains("untyped", annotations[1].ToString(), StringComparison.Ordinal);
        Assert.Empty(issues);
    }

    /// <summary>
    ///     Proves that malformed entries are skipped and reported, and the valid ones still read.
    /// </summary>
    [Fact]
    public void PdfAnnotation_MalformedEntries_SkippedAndReported()
    {
        // Arrange: a string, a reference to nothing, no /Rect, a three-number /Rect, a /Rect with a name, a
        // reference cycle, and one valid annotation at the end
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        AnnotationTestFile.AddEntry(page, PdfString.FromText("junk"));
        AnnotationTestFile.AddEntry(page, new PdfReference(999, 0));
        var noRect = AnnotationTestFile.Annotation("Square");
        noRect.Remove("Rect");
        AnnotationTestFile.Add(document, page, noRect);
        var shortRect = AnnotationTestFile.Annotation("Square");
        shortRect["Rect"] = AnnotationTestFile.Numbers(1, 2, 3);
        AnnotationTestFile.Add(document, page, shortRect);
        var nameRect = AnnotationTestFile.Annotation("Square");
        ((PdfArray)nameRect["Rect"])[2] = new PdfName("wide");
        AnnotationTestFile.Add(document, page, nameRect);
        AnnotationTestFile.AddEntry(page, SelfReference(document));
        AnnotationTestFile.Add(document, page, AnnotationTestFile.Annotation("Square"));

        // Act: read the annotations
        var (annotations, issues) = page.ReadAnnotations();

        // Assert: the valid annotation at index 6, and one issue per skipped entry in order
        var annotation = Assert.Single(annotations);
        Assert.Equal(6, annotation.Index);
        Assert.Equal(["0", "1", "2", "3", "4", "5"], issues.Select(issue => issue.Context["annotationIndex"]));
        Assert.All(issues, issue => Assert.Equal(PdfIssueKind.AnnotationDefect, issue.Kind));
        Assert.Null(issues[0].ObjectId);
        Assert.Equal(new PdfObjectId(999, 0), issues[1].ObjectId);
        Assert.Contains("not an annotation dictionary", issues[1].Message, StringComparison.Ordinal);
        Assert.Contains("/Rect", issues[2].Message, StringComparison.Ordinal);
        Assert.Contains("cannot be loaded", issues[5].Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the issue of a skipped entry names its subtype when the entry is a dictionary that has one, so that
    ///     a caller can tell a skipped comment from a skipped link, and has no subtype key otherwise.
    /// </summary>
    [Fact]
    public void PdfAnnotation_SkippedEntry_IssueContextNamesSubtype()
    {
        // Arrange: a text annotation without /Rect, a string, a dictionary without /Subtype, and a link without /Rect
        // that is reached through a reference
        using var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        var noRect = AnnotationTestFile.Annotation("Text");
        noRect.Remove("Rect");
        AnnotationTestFile.Add(document, page, noRect);
        AnnotationTestFile.AddEntry(page, PdfString.FromText("junk"));
        AnnotationTestFile.AddEntry(page, new PdfDictionary());
        var linkWithoutRect = AnnotationTestFile.Annotation("Link");
        linkWithoutRect.Remove("Rect");
        AnnotationTestFile.AddEntry(page, document.AddObject(linkWithoutRect));

        // Act: read the annotations
        var (annotations, issues) = page.ReadAnnotations();

        // Assert: all four are skipped; the subtype is in the context of the two that have one
        Assert.Empty(annotations);
        Assert.Equal(4, issues.Count);
        Assert.Equal("Text", issues[0].Context["annotationSubtype"]);
        Assert.DoesNotContain("annotationSubtype", issues[1].Context.Keys);
        Assert.DoesNotContain("annotationSubtype", issues[2].Context.Keys);
        Assert.Equal("Link", issues[3].Context["annotationSubtype"]);
    }

    /// <summary>
    ///     Proves that an /Annots value that is not an array, or a page without one, gives no annotations.
    /// </summary>
    [Fact]
    public void PdfAnnotation_AnnotsNotArray_NoAnnotationsAndIssue()
    {
        // Arrange: page 1 with a dictionary as /Annots, page 2 without /Annots
        using var document = AnnotationTestFile.CreateDocument(2);
        document.Pages[0].Dictionary[PdfNames.Annots] = new PdfDictionary();

        // Act: read both pages
        var (first, firstIssues) = document.Pages[0].ReadAnnotations();
        var (second, secondIssues) = document.Pages[1].ReadAnnotations();

        // Assert: no annotations; an issue for the invalid array only
        Assert.Empty(first);
        var arrayIssue = Assert.Single(firstIssues);
        Assert.Equal(PdfIssueKind.AnnotationDefect, arrayIssue.Kind);
        Assert.Equal(0, arrayIssue.PageIndex);
        Assert.DoesNotContain("annotationIndex", arrayIssue.Context.Keys);
        Assert.Empty(second);
        Assert.Empty(secondIssues);
    }

    /// <summary>
    ///     Proves that an /Annots reference that cannot be loaded is reported, not thrown.
    /// </summary>
    [Fact]
    public void PdfAnnotation_AnnotsCannotBeLoaded_Reported()
    {
        // Arrange: /Annots as a reference cycle
        using var document = AnnotationTestFile.CreateDocument(1);
        var cycle = SelfReference(document);
        document.Pages[0].Dictionary[PdfNames.Annots] = cycle;

        // Act: read the annotations
        var (annotations, issues) = document.Pages[0].ReadAnnotations();

        // Assert: none, with one issue for the array
        Assert.Empty(annotations);
        var issue = Assert.Single(issues);
        Assert.DoesNotContain("annotationIndex", issue.Context.Keys);
        Assert.Equal(PdfErrorCodes.AnnotationDefect, issue.Code);
        Assert.Equal(cycle.Id, issue.ObjectId);
    }

    /// <summary>
    ///     Proves that reading annotations of a disposed document throws <see cref="ObjectDisposedException"/>.
    /// </summary>
    [Fact]
    public void PdfAnnotation_DisposedDocument_ThrowsObjectDisposedException()
    {
        // Arrange: a page of a disposed document
        var document = AnnotationTestFile.CreateDocument(1);
        var page = document.Pages[0];
        document.Dispose();

        // Act / Assert: refused
        Assert.Throws<ObjectDisposedException>(() => page.GetAnnotations());
    }

    /// <summary>
    ///     Proves that an annotation's optional content entry is kept as written and evaluated against the document's
    ///     optional content: visible in a group that is on, hidden in one that is off, and visible without an entry or
    ///     without document optional content.
    /// </summary>
    [Fact]
    public void PdfAnnotation_OptionalContent_EvaluatedAgainstDocument()
    {
        // Arrange: a document with a layer that is on and one that is off, and three notes: on, off, and without /OC
        using var document = AnnotationTestFile.CreateDocument(1);
        var on = document.AddObject(new PdfDictionary { [PdfNames.Type] = new PdfName("OCG"), ["Name"] = PdfString.FromText("On") });
        var off = document.AddObject(new PdfDictionary { [PdfNames.Type] = new PdfName("OCG"), ["Name"] = PdfString.FromText("Off") });
        document.Catalog["OCProperties"] = new PdfDictionary
        {
            ["OCGs"] = new PdfArray([on, off]),
            ["D"] = new PdfDictionary { ["OFF"] = new PdfArray([off]) },
        };
        var shown = AnnotationTestFile.Annotation("Text");
        shown["OC"] = on;
        var hidden = AnnotationTestFile.Annotation("Text");
        hidden["OC"] = off;
        AnnotationTestFile.Add(document, document.Pages[0], shown);
        AnnotationTestFile.Add(document, document.Pages[0], hidden);
        AnnotationTestFile.Add(document, document.Pages[0], AnnotationTestFile.Annotation("Text"));

        // Act: read the annotations
        var annotations = document.Pages[0].GetAnnotations();

        // Assert: the entry as stored, and the visibility of each
        Assert.Equal(on, annotations[0].OptionalContent);
        Assert.Equal(off, annotations[1].OptionalContent);
        Assert.Null(annotations[2].OptionalContent);
        Assert.Equal([true, false, true], annotations.Select(annotation => annotation.IsOptionalContentVisible()).ToArray());
        Assert.Equal([true, false, true], annotations.Select(annotation => annotation.IsOptionalContentVisible(PdfOptionalContentContext.ForPrint)).ToArray());
    }

    /// <summary>
    ///     Proves that an annotation with an optional content entry is visible when the document has no optional
    ///     content.
    /// </summary>
    [Fact]
    public void PdfAnnotation_OptionalContent_DocumentWithoutLayers_Visible()
    {
        // Arrange: a note that names a group the document does not define
        using var document = AnnotationTestFile.CreateDocument(1);
        var note = AnnotationTestFile.Annotation("Text");
        note["OC"] = new PdfReference(77, 0);
        AnnotationTestFile.Add(document, document.Pages[0], note);

        // Act / Assert: visible
        Assert.True(AnnotationTestFile.SingleAnnotation(document).IsOptionalContentVisible());
    }

    /// <summary>
    ///     Adds an object that is a reference to itself, which cannot be resolved.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The reference to the object.</returns>
    private static PdfReference SelfReference(PdfDocument document)
    {
        var placeholder = document.AddObject(PdfNull.Instance);
        var self = new PdfReference(placeholder.Id);
        document.SetObject(placeholder.Id, self);
        return self;
    }
}
