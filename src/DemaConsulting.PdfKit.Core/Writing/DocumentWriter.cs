using System.Globalization;
using System.Security.Cryptography;
using DemaConsulting.PdfKit.Objects;
using DemaConsulting.PdfKit.Parsing;
using DemaConsulting.PdfKit.Security;

namespace DemaConsulting.PdfKit.Writing;

/// <summary>
///     Writes a complete PDF file from a document's objects: a full save.
/// </summary>
/// <remarks>
///     <para>
///         A full save writes only what the document needs: the objects reachable from the catalog and the
///         document information, renumbered densely from 1 in the order a breadth-first walk meets them, all
///         with generation 0. An information dictionary held directly in the trailer is written as an object of
///         its own, which the new trailer names. Unreachable objects, free entries, and old revisions are left
///         behind, so a full save also compacts and repairs a document. References to objects that are not
///         written become <c>null</c>.
///     </para>
///     <para>
///         The file has a header with the document version (raised to 1.5 for a cross-reference stream), the
///         objects, optionally packed into object streams, a classic cross-reference table or a cross-reference
///         stream, a trailer with <c>/Size</c>, <c>/Root</c>, <c>/Info</c>, and <c>/ID</c>, and the end-of-file
///         lines. For the same input the output is byte-identical on the same runtime (the platform compressor
///         may differ between .NET versions).
///     </para>
///     <para>
///         Encrypted documents are refused unless the caller asks for a decrypted copy
///         (<see cref="PdfSaveOptions.RemoveEncryption"/>) or for new protection (<see cref="PdfSaveOptions.Encryption"/>),
///         so that protection is never removed by accident. The objects are held decrypted, so no stored crypt filter is
///         written: a decrypted copy has no <c>/Encrypt</c>, and an encrypted copy is encrypted as it is written, with
///         the encryption dictionary as the object after the plan's objects, its reference in the trailer, and a
///         permanent file identifier that is known before the first object (a random one when the document has none).
///         No stored crypt filter is written, whether it comes from the source document or was imported from an
///         encrypted one, and whether the filter is named directly or
///         through an indirect <c>/Filter</c> or <c>/DecodeParms</c>; an object that only such a removed entry
///         referred to is not written. The document's objects are never changed.
///         The class is stateless; one call must not run concurrently with changes to the document.
///     </para>
/// </remarks>
internal static class DocumentWriter
{
    /// <summary>
    ///     The lowest version that supports cross-reference streams and object streams.
    /// </summary>
    private static readonly Version CrossReferenceStreamVersion = new(1, 5);

    /// <summary>
    ///     Gets the lowest PDF version that supports the encryption scheme (ISO 32000-2 §7.6.2, Table 20 and
    ///     Table 21; the revision is in <c>/R</c>): RC4 with a 40-bit key (<c>/V</c> 1, <c>/R</c> 2) is PDF 1.1; RC4
    ///     with a 128-bit key (<c>/V</c> 2, <c>/R</c> 3) is PDF 1.4; the crypt filter dictionaries of
    ///     <c>/V</c> 4 (<c>/R</c> 4, AESV2) are PDF 1.6; and <c>/V</c> 5 with <c>/R</c> 6 (AESV3) is PDF 2.0.
    /// </summary>
    /// <param name="scheme">The encryption scheme.</param>
    /// <returns>The minimum version.</returns>
    internal static Version GetMinimumVersion(PdfEncryptionScheme scheme) => scheme switch
    {
        PdfEncryptionScheme.Aes256 => new Version(2, 0),
        PdfEncryptionScheme.Aes128 => new Version(1, 6),
        PdfEncryptionScheme.LegacyRc4Key128 => new Version(1, 4),
        _ => new Version(1, 1),
    };

