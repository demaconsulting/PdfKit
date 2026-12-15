---
title: metadata
summary: Show or change the document information and XMP metadata of a PDF file.
tags:
  - reference
order: 9
see-also:
  - commands
  - info
examples:
  - name: show
    kind: command
    language: shell
    description: Print the document information and whether XMP metadata exists.
    content: '{{tool}} metadata sample.pdf'
    expect: 'XMP metadata: none'
  - name: set
    kind: command
    language: shell
    description: Set a title and a custom entry in a new file.
    content: '{{tool}} metadata sample.pdf -o titled.pdf --set Title=Report --set Project=Apollo'
    expect: 'Wrote titled.pdf'
  - name: needs-output
    kind: command
    language: shell
    description: A change needs an output file. Exits 1.
    content: '{{tool}} metadata sample.pdf --set Title=Report'
    exit: 1
    expect: 'output file is required'
---
`{{tool}} metadata <file> [-o <out.pdf>] [--set Key=Value]... [--remove Key]... [--xmp <file.xml>]
[--xmp-out <file.xml>] [--password <text>]`

**Without changes** the command prints the document information and whether the file has XMP metadata
([[#show]]). **With `--set`, `--remove`, or `--xmp`** it needs `-o` and writes a new file ([[#set]], [[#needs-output]]);
`-o` without a change is an error.

- `--set Key=Value` sets an entry; the text after the first `=` is the value. Repeat it for several entries.
- `--remove Key` removes an entry. Removals are applied before settings.
- `--xmp <file.xml>` replaces the XMP metadata with the XML in the file.
- `--xmp-out <file.xml>` writes the XMP metadata of the file to an XML file, and needs no `-o`. It is an error when
  the file has no XMP metadata.

The keys `Title`, `Author`, `Subject`, `Keywords`, `Creator`, `Producer`, `CreationDate`, `ModDate` (or
`ModificationDate`), and `Trapped` are matched without regard to case. Any other key is a custom text entry. The two
dates are written
in ISO 8601 (`yyyy-MM-dd`, or `yyyy-MM-ddTHH:mm[:ss[.fraction]]` with an optional `Z` or offset such as `+01:00`; other
formats are an error) and read as UTC when they have no offset; they print the same way. `Trapped` is `True`, `False`,
or `Unknown` in any case (anything else is an error), is stored as a name, and prints in that spelling;
`--remove Trapped` removes it.
