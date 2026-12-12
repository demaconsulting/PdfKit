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
  - name: decorations
    kind: command
    language: shell
    description: Print the text with the running headers, footers, and page numbers kept in place.
    content: '{{tool}} text sample.pdf --include-decorations'
    expect: '--- Page 1 ---'
  - name: issues
    kind: command
    language: shell
    description: Print the text and report on stderr what could not be read cleanly.
    content: '{{tool}} text sample.pdf --show-issues'
    expect: '--- Page 1 ---'
---
`{{tool}} text <file> [--pages <list>] [--raw] [--include-decorations] [--show-issues] [--password <text>]` prints the
text of a file.

By default the text is in **reading order**. A file with a usable tag tree is read in the order of its tags;
otherwise the page geometry decides, with columns, headers, and footers recognized and **left out**. With
`--include-decorations` the running headers, footers, page numbers, and margin texts are kept in their reading
position instead: a header comes before the body, and a footer or page number after it. Decorations are found by
comparing the pages that are printed, so a header needs at least three pages in the printed range (two for page
numbers) and is found only in the top or bottom margin band. With `--raw` the text is in
**content order**, exactly as the content stream draws it, which is fast and predictable but can scramble columns
([[#raw]]).

**Page separators.** Every page is introduced by a line `--- Page N ---`, where N is the page number in the file, and
is followed by its text and an empty line. The separators are always printed, also for a single page, so a script
can split the output on them ([[#pages]]). `--pages` takes a page-range list (see [[page-ranges]]); without it, all
pages are printed.

The output is UTF-8 text without a byte order mark: the tool sets the console encoding itself, so non-ASCII text also
shows correctly on a Windows console, and a redirected file is UTF-8.

**Issues.** A file can be damaged or odd in ways the extraction tolerates: malformed content, a font with defects,
glyphs that have no Unicode text (for example a CID font without a ToUnicode map, whose text then shows as
replacement characters), or a limit that cut the text short. With `--show-issues` each such problem is written to
**stderr** as a warning line `page N: [Severity] Kind: Message` (problems of the whole document start with
`document:`), and `page N: K glyphs had no Unicode mapping` summarizes the glyphs without text. The text on stdout and
the exit code do not change, `--silent` suppresses the warnings, and `--log` records them. The format is for people,
not for scripts.
