### PdfXmpProperties

![Document Structure](DocumentView.svg)

#### Purpose

The `PdfXmpProperties` unit reads, writes, and removes custom text properties of a document's XMP metadata in a
namespace the caller names (ISO 16684-1 for XMP, ISO 19005 for the PDF/A extension schemas). Documents carry named facts
that other tools read later: a content digest, an identifier, an approver. The document information dictionary holds
custom text entries (`PdfDocumentInfo.SetCustomEntry`), but PDF/A-4 allows only `/ModDate` in that dictionary and
machines prefer XMP, so the facts belong in XMP, where PDF/A-1 to PDF/A-3 require every property outside the predefined
schemas to be declared in an extension schema description. The unit exists so that a caller sets one property with one
call and gets a valid packet: the property element, the prefix binding, and the declaration are written together,
whether or not the document is a PDF/A document, so the order of the calls, a change of the PDF/A part, and the save of
the signer cannot separate them.

Source files (`src/DemaConsulting.PdfKit.Core/Document/`): `PdfDocument.XmpProperties.cs` (the public members
`FindXmpProperty`, `GetXmpProperties`, and `SetXmpProperty`) and `XmpPropertyEditor.cs` (the internal editor). The
helpers of the packet that the PDF/A output already owns (`PdfAMetadata`: the namespaces, `GetOrAddRdf`,
`AddDescription`, `NewPacket`, the schema description readers, `IsManagedNamespace`, and the property-level
`FindUndeclaredProperties`) belong to the `PdfAOutput` unit and are shared by the internals. The decoding, parsing, and
writing of the packet (`GetXmpMetadataDocument`, `SetXmpMetadata(XDocument)`) belong to the `PdfDocument` unit.

#### Data Model

- **PdfDocument** (public sealed partial class, the part in `PdfDocument.XmpProperties.cs`):
  `string? FindXmpProperty(string namespaceUri, string name)`,
  `IReadOnlyDictionary<string, string> GetXmpProperties(string namespaceUri)`, and
  `void SetXmpProperty(string namespaceUri, string prefix, string name, string? value, string? description = null)`. No
  new public type: values are strings only (XMP `Text`), which is a deliberate limit; callers format numbers and dates,
  and a typed API would need value types, `Seq`, `Bag`, and `Alt` in the declarations.
- **XmpPropertyEditor** (internal static class): `ValidateLookup`, `ValidateWrite`, `Find`, `ReadAll`, and `Edit`; it
  holds no state.
- The reserved prefixes (`rdf`, `x`, `dc`, `xmp`, `pdf`, `pdfaid`, `pdfuaid`, `pdfaExtension`, `pdfaSchema`,
  `pdfaProperty`, `pdfaType`, `pdfaField`, `xmpMM`, `xmpRights`, `xmpBJ`, `xmpTPg`, `photoshop`, `tiff`, `exif`) and the
  bound of 1,000 descriptions for reading (shared with `PdfXmpInfo`).

#### Key Methods

**FindXmpProperty / GetXmpProperties**: check the arguments, throw `ObjectDisposedException` for a closed document, then
read the packet with `GetXmpMetadataDocument`; a `PdfException` (no readable metadata) gives `null` or an empty
dictionary. `ReadAll` walks the `rdf:Description` elements below the `rdf:RDF` elements (at most 1,000) and takes from
each its attributes of the namespace, then its child elements of the namespace; an element without child elements is
its text, and an element that has an `rdf:Alt`, `rdf:Seq`, or `rdf:Bag` is the text of the `x-default` item (ignoring
case) or else the first item without child elements; any other structure gives no value. The first occurrence of a local
name wins, in packet order (an `OrderedDictionary`); values are not cut, so the exact text comes back.

**SetXmpProperty**: `ValidateWrite` refuses the arguments first (see Error Handling), then the method reads the packet
(`GetXmpMetadataDocument`, which throws `PdfFormatException` for a packet that cannot be read, so a damaged packet is
never replaced silently), lets `Edit` change a copy of it, and writes the result with `SetXmpMetadata(XDocument)` only
when `Edit` returns a packet (it returns `null` when `XNode.DeepEquals` finds the result equal to the original, the
pattern `PdfAMetadata.Write` uses). Setting an equal value again therefore adds no stream and no incremental revision.

