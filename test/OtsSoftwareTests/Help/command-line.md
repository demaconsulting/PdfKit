---
title: Command-line options
summary: Every option of the sample tool.
tags:
  - reference
order: 2
see-also:
  - getting-started
examples:
  - name: unknown-option
    kind: command
    language: shell
    description: An unknown argument is an error. Exits 1.
    content: '{{tool}} --unknown'
    exit: 1
    expect: "Error: Unsupported argument '--unknown'"
---

| Option | Meaning |
| --- | --- |
| `--version` | Print only the version. |

An unknown argument prints `Error: ...` and exits 1 ([[#unknown-option]]).