    /// <summary>
    ///     Chooses the version to write in the header: the greatest of the document's version, the version that
    ///     supports cross-reference streams and object streams when they are written, and the version the encryption
    ///     scheme requires.
    /// </summary>
    /// <param name="documentVersion">The version of the document.</param>
    /// <param name="needsStreams">Whether a cross-reference stream or object streams are written.</param>
    /// <param name="encryption">The encryption to apply, or <see langword="null"/>.</param>
    /// <returns>The version to write.</returns>
    internal static Version ChooseHeaderVersion(Version documentVersion, bool needsStreams, PdfEncryptionOptions? encryption)
    {
        var version = documentVersion;
        if (needsStreams && version < CrossReferenceStreamVersion)
        {
            version = CrossReferenceStreamVersion;
        }

        if (encryption is not null)
        {
            var required = GetMinimumVersion(encryption.Scheme);
            if (version < required)
            {
                version = required;
            }
        }

        return version;
    }

    /// <summary>
    ///     Writes a full save of a document.
    /// </summary>
    /// <param name="output">The writable stream to write to; need not be seekable; left open.</param>
    /// <param name="input">The document state to save.</param>
    /// <param name="options">The save options; <see cref="PdfSaveOptions.Mode"/> is not consulted.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="ArgumentNullException">Thrown when an argument is null.</exception>
    /// <exception cref="ArgumentException">Thrown when the stream is not writable or the options are invalid.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the document is encrypted and <see cref="PdfSaveOptions.RemoveEncryption"/> is not set.
    /// </exception>
    /// <exception cref="PdfFormatException">
    ///     Thrown when the trailer has no catalog reference or a reachable object cannot be read; nothing is
    ///     dropped silently.
    /// </exception>
    /// <exception cref="InvalidOperationException">Thrown when a reachable object cannot be written.</exception>
    /// <exception cref="IOException">Thrown when the stream fails.</exception>
    public static PdfSaveResult Write(Stream output, FullSaveInput input, PdfSaveOptions options)
    {
        ArgumentNullException.ThrowIfNull(output);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(options);
        options.Validate();

        // Never strip protection unless asked to: a decrypted copy needs RemoveEncryption, a new protection replaces it
        if (input.IsEncrypted && !options.RemoveEncryption && options.Encryption is null)
        {
            throw new PdfUnsupportedFeatureException(
                "Saving an encrypted document would remove its encryption; set RemoveEncryption to write a " +
                "decrypted copy, or Encryption to protect the copy again.")
            {
                Code = PdfErrorCodes.EncryptionUnsupportedWrite,
            };
        }

        // Decide what is written and under which identities before writing anything; the serializer writes
        // no stored crypt filters, following indirect filter entries through the document, because the objects
        // are held decrypted
        var tracked = new HashSet<PdfObject>(options.TrackedObjects, ReferenceEqualityComparer.Instance);
        var plan = Plan(input, tracked);
        var useStream = options.CrossReferenceFormat == PdfCrossReferenceFormat.Stream;

        // An encrypted file needs its identifier before the first object is written (the keys of revisions 2 to 4
        // depend on it), and its encryption dictionary is the object after the plan's objects
        var existingId = ReadExistingId(input);
        var nextNumber = plan.Objects.Count + 1;
        PdfDictionary? encryptionDictionary = null;
        PdfObjectId? encryptionId = null;
        StandardSecurityHandler? encryptor = null;
        if (options.Encryption is { } encryption)
        {
            existingId = EnsurePermanentId(existingId, out var permanentId);
            encryptionId = new PdfObjectId(nextNumber++, 0);
            encryptionDictionary = StandardEncryptionWriter.CreateDictionary(encryption, permanentId);

            // Reading the dictionary back with the owner password derives the file key and proves it can be read
            encryptor = StandardSecurityHandler.Create(
                encryptionDictionary,
                permanentId,
                string.IsNullOrEmpty(encryption.OwnerPassword) ? encryption.UserPassword : encryption.OwnerPassword,
                input.Resolver,
                encryptionId);
        }

        var settings = new SerializerSettings(options.CompressStreams, plan.Remap, options.TrackedObjects, input.Resolver, encryptor);

        using var pdf = new PdfOutput(output);
        var serializer = new ObjectSerializer(pdf, settings);

        // Header with a binary comment line, so transfer tools treat the file as binary
        pdf.StartHash();
        var version = ChooseHeaderVersion(input.Version, useStream || options.UseObjectStreams, options.Encryption);
        pdf.WriteAscii(string.Create(CultureInfo.InvariantCulture, $"%PDF-{version.Major}.{Math.Max(version.Minor, 0)}\n"));
        pdf.Write([(byte)'%', 0xE2, 0xE3, 0xCF, 0xD3, (byte)'\n']);

        // Body: the encryption dictionary, direct objects, then object streams holding the packed ones
        var entries = new List<(int Number, CrossReferenceEntry Entry)>();
        var offsets = new Dictionary<PdfObjectId, long>();
        var packed = new List<(PdfObjectId Id, PdfObject Value)>();
        if (encryptionId is { } dictionaryId)
        {
            var dictionaryOffset = serializer.WriteIndirectObject(dictionaryId, encryptionDictionary!);
            offsets[dictionaryId] = dictionaryOffset;
            entries.Add((dictionaryId.Number, CrossReferenceEntry.InUse(dictionaryOffset, 0)));
        }

        foreach (var (newId, value) in plan.Objects)
        {
            // A signature dictionary keeps its /Contents in the clear, but a packed object is encrypted with its
            // object stream, so under encryption it is written directly
            if (options.UseObjectStreams && plan.Packable.Contains(newId) &&
                !(encryptor is not null && value is PdfDictionary dictionary && encryptor.IsSignatureDictionary(dictionary)))
            {
                packed.Add((newId, value));
                continue;
            }

            var offset = serializer.WriteIndirectObject(newId, value);
            offsets[newId] = offset;
            entries.Add((newId.Number, CrossReferenceEntry.InUse(offset, 0)));
        }

        foreach (var chunk in packed.Chunk(ObjectStreamWriter.MaxObjectsPerStream))
        {
            var streamId = new PdfObjectId(nextNumber++, 0);
            var bodies = chunk.Select(item => (item.Id.Number, ObjectSerializer.ToBytes(item.Value, settings))).ToList();
            var offset = serializer.WriteIndirectObject(streamId, ObjectStreamWriter.Build(bodies, options.CompressStreams));
            offsets[streamId] = offset;
            entries.Add((streamId.Number, CrossReferenceEntry.InUse(offset, 0)));
            for (var index = 0; index < chunk.Length; index++)
            {
                entries.Add((chunk[index].Id.Number, CrossReferenceEntry.Compressed(streamId.Number, index)));
            }
        }

        // Trailer from the digest of everything written so far, then the section and the end of the file; its
        // references already hold the written identities, so it is written without the remap, and nothing in it
        // is encrypted (the identifier and the section stay in the clear)
        var xrefNumber = nextNumber;
        var size = useStream ? xrefNumber + 1 : xrefNumber;
        var trailer = TrailerBuilder.BuildFull(plan.Root, plan.Info, size, existingId, pdf.GetHash());
        if (encryptionId is { } encryptDictionaryId)
        {
            trailer.Add(PdfNames.Encrypt, new PdfReference(encryptDictionaryId));
        }

        var trailerSerializer = new ObjectSerializer(pdf, settings with { Remap = null, Encryptor = null });
        var xrefOffset = useStream
            ? CrossReferenceWriter.WriteStream(trailerSerializer, xrefNumber, entries, trailer, 0, options.CompressStreams, includeFreeListHead: true)
            : CrossReferenceWriter.WriteTable(trailerSerializer, entries, trailer, includeFreeListHead: true);
        if (useStream)
        {
            offsets[new PdfObjectId(xrefNumber, 0)] = xrefOffset;
        }

        CrossReferenceWriter.WriteEnd(pdf, xrefOffset);
        pdf.Flush();

        return new PdfSaveResult(pdf.Position, 0, xrefOffset, true, offsets, plan.Remap, serializer.Positions);
    }

