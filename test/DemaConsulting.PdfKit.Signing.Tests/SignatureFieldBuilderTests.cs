using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the SignatureFieldBuilder unit: adding or filling signature fields and recording permissions.
/// </summary>
/// <remarks>
///     Documents come from the PdfKitCore API; fields are read back with the SignatureFieldReader unit (a documented
///     dependency) and the PdfKitCore object model.
/// </remarks>
public class SignatureFieldBuilderTests
{
    /// <summary>
    ///     Proves that a new field is a merged signature field and widget on the chosen page, added to a new interactive
    ///     form with the signature flags and to the page's annotations.
    /// </summary>
    [Fact]
    public void SignatureFieldBuilder_Apply_NewField_AddsWidgetToFormAndPage()
    {
        // Arrange: a two-page document without a form, and a signature value
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument(pages: 2));
        var value = document.AddObject(new PdfDictionary { [SignatureNames.Type] = new PdfName("Sig") });
        var appearance = document.AddObject(new PdfDictionary());
        var target = SignatureFieldBuilder.Resolve(document, [], null, "Signature", 1, new PdfRectangle(10, 20, 110, 70));

        // Act: apply, save, and reopen
        SignatureFieldBuilder.Apply(document, target, value, appearance, null);
        using var saved = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        var form = SignatureFieldReader.GetAcroForm(saved)!;
        var field = Assert.Single(SignatureFieldReader.ReadFields(saved, out _));
        var widget = field.Field;

        // Assert: the form, the field and widget entries, and the page annotation
        Assert.Equal(3, form.Get<PdfInteger>("SigFlags")!.Value);
        Assert.Equal("Signature1", field.FullName);
        Assert.True(field.IsSignature);
        Assert.Equal(value.Id, field.ValueId);
        Assert.Equal(132, widget.Get<PdfInteger>("F")!.Value);
        Assert.Equal(new PdfName("Widget"), widget[SignatureNames.Subtype]);
        Assert.Equal(saved.Pages[1].ObjectId, ((PdfReference)widget[SignatureNames.P]).Id);
        Assert.Equal([10.0, 20.0, 110.0, 70.0], widget.Get<PdfArray>("Rect")!.Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Equal(appearance.Id, ((PdfReference)widget.Get<PdfDictionary>("AP")![SignatureNames.N]).Id);
        Assert.Equal(field.FieldId, ((PdfReference)Assert.Single(saved.Pages[1].Dictionary.Get<PdfArray>(SignatureNames.Annots, saved)!)).Id);
    }

    /// <summary>
    ///     Proves that a new field is appended to an existing direct form and an indirect annotation array, keeping the
    ///     existing flags, and takes the first free default name.
    /// </summary>
    [Fact]
    public void SignatureFieldBuilder_Apply_ExistingDirectFormAndIndirectAnnots_Appends()
    {
        // Arrange: a direct form with a field "Signature1" and flags 4, and an indirect empty annotation array
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var existing = document.AddObject(new PdfDictionary { ["T"] = PdfString.FromText("Signature1"), ["FT"] = new PdfName("Tx") });
        document.Catalog["AcroForm"] = new PdfDictionary { ["Fields"] = new PdfArray([existing]), ["SigFlags"] = new PdfInteger(4) };
        var annotations = document.AddObject(new PdfArray());
        document.Pages[0].Dictionary[SignatureNames.Annots] = annotations;
        var fields = SignatureFieldReader.ReadFields(document, out _);
        var target = SignatureFieldBuilder.Resolve(document, fields, null, "Signature", 0, null);

        // Act: apply
        SignatureFieldBuilder.Apply(document, target, document.AddObject(new PdfDictionary()), document.AddObject(new PdfDictionary()), null);

        // Assert: the next name, both arrays extended, the flags combined
        Assert.Equal("Signature2", target.FullName);
        var form = SignatureFieldReader.GetAcroForm(document)!;
        Assert.Equal(2, form.Get<PdfArray>("Fields")!.Count);
        Assert.Single(document.Resolve<PdfArray>(annotations)!);
        Assert.Equal(7, form.Get<PdfInteger>("SigFlags")!.Value);
    }

