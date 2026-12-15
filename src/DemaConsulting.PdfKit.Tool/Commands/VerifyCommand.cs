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

using System.Security.Cryptography.X509Certificates;
using DemaConsulting.FileScope;
using DemaConsulting.PdfKit.Signing;
using DemaConsulting.PdfKit.Tool.Cli;

namespace DemaConsulting.PdfKit.Tool.Commands;

/// <summary>
///     The <c>verify</c> command: verifies the signatures and timestamps of a PDF file.
/// </summary>
/// <remarks>
///     <para>
///         The command prints one block per signature or document timestamp (field, signer, time, SubFilter, whether
///         it is intact, whether it is trusted, which revision it covers, and how later changes are classified) and
///         the document-level completeness. The verdict is reported through <see cref="Context.WriteError"/> when
///         it fails, which sets exit code 1: the file has no signature, the verification was not complete, a signature
///         is not intact, or, when <c>--trust</c> certificates are given, a signature is not trusted.
///     </para>
///     <para>
///         Each <c>--trust</c> file is a certificate that is accepted as a trust root; with at least one, the
///         certificate chain of every signer is built against exactly these roots, without revocation checking.
///         Without <c>--trust</c> no trust is evaluated and the report says so.
///     </para>
/// </remarks>
internal static class VerifyCommand
{
    /// <summary>
    ///     The name of the command as the user types it.
    /// </summary>
    public const string Name = "verify";

    /// <summary>
    ///     The options of the command that take a value.
    /// </summary>
    private static readonly string[] ValueOptions = ["--trust", "--password"];

    /// <summary>
    ///     Runs the command.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="args">The arguments that follow the command name.</param>
    /// <exception cref="ArgumentException">Thrown when the arguments are invalid.</exception>
    /// <exception cref="InvalidDataException">
    ///     Thrown when the file cannot be read as a PDF document or a trust certificate cannot be loaded.
    /// </exception>
    public static void Run(Context context, IReadOnlyList<string> args)
    {
        ArgumentNullException.ThrowIfNull(context);
        var reader = ArgumentReader.Parse(Name, args, ValueOptions, []);
        var path = reader.RequireSingleInput(Name);
        var trustFiles = reader.GetValues("--trust");

        var bytes = PdfFile.ReadAllBytes(context.Files, path);
        var policy = trustFiles.Count > 0 ? CreatePolicy(context.Files, trustFiles) : null;
        PdfSignatureVerification verification;
        try
        {
            verification = PdfSignatureVerifier.Verify(
                bytes,
                new PdfVerificationOptions { Password = reader.GetValue("--password"), ChainPolicy = policy });
        }
        catch (PdfException ex)
        {
            throw PdfFile.ReadFailure(ex, path);
        }

        context.WriteLine($"File: {path}");
        context.WriteLine($"Revisions: {verification.RevisionCount}");
        context.WriteLine($"Signatures: {verification.Signatures.Count}");
        for (var index = 0; index < verification.Signatures.Count; index++)
        {
            WriteSignature(context, index + 1, verification, verification.Signatures[index], policy != null);
        }

        context.WriteLine($"Verification complete: {(verification.IsComplete ? "yes" : "no")}");
        foreach (var issue in verification.Issues)
        {
            context.WriteLine($"Issue: {issue.Message} ({issue.Code})");
        }

        ReportVerdict(context, verification, policy != null);
    }

    /// <summary>
    ///     Writes the verdict, setting the failure exit code when the verification did not pass.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="verification">The verification result.</param>
    /// <param name="trustEvaluated">Whether trust roots were given.</param>
    private static void ReportVerdict(Context context, PdfSignatureVerification verification, bool trustEvaluated)
    {
        string? failure = null;
        if (verification.Signatures.Count == 0)
        {
            failure = "the document has no signatures";
        }
        else if (!verification.IsComplete)
        {
            failure = "the verification was not complete";
        }
        else if (verification.Signatures.Any(signature => !signature.IsIntact))
        {
            failure = "a signature is not intact";
        }
        else if (trustEvaluated && verification.Signatures.Any(signature => !signature.IsTrusted))
        {
            failure = "a signature is not trusted";
        }

        if (failure == null)
        {
            context.WriteLine(trustEvaluated
                ? "Verification passed: every signature is intact and trusted."
                : "Verification passed: every signature is intact (trust was not evaluated).");
        }
        else
        {
            context.WriteError($"Verification failed: {failure}.");
        }
    }