    /// <summary>
    ///     Finds the reachable objects in breadth-first order and assigns their new identities.
    /// </summary>
    /// <remarks>
    ///     The walk starts at <c>/Root</c>, then <c>/Info</c>, and follows every reference in an object's direct
    ///     value in serialization order, except a stream's <c>/Length</c>, which the serializer writes directly.
    ///     A stream's <c>/Filter</c> and <c>/DecodeParms</c> are walked as they will be written, without crypt
    ///     filters, so an object referred to only by a removed entry (an indirect filter array naming
    ///     <c>/Crypt</c>, for example) is not reachable and not written.
    ///     An identity that holds no object is not written, so references to it become <c>null</c>. An
    ///     information dictionary held directly in the trailer is written as an object of its own, so that it is
    ///     never lost.
    /// </remarks>
    /// <param name="input">The document state.</param>
    /// <param name="tracked">The tracked values, by reference identity.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="PdfFormatException">Thrown when there is no catalog or a reachable object cannot be read.</exception>
    private static SavePlan Plan(FullSaveInput input, HashSet<PdfObject> tracked)
    {
        // The catalog must be an indirect object; the information dictionary is optional and may be direct
        if (input.Trailer.Get(PdfNames.Root) is not PdfReference root)
        {
            throw new PdfFormatException("The document has no catalog reference in its trailer.");
        }

        var infoEntry = input.Trailer.Get(PdfNames.Info);

        // Breadth-first walk from the catalog and the information dictionary; a queued item is an in-memory
        // identity, or the direct information dictionary, which has none
        var objects = new List<(PdfObjectId Id, PdfObject Value)>();
        var remap = new Dictionary<PdfObjectId, PdfObjectId>();
        var packable = new HashSet<PdfObjectId>();
        var seen = new HashSet<PdfObjectId>();
        var queue = new Queue<(PdfObjectId? Id, PdfDictionary? Direct)>();
        seen.Add(root.Id);
        queue.Enqueue((root.Id, null));
        EnqueueInfo(infoEntry, seen, queue);

        PdfObjectId? directInfoId = null;
        while (queue.TryDequeue(out var item))
        {
            // A missing or free object is not written; references to it become null
            var value = item.Id is { } oldId ? input.Resolver.GetObject(oldId) : item.Direct!;
            if (value is PdfNull)
            {
                continue;
            }

            var newId = new PdfObjectId(objects.Count + 1, 0);
            objects.Add((newId, value));
            if (item.Id is { } id)
            {
                remap[id] = newId;
            }
            else
            {
                directInfoId = newId;
            }

            // Queue the references of the direct value, and note whether it may go into an object stream
            EnqueueReferences(value, newId, tracked, input.Resolver, seen, queue, packable);
        }

        if (!remap.TryGetValue(root.Id, out var writtenRoot))
        {
            throw new PdfFormatException("The document catalog does not exist.");
        }

        // The trailer names the written identities
        PdfObjectId? writtenInfo = infoEntry is PdfReference infoReference && remap.TryGetValue(infoReference.Id, out var written)
            ? written
            : directInfoId;
        return new SavePlan(
            objects,
            remap,
            packable,
            new PdfReference(writtenRoot),
            writtenInfo is { } infoId ? new PdfReference(infoId) : null);
    }