    /// <summary>
    ///     Proves that a new field is appended to an indirect form whose field array is also indirect, and to a direct
    ///     annotation array, keeping the existing flags.
    /// </summary>
    [Fact]
    public void SignatureFieldBuilder_Apply_IndirectFormAndFields_Appends()
    {
        // Arrange: an indirect form with an indirect field array and flags 4, and a direct annotation array
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var existing = document.AddObject(new PdfDictionary { ["T"] = PdfString.FromText("Signature1"), ["FT"] = new PdfName("Tx") });
        var fieldArray = document.AddObject(new PdfArray([existing]));
        var formReference = document.AddObject(new PdfDictionary { ["Fields"] = fieldArray, ["SigFlags"] = new PdfInteger(4) });
        document.Catalog["AcroForm"] = formReference;
        document.Pages[0].Dictionary[SignatureNames.Annots] = new PdfArray();
        var fields = SignatureFieldReader.ReadFields(document, out _);
        var target = SignatureFieldBuilder.Resolve(document, fields, null, "Signature", 0, null);

        // Act: apply
        SignatureFieldBuilder.Apply(document, target, document.AddObject(new PdfDictionary()), document.AddObject(new PdfDictionary()), null);

        // Assert: the form stayed the same indirect object, its indirect field array and the direct list were extended
        Assert.Equal("Signature2", target.FullName);
        Assert.Equal(formReference, document.Catalog["AcroForm"]);
        Assert.Equal(2, document.Resolve<PdfArray>(fieldArray)!.Count);
        Assert.Single(document.Pages[0].Dictionary.Get<PdfArray>(SignatureNames.Annots, document)!);
        Assert.Equal(7, document.Resolve<PdfDictionary>(formReference)!.Get<PdfInteger>("SigFlags")!.Value);
    }

    /// <summary>
    ///     Proves that an existing empty signature field is filled with its own rectangle, page, and lock.
    /// </summary>
    [Fact]
    public void SignatureFieldBuilder_Resolve_ExistingEmptyField_UsesItsWidgetAndLock()
    {
        // Arrange: the form document with a lock on its approval field
        using var document = PdfDocument.Open(SigningTestDocuments.FormDocument(new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = ["Comment"] }));
        var fields = SignatureFieldReader.ReadFields(document, out _);

        // Act: resolve and fill the approval field
        var target = SignatureFieldBuilder.Resolve(document, fields, "Approval", "Signature", 0, null);
        var value = document.AddObject(new PdfDictionary());
        SignatureFieldBuilder.Apply(document, target, value, document.AddObject(new PdfDictionary()), null);

