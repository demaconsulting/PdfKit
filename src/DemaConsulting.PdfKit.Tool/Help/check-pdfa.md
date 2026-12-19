---
title: check-pdfa
summary: Check a file for common violations of a PDF/A level (not a validator).
aliases:
  - pdfa
tags:
  - reference
order: 13
see-also:
  - commands
  - check-ua
  - info
examples:
  - name: check
    kind: command
    language: shell
    description: A file that is not PDF/A has issues. Exits 1.
    content: '{{tool}} check-pdfa sample.pdf'
    exit: 1
    expect: 'PDF/A check failed'
  - name: level
    kind: command
    language: shell
    description: A file that does not claim the level that --level names is reported, never silently passed. Exits 1.
    content: '{{tool}} check-pdfa sample.pdf --level 4'
    exit: 1
    expect: 'MissingIdentification'
---
`{{tool}} check-pdfa <file> [--level <level>] [--password <text>]` checks a file for common violations of the PDF/A
level it claims, or of the level `--level` names, that PdfKit can test, and prints one line per issue as
`Kind: message (code)` ([[#check]]).

`--level` is one of `1a`, `1b`, `2a`, `2b`, `2u`, `3a`, `3b`, `3u`, `4`, `4e`, or `4f`; the prefixes `A` and `PDF/A-`
and any case are accepted (`2b`, `A2b`, and `PDF/A-2b` are the same level). Without it the command checks the level the
XMP metadata claims. A file without a claim gets `MissingIdentification` and is also checked as PDF/A-3b. The first line
says which level was checked and why, for example `Checked as PDF/A-2b (claimed by the XMP metadata)`.

This version checks PDF/A-1, PDF/A-2, PDF/A-3, and PDF/A-4 (including 4e and 4f). A claim of a part that it does not
check (a part that does not exist, such as PDF/A-9) is reported as `UnsupportedConformance` and nothing else is
checked, so a file that was not checked never looks clean. A file that does not claim the level that `--level` names
gets `MissingIdentification` or `IdentificationMismatch` ([[#level]]).

**This is not a conformance validator.** It looks for common violations only. A clean result shows that none of
the tested rules was broken; it does not show that the file conforms to PDF/A. Use veraPDF (<https://verapdf.org>) to
validate or certify PDF/A conformance.

The checks cover, among others: the PDF/A identification in the XMP metadata (for PDF/A-4 also `pdfaid:rev`); the
tagged structure and language of level A; the file identifier, header version (PDF 2.0 for PDF/A-4), and encryption;
the output intent and its ICC profile; the XMP extension schemas (not in PDF/A-4); embedded fonts and their Unicode
maps; filters, actions, annotation types, and features that PDF/A forbids (for PDF/A-1 also transparency, optional
content, embedded files, cross-reference and object streams, and JPEG 2000 images; for PDF/A-4 an information
dictionary and additional-action keys that the part does not allow); and the embedded files that the level requires
(associated files for PDF/A-3, PDF/A attachments for PDF/A-2 and PDF/A-4, and at least one file for PDF/A-4f).

When there are no issues the command prints `No common PDF/A-2b violations found.` (the level that was checked) and
exits 0. With issues it prints `PDF/A check failed: N issues found.` and exits 1. The note about veraPDF is printed in
both cases.
