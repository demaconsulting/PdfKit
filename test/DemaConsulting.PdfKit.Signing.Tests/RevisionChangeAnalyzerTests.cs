using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the RevisionChangeAnalyzer unit: comparing later revisions with earlier ones and classifying the
///     changes.
/// </summary>
/// <remarks>
///     The revisions are incremental updates made with the PdfKitCore API (a documented dependency), laid out like the
///     updates of signers, form fillers, annotators, and editors; no cryptography is involved.
/// </remarks>
public class RevisionChangeAnalyzerTests
{
    /// <summary>
    ///     Proves that each kind of update is classified by its role: a signature field, a document timestamp, a field
    ///     value, an annotation, page content, document information, an unreferenced new object, and a new signature
    ///     field whose value copies or shares an earlier signature instead of signing the update.
    /// </summary>
    /// <param name="update">The kind of update.</param>
    /// <param name="expected">The expected classification.</param>
    [Theory]
    [InlineData("Signature", PdfModificationLevel.Signatures)]
    [InlineData("SecondSignature", PdfModificationLevel.Signatures)]
    [InlineData("DocumentTimestamp", PdfModificationLevel.DocumentSecurity)]
    [InlineData("FieldValue", PdfModificationLevel.FormFilling)]
    [InlineData("Annotation", PdfModificationLevel.Annotations)]
    [InlineData("Content", PdfModificationLevel.Other)]
    [InlineData("Information", PdfModificationLevel.Other)]
    [InlineData("Orphan", PdfModificationLevel.Other)]
    [InlineData("NewTextField", PdfModificationLevel.Other)]
    [InlineData("CopiedSignature", PdfModificationLevel.Other)]
    [InlineData("SharedSignature", PdfModificationLevel.Other)]
    [InlineData("SignedFieldAppearance", PdfModificationLevel.Other)]
    [InlineData("EmptyFieldAppearance", PdfModificationLevel.FormFilling)]
    public void RevisionChangeAnalyzer_AnalyzeRevision_UpdateKinds_Classified(string update, PdfModificationLevel expected)
    {
        // Arrange: the form document, then one update of the kind
        var form = SigningTestDocuments.FormDocument();
        var pdf = update switch
        {
            "Signature" => SigningTestDocuments.AddSignatureField(form, "First"),
            "SecondSignature" => SigningTestDocuments.AddSignatureField(SigningTestDocuments.AddSignatureField(form, "First"), "Second"),
            "DocumentTimestamp" => SigningTestDocuments.AddSignatureField(form, "Stamp", documentTimestamp: true),
            "FieldValue" => SigningTestDocuments.FillField(form, "Comment", "final"),
            "Annotation" => SigningTestDocuments.AddAnnotation(form),
            "Content" => SigningTestDocuments.ChangeContent(form),
            "Information" => SigningTestDocuments.Update(form, document => document.Info.Title = "Changed"),
            "Orphan" => SigningTestDocuments.Update(form, document => document.AddObject(PdfString.FromText("unreferenced"))),
            "CopiedSignature" or "SharedSignature" => SigningTestDocuments.Update(
                SigningTestDocuments.AddSignatureField(form, "First"),
                document => ReuseSignature(document, update == "CopiedSignature")),
            "SignedFieldAppearance" => SigningTestDocuments.Update(
                SigningTestDocuments.AddSignatureField(form, "First"), document => RewriteAppearance(document, "First")),
            "EmptyFieldAppearance" => SigningTestDocuments.Update(form, document => RewriteAppearance(document, "Approval")),
            _ => SigningTestDocuments.Update(form, document =>
            {
                var field = document.AddObject(new PdfDictionary { ["FT"] = new PdfName("Tx"), ["T"] = PdfString.FromText("Added") });
                SignatureFieldReader.GetAcroForm(document)!.Get<PdfArray>("Fields", document)!.Add(field);
            }),
        };
        using var document = PdfDocument.Open(pdf);

        // Act: analyze the last revision
        var changes = RevisionChangeAnalyzer.AnalyzeRevision(pdf, document.Revisions, document.Revisions.Count - 1, null, 10_000);

        // Assert: the classification, with the analysis complete
        Assert.Equal(expected, changes.Level);
        Assert.False(changes.IsTruncated);
        Assert.Equal(document.Revisions.Count - 1, changes.RevisionIndex);
    }

