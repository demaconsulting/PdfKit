using System.Text;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Objects;

/// <summary>
///     Unit tests for the PdfName unit.
/// </summary>
public class PdfNameTests
{
    /// <summary>
    ///     Proves that <see cref="PdfName.Of(string)"/> equals a name built from the same text, shares the instance of a
    ///     name the library uses often, and creates any other name without caching it.
    /// </summary>
    [Fact]
    public void PdfName_Of_KnownAndUnknownText_EqualsConstructedName()
    {
        // Arrange / Act: a common name, one the library does not predefine, and the empty name
        var known = PdfName.Of("Kids");
        var unknown = PdfName.Of("NotAPredefinedName");
        var empty = PdfName.Of(string.Empty);

        // Assert: equal by value; the common name is shared; the others are new instances each time
        Assert.Equal(new PdfName("Kids"), known);
        Assert.Same(PdfNames.Kids, known);
        Assert.Equal(new PdfName("NotAPredefinedName"), unknown);
        Assert.NotSame(unknown, PdfName.Of("NotAPredefinedName"));
        Assert.Equal(string.Empty, empty.Value);
        Assert.Throws<ArgumentNullException>(() => PdfName.Of(null!));
    }

    /// <summary>
    ///     Proves that every predefined name is found by its text and that the text is the name of its property.
    /// </summary>
    [Fact]
    public void PdfNames_Find_EveryPredefinedName_ReturnsTheSharedInstance()
    {
        // Arrange: every predefined name by reflection over the internal class
        var properties = typeof(PdfNames).GetProperties(System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic)
            .Where(property => property.PropertyType == typeof(PdfName))
            .ToList();

        // Act / Assert: each is found by its own text, whose spelling is the property name
        Assert.True(properties.Count >= 51);
        foreach (var property in properties)
        {
            var name = (PdfName)property.GetValue(null)!;
            Assert.Equal(property.Name, name.Value);
            Assert.Same(name, PdfNames.Find(name.Value));
        }

        Assert.Null(PdfNames.Find("NotAPredefinedName"));
    }

    /// <summary>
    ///     Proves that two separately created names with the same bytes are equal and hash alike.
    /// </summary>
    [Fact]
    public void PdfName_Equals_SameBytesDifferentInstances_ReturnsTrue()
    {
        // Arrange: one name from text and one from bytes, as a parser would create it
        var fromText = new PdfName("MediaBox");
        var fromBytes = PdfName.FromBytes("MediaBox"u8);

        // Act: compare them
        var equal = fromText.Equals(fromBytes);

        // Assert: the names are equal by value and hash alike
        Assert.True(equal);
        Assert.True(fromText.Equals((object)fromBytes));
        Assert.Equal(fromText.GetHashCode(), fromBytes.GetHashCode());
        Assert.NotSame(fromText, fromBytes);
    }

    /// <summary>
    ///     Proves that the equality operators compare values, so a parsed name equals a predefined name.
    /// </summary>
    [Fact]
    public void PdfName_EqualityOperator_ParsedAndPredefined_ReturnsTrue()
    {
        // Arrange: a name as a parser would create it
        var parsed = PdfName.FromBytes("Type"u8);
        PdfName? missing = null;

        // Act / Assert: the operators compare by value and handle null
        Assert.True(parsed == PdfNames.Type);
        Assert.False(parsed != PdfNames.Type);
        Assert.True(parsed != PdfNames.Pages);
        Assert.False(parsed == missing);
        Assert.Null(missing);
    }

    /// <summary>
    ///     Proves that names differing only in letter case are different names.
    /// </summary>
    [Fact]
    public void PdfName_Equals_CaseDiffers_ReturnsFalse()
    {
        // Arrange: two names that differ only in case
        var upper = new PdfName("Type");
        var lower = new PdfName("type");

        // Act: compare them
        var equal = upper.Equals(lower);

        // Assert: PDF names are case-sensitive
        Assert.False(equal);
        Assert.False(upper.Equals(null));
    }

    /// <summary>
    ///     Proves that a name built from text holds the UTF-8 bytes of that text.
    /// </summary>
    [Fact]
    public void PdfName_Constructor_Text_EncodesUtf8Bytes()
    {
        // Arrange: text with a non-ASCII character
        const string text = "Caf\u00e9";

        // Act: create the name
        var name = new PdfName(text);

        // Assert: the bytes are UTF-8 and the value round-trips
        Assert.Equal(Encoding.UTF8.GetBytes(text), name.Bytes.ToArray());
        Assert.Equal(text, name.Value);
    }

