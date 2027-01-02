using System.Security.Cryptography.X509Certificates;
using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Signing;

/// <summary>
///     Signs PDF documents and adds document timestamps by incremental update, so that the signed bytes and every
///     earlier signature stay intact.
/// </summary>
/// <remarks>
///     <para>
///         Each operation appends one incremental update (ISO 32000-2 §7.5.6) holding the signature field and widget,
///         the signature (or document timestamp) dictionary, and the form changes, then signs it: the update is saved
///         with a zero-filled <c>/Contents</c> placeholder and a placeholder <c>/ByteRange</c>, the byte range is
///         written around the placeholder, the covered bytes are digested, the CMS signature (or RFC 3161 token) is
///         produced, and it is written into the placeholder. Several signers sign the same document one after another
///         by signing the output of the previous signer; each signature covers the revision it was added in. To chain
///         signers in memory, sign a <see cref="PdfDocument"/> into a <see cref="MemoryStream"/> and pass its
///         <c>ToArray()</c> bytes to the next call (the byte-array overload), as the second example does with a file.
///     </para>
///     <para>
///         The document is never changed: a document opened from a file is first saved as is (its pending edits, if
///         any, become their own update before the signature's), and a created document is saved in full first. The
///         finished file is written to the output only after it is complete, so nothing is written on failure. The
///         space reserved for the signature is estimated from the certificates, key, and timestamp reservation; when
///         the real signature is larger, the update is built once more with the required size, calling the signer
///         (and the authority) a second time.
///     </para>
///     <para>
///         Encrypted documents cannot be signed, because incremental updates of encrypted documents are not supported, and repaired documents
///         cannot be updated incrementally. A certification signature must be the first signature, and no approval
///         signature can be added to a document certified with <see cref="PdfCertificationLevel.NoChanges"/>.
///     </para>
///     <para>
///         The methods are stateless and safe to call concurrently for different documents; a
///         <see cref="PdfDocument"/> itself is not thread-safe and must not be used by another thread during a call.
///     </para>
/// </remarks>
/// <example>
///     Sign a file with a visible PAdES signature (the default CAdES encoding) that carries an RFC 3161 signature
///     timestamp, and read what was written from the result:
///     <code language="csharp">
///     using System.Security.Cryptography.X509Certificates;
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Signing;
///
///     // signer.pfx holds the signer certificate and its private key
///     using var certificate = X509CertificateLoader.LoadPkcs12FromFile("signer.pfx", "pfx-password");
///     var signer = new PdfCertificateSigner(certificate);
///
///     // The RFC 3161 authority is reached over HTTP with a client you own (headers, proxy, timeout)
///     using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
///     var timestampClient = new PdfHttpTimestampClient(new Uri("https://tsa.example.com/rfc3161"), http);
///
///     var options = new PdfSignatureOptions
///     {
///         Reason = "Approved",
///         Location = "Ottawa",
///         TimestampClient = timestampClient, // PAdES B-T: the default CAdES signature plus a signature timestamp
///         Appearance = new PdfSignatureAppearance
///         {
///             // Points on the first page, origin at the lower left: 228 wide and 60 high at the bottom left
///             Rectangle = new PdfRectangle(72, 72, 300, 132),
///         },
///     };
///
///     using var document = PdfDocument.Open("contract.pdf");
///     await using var output = File.Create("contract-signed.pdf");
///     PdfSigningResult result = await PdfDocumentSigner.SignAsync(document, output, signer, options);
///
///     Console.WriteLine($"{result.FieldName}: {result.Length} bytes, signed {result.SigningTime:u}");
///     Console.WriteLine($"Authority time: {result.TimestampTime:u}");
///     Console.WriteLine($"Signature uses {result.SignatureSize} of {result.ContentsSize} reserved bytes");
///     </code>
/// </example>
/// <example>
///     Certify a document for a two-step approval: the author adds an empty signature field and certifies with
///     <c>FormFilling</c>, a second signer fills the prepared field by name, and both signatures are verified:
///     <code language="csharp">
///     using System.Security.Cryptography.X509Certificates;
///     using DemaConsulting.PdfKit;
///     using DemaConsulting.PdfKit.Signing;
///
///     using var authorCertificate = X509CertificateLoader.LoadPkcs12FromFile("author.pfx", "pfx-password");
///     using var approverCertificate = X509CertificateLoader.LoadPkcs12FromFile("approver.pfx", "pfx-password");
///
///     // Step 1: the author adds the empty field the approver will sign, then certifies the document. The field has to
///     // exist before the certification: creating a signature field afterwards is a disallowed change under FormFilling
///     using (var document = PdfDocument.Open("contract.pdf"))
///     {
///         PdfDocumentSigner.AddEmptySignatureField(
///             document, "ApproverSignature", pageIndex: 0, rectangle: new PdfRectangle(320, 72, 548, 132));
///
///         await using var output = File.Create("contract-certified.pdf");
///         await PdfDocumentSigner.SignAsync(
///             document,
///             output,
///             new PdfCertificateSigner(authorCertificate),
///             new PdfSignatureOptions
///             {
///                 FieldName = "AuthorSignature",
///                 Certification = PdfCertificationLevel.FormFilling, // later signing and form filling stay permitted
///                 Reason = "Author",
///             });
///     }
///
///     // Step 2: the approver signs the prepared field by its name; a visible signature is drawn into the rectangle
///     // of the field itself, so the appearance has no rectangle of its own
///     var approved = await PdfDocumentSigner.SignAsync(
///         await File.ReadAllBytesAsync("contract-certified.pdf"),
///         new PdfCertificateSigner(approverCertificate),
///         new PdfSignatureOptions
///         {
///             FieldName = "ApproverSignature",
///             Reason = "Approved",
///             Appearance = new PdfSignatureAppearance(),
///         });
///     await File.WriteAllBytesAsync("contract-approved.pdf", approved);
///
///     // Step 3: with the default (strict) options both signatures are intact: the approval is a permitted later change
///     // of the certification, which still covers an earlier revision
///     var verification = PdfSignatureVerifier.Verify(approved);
///     foreach (var signature in verification.Signatures)
///     {
///         Console.WriteLine(
///             $"{signature.FieldName} ({signature.Kind}): intact {signature.IsIntact}, whole file {signature.CoversWholeFile}");
///     }
///     </code>
/// </example>
/// <example>
///     Add a document timestamp, which proves the whole file (signatures included) existed at the authority's time:
///     <code language="csharp">
///     using DemaConsulting.PdfKit.Signing;
///
///     // A document timestamp proves the whole file, signatures included, existed at the authority's time;
///     // earlier signatures stay intact because it is a permitted later change at every certification level
///     using var http = new HttpClient();
///     var authority = new PdfHttpTimestampClient(new Uri("https://tsa.example.com/rfc3161"), http);
///
///     var timestamped = await PdfDocumentSigner.AddDocumentTimestampAsync(
///         await File.ReadAllBytesAsync("contract-signed.pdf"), authority);
///     await File.WriteAllBytesAsync("contract-timestamped.pdf", timestamped);
///     </code>
/// </example>
public static class PdfDocumentSigner
{
    /// <summary>
    ///     The bytes added to an estimate or a measured size before it is rounded.
    /// </summary>
    private const int Margin = 512;