    /// <summary>
    ///     Queues the information dictionary of the trailer for the walk, so that it is written even when it is direct.
    /// </summary>
    /// <param name="infoEntry">The trailer's <c>/Info</c> entry, or null.</param>
    /// <param name="seen">The identities already queued; receives an indirect information dictionary.</param>
    /// <param name="queue">The walk queue.</param>
    private static void EnqueueInfo(
        PdfObject? infoEntry,
        HashSet<PdfObjectId> seen,
        Queue<(PdfObjectId? Id, PdfDictionary? Direct)> queue)
    {
        switch (infoEntry)
        {
            case PdfReference reference when seen.Add(reference.Id):
                queue.Enqueue((reference.Id, null));
                break;

            case PdfDictionary direct:
                queue.Enqueue((null, direct));
                break;

            default:
                break;
        }
    }

    /// <summary>
    ///     Queues the objects an object refers to that were not seen yet, and notes whether the object may go into an
    ///     object stream.
    /// </summary>
    /// <param name="value">The value of the object being written.</param>
    /// <param name="newId">The new identity of the object.</param>
    /// <param name="tracked">The tracked values.</param>
    /// <param name="resolver">The resolver used to follow a stream's indirect filter entries.</param>
    /// <param name="seen">The identities already queued; receives the newly queued ones.</param>
    /// <param name="queue">The walk queue.</param>
    /// <param name="packable">Receives the new identity when the object may be packed into an object stream.</param>
    /// <exception cref="PdfFormatException">Thrown when an indirect filter entry cannot be followed.</exception>
    private static void EnqueueReferences(
        PdfObject value,
        PdfObjectId newId,
        HashSet<PdfObject> tracked,
        IPdfObjectResolver resolver,
        HashSet<PdfObjectId> seen,
        Queue<(PdfObjectId? Id, PdfDictionary? Direct)> queue,
        HashSet<PdfObjectId> packable)
    {
        var references = CollectReferences(value, tracked, resolver, out var containsTracked);
        foreach (var reference in references.Where(seen.Add))
        {
            queue.Enqueue((reference, null));
        }

        if (value is not PdfStream && !containsTracked)
        {
            packable.Add(newId);
        }
    }

