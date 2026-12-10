---
title: text
summary: Print the text of a PDF file in reading order, or in content order with --raw.
tags:
  - reference
order: 5
see-also:
  - commands
  - page-ranges
  - structure
examples:
  - name: pages
    kind: command
    language: shell
    description: Print the text of pages 1 and 2.
    content: '{{tool}} text sample.pdf --pages 1-2'
    expect: '--- Page 1 ---'
  - name: raw
    kind: command
    language: shell
    description: Print the text in the order the content stream draws it.
    content: '{{tool}} text sample.pdf --raw'
    expect: '--- Page 3 ---'
---
`{{tool}} text <file> [--pages <list>] [--raw] [--password <text>]` prints the text of a file.

By default the text is in **reading order**. A file with a usable tag tree is read in the order of its tags;
otherwise the page geometry decides, with columns, headers, and footers recognized. With `--raw` the text is in
**content order**, exactly as the content stream draws it, which is fast and predictable but can scramble columns
([[#raw]]).

**Page separators.** Every page is introduced by a line `--- Page N ---`, where N is the page number in the file, and
is followed by its text and an empty line. The separators are always printed, also for a single page, so a script
can split the output on them ([[#pages]]). `--pages` takes a page-range list (see [[page-ranges]]); without it, all
pages are printed.

The output is UTF-8 text without a byte order mark: the tool sets the console encoding itself, so non-ASCII text also
shows correctly on a Windows console, and a redirected file is UTF-8.