    /// <summary>
    ///     The granularity of reservations, in bytes.
    /// </summary>
    private const int Granularity = 1024;

    /// <summary>
    ///     Signs a document and writes the signed file to a stream.
    /// </summary>
    /// <param name="document">The document to sign; not changed. Must not be encrypted or repaired.</param>
    /// <param name="output">The writable stream that receives the complete signed file; left open. A seekable stream is truncated to the end of the file.</param>
    /// <param name="signer">The signer; must not be null.</param>
    /// <param name="options">The signature options; null for the defaults.</param>
    /// <param name="cancellationToken">Cancels the operation, including the signer and timestamp calls.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/>, <paramref name="output"/>, or <paramref name="signer"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the stream is not writable, the options are invalid, the signer has no certificate, a new field
    ///     name is invalid, or an appearance rectangle is missing for a new visible field or given for an existing one.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the page index is outside the document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document is encrypted.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the document was repaired.</exception>
    /// <exception cref="PdfSigningException">
    ///     Thrown when the document's permissions forbid the signature, the field cannot be used, the appearance text
    ///     cannot be shown, the reserved space is too small, or the signer or authority fails or returns an unusable
    ///     value (the cause is the inner exception). A failure of the time-stamping authority, including a timeout that
    ///     the caller did not request, is the derived <see cref="PdfTimestampException"/>.
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when an object of the document cannot be read.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    /// <exception cref="IOException">Thrown when writing to the stream fails.</exception>
    public static async Task<PdfSigningResult> SignAsync(
        PdfDocument document,
        Stream output,
        IPdfSigner signer,
        PdfSignatureOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        CheckOutput(output);
        var (file, result) = await SignCoreAsync(Snapshot(document), signer, options, cancellationToken).ConfigureAwait(false);
        await WriteOutputAsync(output, file, cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <summary>
    ///     Signs a PDF file held in memory and returns the signed file.
    /// </summary>
    /// <param name="pdf">The PDF file; not changed. Must not be encrypted or need repair.</param>
    /// <param name="signer">The signer; must not be null.</param>
    /// <param name="options">The signature options; null for the defaults.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The signed file: the original bytes followed by the signature's incremental update.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="signer"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown as described for the document overload.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the page index is outside the document.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data is not a readable PDF file.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the file is encrypted with a user password.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the file is encrypted.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the file needs repair.</exception>
    /// <exception cref="PdfSigningException">Thrown as described for the document overload.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    public static async Task<byte[]> SignAsync(
        ReadOnlyMemory<byte> pdf,
        IPdfSigner signer,
        PdfSignatureOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var (file, _) = await SignCoreAsync(pdf.ToArray(), signer, options, cancellationToken).ConfigureAwait(false);
        return file;
    }

    /// <summary>
    ///     Adds a document timestamp to a document and writes the timestamped file to a stream.
    /// </summary>
    /// <param name="document">The document; not changed. Must not be encrypted or repaired.</param>
    /// <param name="output">The writable stream that receives the complete file; left open. A seekable stream is truncated to the end of the file.</param>
    /// <param name="client">The time-stamping authority; must not be null.</param>
    /// <param name="options">The timestamp options; null for the defaults.</param>
    /// <param name="cancellationToken">Cancels the operation, including the timestamp request.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/>, <paramref name="output"/>, or <paramref name="client"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the stream is not writable or the options or field name are invalid.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document is encrypted.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the document was repaired.</exception>
    /// <exception cref="PdfSigningException">
    ///     Thrown when the field cannot be used or the reserved space is too small.
    /// </exception>
    /// <exception cref="PdfTimestampException">
    ///     Thrown (it is a <see cref="PdfSigningException"/>) when the authority fails, times out while the caller did
    ///     not cancel, or returns an unusable token; see <see cref="PdfTimestampException.Kind"/>.
    /// </exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    /// <exception cref="IOException">Thrown when writing to the stream fails.</exception>
    public static async Task<PdfSigningResult> AddDocumentTimestampAsync(
        PdfDocument document,
        Stream output,
        IPdfTimestampClient client,
        PdfDocumentTimestampOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(document);
        CheckOutput(output);
        var (file, result) = await TimestampCoreAsync(Snapshot(document), client, options, cancellationToken).ConfigureAwait(false);
        await WriteOutputAsync(output, file, cancellationToken).ConfigureAwait(false);
        return result;
    }

    /// <summary>
    ///     Adds a document timestamp to a PDF file held in memory and returns the timestamped file.
    /// </summary>
    /// <param name="pdf">The PDF file; not changed.</param>
    /// <param name="client">The time-stamping authority; must not be null.</param>
    /// <param name="options">The timestamp options; null for the defaults.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The timestamped file.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="client"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the options or field name are invalid.</exception>
    /// <exception cref="PdfFormatException">Thrown when the data is not a readable PDF file.</exception>
    /// <exception cref="PdfPasswordException">Thrown when the file is encrypted with a user password.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the file is encrypted.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the file needs repair.</exception>
    /// <exception cref="PdfSigningException">Thrown as described for the document overload.</exception>
    /// <exception cref="OperationCanceledException">Thrown when <paramref name="cancellationToken"/> is canceled.</exception>
    public static async Task<byte[]> AddDocumentTimestampAsync(
        ReadOnlyMemory<byte> pdf,
        IPdfTimestampClient client,
        PdfDocumentTimestampOptions? options = null,
        CancellationToken cancellationToken = default)
    {
        var (file, _) = await TimestampCoreAsync(pdf.ToArray(), client, options, cancellationToken).ConfigureAwait(false);
        return file;
    }

    /// <summary>
    ///     Adds an empty signature field to a document, so that a later signer can sign it by naming it in
    ///     <see cref="PdfSignatureOptions.FieldName"/>.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A multi-step approval workflow certifies the document with <see cref="PdfCertificationLevel.FormFilling"/>
    ///         (DocMDP <c>/P 2</c>) and lets later signers sign existing signature fields. Creating a signature field
    ///         after such a certification is a disallowed change (the verifier is strict about it, like Acrobat), so
    ///         every field the later signers need must be in the document before it is certified. Call this method
    ///         for each of them, then sign (or save): a document opened from a file keeps the new fields as pending
    ///         edits, which <see cref="SignAsync(PdfDocument, Stream, IPdfSigner, PdfSignatureOptions?, CancellationToken)"/>
    ///         saves as their own revision before the certifying signature's, and a created document is saved in
    ///         full. To keep the fields without signing, save the document with <see cref="PdfDocument.Save(Stream, PdfSaveOptions?)"/>
    ///         (full, or <see cref="PdfSaveMode.Incremental"/> for a document opened from a file) as usual.
    ///     </para>
    ///     <para>
    ///         The field is one merged field and widget annotation (<c>/FT /Sig</c>) without a value and without an
    ///         appearance, so viewers show it as a place to sign; signing it later draws the appearance of
    ///         <see cref="PdfSignatureOptions.Appearance"/> into the field's own rectangle. A field lock
    ///         (<paramref name="fieldLock"/>) is recorded in the field's <c>/Lock</c> dictionary and is applied by
    ///         whoever signs the field. The document is edited in memory only: nothing is signed or saved, and the
    ///         edit is lost if the document is not saved.
    ///     </para>
    ///     <para>
    ///         As a guard, the method refuses a document that already names a certification signature with a level
    ///         below <see cref="PdfCertificationLevel.FormFillingAndAnnotations"/> in its catalog, because the new
    ///         widget would break that certification; the verifier remains the authority on what a signed file permits.
    ///         The method is not thread-safe for the document: do not use the document on another thread during the call.
    ///     </para>
    /// </remarks>
    /// <param name="document">The document to add the field to; edited in place. Must not be encrypted.</param>
    /// <param name="fieldName">
    ///     The name of the new field. Must be non-empty, must not contain a period (a new field is always a top-level
    ///     field), and must not be the name of an existing field or the parent of existing fields.
    /// </param>
    /// <param name="pageIndex">The zero-based index of the page that holds the field's widget; 0 by default.</param>
    /// <param name="rectangle">
    ///     The area of the widget in page space (default user space, origin at the lower left), at least one point
    ///     wide and high, or <see langword="null"/> (the default) for an invisible field, which has an empty
    ///     rectangle and cannot show a visible appearance when signed.
    /// </param>
    /// <param name="fieldLock">
    ///     The lock recorded on the field (FieldMDP, applied by the signature that fills it), or <see langword="null"/>
    ///     (the default) for none.
    /// </param>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="document"/> or <paramref name="fieldName"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the name is empty or contains a period, the rectangle is smaller than one point wide or high,
    ///     or the field lock is invalid.
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the page index is outside the document.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document is encrypted.</exception>
    /// <exception cref="PdfSigningException">
    ///     Thrown when a field of that name exists or the name is used by a field hierarchy, or the document is
    ///     certified at a level that does not permit new signature fields.
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when an object of the document cannot be read.</exception>
    public static void AddEmptySignatureField(
        PdfDocument document,
        string fieldName,
        int pageIndex = 0,
        PdfRectangle? rectangle = null,
        PdfFieldLock? fieldLock = null)
    {
        // Validate before any edit, so a refused call changes nothing
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(fieldName);
        if (document.IsEncrypted)
        {
            throw new PdfUnsupportedFeatureException(
                "Adding signature fields to encrypted documents is not supported, because incremental updates of encrypted documents are not supported.")
            {
                Code = PdfErrorCodes.EncryptionUnsupportedWrite,
            };
        }

        fieldLock?.Validate(nameof(fieldLock));
        if (rectangle is { } area && (Math.Abs(area.Width) < 1 || Math.Abs(area.Height) < 1))
        {
            throw new ArgumentException("The field rectangle must be at least one point wide and high.", nameof(rectangle));
        }

        // A certification below level 3 forbids new signature widgets afterwards
        if (SignatureFieldReader.GetDocMdpSignature(document, out _) is { } docMdp &&
            (SignatureFieldReader.GetCertificationLevel(document, docMdp) ?? PdfCertificationLevel.FormFilling) !=
            PdfCertificationLevel.FormFillingAndAnnotations)
        {
            throw new PdfSigningException(
                "The document is certified at a level that does not permit new signature fields; add the field before certifying.");
        }

        var fields = SignatureFieldReader.ReadFields(document, out _);
        SignatureFieldBuilder.AddEmpty(document, fields, fieldName, pageIndex, rectangle, fieldLock);
    }

    /// <summary>
    ///     Signs file bytes.
    /// </summary>
    /// <param name="original">The file to sign.</param>
    /// <param name="signer">The signer.</param>
    /// <param name="options">The options, or null.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The signed file and the result.</returns>
    private static Task<(byte[] File, PdfSigningResult Result)> SignCoreAsync(
        byte[] original,
        IPdfSigner signer,
        PdfSignatureOptions? options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(signer);
        options ??= PdfSignatureOptions.Default;
        options.Validate();
        var certificate = signer.Certificate ?? throw new ArgumentException("The signer has no certificate.", nameof(signer));
        if (signer.CertificateChain is null || !Enum.IsDefined(signer.SignatureAlgorithm))
        {
            throw new ArgumentException("The signer has no certificate chain list or an undefined algorithm.", nameof(signer));
        }

        // The signing time has the resolution of a PDF date
        var now = options.SigningTime ?? DateTimeOffset.UtcNow;
        var signingTime = new DateTimeOffset(now.Ticks - (now.Ticks % TimeSpan.TicksPerSecond), now.Offset);
        var signerName = options.SignerName ?? certificate.GetNameInfo(X509NameType.SimpleName, false);
        var estimate = CmsSignatureBuilder.EstimateSize(signer, options.DigestAlgorithm, options.TimestampClient?.EstimatedTokenSize ?? 0);

        return RunAsync(
            original,
            options.ContentsSize,
            estimate,
            options.DigestAlgorithm,
            document => PrepareSignature(original, document, options, certificate, signerName, signingTime),
            async (digest, token) =>
            {
                var cms = await ProduceAsync(
                    () => CmsSignatureBuilder.BuildAsync(
                        signer,
                        options.DigestAlgorithm,
                        digest,
                        options.SubFilter == PdfSubFilter.Pkcs7Detached ? signingTime : null,
                        options.TimestampClient,
                        token),
                    token).ConfigureAwait(false);
                return (cms.Encoded, signingTime, cms.TimestampTime);
            },
            cancellationToken);
    }

    /// <summary>
    ///     Adds a document timestamp to file bytes.
    /// </summary>
    /// <param name="original">The file.</param>
    /// <param name="client">The authority.</param>
    /// <param name="options">The options, or null.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The timestamped file and the result.</returns>
    private static Task<(byte[] File, PdfSigningResult Result)> TimestampCoreAsync(
        byte[] original,
        IPdfTimestampClient client,
        PdfDocumentTimestampOptions? options,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(client);
        options ??= PdfDocumentTimestampOptions.Default;
        var algorithm = options.DigestAlgorithm;

        return RunAsync(
            original,
            options.ContentsSize,
            client.EstimatedTokenSize,
            algorithm,
            document => PrepareTimestamp(document, options),
            async (digest, token) =>
            {
                // The token's imprint must be the digest of the covered bytes, and it must verify; every failure of the
                // authority is a PdfTimestampException
                var check = await CmsSignatureBuilder
                    .RequestTimestampAsync(client, digest, algorithm, "the document", token)
                    .ConfigureAwait(false);
                return (check.Encoded, check.Time!.Value, check.Time);
            },
            cancellationToken);
    }

    /// <summary>
    ///     Builds, patches, and signs the update, building it once more with a larger reservation when needed.
    /// </summary>
    /// <param name="original">The file to update.</param>
    /// <param name="explicitSize">The caller's reservation, or null to use the estimate.</param>
    /// <param name="estimate">The estimated size of the signature contents.</param>
    /// <param name="algorithm">The digest algorithm of the covered bytes.</param>
    /// <param name="prepare">Adds the signature objects to a fresh document and returns its placeholders.</param>
    /// <param name="produce">Produces the signature contents for the digest of the covered bytes.</param>
    /// <param name="cancellationToken">Cancels the operation.</param>
    /// <returns>The finished file and the result.</returns>
    private static async Task<(byte[] File, PdfSigningResult Result)> RunAsync(
        byte[] original,
        int? explicitSize,
        int estimate,
        PdfDigestAlgorithm algorithm,
        Func<PdfDocument, PreparedSignature> prepare,
        Func<byte[], CancellationToken, Task<(byte[] Value, DateTimeOffset SigningTime, DateTimeOffset? TimestampTime)>> produce,
        CancellationToken cancellationToken)
    {
        var size = explicitSize ?? Reserve(estimate + (estimate / 10));
        var retried = false;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();

            // A fresh document for each attempt, so a retry starts from the unchanged file
            byte[] file;
            PdfByteRange contentsRange;
            long[] byteRange;
            string fieldName;
            using (var document = OpenForUpdate(original))
            {
                var prepared = prepare(document);
                (file, contentsRange, byteRange) = SaveWithPlaceholders(document, prepared, size);
                fieldName = prepared.FieldName;
            }

            // Sign the covered bytes; use the result when it fits the reservation
            var digest = SignatureByteRange.Digest(file, byteRange, algorithm.ToHashAlgorithmName());
            var (value, signingTime, timestampTime) = await produce(digest, cancellationToken).ConfigureAwait(false);
            var capacity = SignatureByteRange.Capacity(contentsRange);
            if (value.Length <= capacity)
            {
                SignatureByteRange.WriteContents(file, contentsRange, value);
                return (file, new PdfSigningResult(fieldName, byteRange, capacity, value.Length, file.LongLength, signingTime, timestampTime));
            }

            // An explicit reservation, or a second attempt, that is too small is an error
            if (explicitSize is not null || retried || value.Length > PdfSignatureOptions.MaxContentsSize)
            {
                throw new PdfSigningException(
                    $"The signature needs {value.Length} bytes but only {capacity} bytes were reserved; reserve at least {Reserve(value.Length)} bytes.");
            }

            size = Reserve(value.Length);
            retried = true;
        }
    }

