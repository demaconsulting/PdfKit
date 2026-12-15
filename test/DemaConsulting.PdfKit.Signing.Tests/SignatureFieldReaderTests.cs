using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Signing.Tests.TestSupport;

namespace DemaConsulting.PdfKit.Signing.Tests;

/// <summary>
///     Unit tests for the SignatureFieldReader unit: the bounded walk of the form field tree and the reading of
///     certification and field lock entries.
/// </summary>
/// <remarks>
///     Field trees are built with the PdfKitCore object API (a documented dependency).
/// </remarks>
public class SignatureFieldReaderTests
{
    /// <summary>
    ///     Proves that nested fields are reported with fully qualified names, inherited types and values, and widgets.
    /// </summary>
    [Fact]
    public void SignatureFieldReader_ReadFields_NestedFields_QualifiedNamesAndInheritedType()
    {
        // Arrange: a parent "approvals" of type /Sig with kids "qa" (signed, with two widgets) and "lead" (empty)
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var signature = document.AddObject(new PdfDictionary { [SignatureNames.Type] = new PdfName("Sig") });
        var widgetA = document.AddObject(new PdfDictionary { [SignatureNames.Subtype] = new PdfName("Widget") });
        var widgetB = document.AddObject(new PdfDictionary { [SignatureNames.Subtype] = new PdfName("Widget") });
        var qa = document.AddObject(new PdfDictionary { ["T"] = PdfString.FromText("qa"), ["V"] = signature, [SignatureNames.Kids] = new PdfArray([widgetA, widgetB]) });
        var lead = document.AddObject(new PdfDictionary { ["T"] = PdfString.FromText("lead") });
        var parent = document.AddObject(new PdfDictionary { ["T"] = PdfString.FromText("approvals"), ["FT"] = new PdfName("Sig"), [SignatureNames.Kids] = new PdfArray([qa, lead]) });
        document.Catalog["AcroForm"] = new PdfDictionary { ["Fields"] = new PdfArray([parent]) };

        // Act: read the fields
        var fields = SignatureFieldReader.ReadFields(document, out var isTruncated);

        // Assert: two terminal signature fields in tree order, with their values and widgets
        Assert.False(isTruncated);
        Assert.Equal(["approvals.qa", "approvals.lead"], fields.Select(field => field.FullName));
        Assert.All(fields, field => Assert.True(field.IsSignature));
        Assert.Equal(signature.Id, fields[0].ValueId);
        Assert.NotNull(fields[0].ValueDictionary);
        Assert.Equal([widgetA.Id, widgetB.Id], fields[0].WidgetIds);
        Assert.Null(fields[1].Value);
        Assert.Equal(lead.Id, fields[1].FieldId);
        Assert.Equal([lead.Id], fields[1].WidgetIds);
    }

    /// <summary>
    ///     Proves that a root field list or a kids array larger than the field limit is queued only up to the limit and
    ///     reported truncated.
    /// </summary>
    [Fact]
    public void SignatureFieldReader_ReadFields_OversizedFieldLists_CappedAndTruncated()
    {
        // Arrange: a document whose root list holds more terminal fields than the limit, and one whose single parent
        // holds more kid fields than the limit
        using var roots = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var rootFields = new PdfArray();
        for (var index = 0; index < SignatureFieldReader.MaxFields + 5; index++)
        {
            rootFields.Add(new PdfDictionary { ["T"] = PdfString.FromText("f" + index) });
        }

        roots.Catalog["AcroForm"] = new PdfDictionary { ["Fields"] = rootFields };
        using var kids = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var kidFields = new PdfArray();
        for (var index = 0; index < SignatureFieldReader.MaxFields + 5; index++)
        {
            kidFields.Add(new PdfDictionary { ["T"] = PdfString.FromText("k" + index) });
        }

        kids.Catalog["AcroForm"] = new PdfDictionary
        {
            ["Fields"] = new PdfArray([new PdfDictionary { ["T"] = PdfString.FromText("p"), [SignatureNames.Kids] = kidFields }]),
        };

        // Act: read both
        var rootResult = SignatureFieldReader.ReadFields(roots, out var rootsTruncated);
        var kidResult = SignatureFieldReader.ReadFields(kids, out var kidsTruncated);

        // Assert: both are capped and reported truncated, keeping the leading fields in order
        Assert.True(rootsTruncated);
        Assert.True(rootResult.Count <= SignatureFieldReader.MaxFields);
        Assert.Equal("f0", rootResult[0].FullName);
        Assert.True(kidsTruncated);
        Assert.True(kidResult.Count < SignatureFieldReader.MaxFields);
        Assert.Equal("p.k0", kidResult[0].FullName);
    }

