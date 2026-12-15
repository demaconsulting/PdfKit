using DemaConsulting.PdfKit.Core.Tests.TestSupport;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Core.Tests.Objects;

/// <summary>
///     Unit tests for the PdfObject unit: the object hierarchy root, the scalar objects, object identities,
///     references, and reference-chain resolution.
/// </summary>
public class PdfObjectTests
{
    /// <summary>
    ///     Proves that the PDF null object is a single shared instance.
    /// </summary>
    [Fact]
    public void PdfObject_NullInstance_ReadTwice_ReturnsSameInstance()
    {
        // Arrange / Act: read the shared instance twice
        var first = PdfNull.Instance;
        var second = PdfNull.Instance;

        // Assert: the same object is returned and it formats as the PDF keyword
        Assert.Same(first, second);
        Assert.Equal("null", first.ToString());
    }

    /// <summary>
    ///     Proves that booleans map to the two shared instances with the right values.
    /// </summary>
    [Fact]
    public void PdfObject_BooleanFromValue_BothValues_ReturnsSharedInstances()
    {
        // Arrange / Act: convert both .NET booleans
        var trueObject = PdfBoolean.FromValue(true);
        var falseObject = PdfBoolean.FromValue(false);

        // Assert: the shared instances carry the expected values and keywords
        Assert.Same(PdfBoolean.True, trueObject);
        Assert.Same(PdfBoolean.False, falseObject);
        Assert.True(trueObject.Value);
        Assert.False(falseObject.Value);
        Assert.Equal("true", trueObject.ToString());
        Assert.Equal("false", falseObject.ToString());
    }

    /// <summary>
    ///     Proves that an integer keeps a 64-bit value exactly.
    /// </summary>
    [Fact]
    public void PdfObject_Integer_LargeValue_PreservesExactValue()
    {
        // Arrange: a value beyond the 32-bit range, as large file offsets are
        const long value = 5_000_000_000L;

        // Act: wrap it in an integer object
        var integer = new PdfInteger(value);

        // Assert: the value and its PDF text are exact
        Assert.Equal(value, integer.Value);
        Assert.Equal("5000000000", integer.ToString());
    }

    /// <summary>
    ///     Proves that a real keeps its fractional value and formats it independently of the culture.
    /// </summary>
    [Fact]
    public void PdfObject_Real_FractionalValue_PreservesValue()
    {
        // Arrange / Act: a negative fractional value
        var real = new PdfReal(-0.5);

        // Assert: the value and its invariant text are preserved
        Assert.Equal(-0.5, real.Value);
        Assert.Equal("-0.5", real.ToString());
    }

    /// <summary>
    ///     Proves that integers and reals are distinct types that both report their magnitude as a double.
    /// </summary>
    [Fact]
    public void PdfObject_NumberToDouble_IntegerAndReal_ReturnsMagnitude()
    {
        // Arrange: one number of each kind, viewed through the common base type
        PdfNumber[] numbers = [new PdfInteger(612), new PdfReal(792.5)];

        // Act: read both as doubles
        var values = numbers.Select(number => number.ToDouble()).ToArray();

        // Assert: the magnitudes are reported and the concrete types stay distinct
        Assert.Equal([612.0, 792.5], values);
        Assert.IsType<PdfInteger>(numbers[0]);
        Assert.IsType<PdfReal>(numbers[1]);
    }

