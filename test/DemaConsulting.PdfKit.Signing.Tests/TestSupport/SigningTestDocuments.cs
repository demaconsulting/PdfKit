using System.Globalization;
using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Signing.Tests.TestSupport;

/// <summary>
///     Builds the PDF documents the signing tests sign, and the later changes they make to signed files, with the
///     PdfKitCore API.
/// </summary>
/// <remarks>
///     Every document is generated in memory: simple text pages (optionally rotated), a form with a text field and an
///     empty signature field, and incremental updates that fill a field, add an annotation, or change page content.
///     Stateless and thread-safe.
/// </remarks>
internal static class SigningTestDocuments
{
    /// <summary>
    ///     The page size of the test documents (US Letter).
    /// </summary>
    public static readonly PdfRectangle PageSize = new(0, 0, 612, 792);

    /// <summary>
    ///     The rectangle of the empty signature field of <see cref="FormDocument"/>.
    /// </summary>
    public static readonly PdfRectangle ApprovalRectangle = new(72, 100, 322, 170);

    /// <summary>
    ///     Creates a document of text pages, saved in full.
    /// </summary>
    /// <param name="pages">The number of pages.</param>
    /// <param name="rotation">The page rotation.</param>
    /// <returns>The file.</returns>
    public static byte[] SimpleDocument(int pages = 1, int rotation = 0)
    {
        using var document = PdfDocument.Create();
        for (var index = 0; index < pages; index++)
        {
            var page = document.AddPage(PageSize);
            if (rotation != 0)
            {
                page.Dictionary[PdfName.Rotate] = new PdfInteger(rotation);
            }

            var builder = page.BeginContent();
            builder.BeginText()
                .SetFont(PdfStandardFont.Helvetica, 12)
                .MoveText(72, 720)
                .ShowText($"Attestation report, page {index + 1}")
                .EndText();
            builder.Finish();
        }

        return document.ToArray();
    }

    /// <summary>
    ///     Creates a one-page form with a text field <c>Comment</c> (value "draft") and an empty signature field
    ///     <c>Approval</c>, saved in full.
    /// </summary>
    /// <param name="approvalLock">A lock dictionary to put on the signature field, or null.</param>
    /// <returns>The file.</returns>
    public static byte[] FormDocument(PdfFieldLock? approvalLock = null)
    {
        using var document = PdfDocument.Create();
        document.AddPage(PageSize);
        using (var reopened = PdfDocument.Open(document.ToArray()))
        {
            // Build the form on the reopened file, so the page is an indirect object with an identity
            var target = reopened.Pages[0];
            var pageReference = new PdfReference(target.ObjectId!.Value);
            var comment = reopened.AddObject(new PdfDictionary
            {
                [PdfName.Type] = new PdfName("Annot"),
                [PdfName.Subtype] = new PdfName("Widget"),
                ["FT"] = new PdfName("Tx"),
                ["T"] = PdfString.FromText("Comment"),
                ["V"] = PdfString.FromText("draft"),
                ["Rect"] = new PdfArray([new PdfInteger(72), new PdfInteger(600), new PdfInteger(300), new PdfInteger(620)]),
                [PdfName.P] = pageReference,
                ["F"] = new PdfInteger(4),
            });
            var approval = new PdfDictionary
            {
                [PdfName.Type] = new PdfName("Annot"),
                [PdfName.Subtype] = new PdfName("Widget"),
                ["FT"] = new PdfName("Sig"),
                ["T"] = PdfString.FromText("Approval"),
                ["Rect"] = new PdfArray([
                    new PdfInteger((long)ApprovalRectangle.Left), new PdfInteger((long)ApprovalRectangle.Bottom),
                    new PdfInteger((long)ApprovalRectangle.Right), new PdfInteger((long)ApprovalRectangle.Top),
                ]),
                [PdfName.P] = pageReference,
                ["F"] = new PdfInteger(132),
            };
            if (approvalLock is not null)
            {
                approval["Lock"] = new PdfDictionary
                {
                    [PdfName.Type] = new PdfName("SigFieldLock"),
                    ["Action"] = new PdfName("Include"),
                    ["Fields"] = new PdfArray(approvalLock.Fields.Select(name => (PdfObject)PdfString.FromText(name))),
                };
            }

            var approvalReference = reopened.AddObject(approval);
            reopened.Catalog["AcroForm"] = reopened.AddObject(new PdfDictionary
            {
                ["Fields"] = new PdfArray([comment, approvalReference]),
            });
            target.Dictionary[PdfName.Annots] = new PdfArray([comment, approvalReference]);
            return reopened.ToArray();
        }
    }