    /// <summary>
    ///     Proves that a field tree that contains itself ends, a tree deeper than the limit is reported truncated, and a
    ///     document without a form has no fields.
    /// </summary>
    [Fact]
    public void SignatureFieldReader_ReadFields_CyclicOrDeepOrMissing_Bounded()
    {
        // Arrange: a cyclic tree, a tree 70 levels deep, and a document without a form
        using var cyclic = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var loop = new PdfDictionary { ["T"] = PdfString.FromText("loop") };
        var loopReference = cyclic.AddObject(loop);
        loop[SignatureNames.Kids] = new PdfArray([loopReference]);
        cyclic.Catalog["AcroForm"] = new PdfDictionary { ["Fields"] = new PdfArray([loopReference]) };

        using var deep = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        PdfObject node = deep.AddObject(new PdfDictionary { ["T"] = PdfString.FromText("leaf") });
        for (var level = 0; level < 70; level++)
        {
            node = deep.AddObject(new PdfDictionary { ["T"] = PdfString.FromText("n" + level), [SignatureNames.Kids] = new PdfArray([node]) });
        }

        deep.Catalog["AcroForm"] = new PdfDictionary { ["Fields"] = new PdfArray([node]) };
        using var empty = PdfDocument.Open(SigningTestDocuments.SimpleDocument());

        // Act: read each
        var cyclicFields = SignatureFieldReader.ReadFields(cyclic, out var cyclicTruncated);
        var deepFields = SignatureFieldReader.ReadFields(deep, out var deepTruncated);
        var emptyFields = SignatureFieldReader.ReadFields(empty, out _);

        // Assert: the cycle ends without fields, the deep tree is truncated, and there is no form
        Assert.Empty(cyclicFields);
        Assert.False(cyclicTruncated);
        Assert.Empty(deepFields);
        Assert.True(deepTruncated);
        Assert.Empty(emptyFields);
        Assert.Null(SignatureFieldReader.GetAcroForm(empty));
    }

    /// <summary>
    ///     Proves that the certification signature named by the catalog, its level, and the field lock of a signature
    ///     are read.
    /// </summary>
    [Fact]
    public void SignatureFieldReader_GetDocMdpSignatureAndFieldLock_CertifiedDocument_ReadsPermissions()
    {
        // Arrange: a signature with DocMDP level 3 and a FieldMDP lock on "Comment", named in the catalog's /Perms
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var signature = new PdfDictionary
        {
            [SignatureNames.Type] = new PdfName("Sig"),
            ["Reference"] = new PdfArray([
                new PdfDictionary
                {
                    ["TransformMethod"] = new PdfName("DocMDP"),
                    ["TransformParams"] = new PdfDictionary { [SignatureNames.P] = new PdfInteger(3) },
                },
                new PdfDictionary
                {
                    ["TransformMethod"] = new PdfName("FieldMDP"),
                    ["TransformParams"] = new PdfDictionary
                    {
                        ["Action"] = new PdfName("Include"),
                        ["Fields"] = new PdfArray([PdfString.FromText("Comment")]),
                    },
                },
            ]),
        };
        var reference = document.AddObject(signature);
        document.Catalog["Perms"] = new PdfDictionary { ["DocMDP"] = reference };

        // Act: read the permissions
        var found = SignatureFieldReader.GetDocMdpSignature(document, out var id);
        var level = SignatureFieldReader.GetCertificationLevel(document, found!);
        var fieldLock = SignatureFieldReader.GetFieldLock(document, found!);

        // Assert: the signature, its level, and its lock
        Assert.Same(signature, found);
        Assert.Equal(reference.Id, id);
        Assert.Equal(PdfCertificationLevel.FormFillingAndAnnotations, level);
        Assert.Equal(PdfFieldLockAction.Include, fieldLock!.Action);
        Assert.Equal(["Comment"], fieldLock.Fields);
    }
    /// <summary>
    ///     Proves that lock dictionaries are decoded with every action, and that a certification level defaults to form
    ///     filling when <c>/P</c> is missing.
    /// </summary>
    [Fact]
    public void SignatureFieldReader_ReadLock_Actions_DecodedWithDefaults()
    {
        // Arrange: lock dictionaries and a signature with a DocMDP reference without /P
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var exclude = new PdfDictionary { ["Action"] = new PdfName("Exclude"), ["Fields"] = new PdfArray([PdfString.FromText("a")]) };
        var all = new PdfDictionary { ["Action"] = new PdfName("All") };
        var signature = new PdfDictionary
        {
            ["Reference"] = new PdfArray([new PdfDictionary { ["TransformMethod"] = new PdfName("DocMDP") }]),
        };

        // Act: decode
        var excludeLock = SignatureFieldReader.ReadLock(document, exclude);
        var allLock = SignatureFieldReader.ReadLock(document, all);
        var level = SignatureFieldReader.GetCertificationLevel(document, signature);

        // Assert: the actions, fields, and default level; no FieldMDP reference means no lock
        Assert.Equal(PdfFieldLockAction.Exclude, excludeLock.Action);
        Assert.Equal(["a"], excludeLock.Fields);
        Assert.Equal(PdfFieldLockAction.All, allLock.Action);
        Assert.Equal(PdfCertificationLevel.FormFilling, level);
        Assert.Null(SignatureFieldReader.GetFieldLock(document, signature));
    }

