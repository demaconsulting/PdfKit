using System.Collections;
using System.IO.Compression;
using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the PdfJavaScriptInventory unit: <see cref="PdfJavaScriptInventory"/>, <see cref="PdfJavaScript"/>,
///     <see cref="PdfJavaScriptLocation"/>, and <see cref="PdfJavaScriptInventoryOptions"/>, through
///     <see cref="PdfJavaScriptInventory.Read"/>.
/// </summary>
/// <remarks>
///     Each test writes a whole PDF file in PDF syntax with <see cref="JavaScriptTestFile"/>, so every entry that affects
///     the inventory (catalog entries, pages, annotations, fields, and actions) is visible in the test, and reads it
///     through the public API.
/// </remarks>
public class PdfJavaScriptInventoryTests
{
    /// <summary>
    ///     The first object number of the pages of a <see cref="JavaScriptTestFile"/>.
    /// </summary>
    private const int FirstPage = 100_000;

    /// <summary>
    ///     Reads the inventory of a document with the test's cancellation token.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="options">The options, or null for the defaults.</param>
    /// <returns>The inventory.</returns>
    private static PdfJavaScriptInventory Read(PdfDocument document, PdfJavaScriptInventoryOptions? options = null) =>
        PdfJavaScriptInventory.Read(document, options, TestContext.Current.CancellationToken);

    /// <summary>
    ///     Describes a script in one line: location, trigger, page index, field name, name, and source.
    /// </summary>
    /// <param name="script">The script.</param>
    /// <returns>The description; an absent part is empty.</returns>
    private static string Summary(PdfJavaScript script) =>
        $"{script.Location}|{script.Trigger}|{script.PageIndex}|{script.FieldName}|{script.Name}|{script.Source}";

    /// <summary>
    ///     Compresses text with the zlib format that the Flate filter reads.
    /// </summary>
    /// <param name="text">The text, in Latin-1.</param>
    /// <returns>The compressed bytes.</returns>
    private static byte[] Deflate(string text)
    {
        using var output = new MemoryStream();
        using (var compressor = new ZLibStream(output, CompressionLevel.Optimal))
        {
            compressor.Write(Encoding.Latin1.GetBytes(text));
        }

        return output.ToArray();
    }

    /// <summary>
    ///     Proves that a document without any action has an empty inventory that is not truncated, which is the
    ///     assertion "no JavaScript", and that the same holds for a document created with PdfKit.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_NoJavaScript_EmptyAndNotTruncated()
    {
        // Arrange: a page with a plain link annotation and a document created with PdfKit
        using var document = new JavaScriptTestFile()
            .Page("/Annots [10 0 R]")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 10 10] /A 11 0 R >>")
            .Object(11, JavaScriptTestFile.Uri())
            .Open();
        using var created = PdfDocument.Create();
        created.AddPage(PdfPageSize.A4);

        // Act
        var scripts = Read(document);
        var createdScripts = Read(created);