    /// <summary>
    ///     Creates a hand-written file whose second revision frees an object that has generation 1 (a number reused
    ///     once before), which the PdfKitCore writer cannot produce.
    /// </summary>
    /// <returns>The file: the original and an update that frees object 4.</returns>
    public static byte[] FreedGenerationOneObject()
    {
        var text = new StringBuilder("%PDF-1.7\n");
        var offsets = new long[5];
        void Add(int number, int generation, string body)
        {
            offsets[number] = text.Length;
            text.Append(string.Create(CultureInfo.InvariantCulture, $"{number} {generation} obj\n{body}\nendobj\n"));
        }

        Add(1, 0, "<< /Type /Catalog /Pages 2 0 R >>");
        Add(2, 0, "<< /Type /Pages /Kids [3 0 R] /Count 1 >>");
        Add(3, 0, "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] >>");
        Add(4, 1, "(deleted later)");

        // The original cross-reference section, then an update whose section frees object 4 (generation 1 becomes 2)
        var first = text.Length;
        text.Append("xref\n0 5\n0000000000 65535 f \n");
        for (var number = 1; number <= 4; number++)
        {
            text.Append(string.Create(CultureInfo.InvariantCulture, $"{offsets[number]:D10} {(number == 4 ? 1 : 0):D5} n \n"));
        }

        text.Append(string.Create(CultureInfo.InvariantCulture, $"trailer\n<< /Size 5 /Root 1 0 R >>\nstartxref\n{first}\n%%EOF\n"));
        var second = text.Length;
        text.Append("xref\n4 1\n0000000000 00002 f \n");
        text.Append(string.Create(
            CultureInfo.InvariantCulture, $"trailer\n<< /Size 5 /Root 1 0 R /Prev {first} >>\nstartxref\n{second}\n%%EOF\n"));
        return Encoding.Latin1.GetBytes(text.ToString());
    }

    /// <summary>
    ///     Appends an update that sets the value of a text field.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="fieldName">The field's partial name.</param>
    /// <param name="value">The new value.</param>
    /// <returns>The updated file.</returns>
    public static byte[] FillField(byte[] pdf, string fieldName, string value)
    {
        using var document = PdfDocument.Open(pdf);
        var form = document.Resolve<PdfDictionary>(document.Catalog["AcroForm"])!;
        var field = form.Get<PdfArray>("Fields", document)!
            .Select(item => document.Resolve<PdfDictionary>(item)!)
            .First(item => item.Get<PdfString>("T", document)?.ToText() == fieldName);
        field["V"] = PdfString.FromText(value);
        return document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
    }

    /// <summary>
    ///     Appends an update that adds a text (sticky note) annotation to the first page.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The updated file.</returns>
    public static byte[] AddAnnotation(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        var page = document.Pages[0];
        var note = document.AddObject(new PdfDictionary
        {
            [PdfName.Type] = new PdfName("Annot"),
            [PdfName.Subtype] = new PdfName("Text"),
            ["Rect"] = new PdfArray([new PdfInteger(400), new PdfInteger(700), new PdfInteger(420), new PdfInteger(720)]),
            [PdfName.Contents] = PdfString.FromText("Reviewer note"),
        });
        if (page.Dictionary.Get<PdfArray>(PdfName.Annots, document) is { } annotations)
        {
            annotations.Add(note);
        }
        else
        {
            page.Dictionary[PdfName.Annots] = new PdfArray([note]);
        }

        return document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
    }

    /// <summary>
    ///     Appends an update that adds text to the content of the first page.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <returns>The updated file.</returns>
    public static byte[] ChangeContent(byte[] pdf)
    {
        using var document = PdfDocument.Open(pdf);
        var builder = document.Pages[0].BeginContent();
        builder.BeginText().SetFont(PdfStandardFont.Helvetica, 12).MoveText(72, 650).ShowText("Changed after signing").EndText();
        builder.Finish();
        return document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
    }

