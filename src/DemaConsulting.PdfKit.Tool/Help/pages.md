---
title: pages
summary: Select, delete, or rotate pages of a PDF file and write a new file.
tags:
  - reference
order: 8
see-also:
  - commands
  - page-ranges
  - merge
examples:
  - name: select
    kind: command
    language: shell
    description: Keep page 3, then page 1.
    content: '{{tool}} pages sample.pdf -o selected.pdf --select 3,1'
    expect: 'Wrote selected.pdf: 2 pages'
  - name: delete
    kind: command
    language: shell
    description: Remove page 2.
    content: '{{tool}} pages sample.pdf -o shorter.pdf --delete 2'
    expect: 'Wrote shorter.pdf: 2 pages'
  - name: rotate
    kind: command
    language: shell
    description: Turn page 1 clockwise by 90 degrees and page 3 by 180.
    content: '{{tool}} pages sample.pdf -o rotated.pdf --rotate 90:1,180:3'
    expect: 'Wrote rotated.pdf: 3 pages'
  - name: two-operations
    kind: command
    language: shell
    description: Exactly one operation is allowed. Exits 1.
    content: '{{tool}} pages sample.pdf -o out.pdf --select 1 --delete 2'
    exit: 1
    expect: 'exactly one'
---
`{{tool}} pages <file> -o <out.pdf> (--select <list> | --delete <list> | --rotate <list>) [--password <text>]
[--no-outlines] [--no-forms] [--no-structure]` changes the pages of one file and writes a new file.

Give **exactly one** operation per run ([[#two-operations]]). All page numbers then refer to the pages of the
input file, which keeps the meaning of every run clear. To combine operations, run the command again on its
output.

- `--select <list>` ([[#select]]) keeps the listed pages in the listed order; a page may be listed twice. The
  document information of the input is kept.
- `--delete <list>` ([[#delete]]) removes the listed pages. Deleting every page is an error.
- `--rotate <entries>` ([[#rotate]]) turns pages clockwise: entries are `angle:pages` with the angle 90, 180, or 270,
  such as `90:2-5,180:7`. The angle is added to the rotation the page already has.

The list syntax is in [[page-ranges]]. The output must not be the input. Bookmarks, form fields, and tag structure
follow the pages: a deleted page takes its bookmarks, its form fields, and its tagged content with it, and a
selection keeps those of the selected pages. `--no-outlines`, `--no-forms`, and `--no-structure` leave a kind of
feature out of a selection.