    /// <summary>
    ///     Saves the update with the placeholders and writes the byte range.
    /// </summary>
    /// <param name="document">The document holding the signature objects.</param>
    /// <param name="prepared">The placeholders.</param>
    /// <param name="size">The reservation in bytes.</param>
    /// <returns>The file, the written range of the contents placeholder, and the byte range values.</returns>
    private static (byte[] File, PdfByteRange Contents, long[] ByteRange) SaveWithPlaceholders(
        PdfDocument document,
        PreparedSignature prepared,
        int size)
    {
        // The placeholders are written directly into the signature dictionary, so their positions are reported
        var contents = SignatureByteRange.CreateContentsPlaceholder(size);
        var byteRange = SignatureByteRange.CreateByteRangePlaceholder();
        prepared.Signature[SignatureNames.Contents] = contents;
        prepared.Signature[SignatureNames.ByteRange] = byteRange;

        using var buffer = new MemoryStream();
        var saved = document.Save(
            buffer,
            new PdfSaveOptions { Mode = PdfSaveMode.Incremental, TrackedObjects = [contents, byteRange] });
        var file = buffer.ToArray();
        var contentsRanges = saved.GetPositions(contents);
        var byteRangeRanges = saved.GetPositions(byteRange);
        if (contentsRanges.Count != 1 || byteRangeRanges.Count != 1)
        {
            throw new PdfSigningException("The signature placeholders were not written exactly once.");
        }

        var values = SignatureByteRange.Patch(file, contentsRanges[0], byteRangeRanges[0]);
        return (file, contentsRanges[0], values);
    }

