using DemaConsulting.PdfKit.Writing;

namespace DemaConsulting.PdfKit;

/// <summary>
///     The saving members of <see cref="PdfDocument"/>: full saves and incremental updates to a stream, a file,
///     or a byte array.
/// </summary>
public sealed partial class PdfDocument
{
    /// <summary>
    ///     Saves the document to a stream.
    /// </summary>
    /// <remarks>
    ///     <para>
    ///         A full save (the default) writes a complete new file holding the objects reachable from the catalog
    ///         and the document information, renumbered densely; it may be read with any PDF reader and also
    ///         compacts and repairs the document. An incremental save (<see cref="PdfSaveMode.Incremental"/>) writes
    ///         the original file bytes unchanged, followed by the new and changed objects and a new
    ///         cross-reference section, which keeps existing digital signatures valid; it writes the original
    ///         unchanged and reports no new revision when nothing changed. A save never writes a linearized ("fast web
    ///         view") file: an incremental save of a linearized document appends a third cross-reference section, so
    ///         <see cref="PdfLinearization.IsValid"/> of the saved file is false, and a full save writes a file without a
    ///         linearization dictionary (see <see cref="Linearization"/>).
    ///     </para>
    ///     <para>
    ///         Edits to the trailer alone are written only together with a changed object. Saving completes the
    ///         objects of the embedded fonts the document uses (<see cref="PdfEmbeddedFont"/>): their font programs
    ///         (subsets of the glyphs shown so far), widths, and ToUnicode maps are written into the objects reserved
    ///         for them when the fonts were first used, so a later save after more text was drawn rewrites the same
    ///         objects with a larger subset. Apart from that, the document in memory is not changed by saving, and
    ///         keeps describing the file it was opened from, so a second incremental save writes an update of the
    ///         original file again; to chain updates, open the saved file. A seekable
    ///         stream must be at its start (position 0), so that the offsets the file records and the positions the
    ///         result reports are both file offsets and stream positions; a non-seekable stream is written as it
    ///         is, and the offsets count from the first byte written. The stream is left open.
    ///     </para>
    /// </remarks>
    /// <param name="output">The writable stream to write to; must not be null.</param>
    /// <param name="options">The save options; <see langword="null"/> for the defaults.</param>
    /// <returns>What was written: its length, the offsets of the written objects, and the tracked positions.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="output"/> is null.</exception>
    /// <exception cref="ArgumentException">
    ///     Thrown when the stream is not writable, is seekable but not at position 0, or the options are invalid.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when an incremental save is requested for a created document (it has no original file) or a
    ///     repaired document (its offsets are not reliable; save it in full instead), an incremental update would
    ///     need an object number or a <c>/Size</c> past <see cref="int.MaxValue"/> (save it in full instead), or
    ///     an object cannot be written (a cycle of direct values, nesting deeper than 64 levels, a name with a NUL
    ///     byte, or a stream written as a direct value).
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">
    ///     Thrown when the document is encrypted and either an incremental save is requested (not supported; the code is
    ///     <see cref="PdfErrorCodes.EncryptionUnsupportedWrite"/>) or a full save is requested with neither
    ///     <see cref="PdfSaveOptions.RemoveEncryption"/> nor <see cref="PdfSaveOptions.Encryption"/>; when the
    ///     encryption dictionary of the opened document could not be read (<see cref="PdfIssueKind.EncryptionUnreadable"/>),
    ///     whatever the options (the same code); and when
    ///     <see cref="PdfSaveOptions.Encryption"/> is combined with PDF/A (<see cref="EnablePdfA(PdfAConformance)"/>),
    ///     which forbids encryption (<see cref="PdfErrorCodes.EncryptionPdfAForbidden"/>).
    /// </exception>
    /// <exception cref="PdfFormatException">Thrown when an object that must be written cannot be read from the file.</exception>
    /// <exception cref="IOException">Thrown when writing to the stream fails.</exception>
    public PdfSaveResult Save(Stream output, PdfSaveOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(output);
        ThrowIfDisposed();
        if (!output.CanWrite)
        {
            throw new ArgumentException("The stream must be writable.", nameof(output));
        }

        // The recorded offsets count from the first byte written, so a seekable stream must start the file
        if (output.CanSeek && output.Position != 0)
        {
            throw new ArgumentException("A seekable stream must be at position 0, where the file starts.", nameof(output));
        }

        // Check the options before choosing the writer, so invalid options never produce output
        options ??= PdfSaveOptions.Default;
        options.Validate();

        // A document whose encryption dictionary could not be read still holds ciphertext in its strings, and no
        // option could turn that into a file that says what it means: refuse every save, never write it as plain
        if (_store is { IsEncryptionUnreadable: true })
        {
            throw new PdfUnsupportedFeatureException(
                "The document cannot be saved because its encryption dictionary cannot be read: its strings may still be encrypted and its streams cannot be decrypted.")
            {
                Code = PdfErrorCodes.EncryptionUnsupportedWrite,
            };
        }

        if (options.Mode == PdfSaveMode.Incremental)
        {
            return SaveIncremental(output, options);
        }

        // PDF/A forbids encryption, so the combination would write a file that cannot conform
        if (options.Encryption is not null && _pdfA is not null)
        {
            throw new PdfUnsupportedFeatureException(
                "PDF/A forbids encryption; save the document without PdfSaveOptions.Encryption, or do not enable PDF/A.")
            {
                Code = PdfErrorCodes.EncryptionPdfAForbidden,
            };
        }

        // Write the embedded fonts' programs, widths, and ToUnicode maps for the glyphs shown so far
        CompleteEmbeddedFonts();
        CompleteCatalogWriters();
        CompleteStructure();
        return DocumentWriter.Write(output, new FullSaveInput(this, _trailer, _version, IsEncrypted), options);
    }

