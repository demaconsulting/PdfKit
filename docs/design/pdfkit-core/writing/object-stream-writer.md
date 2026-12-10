### ObjectStreamWriter

![Writing Structure](WritingView.svg)

#### Purpose

The `ObjectStreamWriter` unit packs objects into object streams (ISO 32000-2 §7.5.7). Its single responsibility is
the layout of an object stream: the header of object numbers and offsets, the bodies, and the stream dictionary.

Source file: `src/DemaConsulting.PdfKit.Core/Writing/ObjectStreamWriter.cs`.

#### Data Model

The unit is a static class with no state.

**MaxObjectsPerStream** (100): the largest number of objects in one stream. A reader decodes a whole object stream to
load any one of its objects, so the cap keeps loading cheap; callers split larger sets.

#### Key Methods

**Build(IReadOnlyList<(int Number, byte[] Body)> objects, bool compress)**: builds an object stream.

- *Algorithm*:
  1. Check that there are 1 to 100 objects, each with a positive number, a number no other object in the stream
     uses (the number-to-index mapping must be unambiguous), and a body.
  2. Write the header as `number offset` pairs separated by spaces and ending with a line feed, where each offset
     counts from the start of the first body; the header length is `/First`.
  3. Append each body followed by a line feed.
  4. Create the stream with `/Type /ObjStm`, `/N` (the object count), and `/First` through `PdfStream.Create`,
     Flate-encoded when `compress` is set.
- *Preconditions*: the bodies come from `ObjectSerializer.ToBytes`, and the objects are not streams and have
  generation 0 (the caller chooses them).
- *Postconditions*: the object at position `i` has index `i` in the stream, which is the index the caller writes in
  its compressed cross-reference entry.

#### Error Handling

`ArgumentException` for no objects, more than 100, a number that is not positive, or a number that appears twice;
`ArgumentNullException` for a
null list or body. These are caller defects; nothing is written.

#### Dependencies

- **PdfStream**, **PdfDictionary**, **PdfName**, **PdfObject** — the stream and its dictionary.
- **FilterPipeline** — compression, through `PdfStream.Create` (see *Filters*).
- **ObjectSerializer** — produces the bodies the caller passes in.

#### Callers

- **DocumentWriter** — when object streams are requested.