    /// <summary>
    ///     Adds the signature dictionary, field, appearance, and permissions of an approval or certification signature.
    /// </summary>
    /// <param name="original">The bytes of the file being updated.</param>
    /// <param name="document">The document to update.</param>
    /// <param name="options">The options.</param>
    /// <param name="certificate">The signer certificate.</param>
    /// <param name="signerName">The printed signer name.</param>
    /// <param name="signingTime">The signing time.</param>
    /// <returns>The signature dictionary and field name.</returns>
    private static PreparedSignature PrepareSignature(
        byte[] original,
        PdfDocument document,
        PdfSignatureOptions options,
        X509Certificate2 certificate,
        string signerName,
        DateTimeOffset signingTime)
    {
        // The document's permissions must allow another signature; the certification is the one the first signed
        // revision records, never only the latest catalog's claim (an unsigned update could remove or redirect it)
        var fields = SignatureFieldReader.ReadFields(document, out _);
        var certification = ResolveExistingCertification(original, document, fields);
        ValidateCertificationAllowsSigning(options, certification, fields);

        // The field, which a visible appearance needs a rectangle for
        var target = SignatureFieldBuilder.Resolve(
            document, fields, options.FieldName, "Signature", options.PageIndex, options.Appearance?.Rectangle);
        ValidateTarget(target, options, certification);

        // The signature dictionary with its descriptive entries
        var signature = BuildSignatureDictionary(options, signerName, signingTime);
        var signatureReference = document.AddObject(signature);

        // Permissions: certification, and the field's own lock (a requested lock must not differ from it)
        if (options.Certification is { } level)
        {
            SignatureFieldBuilder.Certify(document, signature, signatureReference, level);
        }

        if (ChooseFieldLock(target, options.FieldLock) is { } fieldLock)
        {
            SignatureFieldBuilder.AddFieldLock(signature, fieldLock);
        }

        // The appearance and the field
        var appearance = BuildAppearance(document, target, options, certificate, signerName, signingTime);
        SignatureFieldBuilder.Apply(document, target, signatureReference, appearance, options.FieldLock);
        return new PreparedSignature(signature, target.FullName);
    }

