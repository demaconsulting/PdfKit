using System.Text;
using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Filters;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Filters;

/// <summary>
///     Unit tests for the FilterPipeline unit.
/// </summary>
public class FilterPipelineTests
{
    /// <summary>
    ///     The original data most tests encode and expect back.
    /// </summary>
    private static readonly byte[] Original = TestEncoders.CreateSampleData(600);

    /// <summary>
    ///     Proves that a dictionary without a filter leaves the data unchanged and complete.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_NoFilter_ReturnsDataUnchanged()
    {
        // Arrange: data in a memory block, and a dictionary with no /Filter
        var data = new ReadOnlyMemory<byte>(Original);

        // Act: decode it
        var result = FilterPipeline.Decode([], data, null);

        // Assert: the data is returned as is and nothing remains
        Assert.True(result.IsComplete);
        Assert.True(result.Data.Equals(data));
        Assert.Empty(result.RemainingFilters);
        Assert.Empty(result.RemainingDecodeParms);
    }

    /// <summary>
    ///     Proves that a null /Filter entry means no filter.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_NullFilter_ReturnsDataUnchanged()
    {
        // Arrange: a /Filter entry holding the null object
        var dictionary = new PdfDictionary { { PdfNames.Filter, PdfNull.Instance } };

        // Act: decode
        var result = FilterPipeline.Decode(dictionary, Original, null);

        // Assert: the data is unchanged
        Assert.True(result.IsComplete);
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that each standard filter, named by its full or abbreviated name, decodes its data.
    /// </summary>
    /// <param name="filterName">The filter name.</param>
    [Theory]
    [InlineData("FlateDecode")]
    [InlineData("Fl")]
    [InlineData("LZWDecode")]
    [InlineData("LZW")]
    [InlineData("ASCIIHexDecode")]
    [InlineData("AHx")]
    [InlineData("ASCII85Decode")]
    [InlineData("A85")]
    [InlineData("RunLengthDecode")]
    [InlineData("RL")]
    [InlineData("BrotliDecode")]
    public void FilterPipeline_Decode_StandardFilterNames_DecodeData(string filterName)
    {
        // Arrange: data encoded for the filter
        var encoded = Encode(filterName, Original);
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfName(filterName) } };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the original data is restored
        Assert.True(result.IsComplete);
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that an array of filters is applied in order.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_FilterArray_AppliesInOrder()
    {
        // Arrange: compressed, then hexadecimal-encoded data; decoding must undo the hex first
        var encoded = Encoding.ASCII.GetBytes(Convert.ToHexString(TestEncoders.ZlibCompress(Original)) + ">");
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("ASCIIHexDecode"), new PdfName("FlateDecode")]) },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the original data is restored
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that a parameter array with null entries aligns each parameter dictionary with its filter.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_DecodeParmsArrayWithNull_AlignsParameters()
    {
        // Arrange: PNG-predicted, compressed, then base-85 data; only the second filter has parameters
        var encoded = TestEncoders.Ascii85Encode(TestEncoders.ZlibCompress(TestEncoders.PngPredict(Original, 6, 3, 2)));
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("ASCII85Decode"), new PdfName("FlateDecode")]) },
            { PdfNames.DecodeParms, new PdfArray([PdfNull.Instance, PngParameters(colors: 3, columns: 2)]) },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the predictor was applied after the second filter
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that one parameter dictionary given for an array of filters applies to every filter.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_SingleDecodeParmsForFilterArray_AppliesToEachFilter()
    {
        // Arrange: PNG-predicted, compressed, then base-85 data with one shared parameter dictionary
        var encoded = TestEncoders.Ascii85Encode(TestEncoders.ZlibCompress(TestEncoders.PngPredict(Original, 6, 3, 4)));
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("A85"), new PdfName("Fl")]) },
            { PdfNames.DecodeParms, PngParameters(colors: 3, columns: 2) },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the predictor was applied after the compression filter
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that filters beyond a short parameter array have no parameters.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_ShortDecodeParmsArray_RemainingFiltersWithoutParameters()
    {
        // Arrange: hexadecimal, then compressed data, with a parameter array of one null entry
        var encoded = Encoding.ASCII.GetBytes(Convert.ToHexString(TestEncoders.ZlibCompress(Original)));
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("AHx"), new PdfName("Fl")]) },
            { PdfNames.DecodeParms, new PdfArray([PdfNull.Instance]) },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: both filters were applied without a predictor
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that indirect filter names, parameter dictionaries, and parameter values are resolved.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_IndirectEntries_ResolvedThroughResolver()
    {
        // Arrange: every entry the pipeline reads is an indirect reference
        var resolver = new TestObjectResolver();
        var filterName = resolver.Add(1, new PdfName("FlateDecode"));
        var filters = resolver.Add(2, new PdfArray([filterName]));
        var columns = resolver.Add(3, new PdfInteger(2));
        var parms = resolver.Add(4, new PdfDictionary
        {
            { "Predictor", new PdfInteger(12) },
            { "Colors", new PdfInteger(3) },
            { "Columns", columns },
        });
        var dictionary = new PdfDictionary { { PdfNames.Filter, filters }, { PdfNames.DecodeParms, parms } };
        var encoded = TestEncoders.ZlibCompress(TestEncoders.PngPredict(Original, 6, 3, 1));

        // Act: decode with the resolver
        var result = FilterPipeline.Decode(dictionary, encoded, resolver);

        // Assert: the original data is restored
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that an indirect entry without a resolver is reported as a caller error.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_IndirectEntryWithoutResolver_ThrowsInvalidOperationException()
    {
        // Arrange: a /Filter entry that is a reference
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfReference(1, 0) } };

        // Act / Assert: decoding without a resolver is refused
        Assert.Throws<InvalidOperationException>(() => FilterPipeline.Decode(dictionary, Original, null));
    }

    /// <summary>
    ///     Proves that the TIFF predictor is reversed after LZW decoding, and that /EarlyChange 0 is honored.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_LzwWithTiffPredictorAndLateWidening_ReturnsOriginal()
    {
        // Arrange: one row of 600 one-byte samples, TIFF-predicted, then LZW-encoded with late widening
        var predicted = (byte[])Original.Clone();
        for (var i = predicted.Length - 1; i > 0; i--)
        {
            predicted[i] = (byte)(predicted[i] - predicted[i - 1]);
        }

        var encoded = TestEncoders.LzwEncode(predicted, earlyChange: false);
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfName("LZWDecode") },
            {
                PdfNames.DecodeParms,
                new PdfDictionary
                {
                    { "Predictor", new PdfInteger(2) },
                    { "Columns", new PdfInteger(600) },
                    { "EarlyChange", new PdfInteger(0) },
                }
            },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the original data is restored
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that a parameter written as a real number is used as an integer.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_RealParameter_UsedAsInteger()
    {
        // Arrange: PNG parameters with /Columns written as 2.0
        var encoded = TestEncoders.ZlibCompress(TestEncoders.PngPredict(Original, 6, 3, 2));
        var parms = PngParameters(colors: 3, columns: 2);
        parms["Columns"] = new PdfReal(2.0);
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfName("FlateDecode") },
            { PdfNames.DecodeParms, parms },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the original data is restored
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that decoding stops before an image filter and reports it with its parameters.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_ImageFilterAfterFlate_StopsWithRemainingFilters()
    {
        // Arrange: compressed data followed by an image filter with parameters
        var imageParms = new PdfDictionary { { "ColorTransform", new PdfInteger(0) } };
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("FlateDecode"), new PdfName("DCTDecode")]) },
            { PdfNames.DecodeParms, new PdfArray([PdfNull.Instance, imageParms]) },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, TestEncoders.ZlibCompress(Original), null);

        // Assert: the compression was undone, and the image filter and its parameters remain
        Assert.False(result.IsComplete);
        Assert.Equal(Original, result.Data.ToArray());
        Assert.Equal("DCTDecode", Assert.Single(result.RemainingFilters).Value);
        Assert.Same(imageParms, Assert.Single(result.RemainingDecodeParms));
    }

    /// <summary>
    ///     Proves that every image filter stops decoding and is reported by its full name.
    /// </summary>
    /// <param name="filterName">The image filter name as written.</param>
    /// <param name="fullName">The full name expected in the result.</param>
    [Theory]
    [InlineData("DCTDecode", "DCTDecode")]
    [InlineData("DCT", "DCTDecode")]
    [InlineData("JPXDecode", "JPXDecode")]
    [InlineData("CCITTFaxDecode", "CCITTFaxDecode")]
    [InlineData("CCF", "CCITTFaxDecode")]
    [InlineData("JBIG2Decode", "JBIG2Decode")]
    public void FilterPipeline_Decode_ImageFilters_StopBeforeThem(string filterName, string fullName)
    {
        // Arrange: a stream whose only filter is an image filter
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfName(filterName) } };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, Original, null);

        // Assert: the data is untouched and the filter is reported by its full name, without parameters
        Assert.False(result.IsComplete);
        Assert.Equal(Original, result.Data.ToArray());
        Assert.Equal(fullName, Assert.Single(result.RemainingFilters).Value);
        Assert.Same(PdfNull.Instance, Assert.Single(result.RemainingDecodeParms));
    }

    /// <summary>
    ///     Proves that filters after an image filter are reported as remaining, even unknown ones.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_FiltersAfterImageFilter_ReportedAsRemaining()
    {
        // Arrange: an image filter followed by a filter PdfKit does not know
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("JPXDecode"), new PdfName("FutureDecode")]) },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, Original, null);

        // Assert: both filters remain, in order
        Assert.Equal(["JPXDecode", "FutureDecode"], result.RemainingFilters.Select(name => name.Value));
        Assert.Equal(2, result.RemainingDecodeParms.Count);
    }

    /// <summary>
    ///     Proves that the Crypt filter passes data through, since decryption happens when objects are loaded.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_CryptFilter_PassesThrough()
    {
        // Arrange: an Identity crypt filter followed by compression
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("Crypt"), new PdfName("FlateDecode")]) },
            {
                PdfNames.DecodeParms,
                new PdfArray([new PdfDictionary { { "Name", new PdfName("Identity") } }, PdfNull.Instance])
            },
        };

        // Act: decode it
        var result = FilterPipeline.Decode(dictionary, TestEncoders.ZlibCompress(Original), null);

        // Assert: only the compression was undone
        Assert.True(result.IsComplete);
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that crypt filters are removed from every shape of <c>/Filter</c> and <c>/DecodeParms</c>, with
    ///     the remaining parameters kept aligned with the remaining filters and the inputs left unchanged.
    /// </summary>
    [Fact]
    public void FilterPipeline_TryRemoveCryptFilters_FilterShapes_RemovesCryptFiltersAndAlignedParameters()
    {
        // Arrange: crypt parameters, Flate parameters, and the filter arrays used below
        var crypt = new PdfName("Crypt");
        var cryptParameters = new PdfDictionary { { PdfNames.Type, new PdfName("CryptFilterDecodeParms") }, { "Name", new PdfName("StdCF") } };
        var flateParameters = new PdfDictionary { { "Predictor", new PdfInteger(12) }, { "Columns", new PdfInteger(4) } };
        var cryptThenFlate = new PdfArray { crypt, PdfNames.FlateDecode };
        var alignedParameters = new PdfArray { cryptParameters, flateParameters };

        // Act: a lone crypt filter with its parameters
        var alone = FilterPipeline.TryRemoveCryptFilters(crypt, cryptParameters, null, out var aloneFilter, out var aloneParameters);

        // Act: a crypt filter before Flate, with aligned parameters for both
        var aligned = FilterPipeline.TryRemoveCryptFilters(cryptThenFlate, alignedParameters, null, out var alignedFilter, out var alignedParms);

        // Act: a crypt filter before Flate, whose parameters leave only nulls
        var nulls = FilterPipeline.TryRemoveCryptFilters(
            cryptThenFlate, new PdfArray { cryptParameters, PdfNull.Instance }, null, out var nullsFilter, out var nullsParameters);

        // Act: a crypt filter before Flate, with a single parameter dictionary belonging to the crypt filter
        var single = FilterPipeline.TryRemoveCryptFilters(cryptThenFlate, cryptParameters, null, out var singleFilter, out var singleParameters);

        // Act: an array holding only the crypt filter, without parameters
        var onlyCrypt = FilterPipeline.TryRemoveCryptFilters(new PdfArray { crypt }, null, null, out var onlyFilter, out var onlyParameters);

        // Assert: every shape reports a removal
        Assert.True(alone && aligned && nulls && single && onlyCrypt);

        // Assert: a lone crypt filter goes with its parameters
        Assert.Null(aloneFilter);
        Assert.Null(aloneParameters);

        // Assert: in an array, the parameters stay aligned with the remaining filters
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(alignedFilter));
        Assert.Same(flateParameters, Assert.Single(Assert.IsType<PdfArray>(alignedParms)));

        // Assert: parameters left with only nulls, and a single dictionary of the crypt filter, are dropped
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(nullsFilter));
        Assert.Null(nullsParameters);
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(singleFilter));
        Assert.Null(singleParameters);

        // Assert: a filter array that becomes empty is omitted
        Assert.Null(onlyFilter);
        Assert.Null(onlyParameters);

        // Assert: the inputs are unchanged
        Assert.Equal([crypt, PdfNames.FlateDecode], cryptThenFlate);
        Assert.Equal(2, alignedParameters.Count);
    }

    /// <summary>
    ///     Proves that values without a crypt filter, including indirect references with or without a resolver,
    ///     are returned as they are.
    /// </summary>
    [Fact]
    public void FilterPipeline_TryRemoveCryptFilters_NoCryptFilter_ReturnsFalseWithInputs()
    {
        // Arrange: no filter, a Flate filter with parameters, a filter array without crypt, and indirect entries
        // the resolver holds indirect entries that name no crypt filter
        var flateParameters = new PdfDictionary { { "Predictor", new PdfInteger(12) } };
        var filterArray = new PdfArray { PdfNames.ASCIIHexDecode, PdfNames.FlateDecode };
        var indirectFilter = new PdfReference(new PdfObjectId(5, 0));
        var indirectParameters = new PdfReference(new PdfObjectId(6, 0));
        var resolver = new TestObjectResolver();
        var resolvedFilter = resolver.Add(7, new PdfArray { PdfNames.ASCIIHexDecode, PdfNames.FlateDecode });
        var resolvedParameters = resolver.Add(8, new PdfArray { PdfNull.Instance, flateParameters });
        var resolvedName = resolver.Add(9, PdfNames.FlateDecode);
        var elementArray = new PdfArray { resolvedName, PdfNames.ASCIIHexDecode };
        (PdfObject? Filter, PdfObject? Parameters, IPdfObjectResolver? Resolver)[] cases =
        [
            (null, null, null),
            (PdfNames.FlateDecode, flateParameters, null),
            (filterArray, null, null),
            (indirectFilter, indirectParameters, null),
            (resolvedFilter, resolvedParameters, resolver),
            (elementArray, flateParameters, resolver),
            (resolvedName, resolvedParameters, resolver),
        ];

        // Act: try to remove crypt filters from each
        var results = cases
            .Select(item => (
                Removed: FilterPipeline.TryRemoveCryptFilters(item.Filter, item.Parameters, item.Resolver, out var filter, out var parameters),
                Filter: filter,
                Parameters: parameters))
            .ToList();

        // Assert: nothing is removed and the outputs are the inputs themselves, references included
        for (var i = 0; i < cases.Length; i++)
        {
            Assert.False(results[i].Removed);
            Assert.Same(cases[i].Filter, results[i].Filter);
            Assert.Same(cases[i].Parameters, results[i].Parameters);
        }
    }

    /// <summary>
    ///     Proves that crypt filters named through indirect <c>/Filter</c>, <c>/DecodeParms</c>, and filter-array
    ///     elements are found through the resolver and removed, with the changed entries inlined, untouched
    ///     references kept, and the inputs left unchanged.
    /// </summary>
    [Fact]
    public void FilterPipeline_TryRemoveCryptFilters_IndirectEntries_ResolvedAndRemoved()
    {
        // Arrange: indirect filters, filter elements, and parameters in a resolver
        var crypt = new PdfName("Crypt");
        var cryptParameters = new PdfDictionary { { PdfNames.Type, new PdfName("CryptFilterDecodeParms") }, { "Name", new PdfName("StdCF") } };
        var flateParameters = new PdfDictionary { { "Predictor", new PdfInteger(12) }, { "Columns", new PdfInteger(4) } };
        var resolver = new TestObjectResolver();
        var cryptName = resolver.Add(8, crypt);
        var cryptParametersReference = resolver.Add(9, cryptParameters);
        var cryptThenFlate = new PdfArray { crypt, PdfNames.FlateDecode };
        var cryptThenFlateReference = resolver.Add(10, cryptThenFlate);
        var alignedParameters = new PdfArray { cryptParameters, flateParameters };
        var alignedParametersReference = resolver.Add(11, alignedParameters);
        var nullParametersReference = resolver.Add(12, new PdfArray { cryptParameters, PdfNull.Instance });
        var singleParametersReference = resolver.Add(13, flateParameters);
        var directCryptThenFlate = new PdfArray { crypt, PdfNames.FlateDecode };
        var elementCryptThenFlate = new PdfArray { cryptName, PdfNames.FlateDecode };
        var flateThenElementCrypt = new PdfArray { PdfNames.FlateDecode, cryptName };

        // Act: a lone indirect crypt filter, with direct and with indirect parameters
        var aloneDirect = FilterPipeline.TryRemoveCryptFilters(cryptName, cryptParameters, resolver, out var aloneDirectFilter, out var aloneDirectParameters);
        var aloneIndirect = FilterPipeline.TryRemoveCryptFilters(
            cryptName, cryptParametersReference, resolver, out var aloneIndirectFilter, out var aloneIndirectParameters);

        // Act: an indirect crypt-then-Flate array with indirect aligned parameters
        var aligned = FilterPipeline.TryRemoveCryptFilters(
            cryptThenFlateReference, alignedParametersReference, resolver, out var alignedFilter, out var alignedParameterValue);

        // Act: a direct crypt-then-Flate array whose indirect parameters leave only nulls
        var nulls = FilterPipeline.TryRemoveCryptFilters(
            directCryptThenFlate, nullParametersReference, resolver, out var nullsFilter, out var nullsParameters);

        // Act: an array whose crypt element is indirect
        var element = FilterPipeline.TryRemoveCryptFilters(elementCryptThenFlate, null, resolver, out var elementFilter, out var elementParameters);

        // Act: a Flate-then-indirect-crypt array with an indirect single parameter dictionary for the Flate filter
        var single = FilterPipeline.TryRemoveCryptFilters(
            flateThenElementCrypt, singleParametersReference, resolver, out var singleFilter, out var singleParameters);

        // Assert: every case reports a removal
        Assert.True(aloneDirect && aloneIndirect && aligned && nulls && element && single);

        // Assert: a lone crypt filter goes with its parameters, direct or indirect
        Assert.Null(aloneDirectFilter);
        Assert.Null(aloneDirectParameters);
        Assert.Null(aloneIndirectFilter);
        Assert.Null(aloneIndirectParameters);

        // Assert: indirect lists become direct lists without the crypt filter, still aligned
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(alignedFilter));
        Assert.Same(flateParameters, Assert.Single(Assert.IsType<PdfArray>(alignedParameterValue)));

        // Assert: indirect parameters left with only nulls are omitted
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(nullsFilter));
        Assert.Null(nullsParameters);

        // Assert: an indirect crypt element is removed from the array
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(elementFilter));
        Assert.Null(elementParameters);

        // Assert: a single parameter dictionary of the kept first filter stays the same reference
        Assert.Equal([PdfNames.FlateDecode], Assert.IsType<PdfArray>(singleFilter));
        Assert.Same(singleParametersReference, singleParameters);

        // Assert: the inputs and the resolved objects are unchanged
        Assert.Equal([crypt, PdfNames.FlateDecode], cryptThenFlate);
        Assert.Equal(2, alignedParameters.Count);
        Assert.Equal([crypt, PdfNames.FlateDecode], directCryptThenFlate);
        Assert.Equal([cryptName, PdfNames.FlateDecode], elementCryptThenFlate);
        Assert.Equal([PdfNames.FlateDecode, cryptName], flateThenElementCrypt);
    }

    /// <summary>
    ///     Proves that a filter PdfKit does not know is reported as an unsupported feature.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_UnknownFilter_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange: a filter name that is not defined
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfName("FutureDecode") } };

        // Act / Assert: the filter is unsupported
        Assert.Throws<PdfUnsupportedFeatureException>(() => FilterPipeline.Decode(dictionary, Original, null));
    }

    /// <summary>
    ///     Proves that a /Filter entry that is not a name or an array of names is reported as malformed.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_FilterNotName_ThrowsPdfFormatException()
    {
        // Arrange: an integer filter, and an array holding an integer
        var integerFilter = new PdfDictionary { { PdfNames.Filter, new PdfInteger(5) } };
        var arrayFilter = new PdfDictionary { { PdfNames.Filter, new PdfArray([new PdfInteger(5)]) } };

        // Act / Assert: both are malformed
        Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(integerFilter, Original, null));
        Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(arrayFilter, Original, null));
    }

    /// <summary>
    ///     Proves that a decode parameter that is not a number is reported as malformed.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_ParameterNotInteger_ThrowsPdfFormatException()
    {
        // Arrange: a /Predictor written as a string
        var dictionary = new PdfDictionary
        {
            { PdfNames.Filter, new PdfName("FlateDecode") },
            { PdfNames.DecodeParms, new PdfDictionary { { "Predictor", new PdfString("12"u8.ToArray()) } } },
        };

        // Act / Assert: the parameter is malformed
        Assert.Throws<PdfFormatException>(
            () => FilterPipeline.Decode(dictionary, TestEncoders.ZlibCompress(Original), null));
    }

    /// <summary>
    ///     Proves that a filter whose output exceeds the limit is refused.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_OutputBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: 1,000 zero bytes, compressed
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfName("FlateDecode") } };
        var encoded = TestEncoders.ZlibCompress(new byte[1000]);

        // Act / Assert: a limit one byte too small is reported as malformed input
        Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(dictionary, encoded, null, 999));
    }

    /// <summary>
    ///     Proves that the limit also bounds <c>ASCIIHexDecode</c>, whose output is smaller than its input but
    ///     may still exceed the caller's limit.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_AsciiHexBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: 22 hexadecimal digits, which decode to eleven bytes
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfName("ASCIIHexDecode") } };
        var encoded = "0102030405060708090A0B"u8.ToArray();

        // Act / Assert: a limit of ten bytes is reported as malformed input
        Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(dictionary, encoded, null, 10));
    }

    /// <summary>
    ///     Proves that a <c>/Filter</c> array of more filters than the limit is refused, and that one at the limit is
    ///     applied.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_FilterChainBeyondLimit_ThrowsPdfFormatException()
    {
        // Arrange: chains of 16 and 17 Crypt filters, which pass the data through
        var atLimit = new PdfDictionary { { PdfNames.Filter, new PdfArray(Enumerable.Repeat<PdfObject>(new PdfName("Crypt"), FilterPipeline.MaxFilters)) } };
        var beyond = new PdfDictionary { { PdfNames.Filter, new PdfArray(Enumerable.Repeat<PdfObject>(new PdfName("Crypt"), FilterPipeline.MaxFilters + 1)) } };

        // Act / Assert: 16 filters decode; 17 are reported as malformed, naming the count
        Assert.Equal(Original, FilterPipeline.Decode(atLimit, Original, null).Data.ToArray());
        var exception = Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(beyond, Original, null));
        Assert.Contains("17 filters", exception.Message, StringComparison.Ordinal);
        Assert.Equal(16, FilterPipeline.MaxFilters);
    }

    /// <summary>
    ///     Proves that a decoding budget is charged the output of every filter of a chain and the length of unfiltered
    ///     data, limits each filter to what is left, and is spent by an expanding filter whose output does not fit.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_Budget_ChargesEveryFilterOutput()
    {
        // Arrange: 1,000 zero bytes, Flate-compressed then hex-encoded, and unfiltered data of 100 bytes
        var compressed = TestEncoders.ZlibCompress(new byte[1000]);
        var hex = Encoding.ASCII.GetBytes(Convert.ToHexString(compressed) + ">");
        var chain = new PdfDictionary { { PdfNames.Filter, new PdfArray([new PdfName("ASCIIHexDecode"), new PdfName("FlateDecode")]) } };
        var budget = new FilterPipeline.DecodeBudget(10_000);

        // Act: decode the chain and the unfiltered data with a shared budget
        var decoded = FilterPipeline.Decode(chain, hex, null, budget);
        var plain = FilterPipeline.Decode([], new byte[100], null, budget);

        // Assert: both filters' outputs and the unfiltered length are charged
        Assert.Equal(1000, decoded.Data.Length);
        Assert.Equal(100, plain.Data.Length);
        Assert.Equal(compressed.Length + 1000 + 100, budget.Used);

        // Act / Assert: with less left than the Flate output, the decode is refused and the budget spent
        var small = new FilterPipeline.DecodeBudget(compressed.Length + 999);
        Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(chain, hex, null, small));
        Assert.Equal(0, small.Remaining);

        // Act / Assert: unfiltered data longer than what is left is refused and spends the budget
        var tiny = new FilterPipeline.DecodeBudget(99);
        Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode([], new byte[100], null, tiny));
        Assert.Equal(0, tiny.Remaining);

        // Act / Assert: a hex filter that fails on a bad digit is charged its input, not the whole budget
        var bad = new FilterPipeline.DecodeBudget(1_000);
        Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(
            new PdfDictionary { { PdfNames.Filter, new PdfName("ASCIIHexDecode") } }, "0G>"u8.ToArray(), null, bad));
        Assert.Equal(3, bad.Used);
    }

    /// <summary>
    ///     Proves that the PNG and TIFF predictors are reversed after Brotli decoding, as after Flate decoding.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_BrotliDecodeWithPredictors_ReturnsOriginal()
    {
        // Arrange: PNG-predicted rows (Up) compressed with Brotli, with the Flate parameters
        var png = new PdfDictionary
        {
            { PdfNames.Filter, new PdfName("BrotliDecode") },
            { PdfNames.DecodeParms, PngParameters(colors: 3, columns: 2) },
        };
        var pngEncoded = TestEncoders.BrotliCompress(TestEncoders.PngPredict(Original, 6, 3, 2));

        // Arrange: one TIFF-predicted row compressed with Brotli
        var predicted = (byte[])Original.Clone();
        for (var i = predicted.Length - 1; i > 0; i--)
        {
            predicted[i] = (byte)(predicted[i] - predicted[i - 1]);
        }

        var tiff = new PdfDictionary
        {
            { PdfNames.Filter, new PdfName("BrotliDecode") },
            { PdfNames.DecodeParms, new PdfDictionary { { "Predictor", new PdfInteger(2) }, { "Columns", new PdfInteger(600) } } },
        };

        // Act: decode both
        var pngResult = FilterPipeline.Decode(png, pngEncoded, null);
        var tiffResult = FilterPipeline.Decode(tiff, TestEncoders.BrotliCompress(predicted), null);

        // Assert: the original data is restored from both
        Assert.Equal(Original, pngResult.Data.ToArray());
        Assert.Equal(Original, tiffResult.Data.ToArray());
    }

    /// <summary>
    ///     Proves that Brotli data inside an ASCII85 chain decodes, and that Brotli has no abbreviation.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_BrotliInChainAndAbbreviation_ChainsAndRejectsAbbreviation()
    {
        // Arrange: Brotli data that is base-85 encoded
        var encoded = TestEncoders.Ascii85Encode(TestEncoders.BrotliCompress(Original));
        var chain = new PdfDictionary
        {
            { PdfNames.Filter, new PdfArray([new PdfName("ASCII85Decode"), new PdfName("BrotliDecode")]) },
        };
        var abbreviated = new PdfDictionary { { PdfNames.Filter, new PdfName("Br") } };

        // Act / Assert: the chain decodes
        Assert.Equal(Original, FilterPipeline.Decode(chain, encoded, null).Data.ToArray());

        // Act / Assert: a made-up abbreviation is an unknown filter
        Assert.Throws<PdfUnsupportedFeatureException>(() => FilterPipeline.Decode(abbreviated, Original, null));
    }

    /// <summary>
    ///     Proves that a Brotli filter's output is charged to the decoding budget, refused when it does not fit, and
    ///     spends the budget when it fails.
    /// </summary>
    [Fact]
    public void FilterPipeline_Decode_BrotliCharged_ToBudget()
    {
        // Arrange: 1,000 zero bytes, Brotli-compressed
        var compressed = TestEncoders.BrotliCompress(new byte[1000]);
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfName("BrotliDecode") } };
        var budget = new FilterPipeline.DecodeBudget(10_000);

        // Act: decode with a budget
        var decoded = FilterPipeline.Decode(dictionary, compressed, null, budget);

        // Assert: the output is charged
        Assert.Equal(1000, decoded.Data.Length);
        Assert.Equal(1000, budget.Used);

        // Act / Assert: with less left than the output, the decode is refused and the budget spent
        var small = new FilterPipeline.DecodeBudget(999);
        var exception = Assert.Throws<PdfFormatException>(() => FilterPipeline.Decode(dictionary, compressed, null, small));
        Assert.Equal(PdfErrorCodes.LimitDecodedSize, exception.Code);
        Assert.Equal(0, small.Remaining);
    }

    /// <summary>
    ///     Proves that encoding with the Brotli filter is refused with a clear message.
    /// </summary>
    [Fact]
    public void FilterPipeline_Encode_BrotliDecode_ThrowsPdfUnsupportedFeatureException()
    {
        // Arrange: a chain that names Brotli
        PdfName[] filters = [new("BrotliDecode")];

        // Act / Assert: the filter is refused, naming it
        var exception = Assert.Throws<PdfUnsupportedFeatureException>(() => FilterPipeline.Encode(Original, filters));
        Assert.Contains("/BrotliDecode", exception.Message, StringComparison.Ordinal);
        Assert.Equal(PdfErrorCodes.FilterUnsupported, exception.Code);
    }

    /// <summary>
    ///     Creates PNG predictor parameters for 8-bit samples.
    /// </summary>
    /// <param name="colors">The number of components per sample.</param>
    /// <param name="columns">The number of samples per row.</param>
    /// <returns>The parameter dictionary.</returns>
    private static PdfDictionary PngParameters(int colors, int columns) => new()
    {
        { "Predictor", new PdfInteger(12) },
        { "Colors", new PdfInteger(colors) },
        { "Columns", new PdfInteger(columns) },
    };

    /// <summary>
    ///     Encodes data for a standard filter with the independent test encoders.
    /// </summary>
    /// <param name="filterName">The full or abbreviated filter name.</param>
    /// <param name="data">The data to encode.</param>
    /// <returns>The encoded data.</returns>
    private static byte[] Encode(string filterName, byte[] data) => filterName switch
    {
        "FlateDecode" or "Fl" => TestEncoders.ZlibCompress(data),
        "LZWDecode" or "LZW" => TestEncoders.LzwEncode(data),
        "ASCIIHexDecode" or "AHx" => Encoding.ASCII.GetBytes(Convert.ToHexString(data) + ">"),
        "ASCII85Decode" or "A85" => TestEncoders.Ascii85Encode(data),
        "BrotliDecode" => TestEncoders.BrotliCompress(data),
        _ => [.. data.Chunk(128).SelectMany(chunk => new[] { (byte)(chunk.Length - 1) }.Concat(chunk)), 128],
    };

    /// <summary>
    ///     Proves that encoding for a chain of two filters applies them so that decoding in <c>/Filter</c> order
    ///     restores the data.
    /// </summary>
    [Fact]
    public void FilterPipeline_Encode_TwoFilterChain_DecodesThroughDictionary()
    {
        // Arrange: ASCII base-85 over Flate, as a /Filter array lists them
        PdfName[] filters = [PdfNames.ASCII85Decode, PdfNames.FlateDecode];
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfArray(filters) } };

        // Act: encode, then decode through the dictionary
        var encoded = FilterPipeline.Encode(Original, filters);
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the outer layer is ASCII base-85 text and the round trip restores the data
        Assert.EndsWith("~>", Encoding.ASCII.GetString(encoded));
        Assert.True(result.IsComplete);
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that the abbreviated filter names are accepted for encoding.
    /// </summary>
    [Fact]
    public void FilterPipeline_Encode_AbbreviatedNames_EncodesData()
    {
        // Arrange: the abbreviated names of the three encodable filters
        PdfName[] filters = [new("AHx"), new("A85"), new("Fl")];
        var dictionary = new PdfDictionary { { PdfNames.Filter, new PdfArray(filters) } };

        // Act: encode, then decode through the dictionary
        var encoded = FilterPipeline.Encode(Original, filters);
        var result = FilterPipeline.Decode(dictionary, encoded, null);

        // Assert: the outer layer is hexadecimal and the round trip restores the data
        Assert.EndsWith(">", Encoding.ASCII.GetString(encoded));
        Assert.Equal(Original, result.Data.ToArray());
    }

    /// <summary>
    ///     Proves that encoding without filters returns a copy of the data.
    /// </summary>
    [Fact]
    public void FilterPipeline_Encode_NoFilters_ReturnsCopyOfData()
    {
        // Arrange: a small buffer
        byte[] data = [1, 2, 3];

        // Act: encode with no filters, then change the source buffer
        var encoded = FilterPipeline.Encode(data, []);
        data[0] = 9;

        // Assert: the result is an independent copy of the original bytes
        Assert.Equal(new byte[] { 1, 2, 3 }, encoded);
    }

    /// <summary>
    ///     Proves that a filter without an encoder is reported as an unsupported feature.
    /// </summary>
    /// <param name="filterName">The filter name.</param>
    [Theory]
    [InlineData("LZWDecode")]
    [InlineData("RunLengthDecode")]
    [InlineData("BrotliDecode")]
    [InlineData("DCTDecode")]
    [InlineData("Crypt")]
    [InlineData("NoSuchDecode")]
    public void FilterPipeline_Encode_UnsupportedFilter_ThrowsPdfUnsupportedFeatureException(string filterName)
    {
        // Arrange: a chain whose second filter has no encoder
        PdfName[] filters = [PdfNames.FlateDecode, new(filterName)];

        // Act / Assert: the filter is refused
        Assert.Throws<PdfUnsupportedFeatureException>(() => FilterPipeline.Encode(Original, filters));
    }

    /// <summary>
    ///     Proves that a null filter list or name is rejected.
    /// </summary>
    [Fact]
    public void FilterPipeline_Encode_NullFilters_ThrowsArgumentNullException()
    {
        // Arrange: a list with a null name
        PdfName[] filters = [PdfNames.FlateDecode, null!];

        // Act / Assert: both the null list and the null name are rejected
        Assert.Throws<ArgumentNullException>(() => FilterPipeline.Encode(Original, null!));
        Assert.Throws<ArgumentNullException>(() => FilterPipeline.Encode(Original, filters));
    }
}