    /// <summary>
    ///     Proves that the catalog's certification claim is read as an identity only, and that the declared
    ///     certification level is accepted only for a DocMDP transform whose <c>/P</c> is absent (form filling) or 1
    ///     to 3, while the lenient reading defaults an invalid value to form filling.
    /// </summary>
    /// <param name="permissions">The <c>/P</c> value, or null for none.</param>
    /// <param name="declared">The expected declared level, or null for no valid declaration.</param>
    [Theory]
    [InlineData(null, PdfCertificationLevel.FormFilling)]
    [InlineData(1L, PdfCertificationLevel.NoChanges)]
    [InlineData(3L, PdfCertificationLevel.FormFillingAndAnnotations)]
    [InlineData(0L, null)]
    [InlineData(7L, null)]
    public void SignatureFieldReader_GetDeclaredCertificationLevel_PermissionValues_ValidOnly(long? permissions, PdfCertificationLevel? declared)
    {
        // Arrange: a signature with a DocMDP reference carrying the value, named directly or by reference in /Perms
        using var document = PdfDocument.Open(SigningTestDocuments.SimpleDocument());
        var parameters = new PdfDictionary();
        if (permissions is { } value)
        {
            parameters[SignatureNames.P] = new PdfInteger(value);
        }

        var signature = new PdfDictionary
        {
            ["Reference"] = new PdfArray([new PdfDictionary { ["TransformMethod"] = new PdfName("DocMDP"), ["TransformParams"] = parameters }]),
        };
        var reference = document.AddObject(signature);
        var unnamed = SignatureFieldReader.GetDocMdpId(document);
        var permissionsDictionary = new PdfDictionary { ["DocMDP"] = signature };
        document.Catalog["Perms"] = permissionsDictionary;
        var direct = SignatureFieldReader.GetDocMdpId(document);
        permissionsDictionary["DocMDP"] = reference;

        // Act: read the claim and the levels
        var named = SignatureFieldReader.GetDocMdpId(document);
        var strict = SignatureFieldReader.GetDeclaredCertificationLevel(document, signature);
        var lenient = SignatureFieldReader.GetCertificationLevel(document, signature);

        // Assert: only an indirect claim is an identity; the strict level rejects invalid values; a signature without
        // a DocMDP transform declares nothing
        Assert.Null(unnamed);
        Assert.Null(direct);
        Assert.Equal(reference.Id, named);
        Assert.Equal(declared, strict);
        Assert.Equal(declared ?? PdfCertificationLevel.FormFilling, lenient);
        Assert.Null(SignatureFieldReader.GetDeclaredCertificationLevel(document, []));
    }
}