    /// <summary>
    ///     Determines the certification level already in force on the document.
    /// </summary>
    /// <remarks>
    ///     The level recorded by the first signed revision is preferred; when none qualifies, the latest catalog's
    ///     DocMDP signature is used as a conservative fallback so a certification is never silently ignored.
    /// </remarks>
    /// <param name="original">The bytes of the file being updated.</param>
    /// <param name="document">The document opened from <paramref name="original"/>.</param>
    /// <param name="fields">The signature fields of the document.</param>
    /// <returns>The level in force, or null when the document is not certified.</returns>
    private static PdfCertificationLevel? ResolveExistingCertification(
        byte[] original,
        PdfDocument document,
        IReadOnlyList<SignatureFieldEntry> fields)
    {
        return FindSignedCertification(original, document, fields) ??
            (SignatureFieldReader.GetDocMdpSignature(document, out _) is { } docMdp
                ? SignatureFieldReader.GetCertificationLevel(document, docMdp) ?? PdfCertificationLevel.FormFilling
                : (PdfCertificationLevel?)null);
    }

    /// <summary>
    ///     Rejects a signing request the document's existing certification or signatures do not allow.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="certification">The certification level in force, or null.</param>
    /// <param name="fields">The signature fields of the document.</param>
    /// <exception cref="PdfSigningException">
    ///     The document is certified with no changes permitted, or a certification is requested after a signature or
    ///     certification already exists.
    /// </exception>
    private static void ValidateCertificationAllowsSigning(
        PdfSignatureOptions options,
        PdfCertificationLevel? certification,
        IReadOnlyList<SignatureFieldEntry> fields)
    {
        if (certification == PdfCertificationLevel.NoChanges)
        {
            throw new PdfSigningException("The document is certified with no changes permitted; it cannot be signed again.");
        }

        if (options.Certification is not null &&
            (certification is not null || fields.Any(field => field.IsSignature && field.Value is not null and not PdfNull)))
        {
            throw new PdfSigningException("Only the first signature of a document can certify it.");
        }
    }