    /// <summary>
    ///     Proves that catalog permissions are a signature change only when the update that adds them makes the
    ///     document's first certification with its own signature: permissions naming an earlier approval signature,
    ///     a certification after another signature, permissions whose signature declares no DocMDP transform, and any
    ///     later removal or redirecting of a certification's permissions are other changes.
    /// </summary>
    /// <param name="update">The kind of permissions update.</param>
    /// <param name="expected">The expected classification of the last update.</param>
    [Theory]
    [InlineData("FirstCertification", PdfModificationLevel.Signatures)]
    [InlineData("PermsAddedLater", PdfModificationLevel.Other)]
    [InlineData("CertificationAfterSignature", PdfModificationLevel.Other)]
    [InlineData("NoDocMdpTransform", PdfModificationLevel.Other)]
    [InlineData("PermsRemoved", PdfModificationLevel.Other)]
    [InlineData("PermsRedirected", PdfModificationLevel.Other)]
    public void RevisionChangeAnalyzer_AnalyzeRevision_PermissionUpdates_Classified(string update, PdfModificationLevel expected)
    {
        // Arrange: the form document, then the updates of the kind
        var form = SigningTestDocuments.FormDocument();
        var pdf = update switch
        {
            "FirstCertification" => SigningTestDocuments.AddSignatureField(form, "First", certifyLevel: 2),
            "PermsAddedLater" => SigningTestDocuments.SetPermissions(SigningTestDocuments.AddSignatureField(form, "First"), "First"),
            "CertificationAfterSignature" => SigningTestDocuments.AddSignatureField(
                SigningTestDocuments.AddSignatureField(form, "First"), "Second", certifyLevel: 2),
            "NoDocMdpTransform" => SigningTestDocuments.AddSignatureField(form, "First", certifyLevel: 2, docMdpTransform: false),
            "PermsRemoved" => SigningTestDocuments.SetPermissions(
                SigningTestDocuments.AddSignatureField(form, "First", certifyLevel: 2), null),
            _ => SigningTestDocuments.SetPermissions(
                SigningTestDocuments.AddSignatureField(SigningTestDocuments.AddSignatureField(form, "First", certifyLevel: 2), "Second"),
                "Second"),
        };
        using var document = PdfDocument.Open(pdf);

        // Act: analyze the last revision
        var changes = RevisionChangeAnalyzer.AnalyzeRevision(pdf, document.Revisions, document.Revisions.Count - 1, null, 10_000);

        // Assert: the classification, with the analysis complete
        Assert.Equal(expected, changes.Level);
        Assert.False(changes.IsTruncated);
    }

    /// <summary>
    ///     Proves that the added and modified objects, the added signature fields, and the changed fields are listed.
    /// </summary>
    [Fact]
    public void RevisionChangeAnalyzer_AnalyzeRevision_SignatureAndFill_ListsObjectsAndFields()
    {
        // Arrange: a field value change and a signature field
        var form = SigningTestDocuments.FormDocument();
        var filled = SigningTestDocuments.FillField(form, "Comment", "final");
        var signed = SigningTestDocuments.AddSignatureField(form, "Approver");
        using var filledDocument = PdfDocument.Open(filled);
        using var signedDocument = PdfDocument.Open(signed);

        // Act: analyze both updates
        var fill = RevisionChangeAnalyzer.AnalyzeRevision(filled, filledDocument.Revisions, 1, null, 10_000);
        var signature = RevisionChangeAnalyzer.AnalyzeRevision(signed, signedDocument.Revisions, 1, null, 10_000);

        // Assert: one modified field object and its name; two added objects, the modified containers, and the field
        Assert.Single(fill.ModifiedObjects);
        Assert.Empty(fill.AddedObjects);
        Assert.Equal(["Comment"], fill.ChangedFields);
        Assert.Equal(2, signature.AddedObjects.Count);
        Assert.NotEmpty(signature.ModifiedObjects);
        Assert.Equal(["Approver"], signature.AddedSignatureFields);
        Assert.Equal(["Approver"], signature.CreatedSignatureFields);
        Assert.Empty(fill.CreatedSignatureFields);
        Assert.Empty(signature.FreedObjectNumbers);
    }

    /// <summary>
    ///     Proves that an update that rewrites an object without changing it is not a change.
    /// </summary>
    [Fact]
    public void RevisionChangeAnalyzer_AnalyzeRevision_IdenticalRewrite_Ignored()
    {
        // Arrange: an update that sets the catalog's type to the same value, rewriting the catalog
        var form = SigningTestDocuments.FormDocument();
        var pdf = SigningTestDocuments.Update(form, document => document.Catalog[PdfName.Type] = new PdfName("Catalog"));
        using var document = PdfDocument.Open(pdf);

        // Act: analyze
        var changes = RevisionChangeAnalyzer.AnalyzeRevision(pdf, document.Revisions, 1, null, 10_000);

        // Assert: a revision exists, but nothing changed
        Assert.Equal(2, document.Revisions.Count);
        Assert.Equal(PdfModificationLevel.None, changes.Level);
        Assert.Empty(changes.ModifiedObjects);
    }