    /// <summary>
    ///     Proves that reals with no PDF representation are rejected.
    /// </summary>
    [Fact]
    public void PdfObject_Real_NonFinite_ThrowsArgumentOutOfRangeException()
    {
        // Arrange / Act / Assert: not-a-number and both infinities are rejected
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfReal(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfReal(double.PositiveInfinity));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfReal(double.NegativeInfinity));
    }

    /// <summary>
    ///     Proves that object identities compare by value and format as an object header.
    /// </summary>
    [Fact]
    public void PdfObject_ObjectId_SameNumbers_AreEqual()
    {
        // Arrange: two identities built separately from the same numbers, and one that differs
        var first = new PdfObjectId(12, 3);
        var second = new PdfObjectId(12, 3);
        var other = new PdfObjectId(12, 4);

        // Act: compare and format them
        var equal = first == second;
        var different = first == other;

        // Assert: value equality and the header form
        Assert.True(equal);
        Assert.False(different);
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Equal(12, first.Number);
        Assert.Equal(3, first.Generation);
        Assert.Equal("12 3", first.ToString());
    }

    /// <summary>
    ///     Proves that identities outside the PDF ranges are rejected.
    /// </summary>
    [Fact]
    public void PdfObject_ObjectId_OutOfRange_ThrowsArgumentOutOfRangeException()
    {
        // Arrange / Act / Assert: negative numbers and generations above 65535 are rejected
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfObjectId(-1, 0));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfObjectId(1, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PdfObjectId(1, PdfObjectId.MaxGeneration + 1));
    }

    /// <summary>
    ///     Proves that the largest PDF generation number is accepted.
    /// </summary>
    [Fact]
    public void PdfObject_ObjectId_MaxGeneration_IsAccepted()
    {
        // Arrange / Act: the boundary value
        var id = new PdfObjectId(0, PdfObjectId.MaxGeneration);

        // Assert: it is stored unchanged
        Assert.Equal(65535, id.Generation);
    }

    /// <summary>
    ///     Proves that references are equal exactly when they point to the same identity.
    /// </summary>
    [Fact]
    public void PdfObject_Reference_SameIdentity_AreEqual()
    {
        // Arrange: two references to one object and one to another
        var first = new PdfReference(7, 0);
        var second = new PdfReference(new PdfObjectId(7, 0));
        var other = new PdfReference(8, 0);

        // Act / Assert: equality, operators, hashing, and syntax
        Assert.True(first == second);
        Assert.True(first.Equals((object)second));
        Assert.True(first != other);
        Assert.False(first.Equals(null));
        Assert.Equal(first.GetHashCode(), second.GetHashCode());
        Assert.Equal("7 0 R", first.ToString());
    }

    /// <summary>
    ///     Proves that a reference to a reference is followed to the final object.
    /// </summary>
    [Fact]
    public void PdfObject_ResolveChain_ReferenceToReference_ReturnsFinalObject()
    {
        // Arrange: object 2 holds a reference to object 1, which holds an integer
        var resolver = new TestObjectResolver();
        var target = new PdfInteger(42);
        var first = resolver.Add(1, target);
        var second = resolver.Add(2, first);

        // Act: resolve the outer reference
        var result = PdfReference.ResolveChain(resolver, second);

        // Assert: the chain ends at the integer
        Assert.Same(target, result);
    }

    /// <summary>
    ///     Proves that a direct object resolves to itself without consulting the resolver.
    /// </summary>
    [Fact]
    public void PdfObject_ResolveChain_DirectObject_ReturnsSameObject()
    {
        // Arrange: a direct object and an empty resolver
        var resolver = new TestObjectResolver();
        var name = PdfNames.Type;

        // Act: resolve the direct object
        var result = PdfReference.ResolveChain(resolver, name);

        // Assert: it is returned unchanged and no lookup happened
        Assert.Same(name, result);
        Assert.Equal(0, resolver.GetObjectCalls);
    }

    /// <summary>
    ///     Proves that a null value and a reference to a missing object both resolve to the PDF null object.
    /// </summary>
    [Fact]
    public void PdfObject_ResolveChain_NullOrMissing_ReturnsPdfNull()
    {
        // Arrange: an empty resolver
        var resolver = new TestObjectResolver();

        // Act: resolve null and a dangling reference
        var fromNull = PdfReference.ResolveChain(resolver, null);
        var fromMissing = PdfReference.ResolveChain(resolver, new PdfReference(99, 0));

        // Assert: both are the PDF null object
        Assert.Same(PdfNull.Instance, fromNull);
        Assert.Same(PdfNull.Instance, fromMissing);
    }

    /// <summary>
    ///     Proves that a reference cycle is reported instead of looping forever.
    /// </summary>
    [Fact]
    public void PdfObject_ResolveChain_Cycle_ThrowsPdfFormatException()
    {
        // Arrange: object 1 refers to object 2, which refers back to object 1
        var resolver = new TestObjectResolver();
        resolver.Add(1, new PdfReference(2, 0));
        resolver.Add(2, new PdfReference(1, 0));

        // Act / Assert: resolving either reference reports the cycle
        Assert.Throws<PdfFormatException>(() => PdfReference.ResolveChain(resolver, new PdfReference(1, 0)));
    }

    /// <summary>
    ///     Proves that a null resolver is rejected.
    /// </summary>
    [Fact]
    public void PdfObject_ResolveChain_NullResolver_ThrowsArgumentNullException()
    {
        // Arrange / Act / Assert: the resolver is required
        Assert.Throws<ArgumentNullException>(() => PdfReference.ResolveChain(null!, PdfNull.Instance));
    }
}