    /// <summary>
    ///     Rejects a resolved signature field that the certification or the requested appearance cannot use.
    /// </summary>
    /// <param name="target">The resolved field.</param>
    /// <param name="options">The options.</param>
    /// <param name="certification">The certification level in force, or null.</param>
    /// <exception cref="PdfSigningException">
    ///     A new field would break a form-fill certification, or an existing field has no area for an appearance.
    /// </exception>
    /// <exception cref="ArgumentException">A visible signature has no appearance rectangle.</exception>
    private static void ValidateTarget(
        SignatureFieldTarget target,
        PdfSignatureOptions options,
        PdfCertificationLevel? certification)
    {
        // Under a certification that permits only form filling and signing, a new field is a disallowed change
        if (target.Existing is null && certification == PdfCertificationLevel.FormFilling &&
            !options.AllowNewSignatureFieldsUnderFormFillCertification)
        {
            throw new PdfSigningException(
                $"The document is certified permitting form filling only; the new signature field \"{target.FullName}\" would " +
                "break the certification. Sign an existing signature field, or set AllowNewSignatureFieldsUnderFormFillCertification.");
        }

        if (options.Appearance is not null && (target.Rectangle.Width is 0 || target.Rectangle.Height is 0))
        {
            throw target.Existing is null
                ? new ArgumentException("A visible signature needs an appearance rectangle.", nameof(options))
                : new PdfSigningException($"The signature field \"{target.FullName}\" has no area to show an appearance in.");
        }
    }

    /// <summary>
    ///     Creates the signature dictionary with its descriptive entries.
    /// </summary>
    /// <param name="options">The options.</param>
    /// <param name="signerName">The printed signer name.</param>
    /// <param name="signingTime">The signing time.</param>
    /// <returns>The signature dictionary, not yet added to the document.</returns>
    private static PdfDictionary BuildSignatureDictionary(
        PdfSignatureOptions options,
        string signerName,
        DateTimeOffset signingTime)
    {
        var signature = new PdfDictionary
        {
            [SignatureNames.Type] = SignatureNames.Sig,
            [SignatureNames.Filter] = SignatureNames.AdobePpkLite,
            [SignatureNames.SubFilter] = options.SubFilter == PdfSubFilter.Pkcs7Detached
                ? SignatureNames.Pkcs7Detached
                : SignatureNames.CadesDetached,
            [SignatureNames.M] = PdfString.FromText(PdfDate.Format(signingTime)),
            [SignatureNames.Name] = PdfString.FromText(signerName),
        };
        AddText(signature, SignatureNames.Reason, options.Reason);
        AddText(signature, SignatureNames.Location, options.Location);
        AddText(signature, SignatureNames.ContactInfo, options.ContactInfo);
        return signature;
    }

    /// <summary>
    ///     Builds the appearance stream: an empty one when the signature is invisible, otherwise the requested one.
    /// </summary>
    /// <param name="document">The document to add the appearance to.</param>
    /// <param name="target">The resolved field.</param>
    /// <param name="options">The options.</param>
    /// <param name="certificate">The signer certificate.</param>
    /// <param name="signerName">The printed signer name.</param>
    /// <param name="signingTime">The signing time.</param>
    /// <returns>The reference to the appearance stream.</returns>
    private static PdfReference BuildAppearance(
        PdfDocument document,
        SignatureFieldTarget target,
        PdfSignatureOptions options,
        X509Certificate2 certificate,
        string signerName,
        DateTimeOffset signingTime)
    {
        if (options.Appearance is null)
        {
            return SignatureAppearanceBuilder.BuildInvisible(document);
        }

        var (width, height) = SignatureAppearanceBuilder.DisplayedSize(target.Rectangle, target.Rotation);
        var context = new PdfSignatureAppearanceContext(
            width, height, signerName, signingTime, options.Reason, options.Location, certificate);
        return SignatureAppearanceBuilder.Build(document, target.Rotation, options.Appearance, context);
    }