    /// <summary>
    ///     Proves that name bytes that are valid UTF-8 are presented as UTF-8 text.
    /// </summary>
    [Fact]
    public void PdfName_FromBytes_ValidUtf8_ReturnsUtf8Value()
    {
        // Arrange: the UTF-8 bytes of "é"
        byte[] bytes = [0xC3, 0xA9];

        // Act: create the name from the bytes
        var name = PdfName.FromBytes(bytes);

        // Assert: the value is the decoded character
        Assert.Equal("\u00e9", name.Value);
    }

    /// <summary>
    ///     Proves that name bytes that are not valid UTF-8 are presented byte for byte, so no information is
    ///     lost and distinct names stay distinct.
    /// </summary>
    [Fact]
    public void PdfName_FromBytes_InvalidUtf8_ReturnsLatin1Value()
    {
        // Arrange: a lone 0xE9 byte, which is not valid UTF-8
        byte[] bytes = [0x41, 0xE9];

        // Act: create the name from the bytes
        var name = PdfName.FromBytes(bytes);

        // Assert: each byte became the character with the same code
        Assert.Equal("A\u00e9", name.Value);
        Assert.Equal(bytes, name.Bytes.ToArray());
    }

    /// <summary>
    ///     Proves that a name copies its source bytes, so later changes to the source do not affect it.
    /// </summary>
    [Fact]
    public void PdfName_FromBytes_SourceModified_NameUnchanged()
    {
        // Arrange: a mutable source buffer
        byte[] source = [0x41, 0x42];
        var name = PdfName.FromBytes(source);

        // Act: modify the source after creating the name
        source[0] = 0x5A;

        // Assert: the name still holds the original bytes
        Assert.Equal("AB", name.Value);
    }

    /// <summary>
    ///     Proves that the empty name, which PDF allows, is supported.
    /// </summary>
    [Fact]
    public void PdfName_Constructor_EmptyText_CreatesEmptyName()
    {
        // Arrange / Act: create the empty name both ways
        var fromText = new PdfName(string.Empty);
        var fromBytes = PdfName.FromBytes([]);

        // Assert: both are the same empty name
        Assert.Equal(fromText, fromBytes);
        Assert.Equal(0, fromText.Bytes.Length);
        Assert.Equal("/", fromText.ToString());
    }

    /// <summary>
    ///     Proves that a null text is rejected.
    /// </summary>
    [Fact]
    public void PdfName_Constructor_Null_ThrowsArgumentNullException()
    {
        // Arrange / Act / Assert: null is not a name
        Assert.Throws<ArgumentNullException>(() => new PdfName(null!));
    }

    /// <summary>
    ///     Proves that a name formats with its leading slash.
    /// </summary>
    [Fact]
    public void PdfName_ToString_Called_ReturnsSlashPrefixedName()
    {
        // Arrange / Act: format a predefined name
        var text = PdfNames.MediaBox.ToString();

        // Assert: the PDF syntax form is returned
        Assert.Equal("/MediaBox", text);
    }

    /// <summary>
    ///     Proves that the predefined names carry the PDF key they are named after.
    /// </summary>
    [Fact]
    public void PdfName_PredefinedNames_Read_HaveExpectedValues()
    {
        // Arrange: a sample of predefined names and their expected keys
        (PdfName Name, string Expected)[] cases =
        [
            (PdfNames.Type, "Type"), (PdfNames.Pages, "Pages"), (PdfNames.Kids, "Kids"),
            (PdfNames.Length, "Length"), (PdfNames.Filter, "Filter"), (PdfNames.DecodeParms, "DecodeParms"),
            (PdfNames.Root, "Root"), (PdfNames.Encrypt, "Encrypt"), (PdfNames.XRefStm, "XRefStm"),
            (PdfNames.ID, "ID"), (PdfNames.ModDate, "ModDate"), (PdfNames.ObjStm, "ObjStm"),
            (PdfNames.A, "A"), (PdfNames.Annots, "Annots"), (PdfNames.ASCII85Decode, "ASCII85Decode"),
            (PdfNames.ASCIIHexDecode, "ASCIIHexDecode"), (PdfNames.B, "B"), (PdfNames.D, "D"),
            (PdfNames.Dest, "Dest"), (PdfNames.FlateDecode, "FlateDecode"), (PdfNames.P, "P"),
            (PdfNames.StructParent, "StructParent"), (PdfNames.StructParents, "StructParents"),
        ];

        // Act / Assert: every predefined name has the expected value and equals a freshly built name
        Assert.All(cases, item =>
        {
            Assert.Equal(item.Expected, item.Name.Value);
            Assert.Equal(new PdfName(item.Expected), item.Name);
        });
    }
}
