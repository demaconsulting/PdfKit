---
title: info
summary: Print version, pages, tags, layers, forms, files, fonts, scripts, signatures.
tags:
  - reference
order: 4
see-also:
  - commands
  - verify
examples:
  - name: summary
    kind: command
    language: shell
    description: Print the summary of a file.
    content: '{{tool}} info sample.pdf'
    expect: 'Pages: 3'
  - name: missing
    kind: command
    language: shell
    description: A file that does not exist is an error. Exits 1.
    content: '{{tool}} info missing.pdf'
    exit: 1
    expect: 'File not found'
---
`{{tool}} info <file> [--password <text>]` prints a summary of one file ([[#summary]]):

- **PDF version**, and a note when the file was damaged and the tool rebuilt its structure in memory.
- **Pages**: the page count, then one line per group of pages with the same size and rotation, as `pages 1-2,5:
  MediaBox 612 x 792 pt, CropBox 612 x 792 pt, rotation 0`. Sizes are in points (1/72 inch).
- **Encrypted** and the number of **revisions** (incremental updates) of the file. For an encrypted file the lines
  below `Encrypted: yes` show the security handler (with `/V` and `/R`), the algorithm and key length, the crypt
  filters, whether metadata is encrypted, the permissions with the raw `/P` value, and which password opened the file
  (`owner password`, `user password`, or `empty user password`). Permissions are reported only; the tool does not
  enforce them.
- **Tagged**: whether the file has a tag tree, and whether that structure is usable for reading order.
- **Optional content**: for a file with layers, `Optional content: N groups (M off by default)` and one line per
  group (the first 50, then `... and K more`) as `Layer name (off by default; intent View; print ON)`: whether the
  layer is on in the default configuration for viewing, its intent, and whether it is on for printing. Text in a layer
  that is off is hidden text (see `text --hidden`). Nothing is printed for a file without layers.
- **Form**: for a file with an interactive form (AcroForm),
  `Form: N fields (M filled, K signed), NeedAppearances yes|no`: the number of fields that hold values, how many of them
  are filled (text and choice fields with a value, buttons that are on), how many signature fields hold a signature, and
  whether the form asks viewers to regenerate the appearances of its fields, so that the stored appearances may not show
  the current values (`text --annotations` then reads the values of the fields). `, incomplete` is added when a limit
  cut the reading of a very large form short. Nothing is printed for a file without a form.
- **Language**: `Language: en-US`, the document language the file declares, with control characters shown as spaces.
  Nothing is printed for a file without a language.
- **Page labels**: `Page labels: page 1 = "i", page 3 = "1"`, the printed label of the first page, of the first page of
  each later label range, and of the last page (at most four examples, the last one the last page). Nothing is printed
  for a file without page labels.
- **Embedded files**: `Embedded files: N (A attachment annotations, B in the name tree, C associated), portfolio
  yes|no`: the number of attached files and where they are reached (a file reached from several places counts in each;
  a place without files is left out), whether the file is a portfolio, and `, incomplete` when a limit cut the reading
  short. Nothing is printed for a file with neither files nor a portfolio description.
- **Display**: `Display: page layout OneColumn, page mode UseOutlines, display title yes`: how a viewer opens the file
  (the page layout and page mode names, and whether the viewer preferences ask it to show the document title instead of
  the file name). Nothing is printed when all three are the defaults (a single page, no panel, no title display).
- **Linearized**: `Linearized: yes (valid)` or `Linearized: yes (not valid)` for a linearized (fast web view) file; a
  file changed after it was linearized is not valid. Nothing is printed for a file that is not linearized.
- **Fonts**: `Fonts: N (all embedded)` or `Fonts: N (M not embedded: Helvetica, Courier)`: the number of fonts the pages
  use (the fonts of pages, forms, patterns, annotation appearances, and Type 3 fonts, without reading the content) and
  the names of the ones whose font program is not embedded, at most five, then `and K more`; a standard 14 font without
  a font file is not embedded. `, incomplete` is added when a limit cut the reading short. Nothing is printed for a file
  without fonts.
- **JavaScript**: `JavaScript: N scripts` (`1 script`): how many scripts the file carries (in the name tree, the open
  action, additional actions, links, and form fields), counted and never run. `, incomplete` is added when a limit cut
  the reading short, so that the count is a lower bound. Nothing is printed for a file without scripts.
- **PDF/A and PDF/UA**: `PDF/A: PDF/A-2b` and `PDF/UA: PDF/UA-1`, the identification the XMP metadata declares (each
  only when declared). The tool reports the claim and does not validate it; use `check-ua` for accessibility checks.
- **Signatures**: how many, and how many are intact. Use `verify` for the details.
- **Document information**: title, author, subject, keywords, creator, producer, dates, and custom entries.

A file that cannot be found or read is an error ([[#missing]]).