    /// <summary>
    ///     Finds the certification level the document's first signature recorded in its own signed revision.
    /// </summary>
    /// <remarks>
    ///     The latest catalog is not trusted: an unsigned later revision could remove or redirect
    ///     <c>/Perms /DocMDP</c>. A signature is the certification only when the revision it covers names it there, its
    ///     dictionary as of that revision declares a valid DocMDP transform, and no other signature field held a
    ///     signature in that revision.
    /// </remarks>
    /// <param name="original">The bytes of the file.</param>
    /// <param name="document">The document opened from <paramref name="original"/>.</param>
    /// <param name="fields">The signature fields of the document.</param>
    /// <returns>The level as signed, or null when no signature qualifies.</returns>
    private static PdfCertificationLevel? FindSignedCertification(
        byte[] original,
        PdfDocument document,
        IReadOnlyList<SignatureFieldEntry> fields)
    {
        PdfCertificationLevel? found = null;
        var foundIndex = int.MaxValue;
        foreach (var field in fields)
        {
            if (!field.IsSignature || field.ValueId is not { } id || field.ValueDictionary is not { } signature)
            {
                continue;
            }

            var range = SignatureByteRange.Check(
                original, document.Resolve(signature.Get(SignatureNames.ByteRange)), document.Revisions, PdfSignatureOptions.MaxContentsSize);
            if (range.CoveredRevisionIndex is not { } index || index >= foundIndex)
            {
                continue;
            }

            if (ReadCertificationAtRevision(original, document, index, id) is { } level)
            {
                found = level;
                foundIndex = index;
            }
        }
        return found;
    }

    /// <summary>
    ///     Reads the certification level a signature declares as of the revision it covers.
    /// </summary>
    /// <remarks>
    ///     The level counts only when that revision names the signature as its DocMDP transform, the signature
    ///     dictionary declares a valid level, it is not a document time stamp, and no other signature field held a
    ///     signature in the revision. A revision that cannot be read does not record a certification.
    /// </remarks>
    /// <param name="original">The bytes of the file.</param>
    /// <param name="document">The document opened from <paramref name="original"/>.</param>
    /// <param name="revisionIndex">The index of the revision the signature covers.</param>
    /// <param name="id">The object identifier of the signature value.</param>
    /// <returns>The level as signed, or null when the revision does not record a certification.</returns>
    private static PdfCertificationLevel? ReadCertificationAtRevision(
        byte[] original,
        PdfDocument document,
        int revisionIndex,
        PdfObjectId id)
    {
        try
        {
            // The last revision is the document itself; earlier ones are opened from their bytes and released here
            var end = document.Revisions[revisionIndex].EndOffset;
            using var opened = end >= original.Length ? null : PdfDocument.Open(original.AsMemory(0, (int)end));
            var covered = opened ?? document;
            if (SignatureFieldReader.GetDocMdpId(covered) != id ||
                covered.GetObject(id) is not PdfDictionary signed ||
                signed.Get<PdfName>(SignatureNames.SubFilter, covered) == SignatureNames.Rfc3161 ||
                signed.Get<PdfName>(SignatureNames.Type, covered) == SignatureNames.DocTimeStamp ||
                SignatureFieldReader.GetDeclaredCertificationLevel(covered, signed) is not { } level)
            {
                return null;
            }

            var coveredFields = SignatureFieldReader.ReadFields(covered, out _);
            // Matched by the signature value's object identity: the field's name is mutable, so a later
            // unsigned update renaming or moving the field must not lift the certification
            var isHeld = coveredFields.Any(item => item.ValueId == id);
            var hasEarlier = coveredFields.Any(item =>
                item.IsSignature && item.Value is not null and not PdfNull && item.ValueId != id);
            return isHeld && !hasEarlier ? level : null;
        }
        catch (PdfException)
        {
            // A revision that cannot be read does not record a certification
            return null;
        }
    }
    /// <summary>
    ///     Chooses the field lock a signature records: the signed field's own lock, which the form author set and which
    ///     always applies, or else the requested one.
    /// </summary>
    /// <param name="target">The resolved signature field.</param>
    /// <param name="requested">The lock requested in the options, or null.</param>
    /// <returns>The lock, or null for none.</returns>
    /// <exception cref="PdfSigningException">Thrown when the field has its own lock and a different one is requested.</exception>
    private static PdfFieldLock? ChooseFieldLock(SignatureFieldTarget target, PdfFieldLock? requested)
    {
        if (target.FieldLock is not { } own)
        {
            return requested;
        }

        // A different request is refused rather than replacing (weakening) or merging the author's lock
        if (requested is not null && !requested.IsSameAs(own))
        {
            throw new PdfSigningException(
                $"The signature field \"{target.FullName}\" has its own field lock; a different field lock cannot be requested for it.");
        }

        return own;
    }

    /// <summary>
    ///     Adds the document timestamp dictionary and its invisible field without an appearance.
    /// </summary>
    /// <param name="document">The document to update.</param>
    /// <param name="options">The options.</param>
    /// <returns>The timestamp dictionary and field name.</returns>
    private static PreparedSignature PrepareTimestamp(PdfDocument document, PdfDocumentTimestampOptions options)
    {
        var fields = SignatureFieldReader.ReadFields(document, out _);
        var target = SignatureFieldBuilder.Resolve(document, fields, options.FieldName, "Timestamp", 0, null);
        var timestamp = new PdfDictionary
        {
            [SignatureNames.Type] = SignatureNames.DocTimeStamp,
            [SignatureNames.Filter] = SignatureNames.AdobePpkLite,
            [SignatureNames.SubFilter] = SignatureNames.Rfc3161,
        };
        var reference = document.AddObject(timestamp);
        // No appearance: ISO 32000-2 recommends none for document timestamps, and validators classify a timestamp
        // field without one as a long-term validation update
        SignatureFieldBuilder.Apply(document, target, reference, null, null);
        return new PreparedSignature(timestamp, target.FullName);
    }

