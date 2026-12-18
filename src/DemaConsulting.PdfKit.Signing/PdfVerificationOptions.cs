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
///         mode) is used as given on a copy that also holds the certificates embedded in the signature; the exception
///         is the chain of a time-stamping authority that falls back to this policy, which is judged at the time its
///         token certifies and for the time-stamping purpose (see <see cref="TimestampChainPolicy"/>).
///     </para>
///     <para>
///         Instances are immutable once initialized; the policies are cloned before use, so the options may be shared
///         between threads.
///     </para>
/// </remarks>
public sealed record PdfVerificationOptions
{
    /// <summary>
    ///     The value of <see cref="MaxInputSize"/>.
    /// </summary>
    private int _maxInputSize = 1_073_741_824;

    /// <summary>
    ///     The value of <see cref="MaxSignatureContentsSize"/>.
    /// </summary>
    private int _maxSignatureContentsSize = 1_048_576;

    /// <summary>
    ///     The value of <see cref="MaxRevisionsAnalyzed"/>.
    /// </summary>
    private int _maxRevisionsAnalyzed = 100;

    /// <summary>
    ///     The value of <see cref="MaxChangedObjects"/>.
    /// </summary>
    private int _maxChangedObjects = 10_000;

    /// <summary>
    ///     The value of <see cref="MaxSignatures"/>.
    /// </summary>
    private int _maxSignatures = 1000;

    /// <summary>
    ///     Gets the default options: no password, no trust evaluation, strict form-fill certification, and the default
    ///     limits.
    /// </summary>
    public static PdfVerificationOptions Default { get; } = new();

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
    /// <remarks>
    ///     A policy given here is used as given, including its verification time, which decides the time the authority's
    ///     chain is judged at. When it is null, <see cref="ChainPolicy"/> is used with its verification time replaced by
    ///     the time the token certifies (<see cref="PdfTimestampInfo.Time"/>), since a signature timestamp proves what
    ///     was true then. In both cases the chain is built for the time-stamping purpose (id-kp-timeStamping) unless the
    ///     policy names application policies of its own.
    /// </remarks>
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
    ///     Gets the largest number of bytes read from a stream by
    ///     <see cref="PdfSignatureVerifier.Verify(Stream, PdfVerificationOptions)"/>; 1 073 741 824 (1 GiB) by default.
    ///     Must be at least 1024.
    /// </summary>
    /// <remarks>
    ///     The stream is read into memory, so this bounds the memory a stream of unknown or hostile length can take. A
    ///     stream that is longer is refused with a <see cref="PdfFormatException"/>. It does not apply to a file passed
    ///     as memory, whose size the caller has already paid for.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1024.</exception>
    public int MaxInputSize
    {
        get => _maxInputSize;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1024);
            _maxInputSize = value;
        }
    }

    /// <summary>
    ///     Gets the largest signature contents accepted, in bytes; 1 048 576 by default. Must be at least 1024.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1024.</exception>
    public int MaxSignatureContentsSize
    {
        get => _maxSignatureContentsSize;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1024);
            _maxSignatureContentsSize = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of later revisions analyzed per signature; 100 by default. Must be at least 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxRevisionsAnalyzed
    {
        get => _maxRevisionsAnalyzed;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxRevisionsAnalyzed = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of objects compared per revision; 10 000 by default. Must be at least 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxChangedObjects
    {
        get => _maxChangedObjects;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxChangedObjects = value;
        }
    }

    /// <summary>
    ///     Gets the largest number of signatures verified; 1000 by default. Must be at least 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when set below 1.</exception>
    public int MaxSignatures
    {
        get => _maxSignatures;
        init
        {
            ArgumentOutOfRangeException.ThrowIfLessThan(value, 1);
            _maxSignatures = value;
        }
    }
}
