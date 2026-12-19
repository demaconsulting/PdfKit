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
  - name: hidden
    kind: command
    language: shell
    description: Print the text without the text a reader cannot see.
    content: '{{tool}} text sample.pdf --hidden exclude'
    expect: '--- Page 1 ---'
  - name: annotations
    kind: command
    language: shell
    description: Print the text of form fields, free text, and stamps after each page's text.
    content: '{{tool}} text sample.pdf --annotations all'
    expect: '--- Page 1 ---'
---
`{{tool}} text <file> [--pages <list>] [--raw] [--include-decorations] [--hidden include|mark|exclude]
[--annotations <kinds>] [--show-issues] [--password <text>]` prints the text of a file.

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

The output is UTF-8 text without a byte order mark, also on a Windows console.

**Issues.** A file can be damaged or odd in ways the extraction tolerates: malformed content, a font with defects,
glyphs that have no Unicode text (for example a CID font without a ToUnicode map, whose text then shows as replacement
characters), or a limit that cut the text short. With `--show-issues` each such problem is written to **stderr** as a
warning line `page N: [Severity] Kind: Message (code)` (the stable code of the issue, such as `font.defect`; problems of
the whole document start with `document:`), and `page N: K glyphs had no Unicode mapping` summarizes the glyphs without
text. The text on stdout and the exit code do not change, `--silent` suppresses the warnings, and `--log` records them.

**Hidden text.** A PDF can hold text that a reader never sees but that a text extractor returns: the invisible text
layer of a scanned page (also a hiding place for words an attacker chooses), text drawn with zero opacity or zero
size, clipped away or placed outside the crop box, or in a layer (optional content) that is off by default.
Conservative heuristics also catch text with the color of its background (white on white, also in a hairline box or a
ruled cell) or almost that color, text covered by a later opaque rectangle or image, text below the minimum visible
size or squeezed to a sliver, and glyphs that draw nothing. Text PdfKit cannot judge from the content (under a soft
mask, or white or black over an image) is **undetermined**: render the page to check.
`--hidden` chooses what the command does with it ([[#hidden]]):

- `include` (the default) prints everything, as earlier versions did, and writes nothing extra.
- `mark` prints everything, and in the reading-order text wraps text no reader sees as `[hidden: ...]`, so it cannot
  pass for visible text. With `--raw` the text is the plain concatenation, so only the warning below is added.
- `exclude` leaves the hidden text out of the output.

For `mark` and `exclude`, every page with hidden glyphs also gets a warning on **stderr**,
`page N: K hidden glyphs (invisible render mode: K)`, and one with undetermined glyphs a line like `page N: K glyphs
with undetermined visibility (soft masked: K); render the page to check`; `--silent` suppresses them. Undetermined
text is never wrapped or left out.
**Security:** if the text goes to a language model, hidden text is an injection vector, so use `exclude` (or `mark` and
review the warnings). The heuristics are conservative (for example, text over a non-solid background is not
detected), so no warning is not proof that all text is visible.

**Annotation text.** Filled-in form fields, free-text notes, and stamps draw their text from the annotation's
appearance, not from the page content, so the text of a form is empty without it. `--annotations <kinds>` takes a
comma-separated list of `widgets` (form fields), `freetext`, `stamps`, `others` (every other annotation except
popups), or `all`, and is off by default, so earlier output does not change ([[#annotations]]). The text of the
selected annotations follows the text of its page after a blank line, one line each: `[field Name] value` for a form
field, `[FreeText] text` or `[Stamp] text` for the others, with line breaks in the text shown as spaces. The lines are
never part of the reading order, and the page's text and structure are what they are without the option. A widget
without a usable appearance, or whose form asks viewers to regenerate the appearances, is reported with the value of
its field; password fields are never printed. Annotations that are hidden, not viewable, or in a layer that is off are
left out. With `--raw` the text of each annotation follows the page text as a plain line, without a label.
