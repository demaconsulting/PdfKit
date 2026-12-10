---
title: Page ranges
summary: The page-range syntax that text, merge, and pages share.
aliases:
  - ranges
tags:
  - reference
order: 3
see-also:
  - text
  - merge
  - pages
examples:
  - name: open-range
    kind: command
    language: shell
    description: Print page 2 to the last page.
    content: '{{tool}} text sample.pdf --pages 2-'
    expect: '--- Page 3 ---'
  - name: out-of-range
    kind: command
    language: shell
    description: A page that the file does not have is an error. Exits 1.
    content: '{{tool}} text sample.pdf --pages 9'
    exit: 1
    expect: 'out of range'
---
Pages are numbered from 1. A page-range list is a comma-separated list of items:

| Item | Pages |
| --- | --- |
| `N` | Page N. |
| `N-M` | Pages N to M, with M not before N. |
| `N-` | Page N to the last page ([[#open-range]]). |

The pages keep the order in which the list names them, so `3,1-2` is page 3, then pages 1 and 2. A page that is
named twice appears twice for `merge` and `pages --select`; `text` and `pages --delete` use each page once.

A list that is empty or malformed, names page 0, runs backwards, or names a page that the file does not have is
an error with exit code 1 ([[#out-of-range]]). Nothing is written when a range is invalid.

**Rotations.** `pages --rotate` takes a list of `angle:pages` entries, such as `90:2-5,180:7`. The angle is 90,
180, or 270 degrees clockwise and is added to the rotation that the page already has. To rotate a page by two
entries, name it in both, as in `90:2,90:2`.

**Ranges after a file name.** `merge` takes a range list after a colon behind a file name, as in `a.pdf:1-3,5`.
The part after the last colon counts as a range list only when it has just digits, commas, and hyphens, and the
whole argument is not an existing file.