    /// <summary>
    ///     Lists the references in an object's direct value in serialization order, skipping a stream's
    ///     <c>/Length</c> and the crypt filters it is written without, and detects tracked values.
    /// </summary>
    /// <param name="value">The value of an indirect object.</param>
    /// <param name="tracked">The tracked values.</param>
    /// <param name="resolver">The resolver used to follow a stream's indirect filter entries.</param>
    /// <param name="containsTracked">Receives whether the value or anything inside it is tracked.</param>
    /// <returns>The referenced identities, possibly repeated.</returns>
    /// <exception cref="PdfFormatException">Thrown when an indirect filter entry cannot be followed.</exception>
    private static List<PdfObjectId> CollectReferences(
        PdfObject value,
        HashSet<PdfObject> tracked,
        IPdfObjectResolver resolver,
        out bool containsTracked)
    {
        // An explicit stack keeps deep values off the call stack; visited containers guard against cycles,
        // which the serializer reports when the object is written
        var references = new List<PdfObjectId>();
        containsTracked = false;
        var visited = new HashSet<PdfObject>(ReferenceEqualityComparer.Instance);
        var stack = new Stack<PdfObject>();
        stack.Push(value);
        while (stack.TryPop(out var current))
        {
            containsTracked |= tracked.Contains(current);
            switch (current)
            {
                case PdfReference reference:
                    references.Add(reference.Id);
                    break;

                case PdfStream stream when visited.Add(stream):
                    PushReversed(stack, WrittenStreamEntries(stream.Dictionary, resolver));
                    containsTracked |= tracked.Contains(stream.Dictionary);
                    break;

                case PdfArray array when visited.Add(array):
                    PushReversed(stack, array.ToList());
                    break;

                case PdfDictionary dictionary when visited.Add(dictionary):
                    PushReversed(stack, dictionary.Select(entry => entry.Value).ToList());
                    break;

                default:
                    break;
            }
        }

        return references;
    }

