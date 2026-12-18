using System.Security.Cryptography;
using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;
using DemaConsulting.PdfKit.Security;
using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit.Core.Tests.Writing;

/// <summary>
///     Unit tests for the ObjectSerializer unit (the object serializer and its byte output).
/// </summary>
/// <remarks>
///     Expected bytes are asserted exactly; where the bytes must also be readable, they are parsed back with the
///     Parsing subsystem's <see cref="Lexer"/> and <see cref="ObjectParser"/>, an independent read-back oracle.
/// </remarks>
public class ObjectSerializerTests
{
    /// <summary>
    ///     Proves that null, booleans, and integers are written in PDF syntax.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteValue_Scalars_WritesPdfSyntax()
    {
        // Arrange: one value of each scalar kind
        PdfObject[] values = [PdfNull.Instance, PdfBoolean.True, PdfBoolean.False, new PdfInteger(42),
            new PdfInteger(-7), new PdfInteger(long.MaxValue)];

        // Act: serialize each
        var texts = values.Select(value => Serialize(value)).ToList();

        // Assert: the keywords and invariant decimal integers
        Assert.Equal(["null", "true", "false", "42", "-7", "9223372036854775807"], texts);
    }

    /// <summary>
    ///     Proves that reals are written as plain decimals that always contain a decimal point.
    /// </summary>
    /// <param name="value">The real value.</param>
    /// <param name="expected">The expected text.</param>
    [Theory]
    [InlineData(1e-7, "0.0000001")]
    [InlineData(1e20, "100000000000000000000.0")]
    [InlineData(1e-11, "0.0")]
    [InlineData(-0.0, "0.0")]
    [InlineData(0.1, "0.1")]
    [InlineData(-2.5, "-2.5")]
    [InlineData(612.0, "612.0")]
    [InlineData(-1.5e-6, "-0.0000015")]
    [InlineData(123456789.12345679, "123456789.12345679")]
    [InlineData(2.5e15, "2500000000000000.0")]
    [InlineData(0.12345678912345, "0.1234567891")]
    [InlineData(1.00000000004, "1.0")]
    [InlineData(6e-11, "0.0000000001")]
    [InlineData(-4e-11, "0.0")]
    public void ObjectSerializer_FormatReal_Values_WritesPlainDecimal(double value, string expected)
    {
        // Arrange / Act: format the value
        var text = ObjectSerializer.FormatReal(value);

        // Assert: plain decimal text that reads back as a real of the rounded value
        Assert.Equal(expected, text);
        var parsed = Assert.IsType<PdfReal>(Parse(Encoding.ASCII.GetBytes(text)));
        Assert.Equal(double.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), parsed.Value);
    }

    /// <summary>
    ///     Proves that a non-finite real cannot be formatted.
    /// </summary>
    [Fact]
    public void ObjectSerializer_FormatReal_NotFinite_ThrowsArgumentOutOfRangeException()
    {
        // Arrange / Act / Assert: infinities and NaN have no PDF form
        Assert.Throws<ArgumentOutOfRangeException>(() => ObjectSerializer.FormatReal(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => ObjectSerializer.FormatReal(double.NaN));
    }

    /// <summary>
    ///     Proves that name bytes outside the regular printable range are escaped and read back unchanged.
    /// </summary>
    /// <param name="value">The name text.</param>
    /// <param name="expected">The expected syntax.</param>
    [Theory]
    [InlineData("Type", "/Type")]
    [InlineData("A B", "/A#20B")]
    [InlineData("a#b", "/a#23b")]
    [InlineData("x/y", "/x#2Fy")]
    [InlineData("(p)[q]{r}<s>%", "/#28p#29#5Bq#5D#7Br#7D#3Cs#3E#25")]
    [InlineData("Ün", "/#C3#9Cn")]
    [InlineData("", "/")]
    public void ObjectSerializer_WriteValue_Names_EscapesAndRoundTrips(string value, string expected)
    {
        // Arrange: the name
        var name = new PdfName(value);

        // Act: serialize it
        var text = Serialize(name);

        // Assert: the escaped syntax reads back as the same name
        Assert.Equal(expected, text);
        Assert.Equal(name, Parse(Encoding.ASCII.GetBytes(text + " ")));
    }

    /// <summary>
    ///     Proves that a literal string escapes delimiters and line breaks and keeps binary bytes.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteValue_LiteralString_EscapesAndRoundTrips()
    {
        // Arrange: text with parentheses, a backslash, CR, LF, NUL, and high bytes
        byte[] bytes = [.. "a(b)c\\d\r\n"u8, 0x00, 0x80, 0xFF];
        var value = new PdfString(bytes);

        // Act: serialize it
        var written = SerializeBytes(value);

        // Assert: exact escapes, raw binary bytes, and an identical literal string when read back
        Assert.Equal([.. "(a\\(b\\)c\\\\d\\r\\n"u8, 0x00, 0x80, 0xFF, (byte)')'], written);
        var parsed = Assert.IsType<PdfString>(Parse(written));
        Assert.Equal(bytes, parsed.Bytes.ToArray());
        Assert.Equal(PdfStringFormat.Literal, parsed.Format);
    }

    /// <summary>
    ///     Proves that a hexadecimal string is written as uppercase digit pairs and reads back unchanged.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteValue_HexString_WritesUppercasePairs()
    {
        // Arrange: binary bytes in hexadecimal form
        var value = new PdfString(new byte[] { 0x00, 0xFF, 0x80, 0x0A }, PdfStringFormat.Hexadecimal);

        // Act: serialize it
        var text = Serialize(value);

        // Assert: uppercase pairs that read back as the same hexadecimal string
        Assert.Equal("<00FF800A>", text);
        var parsed = Assert.IsType<PdfString>(Parse(Encoding.ASCII.GetBytes(text)));
        Assert.Equal(value.Bytes.ToArray(), parsed.Bytes.ToArray());
        Assert.Equal(PdfStringFormat.Hexadecimal, parsed.Format);
    }

    /// <summary>
    ///     Proves that arrays and dictionaries are written with single spaces and dictionary entries in order.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteValue_Containers_WritesInOrderWithSingleSpaces()
    {
        // Arrange: nested containers, including empty ones
        var value = new PdfDictionary
        {
            { PdfNames.Type, PdfNames.Page },
            { "Array", new PdfArray { new PdfInteger(1), new PdfName("N"), new PdfString("s"u8.ToArray()), new PdfArray() } },
            { "Empty", new PdfDictionary() },
            { "Nested", new PdfDictionary { { "K", PdfNull.Instance } } },
        };

        // Act: serialize it
        var text = Serialize(value);

        // Assert: exact syntax that reads back with the same order
        Assert.Equal("<</Type /Page /Array [1 /N (s) []] /Empty <<>> /Nested <</K null>>>>", text);
        var parsed = Assert.IsType<PdfDictionary>(Parse(Encoding.ASCII.GetBytes(text)));
        Assert.Equal(value.Keys, parsed.Keys);
    }

    /// <summary>
    ///     Proves that references are written unchanged without a remap, renumbered with one, and written as
    ///     null when the remap has no entry.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteValue_References_WritesThroughRemap()
    {
        // Arrange: a reference and a remap that renumbers object 12 only
        var reference = new PdfReference(12, 0);
        var other = new PdfReference(13, 0);
        var remap = new Dictionary<PdfObjectId, PdfObjectId> { [new PdfObjectId(12, 0)] = new PdfObjectId(3, 0) };
        var settings = new SerializerSettings(false, remap, [], null);

        // Act: serialize with and without the remap
        var plain = Serialize(reference);
        var renumbered = Serialize(reference, settings);
        var dropped = Serialize(other, settings);

        // Assert: the identity, the new identity, and null for an unwritten target
        Assert.Equal("12 0 R", plain);
        Assert.Equal("3 0 R", renumbered);
        Assert.Equal("null", dropped);
    }

    /// <summary>
    ///     Proves that a stream is written with a direct /Length equal to its data, in place of a wrong one,
    ///     without changing the in-memory dictionary.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteIndirectObject_Stream_WritesActualLength()
    {
        // Arrange: a stream whose dictionary declares a wrong, indirect-looking length
        var dictionary = new PdfDictionary { { PdfNames.Length, new PdfInteger(999) }, { PdfNames.Type, new PdfName("XObject") } };
        var stream = new PdfStream(dictionary, "abc"u8.ToArray());

        // Act: write it as object 1
        var written = Write(serializer => serializer.WriteIndirectObject(new PdfObjectId(1, 0), stream));

        // Assert: the exact framing, the dictionary unchanged, and the data read back by the parser
        Assert.Equal("1 0 obj\n<</Length 3 /Type /XObject>>\nstream\nabc\nendstream\nendobj\n", Encoding.ASCII.GetString(written));
        Assert.Equal(999L, ((PdfInteger)dictionary[PdfNames.Length]).Value);
        var parsed = Assert.IsType<PdfStream>(new ObjectParser(new Lexer(written)).ParseIndirectObject().Value);
        Assert.Equal("abc"u8.ToArray(), parsed.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that a stream without /Length gets one appended.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteIndirectObject_StreamWithoutLength_AppendsLength()
    {
        // Arrange: a stream with an empty dictionary
        var stream = new PdfStream([], "12345"u8.ToArray());

        // Act: write it as object 4
        var text = Encoding.ASCII.GetString(Write(serializer => serializer.WriteIndirectObject(new PdfObjectId(4, 0), stream)));

        // Assert: the length is appended and the dictionary stays empty
        Assert.StartsWith("4 0 obj\n<</Length 5>>\nstream\n12345\nendstream", text);
        Assert.Empty(stream.Dictionary);
    }

    /// <summary>
    ///     Proves that compression on output applies only to unfiltered, non-metadata streams without decode
    ///     parameters, and that compressed streams decode to the original data.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteIndirectObject_CompressStreams_CompressesOnlyEligibleStreams()
    {
        // Arrange: an unfiltered stream, an already filtered one, a metadata stream, and one with parameters
        var content = Encoding.ASCII.GetBytes(string.Concat(Enumerable.Repeat("0 0 m 10 10 l S\n", 50)));
        var plain = new PdfStream([], content);
        var filtered = PdfStream.Create(content, [PdfNames.ASCIIHexDecode]);
        var metadata = new PdfStream(new PdfDictionary { { PdfNames.Type, PdfNames.Metadata } }, content);
        var parms = new PdfStream(new PdfDictionary { { PdfNames.DecodeParms, new PdfDictionary() } }, content);
        var settings = new SerializerSettings(true, null, [], null);

        // Act: write each and parse it back
        var results = new[] { plain, filtered, metadata, parms }
            .Select(stream => ReadStream(Write(s => s.WriteIndirectObject(new PdfObjectId(1, 0), stream), settings)))
            .ToList();

        // Assert: only the plain stream gained a filter; every stream still decodes to the content
        Assert.Equal(PdfNames.FlateDecode, results[0].Dictionary.Get(PdfNames.Filter));
        Assert.True(results[0].EncodedData.Length < content.Length);
        Assert.Equal(filtered.EncodedData.ToArray(), results[1].EncodedData.ToArray());
        Assert.Equal(content, results[2].EncodedData.ToArray());
        Assert.Equal(content, results[3].EncodedData.ToArray());
        Assert.All(results.Take(3), stream => Assert.Equal(content, stream.GetDecodedData()));
        Assert.False(plain.Dictionary.ContainsKey(PdfNames.Filter));
    }

    /// <summary>
    ///     Proves that streams are always written without their crypt filters and the decode parameters at the
    ///     same positions, leaving the other filters, their parameters, and the dictionaries in memory alone.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteIndirectObject_CryptFilteredStream_WritesWithoutCryptFilters()
    {
        // Arrange: a crypt filter alone with its parameters, one before Flate with aligned parameters, and a
        // stream with no crypt filter; the default settings ask for nothing special
        var crypt = new PdfName("Crypt");
        var cryptParameters = new PdfDictionary { { PdfNames.Type, new PdfName("CryptFilterDecodeParms") }, { "Name", new PdfName("StdCF") } };
        var flateParameters = new PdfDictionary { { "Predictor", new PdfInteger(12) }, { "Columns", new PdfInteger(4) } };
        var alone = new PdfStream(new PdfDictionary { { PdfNames.Filter, crypt }, { PdfNames.DecodeParms, cryptParameters } }, "data"u8.ToArray());
        var aligned = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, new PdfArray { crypt, PdfNames.FlateDecode } }, { PdfNames.DecodeParms, new PdfArray { cryptParameters, flateParameters } } },
            "data"u8.ToArray());
        var untouched = new PdfStream(new PdfDictionary { { PdfNames.Filter, PdfNames.FlateDecode }, { PdfNames.DecodeParms, flateParameters } }, "data"u8.ToArray());

        // Act: write each with the plain settings and parse it back
        var results = new[] { alone, aligned, untouched }
            .Select(stream => ReadStream(Write(s => s.WriteIndirectObject(new PdfObjectId(1, 0), stream), SerializerSettings.Plain)))
            .ToList();

        // Assert: a lone crypt filter goes with its parameters, and the data is written unchanged
        Assert.False(results[0].Dictionary.ContainsKey(PdfNames.Filter));
        Assert.False(results[0].Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.Equal("data"u8.ToArray(), results[0].EncodedData.ToArray());

        // Assert: in an array, the parameters stay aligned with the remaining filters
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(results[1].Dictionary[PdfNames.Filter]));
        var remaining = Assert.Single(Assert.IsType<PdfArray>(results[1].Dictionary[PdfNames.DecodeParms]));
        Assert.Equal(12L, Assert.IsType<PdfDictionary>(remaining).Get<PdfInteger>("Predictor")!.Value);

        // Assert: other filters are untouched
        Assert.Equal(PdfNames.FlateDecode, results[2].Dictionary[PdfNames.Filter]);
        Assert.IsType<PdfDictionary>(results[2].Dictionary[PdfNames.DecodeParms]);

        // Assert: the dictionaries in memory are unchanged
        Assert.Equal([crypt, PdfNames.FlateDecode], Assert.IsType<PdfArray>(aligned.Dictionary[PdfNames.Filter]));
        Assert.Equal(2, ((PdfArray)aligned.Dictionary[PdfNames.DecodeParms]).Count);
        Assert.Equal(crypt, alone.Dictionary[PdfNames.Filter]);
        Assert.Same(cryptParameters, alone.Dictionary[PdfNames.DecodeParms]);
    }

    /// <summary>
    ///     Proves that a stream whose <c>/Filter</c> or <c>/DecodeParms</c> is an indirect reference naming a crypt
    ///     filter is written without it, with the remaining entries inlined and aligned, while indirect entries
    ///     without a crypt filter are written as the same references and the dictionaries in memory are unchanged.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteIndirectObject_IndirectCryptFilterEntries_WritesWithoutCryptFilters()
    {
        // Arrange: a resolver holding a lone crypt filter, a crypt-then-Flate array with aligned parameters, and
        // a Flate filter with parameters, each as an indirect object
        var resolver = new TestObjectResolver();
        var cryptParameters = new PdfDictionary { { PdfNames.Type, new PdfName("CryptFilterDecodeParms") }, { "Name", new PdfName("StdCF") } };
        var flateParameters = new PdfDictionary { { "Predictor", new PdfInteger(12) }, { "Columns", new PdfInteger(4) } };
        var cryptReference = resolver.Add(8, new PdfName("Crypt"));
        var cryptParametersReference = resolver.Add(9, cryptParameters);
        var arrayReference = resolver.Add(10, new PdfArray { new PdfName("Crypt"), PdfNames.FlateDecode });
        var parametersReference = resolver.Add(11, new PdfArray { cryptParameters, flateParameters });
        var flateReference = resolver.Add(12, PdfNames.FlateDecode);
        var flateParametersReference = resolver.Add(13, flateParameters);
        var alone = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, cryptReference }, { PdfNames.DecodeParms, cryptParametersReference } },
            "data"u8.ToArray());
        var aligned = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, arrayReference }, { PdfNames.DecodeParms, parametersReference } },
            "data"u8.ToArray());
        var untouched = new PdfStream(
            new PdfDictionary { { PdfNames.Filter, flateReference }, { PdfNames.DecodeParms, flateParametersReference } },
            "data"u8.ToArray());
        var settings = SerializerSettings.Plain with { Resolver = resolver };

        // Act: write each with the resolver and parse it back
        var written = new[] { alone, aligned, untouched }
            .Select(stream => Write(s => s.WriteIndirectObject(new PdfObjectId(1, 0), stream), settings))
            .ToList();
        var results = written.Select(ReadStream).ToList();

        // Assert: the lone indirect crypt filter goes with its parameters, and no crypt filter is named
        Assert.False(results[0].Dictionary.ContainsKey(PdfNames.Filter));
        Assert.False(results[0].Dictionary.ContainsKey(PdfNames.DecodeParms));
        Assert.All(written.Take(2), bytes => Assert.DoesNotContain("Crypt", Encoding.ASCII.GetString(bytes), StringComparison.Ordinal));
        Assert.All(written.Take(2), bytes => Assert.DoesNotContain("StdCF", Encoding.ASCII.GetString(bytes), StringComparison.Ordinal));

        // Assert: the indirect array and parameters are inlined, still aligned
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(results[1].Dictionary[PdfNames.Filter]));
        var remaining = Assert.Single(Assert.IsType<PdfArray>(results[1].Dictionary[PdfNames.DecodeParms]));
        Assert.Equal(12L, Assert.IsType<PdfDictionary>(remaining).Get<PdfInteger>("Predictor")!.Value);

        // Assert: indirect entries without a crypt filter are written as the same references
        Assert.Equal(flateReference.Id, Assert.IsType<PdfReference>(results[2].Dictionary[PdfNames.Filter]).Id);
        Assert.Equal(flateParametersReference.Id, Assert.IsType<PdfReference>(results[2].Dictionary[PdfNames.DecodeParms]).Id);

        // Assert: the dictionaries in memory are unchanged
        Assert.Same(cryptReference, alone.Dictionary[PdfNames.Filter]);
        Assert.Same(cryptParametersReference, alone.Dictionary[PdfNames.DecodeParms]);
        Assert.Same(arrayReference, aligned.Dictionary[PdfNames.Filter]);
        Assert.Same(parametersReference, aligned.Dictionary[PdfNames.DecodeParms]);
    }

    /// <summary>
    ///     Proves that an object written with an encryptor has its strings and stream data encrypted under the object's
    ///     identity, with the encrypted length in <c>/Length</c>, the string syntax kept, and the stored values and the
    ///     plain bytes untouched; and that the encryption dictionary, packed bodies, and the trailer stay in the clear.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteIndirectObject_WithEncryptor_EncryptsStringsAndStreamData()
    {
        // Arrange: an encryptor for object 9, a dictionary with a literal and a hexadecimal string, and a stream
        var (handler, settings) = CreateEncryptorSettings(encryptionDictionaryId: new PdfObjectId(9, 0));
        var literal = new PdfString("literal secret"u8.ToArray());
        var hex = new PdfString("hex secret"u8.ToArray(), PdfStringFormat.Hexadecimal);
        var dictionary = new PdfDictionary { { "A", literal }, { "B", new PdfArray { hex } } };
        var stream = new PdfStream(new PdfDictionary { { "C", literal } }, "stream secret"u8.ToArray());
        var id = new PdfObjectId(4, 0);

        // Act: write the dictionary object, the stream object, the encryption dictionary object, and the same dictionary packed
        var dictionaryBytes = Write(s => s.WriteIndirectObject(id, dictionary), settings);
        var streamBytes = Write(s => s.WriteIndirectObject(id, stream), settings);
        var clearBytes = Write(s => s.WriteIndirectObject(new PdfObjectId(9, 0), dictionary), settings);
        var packedBytes = ObjectSerializer.ToBytes(dictionary, settings);

        // Assert: the written strings decrypt to the plain bytes, and are not the plain bytes
        var parsed = Assert.IsType<PdfDictionary>(new ObjectParser(new Lexer(dictionaryBytes)).ParseIndirectObject().Value);
        Assert.DoesNotContain("secret", Encoding.Latin1.GetString(dictionaryBytes), StringComparison.Ordinal);
        Assert.Equal("literal secret"u8.ToArray(), handler.DecryptString(id, ((PdfString)parsed["A"]).Bytes.Span));
        Assert.Equal(PdfStringFormat.Hexadecimal, ((PdfString)((PdfArray)parsed["B"])[0]).Format);
        Assert.Equal("hex secret"u8.ToArray(), handler.DecryptString(id, ((PdfString)((PdfArray)parsed["B"])[0]).Bytes.Span));

        // Assert: the stream data and its dictionary strings are encrypted, and /Length counts the encrypted bytes
        var readStream = ReadStream(streamBytes);
        Assert.Equal("stream secret"u8.ToArray(), handler.DecryptStreamData(id, readStream.Dictionary, readStream.EncodedData).ToArray());
        Assert.Equal("literal secret"u8.ToArray(), handler.DecryptString(id, ((PdfString)readStream.Dictionary["C"]).Bytes.Span));
        Assert.Equal(readStream.EncodedData.Length, (int)((PdfInteger)readStream.Dictionary[PdfNames.Length]).Value);
        Assert.NotEqual("stream secret".Length, readStream.EncodedData.Length);

        // Assert: the encryption dictionary and a packed body are written in the clear, and the values are unchanged
        Assert.Contains("(literal secret)", Encoding.Latin1.GetString(clearBytes), StringComparison.Ordinal);
        Assert.Contains("(literal secret)", Encoding.Latin1.GetString(packedBytes), StringComparison.Ordinal);
        Assert.Equal("literal secret"u8.ToArray(), literal.Bytes.ToArray());
        Assert.Equal("stream secret"u8.ToArray(), stream.EncodedData.ToArray());
    }

    /// <summary>
    ///     Proves that the <c>/Contents</c> string of a signature dictionary stays in the clear, whether the dictionary is
    ///     recognized by its type or by a direct contents string with a byte range, while other strings are encrypted and
    ///     an ordinary dictionary's <c>/Contents</c> string is encrypted.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteIndirectObject_WithEncryptor_SignatureContentsStayInClear()
    {
        // Arrange
        var (_, settings) = CreateEncryptorSettings();
        var contents = new byte[] { 0xA1, 0xA2, 0xA3, 0xA4 };
        var byType = new PdfDictionary { { PdfNames.Type, new PdfName("Sig") }, { "Contents", new PdfString(contents, PdfStringFormat.Hexadecimal) }, { "Name", new PdfString("signer"u8.ToArray()) } };
        var byRange = new PdfDictionary { { "Contents", new PdfString(contents, PdfStringFormat.Hexadecimal) }, { "ByteRange", new PdfArray([new PdfInteger(0), new PdfInteger(1)]) } };
        var ordinary = new PdfDictionary { { "Contents", new PdfString(contents, PdfStringFormat.Hexadecimal) } };

        // Act
        var typeText = Encoding.Latin1.GetString(Write(s => s.WriteIndirectObject(new PdfObjectId(4, 0), byType), settings));
        var rangeText = Encoding.Latin1.GetString(Write(s => s.WriteIndirectObject(new PdfObjectId(4, 0), byRange), settings));
        var ordinaryText = Encoding.Latin1.GetString(Write(s => s.WriteIndirectObject(new PdfObjectId(4, 0), ordinary), settings));

        // Assert
        Assert.Contains("<A1A2A3A4>", typeText, StringComparison.Ordinal);
        Assert.DoesNotContain("signer", typeText, StringComparison.Ordinal);
        Assert.Contains("<A1A2A3A4>", rangeText, StringComparison.Ordinal);
        Assert.DoesNotContain("<A1A2A3A4>", ordinaryText, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that a metadata stream that the document leaves in the clear is written with the identity crypt filter
    ///     in front of its filters, with its decode parameters aligned, for no filter, a filter name, a filter array, and
    ///     entries given as references, and that a stored crypt filter is replaced by it.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteIndirectObject_WithEncryptorAndClearMetadata_PutsIdentityCryptFilterFirst()
    {
        // Arrange: handler without metadata encryption, a resolver with an indirect filter and parameters
        var (_, settings) = CreateEncryptorSettings(encryptMetadata: false);
        var resolver = new TestObjectResolver();
        var filterReference = resolver.Add(20, PdfNames.FlateDecode);
        var parametersReference = resolver.Add(21, new PdfDictionary { { "Predictor", new PdfInteger(1) } });
        settings = settings with { Resolver = resolver };
        var flateParameters = new PdfDictionary { { "Predictor", new PdfInteger(1) } };
        var cases = new PdfDictionary[]
        {
            Metadata(),
            Metadata((PdfNames.Filter, PdfNames.FlateDecode)),
            Metadata((PdfNames.Filter, PdfNames.FlateDecode), (PdfNames.DecodeParms, flateParameters)),
            Metadata((PdfNames.Filter, new PdfArray { PdfNames.FlateDecode, new PdfName("ASCIIHexDecode") }), (PdfNames.DecodeParms, new PdfArray { flateParameters })),
            Metadata((PdfNames.Filter, filterReference), (PdfNames.DecodeParms, parametersReference)),
            Metadata((PdfNames.Filter, new PdfName("Crypt")), (PdfNames.DecodeParms, new PdfDictionary { { "Name", new PdfName("StdCF") } })),
        };

        // Act: write each and parse the stream dictionary back
        var results = cases
            .Select(dictionary => ReadStream(Write(s => s.WriteIndirectObject(new PdfObjectId(4, 0), new PdfStream(dictionary, "<x/>"u8.ToArray())), settings)))
            .ToList();

        // Assert: the data is not encrypted, and the filters start with Crypt and the identity parameters
        Assert.All(results, result => Assert.Equal("<x/>"u8.ToArray(), result.EncodedData.ToArray()));
        Assert.Equal(new PdfName("Crypt"), results[0].Dictionary[PdfNames.Filter]);
        AssertIdentity(results[0].Dictionary[PdfNames.DecodeParms]);
        Assert.Equal([new PdfName("Crypt"), PdfNames.FlateDecode], (PdfArray)results[1].Dictionary[PdfNames.Filter]);
        AssertIdentity(((PdfArray)results[1].Dictionary[PdfNames.DecodeParms])[0]);
        Assert.Equal(PdfNull.Instance, ((PdfArray)results[1].Dictionary[PdfNames.DecodeParms])[1]);
        Assert.Equal(1L, ((PdfDictionary)((PdfArray)results[2].Dictionary[PdfNames.DecodeParms])[1]).Get<PdfInteger>("Predictor")!.Value);
        Assert.Equal(3, ((PdfArray)results[3].Dictionary[PdfNames.Filter]).Count);
        Assert.Equal(PdfNull.Instance, ((PdfArray)results[3].Dictionary[PdfNames.DecodeParms])[2]);
        Assert.Equal([new PdfName("Crypt"), PdfNames.FlateDecode], (PdfArray)results[4].Dictionary[PdfNames.Filter]);
        Assert.Equal(1L, ((PdfDictionary)((PdfArray)results[4].Dictionary[PdfNames.DecodeParms])[1]).Get<PdfInteger>("Predictor")!.Value);
        Assert.Equal(new PdfName("Crypt"), results[5].Dictionary[PdfNames.Filter]);
        AssertIdentity(results[5].Dictionary[PdfNames.DecodeParms]);
    }

    /// <summary>
    ///     Proves that a metadata stream whose <c>/Type</c> and <c>/Subtype</c> are indirect references is recognized as
    ///     metadata when compression is on: it is not compressed, and the identity crypt filter written for it matches
    ///     the filters it is written with.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteIndirectObject_IndirectMetadataTypeWithCompression_StaysUncompressedWithIdentityFilter()
    {
        // Arrange: handler without metadata encryption, compression on, and the type and subtype as references
        var resolver = new TestObjectResolver();
        var type = resolver.Add(30, PdfNames.Metadata);
        var subtype = resolver.Add(31, new PdfName("XML"));
        var (_, settings) = CreateEncryptorSettings(encryptMetadata: false, resolver: resolver);
        settings = settings with { CompressStreams = true };
        var dictionary = new PdfDictionary { { PdfNames.Type, type }, { PdfNames.Subtype, subtype } };
        var ordinary = new PdfDictionary();

        // Act: write the metadata stream, and an ordinary stream of the same settings
        var metadata = ReadStream(Write(s => s.WriteIndirectObject(new PdfObjectId(4, 0), new PdfStream(dictionary, "<x/>"u8.ToArray())), settings));
        var other = ReadStream(Write(s => s.WriteIndirectObject(new PdfObjectId(5, 0), new PdfStream(ordinary, "<x/>"u8.ToArray())), settings));

        // Assert: the data is neither compressed nor encrypted, and only the identity crypt filter is named
        Assert.Equal("<x/>"u8.ToArray(), metadata.EncodedData.ToArray());
        Assert.Equal(new PdfName("Crypt"), metadata.Dictionary[PdfNames.Filter]);
        AssertIdentity(metadata.Dictionary[PdfNames.DecodeParms]);

        // Assert: an ordinary stream is compressed and encrypted, without the identity filter
        Assert.Equal(PdfNames.FlateDecode, other.Dictionary[PdfNames.Filter]);
        Assert.NotEqual("<x/>"u8.ToArray(), other.EncodedData.ToArray());
    }

    /// <summary>
    ///     Creates settings that encrypt with a handler for a written AES-256 dictionary.
    /// </summary>
    /// <param name="encryptionDictionaryId">The identity of the encryption dictionary object, or null.</param>
    /// <param name="encryptMetadata">Whether the handler encrypts metadata streams.</param>
    /// <param name="resolver">The resolver of the handler and of the settings, or null for a new empty one.</param>
    /// <returns>The handler and the settings that use it.</returns>
    private static (StandardSecurityHandler Handler, SerializerSettings Settings) CreateEncryptorSettings(
        PdfObjectId? encryptionDictionaryId = null,
        bool encryptMetadata = true,
        TestObjectResolver? resolver = null)
    {
        resolver ??= new TestObjectResolver();
        var dictionary = StandardEncryptionWriter.CreateDictionary(
            PdfEncryptionOptions.Aes256("pw", encryptMetadata: encryptMetadata), PdfTestEncryptor.DocumentId);
        var handler = StandardSecurityHandler.Create(dictionary, PdfTestEncryptor.DocumentId, "pw", resolver, encryptionDictionaryId);
        return (handler, SerializerSettings.Plain with { Resolver = resolver, Encryptor = handler });
    }

    /// <summary>
    ///     Creates the dictionary of a metadata stream with the given entries.
    /// </summary>
    /// <param name="entries">The extra entries.</param>
    /// <returns>The dictionary.</returns>
    private static PdfDictionary Metadata(params (PdfName Key, PdfObject Value)[] entries)
    {
        var dictionary = new PdfDictionary { { PdfNames.Type, PdfNames.Metadata }, { "Subtype", new PdfName("XML") } };
        foreach (var (key, value) in entries)
        {
            dictionary[key] = value;
        }

        return dictionary;
    }

    /// <summary>
    ///     Checks that a value is the decode parameter dictionary of the identity crypt filter.
    /// </summary>
    /// <param name="value">The value.</param>
    private static void AssertIdentity(PdfObject value)
    {
        var dictionary = Assert.IsType<PdfDictionary>(value);
        Assert.Equal(new PdfName("Identity"), dictionary["Name"]);
    }

    /// <summary>
    ///     Proves that objects that cannot be read back are refused: a container that contains itself, nesting
    ///     beyond the parser limit, a direct stream, and a name with a NUL byte.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteValue_UnwritableObjects_ThrowsInvalidOperationException()
    {
        // Arrange: a self-containing array, 65 nested arrays, a direct stream, and a NUL name
        var cyclic = new PdfArray();
        cyclic.Add(cyclic);
        var deep = Nest(ObjectParser.MaxNestingDepth + 1);
        var direct = new PdfDictionary { { PdfNames.Contents, new PdfStream([], ReadOnlyMemory<byte>.Empty) } };
        var nul = PdfName.FromBytes("A\0"u8);

        // Act / Assert: each is refused
        Assert.Throws<InvalidOperationException>(() => Serialize(cyclic));
        Assert.Throws<InvalidOperationException>(() => Serialize(deep));
        Assert.Throws<InvalidOperationException>(() => Serialize(direct));
        Assert.Throws<InvalidOperationException>(() => Serialize(nul));
    }

    /// <summary>
    ///     Proves that nesting exactly at the parser limit, and a value shared twice without a cycle, are written.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteValue_DeepAndSharedValues_WritesThem()
    {
        // Arrange: 64 nested arrays, and a dictionary that holds the same array twice
        var deep = Nest(ObjectParser.MaxNestingDepth);
        var shared = new PdfArray { new PdfInteger(1) };
        var twice = new PdfArray { shared, shared };

        // Act: serialize both
        var deepText = Serialize(deep);
        var twiceText = Serialize(twice);

        // Assert: both are written and read back by the parser
        Assert.Equal(new string('[', 64) + new string(']', 64), deepText);
        Assert.Equal("[[1] [1]]", twiceText);
        Assert.IsType<PdfArray>(Parse(Encoding.ASCII.GetBytes(deepText)));
    }

    /// <summary>
    ///     Proves that the positions of tracked objects are recorded, delimiters included, for every place they
    ///     are written.
    /// </summary>
    [Fact]
    public void ObjectSerializer_WriteIndirectObject_TrackedObjects_RecordsPositions()
    {
        // Arrange: a signature-like dictionary with placeholder contents and byte range, the range used twice
        var contents = new PdfString(new byte[8], PdfStringFormat.Hexadecimal);
        var range = new PdfArray { new PdfInteger(0), new PdfInteger(0) };
        var signature = new PdfDictionary { { "Contents", contents }, { "ByteRange", range }, { "Copy", range } };
        var settings = new SerializerSettings(false, null, [contents, range], null);
        ObjectSerializer? serializer = null;

        // Act: write the dictionary as object 7 after some leading bytes
        var written = Write(
            s =>
            {
                serializer = s;
                s.Output.WriteAscii("%PDF-1.7\n");
                s.WriteIndirectObject(new PdfObjectId(7, 0), signature);
            },
            settings);

        // Assert: each recorded range holds exactly the serialized value
        var text = Encoding.ASCII.GetString(written);
        var contentsRange = Assert.Single(serializer!.Positions[contents]);
        Assert.Equal("<0000000000000000>", text.Substring((int)contentsRange.Offset, (int)contentsRange.Length));
        Assert.Equal(2, serializer.Positions[range].Count);
        Assert.All(serializer.Positions[range], item => Assert.Equal("[0 0]", text.Substring((int)item.Offset, (int)item.Length)));
        Assert.False(serializer.Positions.ContainsKey(signature));
    }

    /// <summary>
    ///     Proves that serializing to a byte array gives the same bytes as writing the value to an output.
    /// </summary>
    [Fact]
    public void ObjectSerializer_ToBytes_Value_MatchesWrittenBytes()
    {
        // Arrange: a dictionary with a reference that is renumbered
        var value = new PdfDictionary { { PdfNames.Parent, new PdfReference(9, 0) } };
        var settings = new SerializerSettings(false, new Dictionary<PdfObjectId, PdfObjectId> { [new(9, 0)] = new(2, 0) }, [value], null);

        // Act: serialize both ways
        var bytes = ObjectSerializer.ToBytes(value, settings);

        // Assert: identical, renumbered syntax
        Assert.Equal("<</Parent 2 0 R>>", Encoding.ASCII.GetString(bytes));
        Assert.Equal(SerializeBytes(value, settings), bytes);
    }

    /// <summary>
    ///     Proves that the output counts every byte written, including large blocks, and passes them to the stream
    ///     in order.
    /// </summary>
    [Fact]
    public void ObjectSerializer_PdfOutput_Writes_TracksPositionAndBytes()
    {
        // Arrange: a small write, a block larger than the internal buffer, and ASCII text
        using var memory = new MemoryStream();
        var block = Enumerable.Range(0, 40000).Select(i => (byte)i).ToArray();

        // Act: write through the output
        long afterFirst;
        using (var output = new PdfOutput(memory))
        {
            output.WriteByte(0x25);
            afterFirst = output.Position;
            output.Write(block);
            output.WriteAscii("EOF");
            output.Flush();
            Assert.Equal(1 + block.Length + 3, output.Position);
        }

        // Assert: positions and the bytes in order
        Assert.Equal(1, afterFirst);
        Assert.Equal([0x25, .. block, .. "EOF"u8], memory.ToArray());
    }

    /// <summary>
    ///     Proves that the output hashes exactly the bytes written after the hash is started.
    /// </summary>
    [Fact]
    public void ObjectSerializer_PdfOutput_Hash_CoversBytesSinceStart()
    {
        // Arrange: an output with bytes before and after the hash starts
        using var memory = new MemoryStream();
        using var output = new PdfOutput(memory);
        output.WriteAscii("before");

        // Act: hash the following bytes
        output.StartHash();
        output.WriteAscii("hashed content");
        var hash = output.GetHash();

        // Assert: SHA-256 of exactly the hashed bytes; no hash in progress afterwards
        Assert.Equal(SHA256.HashData("hashed content"u8), hash);
        Assert.Throws<InvalidOperationException>(() => output.GetHash());
    }

    /// <summary>
    ///     Proves that an output cannot be created over a stream that cannot be written.
    /// </summary>
    [Fact]
    public void ObjectSerializer_PdfOutput_ReadOnlyStream_ThrowsArgumentException()
    {
        // Arrange: a read-only stream
        using var readOnly = new MemoryStream([1, 2, 3], writable: false);

        // Act / Assert: the stream is refused
        Assert.Throws<ArgumentException>(() => new PdfOutput(readOnly));
        Assert.Throws<ArgumentNullException>(() => new PdfOutput(null!));
    }

    /// <summary>
    ///     Builds arrays nested to a depth.
    /// </summary>
    /// <param name="depth">The number of nested arrays.</param>
    /// <returns>The outermost array.</returns>
    private static PdfArray Nest(int depth)
    {
        var outer = new PdfArray();
        var current = outer;
        for (var i = 1; i < depth; i++)
        {
            var inner = new PdfArray();
            current.Add(inner);
            current = inner;
        }

        return outer;
    }

    /// <summary>
    ///     Serializes a value and returns its text (Latin-1, byte for byte).
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="settings">The settings; plain when null.</param>
    /// <returns>The text.</returns>
    private static string Serialize(PdfObject value, SerializerSettings? settings = null) =>
        Encoding.Latin1.GetString(SerializeBytes(value, settings));

    /// <summary>
    ///     Serializes a value with <see cref="ObjectSerializer.WriteValue"/>.
    /// </summary>
    /// <param name="value">The value.</param>
    /// <param name="settings">The settings; plain when null.</param>
    /// <returns>The bytes.</returns>
    private static byte[] SerializeBytes(PdfObject value, SerializerSettings? settings = null) =>
        Write(serializer => serializer.WriteValue(value), settings);

    /// <summary>
    ///     Runs an action against a new serializer over memory and returns the bytes written.
    /// </summary>
    /// <param name="action">The writing action.</param>
    /// <param name="settings">The settings; plain when null.</param>
    /// <returns>The bytes.</returns>
    private static byte[] Write(Action<ObjectSerializer> action, SerializerSettings? settings = null)
    {
        using var memory = new MemoryStream();
        using (var output = new PdfOutput(memory))
        {
            action(new ObjectSerializer(output, settings ?? SerializerSettings.Plain));
            output.Flush();
        }

        return memory.ToArray();
    }

    /// <summary>
    ///     Parses one direct object with the Parsing subsystem.
    /// </summary>
    /// <param name="bytes">The bytes.</param>
    /// <returns>The object.</returns>
    private static PdfObject Parse(byte[] bytes) => new ObjectParser(new Lexer(bytes)).ParseObject();

    /// <summary>
    ///     Parses an indirect stream object with the Parsing subsystem.
    /// </summary>
    /// <param name="bytes">The bytes of the indirect object.</param>
    /// <returns>The stream.</returns>
    private static PdfStream ReadStream(byte[] bytes) =>
        Assert.IsType<PdfStream>(new ObjectParser(new Lexer(bytes)).ParseIndirectObject().Value);
}
