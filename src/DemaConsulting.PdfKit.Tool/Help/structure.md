---
title: structure
summary: Print the tag tree of a tagged PDF file and its artifacts.
tags:
  - reference
order: 6
see-also:
  - commands
  - check-ua
examples:
  - name: untagged
    kind: command
    language: shell
    description: A file without tags says so. Exits 0.
    content: '{{tool}} structure sample.pdf'
    expect: 'not tagged'
---
`{{tool}} structure <file> [--password <text>]` prints the tag tree of a tagged file as an indented list, one
element per line:

```text
Document
  H1  "Annual report"
  P [Lang="de"] "Der Bericht ..."
  Figure [Alt="Revenue chart"]
```

Each line has the structure type, `Type -> Standard` when a role map turns a custom type into a standard one, then
`Lang`, `Alt` (the alternate description), and `ActualText` where the element has them, and a snippet of the text
the element holds directly (60 characters at most). Text of child elements is on their own lines.

After the tree come the **artifacts**: decorative content such as headers, footers, and page numbers, counted by
type, and the amount of text and images outside the structure. A file without a tag tree gets a message and
exit code 0 ([[#untagged]]); use `check-ua` to learn what is missing for accessibility.
