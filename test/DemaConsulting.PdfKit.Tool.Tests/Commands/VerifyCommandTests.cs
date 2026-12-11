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

using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Tool.Commands;
using static DemaConsulting.PdfKit.Tool.Tests.Commands.CommandTestSupport;

namespace DemaConsulting.PdfKit.Tool.Tests.Commands;

/// <summary>
///     Unit tests for the <see cref="VerifyCommand"/> class.
/// </summary>
public class VerifyCommandTests
{
    /// <summary>
    ///     Test that an intact signature passes without trust roots and says that trust was not evaluated.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_IntactSignature_PassesWithoutTrustEvaluation()
    {
        // Arrange: a signed document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("signed.pdf", CreateSignedDocument(out _));

        // Act: verify it without trust roots
        var (output, exitCode) = Run(folder, VerifyCommand.Run, path);

        // Assert: one intact signature covering the whole file; trust not evaluated; exit code 0
        Assert.Equal(0, exitCode);
        Assert.Contains("Signature 1: field 'Signature1' (Approval)", output, StringComparison.Ordinal);
        Assert.Contains("Signer: CN=PdfKit Test Signer", output, StringComparison.Ordinal);
        Assert.Contains("SubFilter: ETSI.CAdES.detached", output, StringComparison.Ordinal);
        Assert.Contains("Intact: yes", output, StringComparison.Ordinal);
        Assert.Contains("Trusted: not evaluated", output, StringComparison.Ordinal);
        Assert.Contains("Coverage: the whole file", output, StringComparison.Ordinal);
        Assert.Contains("Later changes: none", output, StringComparison.Ordinal);
        Assert.Contains("Verification complete: yes", output, StringComparison.Ordinal);
        Assert.Contains("Verification passed", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a trust root that holds the signer certificate makes the signature trusted.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_TrustRootIsSigner_ReportsTrusted()
    {
        // Arrange: a signed document and its self-signed certificate as the trust root
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("signed.pdf", CreateSignedDocument(out var certificate));
        var root = folder.Write("root.cer", certificate);

        // Act: verify with the trust root
        var (output, exitCode) = Run(folder, VerifyCommand.Run, path, "--trust", root);

        // Assert: trusted and passed
        Assert.Equal(0, exitCode);
        Assert.Contains("Trusted: yes", output, StringComparison.Ordinal);
        Assert.Contains("every signature is intact and trusted", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a PEM certificate file is accepted as a trust root.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_TrustRootIsPemFile_ReportsTrusted()
    {
        // Arrange: a signed document and its certificate as a PEM file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("signed.pdf", CreateSignedDocument(out var certificate));
        var root = folder.Write("root.pem", System.Text.Encoding.ASCII.GetBytes(ToPem(certificate)));

        // Act: verify with the PEM trust root
        var (output, exitCode) = Run(folder, VerifyCommand.Run, path, "--trust", root);

        // Assert: trusted and passed
        Assert.Equal(0, exitCode);
        Assert.Contains("Trusted: yes", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that every certificate of a PEM bundle is a trust root.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_TrustRootIsPemBundle_UsesEveryCertificate()
    {
        // Arrange: a signed document and a bundle that holds another certificate first and the signer second
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("signed.pdf", CreateSignedDocument(out var certificate));
        CreateSignedDocument(out var other, "CN=PdfKit Test Other Root");
        var bundle = folder.Write(
            "bundle.pem",
            System.Text.Encoding.ASCII.GetBytes(ToPem(other) + ToPem(certificate)));

        // Act: verify with the bundle
        var (output, exitCode) = Run(folder, VerifyCommand.Run, path, "--trust", bundle);

        // Assert: the second certificate of the bundle made the signature trusted
        Assert.True(exitCode == 0, $"verify exited with {exitCode}: {output}");
        Assert.Contains("Trusted: yes", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a PEM file without a certificate block is an error.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_PemFileWithoutCertificate_ThrowsInvalidDataException()
    {
        // Arrange: a document and a PEM file that announces a certificate but holds none that decodes
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));
        var broken = folder.Write(
            "broken.pem",
            "-----BEGIN CERTIFICATE-----\nAAAA\n-----END CERTIFICATE-----\n"u8.ToArray());

        // Act / Assert: the file is reported as not a certificate
        Assert.Throws<InvalidDataException>(() => Run(folder, VerifyCommand.Run, path, "--trust", broken));
    }

    /// <summary>
    ///     Encodes a DER certificate as a PEM block.
    /// </summary>
    /// <param name="der">The DER bytes.</param>
    /// <returns>The PEM text, ending with a line break.</returns>
    private static string ToPem(byte[] der) =>
        new string(System.Security.Cryptography.PemEncoding.Write("CERTIFICATE", der)) + "\n";

    /// <summary>
    ///     Test that a trust root that is another certificate leaves the signature untrusted and fails.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_TrustRootIsOtherCertificate_FailsNotTrusted()
    {
        // Arrange: a signed document and the certificate of another signed document as the trust root
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("signed.pdf", CreateSignedDocument(out _));
        CreateSignedDocument(out var otherCertificate, "CN=PdfKit Test Other Signer");
        var root = folder.Write("other.cer", otherCertificate);

        // Act: verify with the other root
        var (output, exitCode) = Run(folder, VerifyCommand.Run, path, "--trust", root);

        // Assert: intact but not trusted, so the exit code is 1
        Assert.Equal(1, exitCode);
        Assert.Contains("Intact: yes", output, StringComparison.Ordinal);
        Assert.Contains("Trusted: no", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a tampered document fails with exit code 1.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_TamperedDocument_FailsNotIntact()
    {
        // Arrange: a signed document with a changed header byte
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("tampered.pdf", Tamper(CreateSignedDocument(out _)));

        // Act: verify it
        var (output, exitCode) = Run(folder, VerifyCommand.Run, path);

        // Assert: not intact and exit code 1
        Assert.Equal(1, exitCode);
        Assert.Contains("Intact: no", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a document without signatures fails with exit code 1.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_UnsignedDocument_FailsNoSignatures()
    {
        // Arrange: a plain document
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));

        // Act: verify it
        var (output, exitCode) = Run(folder, VerifyCommand.Run, path);

        // Assert: no signatures, exit code 1
        Assert.Equal(1, exitCode);
        Assert.Contains("Signatures: 0", output, StringComparison.Ordinal);
    }

    /// <summary>
    ///     Test that a missing or invalid trust certificate is an error.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_BadTrustFile_ThrowsException()
    {
        // Arrange: a document, a missing certificate, and a file that is not a certificate
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("plain.pdf", CreateDocument(1));
        var notCertificate = folder.Write("bad.cer", "not a certificate"u8.ToArray());

        // Act / Assert: the missing file and the bad file are both reported
        Assert.Throws<FileNotFoundException>(() => Run(folder, VerifyCommand.Run, path, "--trust", folder.PathOf("missing.cer")));
        Assert.Throws<InvalidDataException>(() => Run(folder, VerifyCommand.Run, path, "--trust", notCertificate));
    }

    /// <summary>
    ///     Test that a file that is not a PDF is reported as a read failure.
    /// </summary>
    [Fact]
    public void VerifyCommand_Run_NotAPdf_ThrowsInvalidDataException()
    {
        // Arrange: a text file
        using var folder = ScratchDirectory.Create("pdfkit_test_");
        var path = folder.Write("text.pdf", "not a pdf"u8.ToArray());

        // Act / Assert: the file cannot be read
        Assert.Throws<InvalidDataException>(() => Run(folder, VerifyCommand.Run, path));
    }
}
