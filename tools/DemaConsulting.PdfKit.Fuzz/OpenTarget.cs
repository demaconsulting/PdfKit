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

using DemaConsulting.PdfKit.Objects;

namespace DemaConsulting.PdfKit.Fuzz;

/// <summary>
///     Target 1: opening a document (cross-reference tables and streams, repair, object streams, the trailer,
///     encryption with a wrong or empty password, and incremental updates), reading its objects, and saving it.
/// </summary>
internal sealed class OpenTarget : FuzzTarget
{
    private static readonly string?[] Passwords = [null, string.Empty, SeedDocuments.UserPassword, "wrong"];

    /// <inheritdoc />
    public override string Name => "open";

    /// <inheritdoc />
    public override string Description => "PdfDocument.Open: xref, repair, object streams, trailer, encryption, incremental updates, save";

    /// <inheritdoc />
    public override bool PdfAware => true;

    /// <inheritdoc />
    public override IEnumerable<byte[]> Seeds(SeedContext context) =>
        context.Fixtures("*.pdf").Where(f => f.Length < 100_000).Concat(SeedDocuments.Documents(context, includeEncrypted: true));

    /// <inheritdoc />
    public override void Run(byte[] input)
    {
        // Every fourth input is opened with small limits as well, so that the limit paths run on small files.
        Exercise(input, PdfOpenOptions.Default, "open");
        if (input.Length > 0 && (input[^1] & 3) == 0)
        {
            var tight = new PdfOpenOptions
            {
                MaxParsedValues = 5000,
                MaxObjectStreamCacheBytes = 1 << 20,
                MaxDecodedObjectStreamBytes = 4 << 20,
                MaxObjectStreamBytes = 1 << 20,
                MaxCrossReferenceEntries = 1000,
                ValidatePages = true,
            };
            Exercise(input, tight, "open-tight");
        }
    }

    /// <summary>
    ///     Opens the input with each password until one works, and exercises the document.
    /// </summary>
    /// <param name="input">The file.</param>
    /// <param name="options">The open options.</param>
    /// <param name="site">The name of the variant.</param>
    internal static void Exercise(byte[] input, PdfOpenOptions options, string site)
    {
        foreach (var password in Passwords)
        {
            var document = Guard.Strict($"{site}", () => PdfDocument.Open(input, password, options));
            if (document == null)
            {
                continue;
            }

            using (document)
            {
                DocumentChecks.Everything(document, site);
            }

            return;
        }
    }
}

/// <summary>
///     Reads what a document offers, call by call, under the robustness contract.
/// </summary>
internal static class DocumentChecks
{
    /// <summary>
    ///     Reads the document-level members, walks the objects, and saves the document.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="site">The name of the variant.</param>
    public static void Everything(PdfDocument document, string site)
    {
        Guard.Tolerant($"{site}:IsRepaired", () => document.IsRepaired);
        Guard.Tolerant($"{site}:Issues", () => document.Issues.Select(i => i.Message + i.Code).ToList());
        Guard.Strict($"{site}:HeaderVersion", () => (document.HeaderVersion, document.Version, document.IsEncrypted, document.Encryption));
        Guard.Strict($"{site}:Trailer", () => document.Trailer.Count + document.Catalog.Count);
        Guard.Strict($"{site}:Info", () => (document.Info.Title, document.Info.Author, document.Info.CreationDate, document.Info.ModificationDate, document.Info.Trapped));
        Guard.Strict($"{site}:Language", () => document.Language);
        Guard.Strict($"{site}:Revisions", () => document.Revisions.Select(r => (r.Index, r.EndOffset, r.DefinedObjects.Count, r.Trailer.Count)).ToList());
        Guard.Strict($"{site}:Xmp", () => document.GetXmpMetadata());
        Guard.Strict($"{site}:XmpInfo", () => document.GetXmpInfo());
        Guard.Strict($"{site}:XmpDocument", () => document.GetXmpMetadataDocument());
        Guard.Strict($"{site}:PageCount", () => (document.PageCount, document.DeclaredPageCount));
        WalkObjects(document, site);
        Save(document, site);
    }

    /// <summary>
    ///     Reads every object the revisions define (up to a cap) and decodes the streams.
    /// </summary>
    /// <param name="document">The document.</param>
    /// <param name="site">The name of the variant.</param>
    public static void WalkObjects(PdfDocument document, string site)
    {
        var ids = Guard.Strict($"{site}:DefinedObjects", () => document.Revisions.SelectMany(r => r.DefinedObjects).Distinct().Take(300).ToList()) ?? [];
        var budget = 3000;
        foreach (var id in ids)
        {
            var value = Guard.Strict($"{site}:GetObject", () => document.GetObject(id));
            if (value != null)
            {
                Visit(document, value, site, ref budget, 0);
            }
        }
    }

    private static void Visit(PdfDocument document, PdfObject value, string site, ref int budget, int depth)
    {
        if (--budget < 0 || depth > 30)
        {
            return;
        }

        switch (value)
        {
            case PdfStream stream:
                Guard.Strict($"{site}:DecodeStream", () => stream.GetDecodedData(document, 8 << 20));
                Guard.Strict($"{site}:Decode", () => stream.Decode(document).Data.Length);
                foreach (var entry in stream.Dictionary)
                {
                    Visit(document, entry.Value, site, ref budget, depth + 1);
                }

                break;
            case PdfDictionary dictionary:
                foreach (var entry in dictionary)
                {
                    Visit(document, entry.Value, site, ref budget, depth + 1);
                }

                break;
            case PdfArray array:
                foreach (var item in array.Take(50))
                {
                    Visit(document, item, site, ref budget, depth + 1);
                }

                break;
            case PdfReference reference when depth < 3:
                var target = Guard.Strict($"{site}:Resolve", () => document.Resolve(reference));
                if (target != null)
                {
                    Visit(document, target, site, ref budget, depth + 1);
                }

                break;
        }
    }

    private static void Save(PdfDocument document, string site)
    {
        // The documented exceptions of saving are PdfFormatException (an object that cannot be read) and
        // InvalidOperationException (an update that is not possible, or an object that cannot be written).
        var saved = Guard.Strict($"{site}:Save", () => document.ToArray(), typeof(InvalidOperationException));
        if (saved != null && !document.IsRepaired)
        {
            Guard.Tolerant($"{site}:ReopenSaved", () =>
            {
                using var again = PdfDocument.Open(saved, SeedDocuments.UserPassword);
                _ = again.PageCount;
            });
        }

        Guard.Strict($"{site}:SaveObjectStreams", () => document.ToArray(new PdfSaveOptions { UseObjectStreams = true, CrossReferenceFormat = PdfCrossReferenceFormat.Stream }), typeof(InvalidOperationException));
        Guard.Strict($"{site}:SaveIncremental", () =>
        {
            using var output = new MemoryStream();
            document.Save(output, new PdfSaveOptions { Mode = PdfSaveMode.Incremental });
        }, typeof(InvalidOperationException));
    }
}
