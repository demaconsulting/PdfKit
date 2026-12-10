using System.Security.Cryptography.X509Certificates;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     The choices for signature verification: the password of an encrypted document, the trust policy, and the
///     limits that keep hostile documents bounded.
/// </summary>
/// <remarks>
///     <para>
///         Trust is never implied: without <see cref="ChainPolicy"/> no certificate chain is evaluated and
///         <see cref="PdfSignatureInfo.IsTrusted"/> is false. To trust a private root, pass a policy with
///         <see cref="X509ChainTrustMode.CustomRootTrust"/> and the root in its custom trust store; to trust the system
///         roots, pass a policy with the system trust mode. The policy (including its verification time and revocation
///         mode) is used as given on a copy that also holds the certificates embedded in the signature.
///     </para>
///     <para>
///         Instances are immutable once initialized; the policies are cloned before use, so the options may be shared
///         between threads.
///     </para>
/// </remarks>
public sealed class PdfVerificationOptions
{
    /// <summary>
    ///     Gets the user or owner password of an encrypted document, or null (the default) for none.
    /// </summary>
    public string? Password { get; init; }

    /// <summary>
    ///     Gets the chain policy for signer certificates, or null (the default) for no trust evaluation.
    /// </summary>
    public X509ChainPolicy? ChainPolicy { get; init; }

    /// <summary>
    ///     Gets the chain policy for time-stamping authority certificates, or null (the default) to use
    ///     <see cref="ChainPolicy"/>.
    /// </summary>
    public X509ChainPolicy? TimestampChainPolicy { get; init; }

    /// <summary>
    ///     Gets a value indicating whether the revisions after each signature are analyzed and classified;
    ///     <see langword="true"/> by default.
    /// </summary>
    /// <remarks>
    ///     Turning the analysis off saves work but leaves later revisions without a verdict:
    ///     <see cref="PdfSignatureInfo.IsIntact"/> then covers the signed revision and the signature's own dictionary
    ///     and field only. The binding of each signature to its signed revision, and the descriptive entries read from
    ///     that revision, do not depend on this option.
    /// </remarks>
    public bool AnalyzeChanges { get; init; } = true;

    /// <summary>
    ///     Gets a value indicating whether creating new signature fields (new widget annotations) after a certification
    ///     that permits form filling and signing (<see cref="PdfCertificationLevel.FormFilling"/>, DocMDP
    ///     <c>/P 2</c>) is accepted; <see langword="false"/> by default.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         By default the verifier is strict, like Acrobat and pyHanko: under <c>/P 2</c> only filling existing form
    ///         fields and signing existing signature fields are permitted, and a later revision that creates a new
    ///         signature field is a disallowed change. Set this option for the lenient reading, which treats creating
    ///         a signature field as part of signing. Levels 1 and 3 are not affected: level 3 permits annotations
    ///         (which include widgets) and level 1 permits no signature changes at all.
    ///     </para>
    /// </remarks>
    public bool AllowNewSignatureFieldsUnderFormFillCertification { get; init; }

    /// <summary>
    ///     Gets the largest signature contents accepted, in bytes; 1 048 576 by default. Must be at least 1024.
    /// </summary>
    public int MaxSignatureContentsSize { get; init; } = 1_048_576;

    /// <summary>
    ///     Gets the largest number of later revisions analyzed per signature; 100 by default. Must be at least 1.
    /// </summary>
    public int MaxRevisionsAnalyzed { get; init; } = 100;

    /// <summary>
    ///     Gets the largest number of objects compared per revision; 10 000 by default. Must be at least 1.
    /// </summary>
    public int MaxChangedObjects { get; init; } = 10_000;

    /// <summary>
    ///     Gets the largest number of signatures verified; 1000 by default. Must be at least 1.
    /// </summary>
    public int MaxSignatures { get; init; } = 1000;

    /// <summary>
    ///     Checks that the limits are usable.
    /// </summary>
    /// <exception cref="ArgumentException">Thrown when a limit is below its minimum.</exception>
    internal void Validate()
    {
        if (MaxSignatureContentsSize < 1024 || MaxRevisionsAnalyzed < 1 || MaxChangedObjects < 1 || MaxSignatures < 1)
        {
            throw new ArgumentException("The verification limits are below their minimums.");
        }
    }
}