    /// <summary>
    ///     Calls the signer, wrapping its failures.
    /// </summary>
    /// <remarks>
    ///     A cancellation is passed on only when the caller's token is canceled; a <see cref="OperationCanceledException"/>
    ///     raised while the caller did not cancel is a timeout of the signer and is a signing failure. The time-stamping
    ///     authority is classified separately (see <see cref="CmsSignatureBuilder.RequestTimestampAsync"/>).
    /// </remarks>
    /// <typeparam name="T">The result type.</typeparam>
    /// <param name="call">The call.</param>
    /// <param name="cancellationToken">The caller's token.</param>
    /// <returns>The result.</returns>
    /// <exception cref="PdfSigningException">Thrown for every failure except the caller's cancellation.</exception>
    private static async Task<T> ProduceAsync<T>(Func<Task<T>> call, CancellationToken cancellationToken)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not PdfSigningException && (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested))
        {
            throw new PdfSigningException("The signer or time-stamping authority failed: " + ex.Message, ex);
        }
    }

    /// <summary>
    ///     Saves a document as it is, for signing: an opened document incrementally (keeping its bytes), a created one
    ///     in full.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <returns>The file to sign.</returns>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document is encrypted.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the document was repaired.</exception>
    private static byte[] Snapshot(PdfDocument document)
    {
        CheckDocument(document);
        return document.Revisions.Count == 0
            ? document.ToArray()
            : document.ToArray(new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
    }

    /// <summary>
    ///     Opens file bytes for an update and checks that it can be signed.
    /// </summary>
    /// <param name="data">The file.</param>
    /// <returns>The document; dispose it.</returns>
    private static PdfDocument OpenForUpdate(byte[] data)
    {
        var document = PdfDocument.Open(data);
        try
        {
            CheckDocument(document);
            if (document.Revisions.Count == 0)
            {
                throw new InvalidOperationException("The document needs repair; save it in full and open the saved file before signing.");
            }

            return document;
        }
        catch
        {
            document.Dispose();
            throw;
        }
    }

    /// <summary>
    ///     Refuses documents that cannot be updated incrementally.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document is encrypted.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the document was repaired.</exception>
    private static void CheckDocument(PdfDocument document)
    {
        if (document.IsEncrypted)
        {
            throw new PdfUnsupportedFeatureException(
                "Signing encrypted documents is not supported, because incremental updates of encrypted documents are not supported.")
            {
                Code = PdfErrorCodes.EncryptionUnsupportedWrite,
            };
        }

        if (document.IsRepaired)
        {
            throw new InvalidOperationException(
                "A repaired document cannot be signed, because its offsets are not reliable; save it in full and open the saved file first.");
        }
    }

    /// <summary>
    ///     Writes the finished file to the output stream.
    /// </summary>
    /// <remarks>
    ///     Cancellation is honored only before the first byte is written, so a canceled call never leaves a partial
    ///     file behind; the write itself is not canceled. On a seekable stream, anything beyond the written file (stale
    ///     bytes of a longer earlier content) is truncated, so the stream holds exactly the signed file.
    /// </remarks>
    /// <param name="output">The stream, positioned where the file starts.</param>
    /// <param name="file">The finished file.</param>
    /// <param name="cancellationToken">Cancels the operation before anything is written.</param>
    /// <returns>A task that completes when the file is written.</returns>
    private static async Task WriteOutputAsync(Stream output, byte[] file, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await output.WriteAsync(file, CancellationToken.None).ConfigureAwait(false);
        if (output.CanSeek && output.Length > output.Position)
        {
            output.SetLength(output.Position);
        }
    }

    /// <summary>
    ///     Checks the output stream.
    /// </summary>
    /// <param name="output">The stream.</param>
    private static void CheckOutput(Stream output)
    {
        ArgumentNullException.ThrowIfNull(output);
        if (!output.CanWrite)
        {
            throw new ArgumentException("The output stream must be writable.", nameof(output));
        }

        // Matches PdfDocument.Save: the written file must start at the stream's first byte
        if (output.CanSeek && output.Position != 0)
        {
            throw new ArgumentException("A seekable output stream must be at position 0, where the file starts.", nameof(output));
        }
    }

    /// <summary>
    ///     Adds a text entry when it has a value.
    /// </summary>
    /// <param name="dictionary">The dictionary.</param>
    /// <param name="key">The entry name.</param>
    /// <param name="value">The text, or null.</param>
    private static void AddText(PdfDictionary dictionary, PdfName key, string? value)
    {
        if (!string.IsNullOrEmpty(value))
        {
            dictionary[key] = PdfString.FromText(value);
        }
    }

    /// <summary>
    ///     Rounds a size plus the margin up to the granularity, within the limits.
    /// </summary>
    /// <param name="size">The size.</param>
    /// <returns>The reservation.</returns>
    private static int Reserve(long size)
    {
        var rounded = (size + Margin + Granularity - 1) / Granularity * Granularity;
        return (int)Math.Clamp(rounded, PdfSignatureOptions.MinContentsSize, PdfSignatureOptions.MaxContentsSize);
    }

    /// <summary>
    ///     The signature (or timestamp) dictionary added to a document, which receives the placeholders, and its field.
    /// </summary>
    /// <param name="Signature">The dictionary.</param>
    /// <param name="FieldName">The fully qualified field name.</param>
    private sealed record PreparedSignature(PdfDictionary Signature, string FieldName);
}
