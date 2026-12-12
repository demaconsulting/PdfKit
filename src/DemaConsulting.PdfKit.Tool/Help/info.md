---
title: info
summary: Print version, pages, encryption, tags, and signatures of a PDF file.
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
- **Signatures**: how many, and how many are intact. Use `verify` for the details.
- **Document information**: title, author, subject, keywords, creator, producer, dates, and custom entries.

A file that cannot be found or read is an error ([[#missing]]).
