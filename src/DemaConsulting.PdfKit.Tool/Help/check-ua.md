---
title: check-ua
summary: Check a PDF file for PDF/UA accessibility issues.
aliases:
  - ua
tags:
  - reference
order: 12
see-also:
  - commands
  - structure
  - check-pdfa
examples:
  - name: check
    kind: command
    language: shell
    description: A file without tags has issues. Exits 1.
    content: '{{tool}} check-ua sample.pdf'
    exit: 1
    expect: 'PDF/UA check failed'
---
`{{tool}} check-ua <file> [--password <text>]` checks a file against the structure rules of PDF/UA (accessible PDF)
that PdfKit can test, and prints one line per issue as `Kind (page N): message`; the page is left out for an issue
of the whole file ([[#check]]).

The checks cover, among others: whether the file is tagged and identified as PDF/UA; the document title and
language; whether all content is in the tag tree; alternate descriptions of figures and annotations; heading, list,
and table structure; the tab order; and whether the fonts are embedded.

When there are no issues the command prints `No PDF/UA issues found.` and exits 0. With issues it prints
`PDF/UA check failed: N issues found.` and exits 1. A clean result shows that the tested rules hold; it is not a
full conformance certificate.