        // Assert: the field's rectangle, page, and lock; the value set
        Assert.NotNull(target.Existing);
        Assert.Equal(SigningTestDocuments.ApprovalRectangle, target.Rectangle);
        Assert.Equal(0, target.Page!.Index);
        Assert.Equal(["Comment"], target.FieldLock!.Fields);
        Assert.Equal(value, target.Existing.Field["V"]);
    }

    /// <summary>
    ///     Proves that a signed field, a field of another type, an invalid new name, a rectangle for an existing field,
    ///     and a page outside the document are refused.
    /// </summary>
    [Fact]
    public void SignatureFieldBuilder_Resolve_UnusableTargets_Throw()
    {
        // Arrange: the form document, its approval field marked signed in a copy of the field list
        using var document = PdfDocument.Open(SigningTestDocuments.FormDocument());
        var fields = SignatureFieldReader.ReadFields(document, out _);
        var signed = fields.Select(field => field.FullName == "Approval"
            ? new SignatureFieldEntry { FullName = field.FullName, Field = field.Field, FieldType = field.FieldType, Value = new PdfReference(99, 0), Widgets = field.Widgets }
            : field).ToList();

        // Act / Assert: each is refused
        Assert.Throws<PdfSigningException>(() => SignatureFieldBuilder.Resolve(document, signed, "Approval", "Signature", 0, null));
        Assert.Throws<PdfSigningException>(() => SignatureFieldBuilder.Resolve(document, fields, "Comment", "Signature", 0, null));
        Assert.Throws<ArgumentException>(() => SignatureFieldBuilder.Resolve(document, fields, "a.b", "Signature", 0, null));
        Assert.Throws<ArgumentException>(() => SignatureFieldBuilder.Resolve(document, fields, "Approval", "Signature", 0, new PdfRectangle(0, 0, 10, 10)));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignatureFieldBuilder.Resolve(document, fields, null, "Signature", 5, null));
    }

    /// <summary>
    ///     Proves that an empty field is a merged signature field and widget without a value or appearance, with its
    ///     rectangle, page, and lock, added to a new interactive form with the signature flags and to the page's
    ///     annotations, and that an invisible field has an empty rectangle.
    /// </summary>
    [Fact]
    public void SignatureFieldBuilder_AddEmpty_NewField_AddsValuelessWidgetWithLock()
    {
        // Arrange: a two-page document without a form
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument(pages: 2));
        var fieldLock = new PdfFieldLock { Action = PdfFieldLockAction.Include, Fields = ["Notes"] };

        // Act: add a visible locked field on page 2 and an invisible one, save, and reopen
        SignatureFieldBuilder.AddEmpty(document, [], "Reviewer", 1, new PdfRectangle(10, 20, 110, 70), fieldLock);
        SignatureFieldBuilder.AddEmpty(document, SignatureFieldReader.ReadFields(document, out _), "Hidden", 0, null, null);
        using var saved = PdfDocument.Open(document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental }));
        var fields = SignatureFieldReader.ReadFields(saved, out _);
        var reviewer = fields.Single(field => field.FullName == "Reviewer");
        var hidden = fields.Single(field => field.FullName == "Hidden");

        // Assert: both are empty signature fields with the flags; the visible one has its area, page, and lock
        Assert.Equal(3, SignatureFieldReader.GetAcroForm(saved)!.Get<PdfInteger>("SigFlags")!.Value);
        Assert.All(fields, field => Assert.True(field.IsSignature));
        Assert.All(fields, field => Assert.Null(field.Value));
        Assert.Null(reviewer.Field.Get<PdfDictionary>("AP"));
        Assert.Equal(132, reviewer.Field.Get<PdfInteger>("F")!.Value);
        Assert.Equal(saved.Pages[1].ObjectId, ((PdfReference)reviewer.Field[SignatureNames.P]).Id);
        Assert.Equal([10.0, 20.0, 110.0, 70.0], reviewer.Field.Get<PdfArray>("Rect")!.Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Equal([0.0, 0.0, 0.0, 0.0], hidden.Field.Get<PdfArray>("Rect")!.Select(item => ((PdfNumber)item).ToDouble()));
        Assert.Equal(["Notes"], SignatureFieldReader.ReadLock(saved, reviewer.Field.Get<PdfDictionary>("Lock")!).Fields);
        Assert.Equal(reviewer.FieldId, ((PdfReference)Assert.Single(saved.Pages[1].Dictionary.Get<PdfArray>(SignatureNames.Annots, saved)!)).Id);
    }

    /// <summary>
    ///     Proves that an empty field is refused when a field of that name exists, the name is empty or has a period or
    ///     is the parent of other fields, or the page is outside the document.
    /// </summary>
    [Fact]
    public void SignatureFieldBuilder_AddEmpty_UnusableNameOrPage_Throws()
    {
        // Arrange: the form document, whose fields are Comment and Approval
        using var document = PdfDocument.Open(SigningTestDocuments.FormDocument());
        var fields = SignatureFieldReader.ReadFields(document, out _);
        var parent = fields.Select(field => new SignatureFieldEntry
        {
            FullName = "Group." + field.FullName,
            Field = field.Field,
            FieldType = field.FieldType,
            Value = field.Value,
            Widgets = field.Widgets,
        }).ToList();

        // Act / Assert: each is refused and nothing is added
        Assert.Throws<PdfSigningException>(() => SignatureFieldBuilder.AddEmpty(document, fields, "Approval", 0, null, null));
        Assert.Throws<PdfSigningException>(() => SignatureFieldBuilder.AddEmpty(document, parent, "Group", 0, null, null));
        Assert.Throws<ArgumentException>(() => SignatureFieldBuilder.AddEmpty(document, fields, "", 0, null, null));
        Assert.Throws<ArgumentException>(() => SignatureFieldBuilder.AddEmpty(document, fields, "a.b", 0, null, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => SignatureFieldBuilder.AddEmpty(document, fields, "Late", 5, null, null));
        Assert.Equal(2, SignatureFieldReader.ReadFields(document, out _).Count);
    }

    /// <summary>
    ///     Proves that certification adds a DocMDP signature reference with the level and names the signature in the
    ///     catalog, and that a field lock adds a FieldMDP signature reference and the field's lock.
    /// </summary>
    [Fact]
    public void SignatureFieldBuilder_CertifyAndAddFieldLock_RecordTransforms()
    {
        // Arrange: a signature dictionary in a document
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var signature = new PdfDictionary { [SignatureNames.Type] = new PdfName("Sig") };
        var reference = document.AddObject(signature);
        var fieldLock = new PdfFieldLock { Action = PdfFieldLockAction.Exclude, Fields = ["Notes"] };
        var target = SignatureFieldBuilder.Resolve(document, [], null, "Signature", 0, null);

        // Act: certify, lock, and add the field with the lock
        SignatureFieldBuilder.Certify(document, signature, reference, PdfCertificationLevel.FormFilling);
        SignatureFieldBuilder.AddFieldLock(signature, fieldLock);
        SignatureFieldBuilder.Apply(document, target, reference, document.AddObject(new PdfDictionary()), fieldLock);

        // Assert: both transforms read back, the catalog permissions, and the field's lock dictionary
        Assert.Equal(PdfCertificationLevel.FormFilling, SignatureFieldReader.GetCertificationLevel(document, signature));
        Assert.Equal(PdfFieldLockAction.Exclude, SignatureFieldReader.GetFieldLock(document, signature)!.Action);
        Assert.Same(signature, SignatureFieldReader.GetDocMdpSignature(document, out _));
        var field = Assert.Single(SignatureFieldReader.ReadFields(document, out _));
        var lockDictionary = field.Field.Get<PdfDictionary>("Lock")!;
        Assert.Equal(new PdfName("SigFieldLock"), lockDictionary[SignatureNames.Type]);
        Assert.Equal(["Notes"], SignatureFieldReader.ReadLock(document, lockDictionary).Fields);
    }
}