        // Assert
        Assert.True(scripts.IsEmpty && !scripts.IsTruncated);
        Assert.Empty(scripts.Issues);
        Assert.True(createdScripts.IsEmpty && !createdScripts.IsTruncated);
    }

    /// <summary>
    ///     Proves that the scripts of the name tree (also a tree with kids), the open action, and the catalog's
    ///     additional actions are listed with their location, name, and trigger, and that a destination array as the open
    ///     action is not an action.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_DocumentLocations_ListedWithNamesAndTriggers()
    {
        // Arrange: a name tree with a kid, an open action, and two catalog additional actions
        using var document = new JavaScriptTestFile()
            .Catalog("/Names << /JavaScript 10 0 R >> /OpenAction 13 0 R /AA << /WC 14 0 R /WS 15 0 R >>")
            .Page()
            .Object(10, "<< /Names [(first) 20 0 R] /Kids [11 0 R] >>")
            .Object(11, "<< /Names [(second) 21 0 R] /Limits [(second) (second)] >>")
            .Object(13, JavaScriptTestFile.Script("open();"))
            .Object(14, JavaScriptTestFile.Script("closing();"))
            .Object(15, JavaScriptTestFile.Script("saving();"))
            .Object(20, JavaScriptTestFile.Script("one();"))
            .Object(21, JavaScriptTestFile.Script("two();"))
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: the name tree in tree order, then the open action, then the additional actions
        Assert.Equal(
            [
                "DocumentNameTree||||first|one();",
                "DocumentNameTree||||second|two();",
                "DocumentOpenAction|||||open();",
                "DocumentAdditionalAction|WC||||closing();",
                "DocumentAdditionalAction|WS||||saving();",
            ],
            scripts.Select(Summary));
        Assert.Equal([new PdfObjectId(20, 0), new PdfObjectId(21, 0)], scripts.Take(2).Select(script => script.ObjectId!.Value));
        Assert.All(scripts, script => Assert.False(script.IsChained || script.IsSourceTruncated));
        Assert.False(scripts.IsTruncated);
        Assert.Empty(scripts.Issues);
    }

    /// <summary>
    ///     Proves that an open action that is a destination (an array) is not an action: it is not listed and is not a
    ///     defect, and that a script open action that is a direct dictionary has no object identifier.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_OpenActionDestinationAndDirectAction_HandledAsDocumented()
    {
        // Arrange: one document whose open action is a destination, one whose open action is a direct dictionary
        using var destination = new JavaScriptTestFile()
            .Catalog($"/OpenAction [{FirstPage} 0 R /Fit]")
            .Page()
            .Open();
        using var direct = new JavaScriptTestFile()
            .Catalog("/OpenAction << /S /JavaScript /JS (direct();) >>")
            .Page()
            .Open();

        // Act
        var none = Read(destination);
        var one = Read(direct);

        // Assert
        Assert.True(none.IsEmpty && !none.IsTruncated);
        Assert.Empty(none.Issues);
        var script = Assert.Single(one);
        Assert.Null(script.ObjectId);
        Assert.Equal("direct();", script.Source);
    }

    /// <summary>
    ///     Proves that the additional actions of a page are listed with the page's index and the trigger key.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_PageAdditionalActions_ListedWithPageIndexAndTrigger()
    {
        // Arrange: the second page runs a script when it is opened and another when it is closed
        using var document = new JavaScriptTestFile()
            .Page()
            .Page("/AA << /O 10 0 R /C 11 0 R >>")
            .Object(10, JavaScriptTestFile.Script("opened();"))
            .Object(11, JavaScriptTestFile.Script("closed();"))
            .Open();

        // Act
        var scripts = Read(document);

        // Assert
        Assert.Equal(["PageAdditionalAction|O|1|||opened();", "PageAdditionalAction|C|1|||closed();"], scripts.Select(Summary));
    }

    /// <summary>
    ///     Proves that the <c>/A</c> and <c>/AA</c> of annotations of any subtype (link, text, and others) are listed
    ///     with the page index, and that an annotation that is not a form widget has no field name.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_AnnotationActions_ListedWithPageIndex()
    {
        // Arrange: a link with an action, a text annotation with two additional actions, and a link on the second page
        using var document = new JavaScriptTestFile()
            .Page("/Annots [10 0 R 11 0 R]")
            .Page("/Annots [12 0 R]")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A 20 0 R >>")
            .Object(11, "<< /Type /Annot /Subtype /Text /Rect [0 0 1 1] /AA << /E 21 0 R /X 22 0 R >> >>")
            .Object(12, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A 23 0 R >>")
            .Object(20, JavaScriptTestFile.Script("link();"))
            .Object(21, JavaScriptTestFile.Script("enter();"))
            .Object(22, JavaScriptTestFile.Script("exit();"))
            .Object(23, JavaScriptTestFile.Script("second();"))
            .Open();

        // Act
        var scripts = Read(document);

        // Assert
        Assert.Equal(
            [
                "AnnotationAction||0|||link();",
                "AnnotationAdditionalAction|E|0|||enter();",
                "AnnotationAdditionalAction|X|0|||exit();",
                "AnnotationAction||1|||second();",
            ],
            scripts.Select(Summary));
    }

    /// <summary>
    ///     Proves that a field merged with its widget is listed once, as an annotation of its page with the field's name
    ///     (both its <c>/A</c> and its <c>/AA</c>), and not again as a field.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_MergedFieldAndWidget_ListedOnceAsAnnotationWithFieldName()
    {
        // Arrange: a text field that is also the widget on the page, with an action and two additional actions
        using var document = new JavaScriptTestFile()
            .Catalog("/AcroForm << /Fields [10 0 R] >>")
            .Page("/Annots [10 0 R 10 0 R]")
            .Object(10, JavaScriptTestFile.TextField("price", $"/P {FirstPage} 0 R /A 20 0 R /AA << /K 21 0 R /F 22 0 R >>"))
            .Object(20, JavaScriptTestFile.Script("click();"))
            .Object(21, JavaScriptTestFile.Script("key();"))
            .Object(22, JavaScriptTestFile.Script("format();"))
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: three scripts, each once, on page 0 with the field's name, though the annotation is listed twice
        Assert.Equal(
            [
                "AnnotationAction||0|price||click();",
                "AnnotationAdditionalAction|K|0|price||key();",
                "AnnotationAdditionalAction|F|0|price||format();",
            ],
            scripts.Select(Summary));
        Assert.False(scripts.IsTruncated);
    }

    /// <summary>
    ///     Proves that the additional actions of a parent field (not an annotation) and of a widget field that no page
    ///     lists are reported as form field actions with the fully qualified field name, while the child widget on the
    ///     page is reported as an annotation with the same naming.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_FieldsWithoutPageAnnotation_ListedAsFormFieldActions()
    {
        // Arrange: a parent field with a child widget on the page, and a second field whose widget no page lists
        using var document = new JavaScriptTestFile()
            .Catalog("/AcroForm << /Fields [10 0 R 12 0 R] >>")
            .Page("/Annots [11 0 R]")
            .Object(10, "<< /FT /Tx /T (parent) /AA << /V 20 0 R >> /Kids [11 0 R] >>")
            .Object(11, $"<< /Type /Annot /Subtype /Widget /Parent 10 0 R /T (child) /Rect [10 10 20 20] /P {FirstPage} 0 R /AA << /K 21 0 R >> >>")
            .Object(12, JavaScriptTestFile.TextField("orphan", "/AA << /C 22 0 R >>"))
            .Object(20, JavaScriptTestFile.Script("validate();"))
            .Object(21, JavaScriptTestFile.Script("key();"))
            .Object(22, JavaScriptTestFile.Script("calculate();"))
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: the page's annotation first, then the fields that no page annotation represents
        Assert.Equal(
            [
                "AnnotationAdditionalAction|K|0|parent.child||key();",
                "FormFieldAdditionalAction|V||parent||validate();",
                "FormFieldAdditionalAction|C||orphan||calculate();",
            ],
            scripts.Select(Summary));
    }

    /// <summary>
    ///     Proves that the source is decoded as a text string from a literal string, a UTF-16 string with a byte order
    ///     mark, and a plain, Flate-compressed, or UTF-8 stream.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_SourceFromStringsAndStreams_DecodedAsText()
    {
        // Arrange: six open-action-like annotation actions with every storage of the source
        var utf8 = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes("caf\u00E9();")).ToArray();
        using var document = new JavaScriptTestFile()
            .Page("/Annots [10 0 R 11 0 R 12 0 R 13 0 R 14 0 R]")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /JavaScript /JS <FEFF0061006200630064> >> >>")
            .Object(11, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /JavaScript /JS 20 0 R >> >>")
            .Object(12, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /JavaScript /JS 21 0 R >> >>")
            .Object(13, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /JavaScript /JS 22 0 R >> >>")
            .Object(14, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /JavaScript /JS (a\\(b\\) \\\\ \\251) >> >>")
            .Stream(20, string.Empty, "plain();")
            .Stream(21, "/Filter /FlateDecode", Deflate("compressed();"))
            .Stream(22, string.Empty, utf8)
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: PDFDocEncoding for the literal string (\251 is the copyright sign), UTF-16, and the streams' text
        Assert.Equal(["abcd", "plain();", "compressed();", "caf\u00E9();", "a(b) \\ \u00A9"], scripts.Select(script => script.Source));
        Assert.All(scripts, script => Assert.False(script.IsSourceTruncated));
        Assert.Empty(scripts.Issues);
    }

    /// <summary>
    ///     Proves that a <c>/Next</c> chain is followed through actions that are not JavaScript, that the scripts after
    ///     the first are chained, and that the objects of the actions are reported.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_NextChain_FollowedAndMarkedChained()
    {
        // Arrange: a JavaScript action, then a URI action, then another JavaScript action
        using var document = new JavaScriptTestFile()
            .Page("/Annots [10 0 R]")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A 20 0 R >>")
            .Object(20, JavaScriptTestFile.Script("first();", "/Next 21 0 R"))
            .Object(21, JavaScriptTestFile.Uri("/Next 22 0 R"))
            .Object(22, JavaScriptTestFile.Script("third();"))
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: both scripts, the second reached through the chain, with the location of the chain's start
        Assert.Equal(["first();", "third();"], scripts.Select(script => script.Source));
        Assert.Equal([false, true], scripts.Select(script => script.IsChained));
        Assert.Equal([new PdfObjectId(20, 0), new PdfObjectId(22, 0)], scripts.Select(script => script.ObjectId!.Value));
        Assert.All(scripts, script => Assert.Equal(PdfJavaScriptLocation.AnnotationAction, script.Location));
        Assert.Empty(scripts.Issues);
    }

    /// <summary>
    ///     Proves that <c>/Next</c> may be an array, that a branch is followed in order, and that an array that holds
    ///     itself does not loop.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_NextArrays_BranchesFollowedInOrderAndSelfReferenceEnds()
    {
        // Arrange: an action with a branching array, and one whose /Next array lists itself
        using var document = new JavaScriptTestFile()
            .Catalog("/OpenAction 20 0 R")
            .Page("/AA << /O 30 0 R >>")
            .Object(20, JavaScriptTestFile.Script("a();", "/Next [21 0 R 22 0 R]"))
            .Object(21, JavaScriptTestFile.Script("b();"))
            .Object(22, JavaScriptTestFile.Script("c();"))
            .Object(30, JavaScriptTestFile.Script("x();", "/Next 31 0 R"))
            .Object(31, "[31 0 R 32 0 R]")
            .Object(32, JavaScriptTestFile.Script("y();"))
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: the branches in array order, and the script behind the self-referencing array once
        Assert.Equal(["a();", "b();", "c();", "x();", "y();"], scripts.Select(script => script.Source));
        Assert.Equal([false, true, true, false, true], scripts.Select(script => script.IsChained));
        Assert.Empty(scripts.Issues);
    }

    /// <summary>
    ///     Proves that a <c>/Next</c> chain that returns to an action it visited ends there, lists each action once, and
    ///     reports the cycle.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_NextCycle_EndsAndIsReported()
    {
        // Arrange: two actions that follow each other
        using var document = new JavaScriptTestFile()
            .Catalog("/OpenAction 20 0 R")
            .Page()
            .Object(20, JavaScriptTestFile.Script("a();", "/Next 21 0 R"))
            .Object(21, JavaScriptTestFile.Script("b();", "/Next 20 0 R"))
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: each action once, and one warning about the cycle
        Assert.Equal(["a();", "b();"], scripts.Select(script => script.Source));
        var issue = Assert.Single(scripts.Issues);
        Assert.Equal(PdfIssueKind.JavaScriptDefect, issue.Kind);
        Assert.Equal(PdfErrorCodes.JavaScriptDefect, issue.Code);
        Assert.Equal(PdfIssueSeverity.Warning, issue.Severity);
        Assert.Contains("returns to an action it already visited", issue.Message, StringComparison.Ordinal);
        Assert.False(scripts.IsTruncated);
    }

    /// <summary>
    ///     Proves that an action that two annotations share is listed for each of them, and that an annotation that two
    ///     pages list is read once.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_SharedAction_ListedForEachPlace()
    {
        // Arrange: two links with the same action, and a page that lists the first link again
        using var document = new JavaScriptTestFile()
            .Page("/Annots [10 0 R 11 0 R]")
            .Page("/Annots [10 0 R]")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A 20 0 R >>")
            .Object(11, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A 20 0 R >>")
            .Object(20, JavaScriptTestFile.Script("shared();"))
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: one entry for each annotation, the repeated annotation only once
        Assert.Equal(2, scripts.Count);
        Assert.All(scripts, script => Assert.Equal("shared();", script.Source));
    }

    /// <summary>
    ///     Proves that actions that are not JavaScript are never listed, and that an action that has a <c>/JS</c> entry
    ///     is listed whatever its type says.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_OtherActions_NotListedButJsEntryIs()
    {
        // Arrange: URI, launch, go-to, named, and submit-form links, and one with a /JS entry under another type
        using var document = new JavaScriptTestFile()
            .Page("/Annots [10 0 R 11 0 R 12 0 R 13 0 R 14 0 R 15 0 R]")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /URI /URI (https://example.com/) >> >>")
            .Object(11, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /Launch /F (tool.exe) >> >>")
            .Object(12, $"<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /GoTo /D [{FirstPage} 0 R /Fit] >> >>")
            .Object(13, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /Named /N /NextPage >> >>")
            .Object(14, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /SubmitForm /F (https://example.com/) >> >>")
            .Object(15, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /URI /JS (odd();) >> >>")
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: only the action with a /JS entry
        Assert.Equal(["odd();"], scripts.Select(script => script.Source));
    }

    /// <summary>
    ///     Proves that a JavaScript action without readable source is still listed, with an empty source and a defect
    ///     for each reason: no <c>/JS</c> entry, an entry of the wrong type, and a stream that cannot be decoded.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_ActionsWithoutReadableSource_ListedWithDefects()
    {
        // Arrange: three actions whose source is missing, an integer, and a stream with an invalid hexadecimal filter
        using var document = new JavaScriptTestFile()
            .Page("/Annots [10 0 R 11 0 R 12 0 R]")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /JavaScript >> >>")
            .Object(11, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /JavaScript /JS 7 >> >>")
            .Object(12, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /JavaScript /JS 20 0 R >> >>")
            .Stream(20, "/Filter /ASCIIHexDecode", "this is not hexadecimal data")
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: all three are listed, with no source, not truncated, and one defect each
        // Assert: all three are listed, with no source, not truncated, and one defect each
        Assert.Equal(3, scripts.Count);
        Assert.All(scripts, script => Assert.Equal(string.Empty, script.Source));
        Assert.All(scripts, script => Assert.False(script.IsSourceTruncated));
        Assert.Equal(3, scripts.Issues.Count);
        Assert.All(scripts.Issues, issue => Assert.Equal(PdfIssueKind.JavaScriptDefect, issue.Kind));
        Assert.False(scripts.IsTruncated);
    }

    /// <summary>
    ///     Proves that damaged action entries are skipped with a warning and nothing is listed: an action that is an
    ///     integer or an array, an <c>/AA</c> entry that is not a dictionary, an <c>/Annots</c> entry that is not a
    ///     dictionary, and an <c>/Annots</c> entry that is not an array.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_DamagedEntries_SkippedWithWarnings()
    {
        // Arrange: each kind of damage on its own page
        using var document = new JavaScriptTestFile()
            .Page("/Annots [10 0 R 11 0 R 5 12 0 R]")
            .Page("/AA 5 /Annots [13 0 R]")
            .Page("/Annots 7")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A 5 >>")
            .Object(11, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A [1 2] >>")
            .Object(12, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /AA 9 >>")
            .Object(13, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] >>")
            .Open();

        // Act
        var scripts = Read(document);

        // Assert: nothing listed, each distinct kind of damage reported once (the two /AA damages share a message), none of it a limit
        Assert.True(scripts.IsEmpty && !scripts.IsTruncated);
        Assert.Equal(5, scripts.Issues.Count);
        Assert.All(scripts.Issues, issue => Assert.Equal(PdfIssueKind.JavaScriptDefect, issue.Kind));
    }

    /// <summary>
    ///     Proves that the number of scripts is limited: a document with more scripts than <c>MaxScripts</c> lists that
    ///     many, ends the read, and reports the limit by name, while a document with exactly that many is complete.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_MaxScripts_StopsAndReportsLimit()
    {
        // Arrange: three scripts in the catalog's additional actions
        using var document = new JavaScriptTestFile()
            .Catalog("/AA << /WC 10 0 R /WS 11 0 R /DS 12 0 R >>")
            .Page()
            .Object(10, JavaScriptTestFile.Script("a();"))
            .Object(11, JavaScriptTestFile.Script("b();"))
            .Object(12, JavaScriptTestFile.Script("c();"))
            .Open();

        // Act
        var limited = Read(document, PdfJavaScriptInventoryOptions.Default with { MaxScripts = 2 });
        var exact = Read(document, PdfJavaScriptInventoryOptions.Default with { MaxScripts = 3 });

        // Assert: the first two, truncated, with the limit named
        Assert.Equal(["a();", "b();"], limited.Select(script => script.Source));
        Assert.True(limited.IsTruncated);
        var issue = Assert.Single(limited.Issues);
        Assert.Equal(PdfIssueKind.LimitReached, issue.Kind);
        Assert.Equal("MaxScripts", issue.LimitName);
        Assert.Equal(2, issue.LimitValue);

        // Assert: exactly the limit is complete
        Assert.Equal(3, exact.Count);
        Assert.False(exact.IsTruncated);
        Assert.Empty(exact.Issues);
    }

    /// <summary>
    ///     Proves that a source longer than <c>MaxSourceLength</c> is cut (never inside a surrogate pair), flagged, and
    ///     reported as a limit, and that a source of exactly that length is not.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_MaxSourceLength_CutsStringsAndFlagsThem()
    {
        // Arrange: a ten-character string, and the text "A", U+1F600, "B" as UTF-16 (four code units)
        using var document = new JavaScriptTestFile()
            .Catalog("/AA << /WC 10 0 R /WS 11 0 R >>")
            .Page()
            .Object(10, JavaScriptTestFile.Script("0123456789"))
            .Object(11, "<< /S /JavaScript /JS <FEFF0041D83DDE000042> >>")
            .Open();

        // Act
        var cut = Read(document, PdfJavaScriptInventoryOptions.Default with { MaxSourceLength = 4 });
        var exact = Read(document, PdfJavaScriptInventoryOptions.Default with { MaxSourceLength = 10 });
        var pair = Read(document, PdfJavaScriptInventoryOptions.Default with { MaxSourceLength = 2 });

        // Assert: cut at four characters
        Assert.Equal("0123", cut[0].Source);
        Assert.True(cut[0].IsSourceTruncated);
        Assert.True(cut.IsTruncated);
        Assert.Equal("MaxSourceLength", Assert.Single(cut.Issues).LimitName);

        // Assert: the pair is not split, so only "A" is kept of the first two code units
        Assert.Equal("A", pair[1].Source);
        Assert.True(pair[1].IsSourceTruncated);

        // Assert: a source of exactly the limit is whole
        Assert.Equal("0123456789", exact[0].Source);
        Assert.False(exact[0].IsSourceTruncated);
        Assert.False(exact[1].IsSourceTruncated);
        Assert.False(exact.IsTruncated);
    }

    /// <summary>
    ///     Proves that a stream source is cut at <c>MaxSourceLength</c> when it decodes within the byte limit, and that a
    ///     stream that decodes to more than the byte limit is not read: empty, flagged, and reported as the limit.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_MaxSourceLength_StreamsCutOrSkipped()
    {
        // Arrange: a short stream, and a stream that is small compressed but large decoded (a decompression bomb)
        using var document = new JavaScriptTestFile()
            .Catalog("/AA << /WC 10 0 R /WS 11 0 R >>")
            .Page()
            .Object(10, "<< /S /JavaScript /JS 20 0 R >>")
            .Object(11, "<< /S /JavaScript /JS 21 0 R >>")
            .Stream(20, string.Empty, "0123456789")
            .Stream(21, "/Filter /FlateDecode", Deflate(new string('a', 100_000)))
            .Open();

        // Act: four characters allow 19 bytes of stream data
        var scripts = Read(document, PdfJavaScriptInventoryOptions.Default with { MaxSourceLength = 4 });

        // Assert: the first is cut, the second is skipped as too large
        Assert.Equal(["0123", string.Empty], scripts.Select(script => script.Source));
        Assert.Equal([true, true], scripts.Select(script => script.IsSourceTruncated));
        Assert.True(scripts.IsTruncated);
        Assert.Equal("MaxSourceLength", Assert.Single(scripts.Issues).LimitName);
    }

    /// <summary>
    ///     Proves that a <c>MaxSourceLength</c> of zero keeps no source but still finds every script.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_ZeroMaxSourceLength_DetectsWithoutSource()
    {
        // Arrange: one script with source and one with an empty source
        using var document = new JavaScriptTestFile()
            .Catalog("/AA << /WC 10 0 R /WS 11 0 R >>")
            .Page()
            .Object(10, JavaScriptTestFile.Script("detected();"))
            .Object(11, JavaScriptTestFile.Script(string.Empty))
            .Open();

        // Act
        var scripts = Read(document, PdfJavaScriptInventoryOptions.Default with { MaxSourceLength = 0 });

        // Assert: both are listed without source; only the one that has source is truncated
        Assert.Equal(2, scripts.Count);
        Assert.All(scripts, script => Assert.Equal(string.Empty, script.Source));
        Assert.Equal([true, false], scripts.Select(script => script.IsSourceTruncated));
    }

    /// <summary>
    ///     Proves that the node budget bounds the read: when it is spent before a script is found the inventory is empty
    ///     but truncated, so that it is not taken for proof that the document has no JavaScript, and the limit is named.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_MaxNodes_EmptyButTruncatedIsInconclusive()
    {
        // Arrange: two links without an action, then a link with a script
        using var document = new JavaScriptTestFile()
            .Page("/Annots [10 0 R 11 0 R 12 0 R]")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] >>")
            .Object(11, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] >>")
            .Object(12, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /JavaScript /JS (late();) >> >>")
            .Open();

        // Act: the budget is spent on the first two annotations
        var limited = Read(document, PdfJavaScriptInventoryOptions.Default with { MaxNodes = 2 });
        var complete = Read(document);

        // Assert: empty and truncated, with the limit named
        Assert.True(limited.IsEmpty);
        Assert.True(limited.IsTruncated);
        var issue = Assert.Single(limited.Issues);
        Assert.Equal(PdfIssueKind.LimitReached, issue.Kind);
        Assert.Equal("MaxNodes", issue.LimitName);
        Assert.Equal(2, issue.LimitValue);

        // Assert: with the default budget the script is found
        Assert.Equal(["late();"], complete.Select(script => script.Source));
    }

    /// <summary>
    ///     Proves that the caller's node budget bounds the name-tree read itself: with a budget of one node a large
    ///     tree is not read at all (no script is listed, even though the walk would otherwise list one before it ended),
    ///     and the inventory is truncated with the <c>MaxNodes</c> limit named, not the shared tree limit.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_MaxNodes_BoundsTheNameTreeRead()
    {
        // Arrange: a name tree of ten scripts and a budget of one node
        var pairs = string.Join(' ', Enumerable.Range(0, 10).Select(index => $"(s{index}) {20 + index} 0 R"));
        var file = new JavaScriptTestFile()
            .Catalog("/Names << /JavaScript 10 0 R >>")
            .Page()
            .Object(10, $"<< /Names [{pairs}] >>");
        for (var index = 0; index < 10; index++)
        {
            file.Object(20 + index, JavaScriptTestFile.Script($"s{index}();"));
        }

        using var document = file.Open();

        // Act
        var limited = Read(document, PdfJavaScriptInventoryOptions.Default with { MaxNodes = 1 });
        var partial = Read(document, PdfJavaScriptInventoryOptions.Default with { MaxNodes = 4 });
        var complete = Read(document);

        // Assert: nothing is read with one node, and the limit is the caller's
        Assert.True(limited.IsEmpty);
        Assert.True(limited.IsTruncated);
        var issue = Assert.Single(limited.Issues);
        Assert.Equal("MaxNodes", issue.LimitName);
        Assert.Equal(1, issue.LimitValue);

        // Assert: a small budget lists fewer scripts than the whole tree, and a large one lists all ten
        Assert.True(partial.IsTruncated);
        Assert.True(partial.Count < 10);
        Assert.Equal(10, complete.Count);
        Assert.False(complete.IsTruncated);
    }

    /// <summary>
    ///     Proves that a form that was read only in part makes the inventory truncated, because a field beyond the
    ///     form's limit was not examined.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_TruncatedForm_PropagatesTruncation()
    {
        // Arrange: one field with more widgets than the form reader keeps
        var file = new JavaScriptTestFile()
            .Catalog("/AcroForm << /Fields [10 0 R] >>")
            .Page()
            .Object(10, "<< /FT /Tx /T (big) /Kids [" + string.Join(' ', Enumerable.Range(1000, 1001).Select(number => $"{number} 0 R")) + "] >>");
        foreach (var number in Enumerable.Range(1000, 1001))
        {
            file.Object(number, "<< /Type /Annot /Subtype /Widget /Parent 10 0 R /Rect [0 0 1 1] >>");
        }

        using var document = file.Open();
        Assert.True(document.Form.IsTruncated);

        // Act
        var scripts = Read(document);

        // Assert: empty, truncated, and the form's limit is named
        Assert.True(scripts.IsEmpty);
        Assert.True(scripts.IsTruncated);
        var issue = Assert.Single(scripts.Issues);
        Assert.Equal(PdfIssueKind.LimitReached, issue.Kind);
        Assert.Equal("FormWidgets", issue.LimitName);
    }

    /// <summary>
    ///     Proves that the inventory is not cached: a script added to the open document is found by the next read.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_AfterEdit_SeesTheEdit()
    {
        // Arrange: a clean document that is read once
        using var document = new JavaScriptTestFile().Page().Open();
        Assert.True(Read(document).IsEmpty);

        // Act: add an open action that runs a script
        var action = new PdfDictionary();
        action["S"] = new PdfName("JavaScript");
        action["JS"] = PdfString.FromText("added();");
        document.Catalog["OpenAction"] = action;
        var scripts = Read(document);

        // Assert
        var script = Assert.Single(scripts);
        Assert.Equal(PdfJavaScriptLocation.DocumentOpenAction, script.Location);
        Assert.Equal("added();", script.Source);
    }

    /// <summary>
    ///     Proves that the inventory agrees with <see cref="PdfAChecker"/> on whether a document has JavaScript, for a
    ///     document with a script and one without.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_AgreesWithPdfAChecker()
    {
        // Arrange: a document with a script on a link and a document with a plain link
        using var withScript = new JavaScriptTestFile()
            .Page("/Annots [10 0 R]")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /JavaScript /JS (x();) >> >>")
            .Open();
        using var without = new JavaScriptTestFile()
            .Page("/Annots [10 0 R]")
            .Object(10, "<< /Type /Annot /Subtype /Link /Rect [0 0 1 1] /A << /S /URI /URI (https://example.com/) >> >>")
            .Open();

        // Act and assert: both say the same
        Assert.False(Read(withScript).IsEmpty);
        Assert.Contains(PdfAChecker.Check(withScript), issue => issue.Kind == PdfAIssueKind.ForbiddenAction);
        Assert.True(Read(without).IsEmpty);
        Assert.DoesNotContain(PdfAChecker.Check(without), issue => issue.Kind == PdfAIssueKind.ForbiddenAction && issue.Message.Contains("JavaScript", StringComparison.Ordinal));
    }

    /// <summary>
    ///     Proves the list contract: the indexer, the enumerators, <see cref="PdfJavaScript.ToString"/>, and an index out
    ///     of range.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_ListContract_IndexerEnumeratorAndToString()
    {
        // Arrange: one script on a page's additional action
        using var document = new JavaScriptTestFile()
            .Page("/AA << /O 10 0 R >>")
            .Object(10, JavaScriptTestFile.Script("x();"))
            .Open();

        // Act
        var scripts = Read(document);

        // Assert
        Assert.Single(scripts);
        Assert.Same(scripts[0], scripts.Single());
        Assert.Single(((IEnumerable)scripts).Cast<PdfJavaScript>());
        Assert.Equal("PageAdditionalAction O (page 1)", scripts[0].ToString());
        Assert.Throws<ArgumentOutOfRangeException>(() => scripts[1]);
        Assert.Throws<ArgumentOutOfRangeException>(() => scripts[-1]);
    }

    /// <summary>
    ///     Proves that a token that is already cancelled ends the read with <see cref="OperationCanceledException"/>.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_CancelledToken_ThrowsOperationCanceled()
    {
        // Arrange: a small document and a cancelled token
        using var document = new JavaScriptTestFile().Page().Open();
        using var source = new CancellationTokenSource();
        source.Cancel();

        // Act and assert: the read is cancelled, never swallowed
        Assert.Throws<OperationCanceledException>(() => PdfJavaScriptInventory.Read(document, null, source.Token));
    }

    /// <summary>
    ///     Proves the caller-mistake exceptions and the validation and defaults of the options.
    /// </summary>
    [Fact]
    public void PdfJavaScriptInventory_Read_ArgumentsAndOptions_Validated()
    {
        // Arrange: a document that is disposed
        var disposed = new JavaScriptTestFile().Page().Open();
        disposed.Dispose();

        // Act and assert: the caller mistakes
        Assert.Throws<ArgumentNullException>(() => Read(null!));
        Assert.Throws<ObjectDisposedException>(() => Read(disposed));
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfJavaScriptInventoryOptions.Default with { MaxScripts = 0 });
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfJavaScriptInventoryOptions.Default with { MaxSourceLength = -1 });
        Assert.Throws<ArgumentOutOfRangeException>(() => PdfJavaScriptInventoryOptions.Default with { MaxNodes = 0 });
        Assert.Equal(
            (1_000, 32_768, 1_048_576),
            (PdfJavaScriptInventoryOptions.Default.MaxScripts, PdfJavaScriptInventoryOptions.Default.MaxSourceLength, PdfJavaScriptInventoryOptions.Default.MaxNodes));
    }
}
