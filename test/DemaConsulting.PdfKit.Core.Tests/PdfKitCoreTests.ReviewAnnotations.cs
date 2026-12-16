using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests;

/// <summary>
///     System-level tests of the review annotation write API: notes, free text, and text markups with replies, review
///     states, and popups, in a tagged document.
/// </summary>
/// <remarks>
///     Like the other system tests, the tests use only the public API: documents are created with
///     <see cref="PdfDocument"/>, saved, and read back with the public readers and checkers of a reopened document.
/// </remarks>
public partial class PdfKitCoreTests
{
    /// <summary>
    ///     Proves that a tagged, PDF/UA-identified document with a review thread (a note, a reply, a free text note,
    ///     and the four text markups, each attached to the structure) is read back by the typed readers with every
    ///     value that was written and passes the PDF/UA checker.
    /// </summary>
    [Fact]
    public void PdfKitCore_ReviewAnnotations_TaggedReviewThread_ReadBackAndPassPdfUaChecker()
    {
        // Arrange: a tagged page with a paragraph, and the letters of its first word
        var font = PdfEmbeddedFont.Load(FontFixtures.OpenSans());
        using var built = PdfDocument.Create();
        built.Language = "en-US";
        built.StructureBuilder.EnablePdfUa("Review thread");
        var page = built.AddPage(PdfPageSize.A4);
        var content = page.BeginContent();
        var paragraph = built.StructureBuilder.BeginElement(PdfStandardStructureType.P);
        using (content.Tag(paragraph))
        {
            content.BeginText().SetFont(font, 12).MoveText(72, 700).ShowText("Reviewed text").EndText();
        }

        content.Finish();
        paragraph.End();
        // The embedded font writes its widths when the document is saved, so the letters are taken from a saved copy
        using var probe = PdfDocument.Open(built.ToArray());
        var word = PdfTextExtractor.Extract(probe.Pages[0], null, TestContext.Current.CancellationToken).Letters.Take("Reviewed".Length).Select(letter => letter.Quad).ToList();
        var created = new DateTimeOffset(2026, 5, 6, 7, 8, 9, TimeSpan.Zero);
        PdfMarkupAnnotationOptions By(string author, PdfAnnotation? inReplyTo = null) => new() { Author = author, CreationDate = created, InReplyTo = inReplyTo };

        // Act: add the thread, tag every annotation, save, and reopen
        var note = page.AddTextAnnotation(new PdfRectangle(72, 650, 92, 670), "Please clarify", new PdfTextAnnotationOptions { Icon = "Comment", Markup = By("Reviewer A") with { IncludePopup = true } });
        var reply = page.AddTextAnnotation(new PdfRectangle(72, 650, 92, 670), "Clarified", new PdfTextAnnotationOptions { Markup = By("Author", note) });
        var typed = page.AddFreeTextAnnotation(new PdfRectangle(72, 560, 272, 620), "Typed remark that wraps over lines", new PdfFreeTextAnnotationOptions { Font = font, Justification = PdfTextJustification.Center, Markup = By("Typist") });
        var markups = new PdfTextMarkupAnnotation[]
        {
            page.AddHighlightAnnotation(word, "Highlighted", By("Reviewer A")),
            page.AddUnderlineAnnotation(word, "Underlined", By("Reviewer A")),
            page.AddStrikeOutAnnotation(word, "Struck out", By("Reviewer B")),
            page.AddSquigglyAnnotation(word, "Doubtful", By("Reviewer B")),
        };
        foreach (var annotation in new PdfAnnotation[] { note, reply, typed }.Concat(markups))
        {
            using var holder = built.StructureBuilder.BeginElement(PdfStandardStructureType.Annot);
            holder.AddAnnotation(page, annotation);
        }

        using var reopened = PdfDocument.Open(built.ToArray());
        var annotations = reopened.Pages[0].GetAnnotations();
        var readNote = Assert.IsType<PdfTextAnnotation>(annotations[0]);

        // Assert: the thread, the typed values, the marked word, and an empty report from the checker
        Assert.Equal(("Please clarify", "Reviewer A", "Comment", created), (readNote.Contents, readNote.Title, readNote.Icon, readNote.CreationDate));
        Assert.IsType<PdfPopupAnnotation>(readNote.Popup);
        Assert.Equal("Clarified", Assert.Single(readNote.Replies).Contents);
        var readTyped = annotations.OfType<PdfFreeTextAnnotation>().Single();
        Assert.Equal(("Typist", PdfTextJustification.Center), (readTyped.Title, readTyped.Justification));
        var readMarkups = annotations.OfType<PdfTextMarkupAnnotation>().ToList();
        Assert.Equal(["Highlight", "Underline", "StrikeOut", "Squiggly"], readMarkups.Select(markup => markup.Subtype!.Value));
        var text = PdfTextExtractor.Extract(reopened.Pages[0], null, TestContext.Current.CancellationToken);
        Assert.All(readMarkups, markup => Assert.Equal("Reviewed", markup.GetMarkedText(text)));
        Assert.Empty(PdfUaChecker.Check(reopened));
    }
}