    /// <summary>
    ///     Appends an update that adds an invisible signature field with an unsigned signature (or document timestamp)
    ///     dictionary, laid out like a signing update (a byte range around zero-filled contents that ends with the
    ///     update), without any cryptography.
    /// </summary>
    /// <remarks>
    ///     With <paramref name="certifyLevel"/>, the update also names the signature in the catalog's <c>/Perms</c>
    ///     like a certification, and the signature declares a DocMDP transform with that <c>/P</c> unless
    ///     <paramref name="docMdpTransform"/> is false.
    /// </remarks>
    /// <param name="pdf">The file.</param>
    /// <param name="fieldName">The new field name.</param>
    /// <param name="documentTimestamp">Whether the value is a document timestamp.</param>
    /// <param name="certifyLevel">The DocMDP <c>/P</c> value of a certification, or null for none.</param>
    /// <param name="docMdpTransform">Whether a certification's signature declares its DocMDP transform.</param>
    /// <param name="indirectContents">Whether the <c>/Contents</c> string is an indirect object rather than a direct string.</param>
    /// <returns>The updated file.</returns>
    public static byte[] AddSignatureField(
        byte[] pdf,
        string fieldName,
        bool documentTimestamp = false,
        long? certifyLevel = null,
        bool docMdpTransform = true,
        bool indirectContents = false)
    {
        using var document = PdfDocument.Open(pdf);
        var contents = SignatureByteRange.CreateContentsPlaceholder(64);
        var byteRange = SignatureByteRange.CreateByteRangePlaceholder();
        var signature = new PdfDictionary
        {
            [PdfName.Type] = new PdfName(documentTimestamp ? "DocTimeStamp" : "Sig"),
            ["Filter"] = new PdfName("Adobe.PPKLite"),
            ["ByteRange"] = byteRange,
            [PdfName.Contents] = indirectContents ? document.AddObject(contents) : contents,
        };
        if (certifyLevel is { } level && docMdpTransform)
        {
            signature["Reference"] = new PdfArray([
                new PdfDictionary
                {
                    [PdfName.Type] = new PdfName("SigRef"),
                    ["TransformMethod"] = new PdfName("DocMDP"),
                    ["TransformParams"] = new PdfDictionary { [PdfName.P] = new PdfInteger(level) },
                },
            ]);
        }

        var value = document.AddObject(signature);
        AddField(document, fieldName, value);
        if (certifyLevel is not null)
        {
            // Like the signing workflow: /DocMDP joins existing permissions, or new permissions are created
            if (document.Catalog.Get<PdfDictionary>("Perms", document) is { } permissions)
            {
                permissions["DocMDP"] = value;
            }
            else
            {
                document.Catalog["Perms"] = new PdfDictionary { ["DocMDP"] = value };
            }
        }

        // Save with the placeholders tracked and write the byte range around the contents
        using var output = new MemoryStream();
        var saved = document.Save(
            output, new PdfSaveOptions { Mode = PdfSaveMode.Incremental, TrackedObjects = [contents, byteRange] });
        var file = output.ToArray();
        SignatureByteRange.Patch(file, saved.GetPositions(contents)[0], saved.GetPositions(byteRange)[0]);
        return file;
    }

    /// <summary>
    ///     Adds an invisible signature field with a value to the first page of an opened document, creating the form
    ///     when missing.
    /// </summary>
    /// <param name="document">The opened document; changed.</param>
    /// <param name="fieldName">The new field name.</param>
    /// <param name="value">The field value: a reference to a signature dictionary.</param>
    public static void AddField(PdfDocument document, string fieldName, PdfObject value)
    {
        var page = document.Pages[0];
        var widget = document.AddObject(new PdfDictionary
        {
            [PdfName.Type] = new PdfName("Annot"),
            [PdfName.Subtype] = new PdfName("Widget"),
            ["FT"] = new PdfName("Sig"),
            ["T"] = PdfString.FromText(fieldName),
            ["V"] = value,
            ["Rect"] = new PdfArray([new PdfInteger(0), new PdfInteger(0), new PdfInteger(0), new PdfInteger(0)]),
            [PdfName.P] = new PdfReference(page.ObjectId!.Value),
        });

        // The form, created when missing, and the page's annotations
        if (document.Catalog.Get<PdfDictionary>("AcroForm", document) is { } form)
        {
            form.Get<PdfArray>("Fields", document)!.Add(widget);
        }
        else
        {
            document.Catalog["AcroForm"] = document.AddObject(new PdfDictionary
            {
                ["Fields"] = new PdfArray([widget]),
                ["SigFlags"] = new PdfInteger(3),
            });
        }

        if (page.Dictionary.Get<PdfArray>(PdfName.Annots, document) is { } annotations)
        {
            annotations.Add(widget);
        }
        else
        {
            page.Dictionary[PdfName.Annots] = new PdfArray([widget]);
        }
    }

    /// <summary>
    ///     Appends an update that names an existing signature field's signature in the catalog's <c>/Perms /DocMDP</c>,
    ///     or removes the catalog's permissions when no field is given, without signing anything.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="fieldName">The signature field whose value to name, or null to remove the permissions.</param>
    /// <returns>The updated file.</returns>
    public static byte[] SetPermissions(byte[] pdf, string? fieldName) => Update(pdf, document =>
    {
        if (fieldName is null)
        {
            document.Catalog.Remove("Perms");
            return;
        }

        var field = SignatureFieldReader.ReadFields(document, out _).Single(item => item.FullName == fieldName);
        document.Catalog["Perms"] = new PdfDictionary { ["DocMDP"] = new PdfReference(field.ValueId!.Value) };
    });

    /// <summary>
    ///     Appends an update made by a callback on the opened file.
    /// </summary>
    /// <param name="pdf">The file.</param>
    /// <param name="edit">The edit.</param>
    /// <returns>The updated file.</returns>
    public static byte[] Update(byte[] pdf, Action<PdfDocument> edit)
    {
        using var document = PdfDocument.Open(pdf);
        edit(document);
        return document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
    }
}