    /// <summary>
    ///     Saves the document to a file, creating it or replacing its contents.
    /// </summary>
    /// <remarks>
    ///     The document is first written to memory, so a failed save leaves an existing file untouched, and the
    ///     file the document was opened from may be overwritten, because the document keeps its data in memory.
    ///     See <see cref="Save(Stream, PdfSaveOptions?)"/> for the save modes.
    /// </remarks>
    /// <param name="path">The path of the file to write; must not be null or empty.</param>
    /// <param name="options">The save options; <see langword="null"/> for the defaults.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="path"/> is null.</exception>
    /// <exception cref="ArgumentException">Thrown when <paramref name="path"/> is empty or the options are invalid.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown as described for <see cref="Save(Stream, PdfSaveOptions?)"/>.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown as described for <see cref="Save(Stream, PdfSaveOptions?)"/>.</exception>
    /// <exception cref="PdfFormatException">Thrown as described for <see cref="Save(Stream, PdfSaveOptions?)"/>.</exception>
    /// <exception cref="IOException">Thrown when the file cannot be written.</exception>
    /// <exception cref="UnauthorizedAccessException">Thrown when access to the file is denied.</exception>
    public PdfSaveResult Save(string path, PdfSaveOptions? options = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(path);
        using var buffer = new MemoryStream();
        var result = Save(buffer, options);
        using var file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
        buffer.WriteTo(file);
        return result;
    }

    /// <summary>
    ///     Saves the document to a new byte array.
    /// </summary>
    /// <remarks>
    ///     See <see cref="Save(Stream, PdfSaveOptions?)"/> for the save modes; use that overload when the positions
    ///     of tracked values are needed.
    /// </remarks>
    /// <param name="options">The save options; <see langword="null"/> for the defaults.</param>
    /// <returns>The saved file.</returns>
    /// <exception cref="ArgumentException">Thrown when the options are invalid.</exception>
    /// <exception cref="ObjectDisposedException">Thrown when the document has been disposed.</exception>
    /// <exception cref="InvalidOperationException">Thrown as described for <see cref="Save(Stream, PdfSaveOptions?)"/>.</exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown as described for <see cref="Save(Stream, PdfSaveOptions?)"/>.</exception>
    /// <exception cref="PdfFormatException">Thrown as described for <see cref="Save(Stream, PdfSaveOptions?)"/>.</exception>
    public byte[] ToArray(PdfSaveOptions? options = null)
    {
        using var buffer = new MemoryStream();
        Save(buffer, options);
        return buffer.ToArray();
    }

    /// <summary>
    ///     Writes an incremental update of the opened file, after checking that one can be written.
    /// </summary>
    /// <param name="output">The writable stream.</param>
    /// <param name="options">The validated options.</param>
    /// <returns>What was written.</returns>
    /// <exception cref="InvalidOperationException">
    ///     Thrown when the document was created or repaired, or the update would need an object number or a
    ///     <c>/Size</c> past <see cref="int.MaxValue"/>.
    /// </exception>
    /// <exception cref="PdfUnsupportedFeatureException">Thrown when the document is encrypted.</exception>
    private PdfSaveResult SaveIncremental(Stream output, PdfSaveOptions options)
    {
        // An update needs original bytes, unencrypted objects, and trustworthy offsets
        var store = _store ?? throw new InvalidOperationException(
            "A created document has no original file to update; save it in full instead.");
        if (store.IsEncrypted)
        {
            throw new PdfUnsupportedFeatureException(
                "Incremental updates of encrypted documents are not supported; save in full, with PdfSaveOptions.Encryption to protect the copy again.")
            {
                Code = PdfErrorCodes.EncryptionUnsupportedWrite,
            };
        }

        if (store.IsRepaired || store.Sections.Count == 0)
        {
            throw new InvalidOperationException(
                "A repaired document has no reliable cross-reference data to update; save it in full instead.");
        }

        // Complete the embedded fonts before collecting the changes, so their final objects are written
        CompleteEmbeddedFonts();
        CompleteCatalogWriters();
        CompleteStructure();

        // Append to the newest section, in the original's offset convention
        var newest = store.Sections[^1];
        var input = new IncrementalSaveInput(
            store.Data,
            newest.Offset,
            newest.IsStream,
            store.OffsetBase,
            _trailer,
            PreviousSize(store),
            _tracker.CollectChanges(store.LoadedObjects),
            this);
        return IncrementalWriter.Write(output, input, options);
    }

    /// <summary>
    ///     Writes what the outline, named destination, and embedded file builders hold into the catalog.
    /// </summary>
    /// <remarks>
    ///     Called before every save, and by each builder's reader when it is used; each builder does nothing when
    ///     nothing changed since it last wrote, and the objects it wrote are reused by later writes.
    /// </remarks>
    /// <exception cref="ArgumentException">Thrown when a destination's page is not a page of the document.</exception>
    /// <exception cref="InvalidOperationException">Thrown when no object number is left for an object to write.</exception>
    private void CompleteCatalogWriters()
    {
        CompletePdfA();
        _outlineBuilder?.Complete();
        _namedDestinationBuilder?.Complete();
        _embeddedFileBuilder?.Complete();
    }
}
