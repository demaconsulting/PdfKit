// Copyright (c) DEMA Consulting
// 
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
// 
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

using DemaConsulting.PdfKit.Tool.Commands;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="ArgumentReader"/> class.
/// </summary>
public class ArgumentReaderTests
{
    /// <summary>
    ///     The value options used by the tests.
    /// </summary>
    private static readonly string[] Values = ["--output|-o", "--set"];

    /// <summary>
    ///     The flag options used by the tests.
    /// </summary>
    private static readonly string[] Flags = ["--raw"];

    /// <summary>
    ///     Test that positional arguments, values, aliases, repeated values, and flags are read.
    /// </summary>
    [Fact]
    public void ArgumentReader_Parse_MixedArguments_ReadsEachKind()
    {
        // Arrange: arguments with a positional, an alias, a repeated option, and a flag
        string[] args = ["in.pdf", "-o", "out.pdf", "--set", "A=1", "--raw", "--set", "B=2"];

        // Act: parse them
        var reader = ArgumentReader.Parse("test", args, Values, Flags);

        // Assert: each kind is available under its canonical name
        Assert.Equal(["in.pdf"], reader.Positionals);
        Assert.Equal("out.pdf", reader.GetValue("--output"));
        Assert.Equal(["A=1", "B=2"], reader.GetValues("--set"));
        Assert.Equal("B=2", reader.GetValue("--set"));
        Assert.True(reader.HasFlag("--raw"));
    }

    /// <summary>
    ///     Test that options that were not given are reported as absent.
    /// </summary>
    [Fact]
    public void ArgumentReader_Parse_NoOptions_ReportsAbsent()
    {
        // Act: parse only a positional
        var reader = ArgumentReader.Parse("test", ["in.pdf"], Values, Flags);

        // Assert: nothing else is present
        Assert.Null(reader.GetValue("--output"));
        Assert.Empty(reader.GetValues("--set"));
        Assert.False(reader.HasFlag("--raw"));
    }

    /// <summary>
    ///     Test that an unknown option is rejected and names the command.
    /// </summary>
    [Fact]
    public void ArgumentReader_Parse_UnknownOption_ThrowsArgumentException()
    {
        // Act: parse an option the command does not have
        var exception = Assert.Throws<ArgumentException>(() => ArgumentReader.Parse("test", ["--bogus"], Values, Flags));

        // Assert: the message names the option and the command
        Assert.Equal("Unsupported option '--bogus' for command 'test'", exception.Message);
    }

    /// <summary>
    ///     Test that a value option without a value, or followed by another option, is rejected.
    /// </summary>
    [Theory]
    [InlineData("-o")]
    [InlineData("--output")]
    public void ArgumentReader_Parse_MissingValue_ThrowsArgumentException(string option)
    {
        // Act: give the option at the end, and again followed by a flag
        var atEnd = Assert.Throws<ArgumentException>(() => ArgumentReader.Parse("test", [option], Values, Flags));
        var beforeFlag = Assert.Throws<ArgumentException>(() => ArgumentReader.Parse("test", [option, "--raw"], Values, Flags));

        // Assert: both say that a value is required
        Assert.Equal($"{option} requires a value", atEnd.Message);
        Assert.Equal($"{option} requires a value", beforeFlag.Message);
    }

    /// <summary>
    ///     Test that a single hyphen is a positional argument, not an option.
    /// </summary>
    [Fact]
    public void ArgumentReader_Parse_SingleHyphen_IsPositional()
    {
        // Act: parse a lone hyphen
        var reader = ArgumentReader.Parse("test", ["-"], Values, Flags);

        // Assert: it is a positional
        Assert.Equal(["-"], reader.Positionals);
    }

    /// <summary>
    ///     Test that requiring a single input rejects zero and several positionals.
    /// </summary>
    [Fact]
    public void ArgumentReader_RequireSingleInput_WrongCount_ThrowsArgumentException()
    {
        // Arrange: readers with no positional and with two
        var none = ArgumentReader.Parse("test", [], Values, Flags);
        var two = ArgumentReader.Parse("test", ["a.pdf", "b.pdf"], Values, Flags);

        // Act / Assert: both are rejected with the command name in the message
        Assert.Contains("'test'", Assert.Throws<ArgumentException>(() => none.RequireSingleInput("test")).Message, StringComparison.Ordinal);
        Assert.Contains("exactly one", Assert.Throws<ArgumentException>(() => two.RequireSingleInput("test")).Message, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that exactly one positional is returned as the input.
    /// </summary>
    [Fact]
    public void ArgumentReader_RequireSingleInput_OnePositional_ReturnsIt()
    {
        // Arrange / Act: one positional
        var reader = ArgumentReader.Parse("test", ["a.pdf"], Values, Flags);

        // Assert: it is the input
        Assert.Equal("a.pdf", reader.RequireSingleInput("test"));
    }
}
