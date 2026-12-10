namespace DemaConsulting.PdfKit.Core.Tests.Document;

/// <summary>
///     Unit tests for the <see cref="PdfImportOptions"/> class.
/// </summary>
/// <remarks>
///     The options are a data holder, so the tests use the real class. How the options change an import is verified by
///     the <see cref="PageFeatureEditorTests"/>, which drive imports with them.
/// </remarks>
public class PdfImportOptionsTests
{
    /// <summary>
    ///     Proves that the default options import outlines, form fields, and structure, have no outline title and no
    ///     structure wrapper, leave the document information alone, and are one shared instance.
    /// </summary>
    [Fact]
    public void PdfImportOptions_Default_ImportsFeaturesButNotInfo()
    {
        // Act
        var options = PdfImportOptions.Default;

        // Assert
        Assert.True(options.ImportOutlines);
        Assert.True(options.ImportFormFields);
        Assert.True(options.ImportStructure);
        Assert.False(options.CopyDocumentInfo);
        Assert.Null(options.OutlineTitle);
        Assert.Null(options.StructureWrapper);
        Assert.Same(options, PdfImportOptions.Default);
    }

    /// <summary>
    ///     Proves that initialized values are kept, and that creating an instance does not change the shared default.
    /// </summary>
    [Fact]
    public void PdfImportOptions_Init_ValuesSetAndImmutableDefaultUnchanged()
    {
        // Arrange and act: every option set away from its default
        var options = new PdfImportOptions
        {
            ImportOutlines = false,
            ImportFormFields = false,
            ImportStructure = false,
            CopyDocumentInfo = true,
            OutlineTitle = "From source",
            StructureWrapper = PdfStandardStructureType.Part,
        };

        // Assert: the values are kept
        Assert.False(options.ImportOutlines);
        Assert.False(options.ImportFormFields);
        Assert.False(options.ImportStructure);
        Assert.True(options.CopyDocumentInfo);
        Assert.Equal("From source", options.OutlineTitle);
        Assert.Equal(PdfStandardStructureType.Part, options.StructureWrapper);

        // Assert: the shared default is unchanged
        Assert.NotSame(options, PdfImportOptions.Default);
        Assert.True(PdfImportOptions.Default.ImportOutlines);
        Assert.True(PdfImportOptions.Default.ImportFormFields);
        Assert.True(PdfImportOptions.Default.ImportStructure);
        Assert.False(PdfImportOptions.Default.CopyDocumentInfo);
        Assert.Null(PdfImportOptions.Default.OutlineTitle);
        Assert.Null(PdfImportOptions.Default.StructureWrapper);
    }
}