    /// <summary>
    ///     Lists the entry values of a stream dictionary as they will be written, in serialization order.
    /// </summary>
    /// <remarks>
    ///     The <c>/Length</c> is left out because the serializer writes it directly. When the stream names a crypt
    ///     filter, its <c>/Filter</c> and <c>/DecodeParms</c> are replaced in their stored positions by the values
    ///     the serializer writes (see <see cref="ObjectSerializer.TryGetWrittenFilterEntries"/>), or left out when
    ///     they are omitted, so the walk never reaches an object only a removed entry referred to.
    /// </remarks>
    /// <param name="dictionary">The stream dictionary.</param>
    /// <param name="resolver">The resolver used to follow indirect filter entries.</param>
    /// <returns>The values to walk.</returns>
    /// <exception cref="PdfFormatException">Thrown when an indirect filter entry cannot be followed.</exception>
    private static List<PdfObject> WrittenStreamEntries(PdfDictionary dictionary, IPdfObjectResolver resolver)
    {
        var removed = ObjectSerializer.TryGetWrittenFilterEntries(dictionary, resolver, out var filter, out var parameters);
        var values = new List<PdfObject>(dictionary.Count);
        foreach (var (key, value) in dictionary)
        {
            // Substitute the written filter entries for the stored ones when crypt filters were removed
            PdfObject? written = value;
            if (key == PdfNames.Length)
            {
                written = null;
            }
            else if (removed && key == PdfNames.Filter)
            {
                written = filter;
            }
            else if (removed && key == PdfNames.DecodeParms)
            {
                written = parameters;
            }

            if (written is not null)
            {
                values.Add(written);
            }
        }

        return values;
    }

    /// <summary>
    ///     Pushes items so that they are popped in their original order.
    /// </summary>
    /// <param name="stack">The stack.</param>
    /// <param name="items">The items in order.</param>
    private static void PushReversed(Stack<PdfObject> stack, List<PdfObject> items)
    {
        for (var i = items.Count - 1; i >= 0; i--)
        {
            stack.Push(items[i]);
        }
    }

    /// <summary>
    ///     Reads the source file identifier, following a reference if the trailer holds one.
    /// </summary>
    /// <param name="input">The document state.</param>
    /// <returns>The identifier array, or <see langword="null"/> when there is none.</returns>
    /// <exception cref="PdfFormatException">Thrown when a referenced identifier cannot be read.</exception>
    private static PdfArray? ReadExistingId(FullSaveInput input) =>
        input.Trailer.Get<PdfArray>(PdfNames.ID, input.Resolver);

    /// <summary>
    ///     Makes sure the file identifier has a permanent part that is known before anything is written, because the
    ///     keys of revisions 2 to 4 are derived from it.
    /// </summary>
    /// <param name="existingId">The source identifier, or <see langword="null"/>.</param>
    /// <param name="permanentId">Receives the bytes of the permanent part.</param>
    /// <returns>
    ///     The source identifier when it is a valid pair of strings; otherwise a new pair whose permanent part is
    ///     random.
    /// </returns>
    private static PdfArray EnsurePermanentId(PdfArray? existingId, out byte[] permanentId)
    {
        if (existingId is { Count: 2 } && existingId[0] is PdfString first && existingId[1] is PdfString)
        {
            permanentId = first.Bytes.ToArray();
            return existingId;
        }

        permanentId = RandomNumberGenerator.GetBytes(TrailerBuilder.IdentifierLength);
        return [new PdfString(permanentId, PdfStringFormat.Hexadecimal), new PdfString(permanentId, PdfStringFormat.Hexadecimal)];
    }

    /// <summary>
    ///     The objects a full save writes and the identities it writes them with.
    /// </summary>
    /// <param name="Objects">The reachable objects in breadth-first order, by written identity.</param>
    /// <param name="Remap">The new identity of each reachable in-memory object.</param>
    /// <param name="Packable">The written identities of the objects that may be stored in an object stream.</param>
    /// <param name="Root">The catalog reference, with its written identity.</param>
    /// <param name="Info">The document information reference, with its written identity, when it is written; otherwise null.</param>
    private sealed record SavePlan(
        List<(PdfObjectId Id, PdfObject Value)> Objects,
        Dictionary<PdfObjectId, PdfObjectId> Remap,
        HashSet<PdfObjectId> Packable,
        PdfReference Root,
        PdfReference? Info);
}
