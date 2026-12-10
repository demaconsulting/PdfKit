---
title: merge
summary: Combine pages of several PDF files into a new file.
tags:
  - reference
order: 7
see-also:
  - commands
  - page-ranges
  - pages
examples:
  - name: merge-ranges
    kind: command
    language: shell
    description: Merge all of a file with its first two pages.
    content: '{{tool}} merge -o merged.pdf sample.pdf sample.pdf:1-2'
    expect: 'Wrote merged.pdf: 5 pages from 2 files'
  - name: same-file
    kind: command
    language: shell
    description: The output must not be an input. Exits 1.
    content: '{{tool}} merge -o sample.pdf sample.pdf'
    exit: 1
    expect: 'is the input file'
---
`{{tool}} merge -o <out.pdf> <file>[:ranges] ... [--password <text>] [--no-outlines] [--no-forms] [--no-structure]
[--no-info]` copies the pages of the files, in the order given, into a new file ([[#merge-ranges]]).

A file name may be followed by `:` and a page-range list, as in `report.pdf:1-3,5`, to take only those pages (see
[[page-ranges]]). Without a range, all pages of the file are taken. The same file may be named more than once.

The new file holds the pages with everything they use (content, fonts, images, annotations) and what belongs to
them: the bookmarks that lead to the copied pages, the form fields of their widgets, and the tag structure of their
content. Bookmarks to pages that were not copied are left out. A form field whose name is already used gets a numeric
suffix (`Name_2`), and a signature field is copied empty, because a signature cannot survive a merge. The document
information is taken from the first input. `--no-outlines`, `--no-forms`, `--no-structure`, and `--no-info` leave
the matching feature out. `--password` applies to every input.

The output must not be one of the inputs ([[#same-file]]).