**Edit with a value**: gets or adds the `rdf:RDF` element and the first description (the helpers of `PdfAMetadata`),
then `WriteValue`, which looks at every description of the packet. The first plain element of the property that has a
prefix and no attributes, in any description, keeps its place and gets the new text. Without one, the first occurrence
in any other form (an attribute, or an element with attributes or a structure) is replaced in its own description: an
element by the new element in its place, an attribute by the new element at the end of the description. Without any
occurrence, the new element goes to the first description of the packet that has the namespace in scope with a prefix,
else to the first description. Every other attribute and element of the property is removed from every description. The
prefix is decided by `ResolvePrefix` before anything changes: the prefix the description that receives the element
already has in scope for the namespace (its own `xmlns` attribute or one of an enclosing element such as `rdf:RDF` or
`x:xmpmeta`) is used and the requested one ignored; otherwise the requested prefix is bound on that description, and a
request for a prefix that any `xmlns` attribute anywhere in the packet binds to another namespace is refused with
`ArgumentException`, so a namespace never gets a second prefix and a prefix never changes meaning. `Declare` then finds
the complete extension schema description of the namespace (every `rdf:li` of a `pdfaExtension:schemas` bag anywhere in
the packet that names the namespace; the incomplete ones are removed), creates one in the first bag, or a new bag on the
first description (with the prefixes `pdfaExtension`, `pdfaSchema`, and `pdfaProperty` declared where the bag lives),
and keeps it in step: the `pdfaSchema:prefix` is set to the prefix the packet uses, a missing property is added, and a
property declaration that is not a `Text` value type with a category `external` or `internal` and a description is
replaced. A new declaration is `pdfaProperty:name`, `valueType` `Text`, `category` `external`, and the description: the
text given, else a valid existing one, else `Custom property {name}`; a given description replaces an existing one. The
markup is the one the PDF/UA schema description already uses (`rdf:li` with `rdf:parseType="Resource"` in an `rdf:Bag`,
properties in an `rdf:Seq`), which veraPDF accepts.

**Edit with a null value (removal)**: a packet that is missing gives nothing to write. Otherwise the property is
removed from every description as an attribute and as elements, and from every schema description of the namespace its
declaration; a schema description without a property is removed, and the `pdfaExtension:schemas` element when its bag
becomes empty. A removal that finds nothing leaves the packet equal, so nothing is written.

**PDF/A interplay.** `PdfAMetadata.Write` removes only its managed properties (`pdfaid`, Dublin Core, PDF, and XMP Basic
ones), keeps the existing bag, and adds the PDF/UA schema description to the first bag, so the custom properties and
their declarations survive `EnablePdfA` in either order, which runs before every save. Custom entries of the information
dictionary are not mirrored into XMP: ISO 19005-1 requires equivalence only for the standard entries, ISO 19005-2 and
19005-3 have no such rule, and ISO 19005-4 allows only `/ModDate` in the dictionary. The checker side is the
property-level rule of `PdfAChecker`: `PdfAMetadata.FindUndeclaredProperties` reports each property of a namespace that
is not predefined and whose description is complete but does not declare it, as `MissingExtensionSchema` (parts 1 to 3
only).

**Signing.** Properties written before signing are part of the bytes the signature covers (the signer saves pending
edits as their own revision first). A write after signing is a later revision: the signature's digest and signature
value stay valid, but the change analysis of `PdfSignatureVerifier` classifies the change as `Other`, which no signature
permits, so the signature no longer counts as intact unless the analysis is switched off. The documents say "write
before signing".

#### Error Handling

`ValidateWrite` throws `ArgumentNullException` for a null namespace, prefix, or name, and `ArgumentException` for an
empty one; a namespace that is not an absolute URI (`Uri.TryCreate`, a check that the name is well formed only) or that
has white space or control characters or characters XML cannot hold; a namespace that PDF/A or PdfKit manages (every
predefined schema namespace, RDF, XML, `xmlns`, `adobe:ns:meta/`, and the PDF/UA identification); a prefix that is not
an NCName, starts with `xml` (any case), or is reserved; a name that is not an NCName; a value or description with a
character XML cannot hold or a carriage return (XML readers normalize it, so it could not be read back exactly); and an
empty or white space description. All of it happens before the document is touched, so a refused call changes nothing. A
packet that cannot be read makes `SetXmpProperty` throw `PdfFormatException` (`PdfUnsupportedFeatureException` for an
unknown filter) and leaves the packet unchanged; the find and list methods never throw for the content of a document.
`ObjectDisposedException` is thrown by every member for a closed document.

**Security.** The packet is parsed by the existing safe reader (document type definitions prohibited, no resolver), so
entities cannot expand and nothing is fetched. A namespace name is an identifier compared as ordinal text and never
fetched, and no security decision depends on it or on any path: the managed-namespace check only protects the output
from writing a property that the PDF/A synchronization would overwrite or that would break the extension schema markup,
and the URI check only requires a well-formed name. Reads are bounded at 1,000 descriptions; the size of a value is
bounded by the stream limits of the decoder.

**Approximations (the contract).** Only simple text is written; structured values, qualifiers, and language
alternatives are read as described above and never written. A namespace bound as the default namespace of the packet is
treated as unbound. `SetXmpMetadata` and `RemoveXmpMetadata` replace or drop the whole packet, so raw XMP is set first
and properties after it. The generated schema name is `Custom properties ({prefix})`.

#### Dependencies

- **PdfDocument** — `GetXmpMetadataDocument` and `SetXmpMetadata(XDocument)` read and write the packet;
  `ThrowIfDisposed`.
- **PdfAOutput** — `PdfAMetadata` provides the namespaces, the packet helpers, and the schema description readers.
- **PdfXmpInfo** — the bound on descriptions (`MaxDescriptions`).
- **PdfException** — the damage that the reading methods tolerate.
- **System.Xml.Linq** and **System.Xml** (consumed, part of .NET) — `XDocument`, `XElement`, `XNamespace`, and the name
  and character checks of `XmlConvert`.

#### Callers

- Applications — set and read named facts of a document.
- **PdfDocumentSigner** (PdfKit.Signing) — signs a document that carries properties; it does not call the unit.