    /// <summary>
    ///     Proves that the revision and object limits truncate the analysis as other changes, and that results are
    ///     shared through the cache.
    /// </summary>
    [Fact]
    public void RevisionChangeAnalyzer_Analyze_Limits_TruncatedAndCached()
    {
        // Arrange: three signature updates after the original
        var pdf = SigningTestDocuments.FormDocument();
        foreach (var name in new[] { "A", "B", "C" })
        {
            pdf = SigningTestDocuments.AddSignatureField(pdf, name);
        }

        using var document = PdfDocument.Open(pdf);
        var cache = new Dictionary<int, PdfRevisionChanges>();

        // Act: analyze after revision 0 with at most two revisions, then one revision with an object limit of 1
        var limited = RevisionChangeAnalyzer.Analyze(pdf, document.Revisions, 0, null, 2, 10_000, cache);
        var objects = RevisionChangeAnalyzer.AnalyzeRevision(pdf, document.Revisions, 1, null, 1);

        // Assert: two analyzed revisions and a truncated rest; the object limit truncates too
        Assert.Equal(3, limited.Count);
        Assert.Equal([PdfModificationLevel.Signatures, PdfModificationLevel.Signatures], limited.Take(2).Select(change => change.Level));
        Assert.True(limited[2].IsTruncated);
        Assert.Equal(PdfModificationLevel.Other, limited[2].Level);
        Assert.Equal(2, cache.Count);
        Assert.True(objects.IsTruncated);
    }

    /// <summary>
    ///     Rewrites the appearance entry of an existing signature field.
    /// </summary>
    /// <param name="document">The opened document; changed.</param>
    /// <param name="fieldName">The field name.</param>
    private static void RewriteAppearance(PdfDocument document, string fieldName) =>
        SignatureFieldReader.ReadFields(document, out _).First(field => field.FullName == fieldName).Field["AP"] =
            new PdfDictionary { ["N"] = new PdfDictionary() };

    /// <summary>
    ///     Proves that freeing an object whose generation is 1 or more is detected as a deletion and classified as
    ///     other changes, rather than only generation 0 objects.
    /// </summary>
    [Fact]
    public void RevisionChangeAnalyzer_AnalyzeRevision_FreedGenerationOneObject_DetectedAsOther()
    {
        // Arrange: a file whose update frees object 4, generation 1
        var pdf = SigningTestDocuments.FreedGenerationOneObject();
        using var document = PdfDocument.Open(pdf);

        // Act: analyze the update
        var changes = RevisionChangeAnalyzer.AnalyzeRevision(pdf, document.Revisions, 1, null, 10_000);

        // Assert: the deletion is reported and classified
        Assert.Equal(2, document.Revisions.Count);
        Assert.Equal([4], changes.FreedObjectNumbers);
        Assert.Equal(PdfModificationLevel.Other, changes.Level);
        Assert.False(changes.IsTruncated);
    }

    /// <summary>
    ///     Adds a signature field whose value is an earlier signature's dictionary, or a copy of it with its own reason.
    /// </summary>
    /// <param name="document">The opened document; changed.</param>
    /// <param name="copy">Whether to add a copy rather than share the dictionary.</param>
    private static void ReuseSignature(PdfDocument document, bool copy)
    {
        var original = SignatureFieldReader.ReadFields(document, out _).First(field => field.FullName == "First");
        PdfObject value = new PdfReference(original.ValueId!.Value);
        if (copy)
        {
            var dictionary = original.ValueDictionary!;
            value = document.AddObject(new PdfDictionary
            {
                [PdfName.Type] = new PdfName("Sig"),
                ["ByteRange"] = dictionary["ByteRange"],
                [PdfName.Contents] = dictionary[PdfName.Contents],
                ["Reason"] = PdfString.FromText("Spoofed"),
            });
        }

        SigningTestDocuments.AddField(document, "Forged", value);
    }

    /// <summary>
    ///     Proves that values are compared structurally: equal values of separate instances match, and any difference in
    ///     type, entry, element, or stream data does not.
    /// </summary>
    [Fact]
    public void RevisionChangeAnalyzer_DeepEquals_Values_ComparedStructurally()
    {
        // Arrange: pairs of equal and different values
        PdfDictionary Make(string text, long number) => new()
        {
            ["A"] = new PdfArray([new PdfInteger(number), new PdfReal(1.5), PdfString.FromText(text), new PdfReference(4, 0)]),
            ["B"] = PdfBoolean.True,
            ["C"] = PdfNull.Instance,
        };
        var stream = PdfStream.Create([1, 2, 3], null, new PdfDictionary());
        var sameStream = PdfStream.Create([1, 2, 3], null, new PdfDictionary());
        var otherStream = PdfStream.Create([1, 2, 4], null, new PdfDictionary());

        // Act / Assert: equal and different pairs
        Assert.True(RevisionChangeAnalyzer.DeepEquals(Make("x", 1), Make("x", 1), 0));
        Assert.False(RevisionChangeAnalyzer.DeepEquals(Make("x", 1), Make("y", 1), 0));
        Assert.False(RevisionChangeAnalyzer.DeepEquals(Make("x", 1), Make("x", 2), 0));
        Assert.False(RevisionChangeAnalyzer.DeepEquals(new PdfInteger(1), new PdfReal(1), 0));
        Assert.True(RevisionChangeAnalyzer.DeepEquals(stream, sameStream, 0));
        Assert.False(RevisionChangeAnalyzer.DeepEquals(stream, otherStream, 0));
        Assert.False(RevisionChangeAnalyzer.DeepEquals(Make("x", 1), Make("x", 1), 65));
    }
}
