---
title: check-pdfa
summary: Check a PDF file for common PDF/A-3 violations (not a conformance validator).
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
---
`{{tool}} check-pdfa <file> [--password <text>]` checks a file for common violations of PDF/A-3 (ISO 19005-3) that
PdfKit can test, and prints one line per issue as `Kind: message (code)` ([[#check]]).

**This is not a conformance validator.** It looks for common violations only. A clean result shows that none of
the tested rules was broken; it does not show that the file conforms to PDF/A. Use veraPDF (<https://verapdf.org>) to
validate or certify PDF/A conformance.

The checks cover, among others: the PDF/A identification in the XMP metadata; the tagged structure and language of
level A; the file identifier, header version, and encryption; the output intent and its ICC profile; the XMP
extension schemas and the agreement of the XMP properties with the information dictionary; embedded fonts and their
Unicode maps; filters, actions, and features that PDF/A forbids; and the association of embedded files.

When there are no issues the command prints `No common PDF/A-3 violations found.` and exits 0. With issues it prints
`PDF/A check failed: N issues found.` and exits 1. The note about veraPDF is printed in both cases.