    /// <summary>
    ///     Creates the chain policy that trusts exactly the given certificates.
    /// </summary>
    /// <param name="files">The file scope that reads the certificate files.</param>
    /// <param name="trustFiles">The paths of the certificate files.</param>
    /// <returns>The policy, without revocation checking.</returns>
    /// <exception cref="InvalidDataException">Thrown when a file is missing or is not a certificate.</exception>
    private static X509ChainPolicy CreatePolicy(Scope files, IReadOnlyList<string> trustFiles)
    {
        var policy = new X509ChainPolicy
        {
            TrustMode = X509ChainTrustMode.CustomRootTrust,
            RevocationMode = X509RevocationMode.NoCheck
        };
        foreach (var file in trustFiles)
        {
            foreach (var certificate in LoadCertificates(files, file))
            {
                policy.CustomTrustStore.Add(certificate);
            }
        }

        return policy;
    }

    /// <summary>
    ///     Loads the certificates of a certificate file: one DER certificate, or every certificate of a PEM file.
    /// </summary>
    /// <param name="files">The file scope that reads the file.</param>
    /// <param name="file">The path of the file.</param>
    /// <returns>The certificates; at least one.</returns>
    /// <remarks>
    ///     A file is PEM when its text contains a <c>-----BEGIN CERTIFICATE-----</c> line; all such blocks are loaded
    ///     (a bundle holds several roots). Any other file is read as one DER certificate.
    /// </remarks>
    /// <exception cref="InvalidDataException">Thrown when the file is missing or is not a certificate.</exception>
    private static List<X509Certificate2> LoadCertificates(Scope files, string file)
    {
        var bytes = PdfFile.ReadAllBytes(files, file);
        try
        {
            if (System.Text.Encoding.ASCII.GetString(bytes).Contains("-----BEGIN CERTIFICATE-----", StringComparison.Ordinal))
            {
                var collection = new X509Certificate2Collection();
                collection.ImportFromPem(System.Text.Encoding.ASCII.GetString(bytes));
                if (collection.Count == 0)
                {
                    throw new InvalidDataException($"Cannot read the trust certificate '{file}': the PEM file holds no certificate");
                }

                return [.. collection];
            }

            return [X509CertificateLoader.LoadCertificate(bytes)];
        }
        catch (System.Security.Cryptography.CryptographicException ex)
        {
            throw new InvalidDataException($"Cannot read the trust certificate '{file}': {ex.Message}", ex);
        }
    }

    /// <summary>
    ///     Writes the report block of one signature or document timestamp.
    /// </summary>
    /// <param name="context">The context for output.</param>
    /// <param name="number">The one-based number of the signature.</param>
    /// <param name="verification">The verification result, for the revision count.</param>
    /// <param name="signature">The signature.</param>
    /// <param name="trustEvaluated">Whether trust roots were given.</param>
    private static void WriteSignature(
        Context context,
        int number,
        PdfSignatureVerification verification,
        PdfSignatureInfo signature,
        bool trustEvaluated)
    {
        var signer = signature.SignerCertificate?.Subject ?? signature.Name ?? "(unknown)";
        var time = signature.SigningTime ?? signature.CmsSigningTime ?? signature.Timestamp?.Time;
        var timeText = time is { } value ? PdfFile.FormatDate(value) : "(not recorded)";
        var chainResult = signature.IsTrusted ? "yes" : "no";
        context.WriteLine($"Signature {number}: field '{signature.FieldName}' ({signature.Kind})");
        context.WriteLine($"  Signer: {signer}");
        context.WriteLine($"  Time: {timeText}");
        context.WriteLine($"  SubFilter: {signature.SubFilter ?? "(none)"}");
        context.WriteLine($"  Intact: {(signature.IsIntact ? "yes" : "no")}");
        context.WriteLine($"  Trusted: {(trustEvaluated ? chainResult : "not evaluated")}");
        context.WriteLine($"  Coverage: {DescribeCoverage(signature, verification.RevisionCount)}");
        var permitted = signature.AreChangesPermitted ? "permitted" : "not permitted";
        context.WriteLine(signature.Modifications == PdfModificationLevel.None
            ? "  Later changes: none"
            : $"  Later changes: {signature.Modifications} ({permitted})");
        if (signature.Timestamp != null)
        {
            var stamp = signature.Timestamp;
            var stamped = stamp.Time is { } stampTime ? PdfFile.FormatDate(stampTime) : "(no time)";
            context.WriteLine($"  Timestamp: {stamped}, valid: {(stamp.IsValid ? "yes" : "no")}");
        }

        foreach (var issue in signature.Issues)
        {
            context.WriteLine($"  Issue: {issue.Message} ({issue.Code})");
        }
    }

    /// <summary>
    ///     Describes which part of the file a signature covers.
    /// </summary>
    /// <param name="signature">The signature.</param>
    /// <param name="revisionCount">The number of revisions of the file.</param>
    /// <returns>The description.</returns>
    private static string DescribeCoverage(PdfSignatureInfo signature, int revisionCount)
    {
        if (signature.CoversWholeFile)
        {
            return "the whole file";
        }

        return signature.CoveredRevisionIndex is { } revision
            ? $"revision {revision + 1} of {revisionCount}"
            : "a byte range that does not end at a revision";
    }
}
