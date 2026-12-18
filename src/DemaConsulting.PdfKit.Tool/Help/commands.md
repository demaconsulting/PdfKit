---
title: Commands
summary: The PDF commands, their exit codes, and the options they share.
aliases:
  - pdf-commands
tags:
  - reference
order: 2
see-also:
  - info
  - text
  - structure
  - merge
  - pages
  - metadata
  - decrypt
  - verify
  - check-ua
  - check-pdfa
  - page-ranges
examples:
  - name: no-such-command
    kind: command
    language: shell
    description: An unknown command is an error that lists the commands. Exits 1.
    content: '{{tool}} bogus'
    exit: 1
    expect: "Error: Unknown command 'bogus'"
---
Every PDF command is the first argument that is not an option, followed by its own arguments:
`{{tool}} <command> <file> [options]`. The commands are:

| Command | What it does |
| --- | --- |
| `info` | Prints version, pages, encryption, tags, layers, forms, labels, attachments, PDF/A and PDF/UA, signatures. |
| `text` | Prints the text of the pages. |
| `structure` | Prints the tag tree. |
| `merge` | Combines pages of several files. |
| `pages` | Selects, deletes, or rotates pages. |
| `metadata` | Shows or changes document information and XMP. |
| `decrypt` | Writes an unencrypted copy. |
| `verify` | Verifies signatures and timestamps. |
| `check-ua` | Checks for PDF/UA accessibility issues. |
| `check-pdfa` | Checks for common violations of the claimed or a named PDF/A level; not a conformance validator. |

Run `{{tool}} help <command>` for the options and examples of one command; [[page-ranges]] explains the page
lists. The global options of [[command-line]] (`--silent`, `--log`, and the others) work with every command,
before or after it.

**Input and output.** A command that reads a file takes its path as an argument. Every command that reads an encrypted
file accepts `--password <text>`; the tool never asks for a password. A command that writes a PDF file takes `-o <file>`
or `--output <file>`. It creates the folder of the file when it does not exist and replaces an existing file, writing
through a temporary file so that a failure leaves no partial output. **It never overwrites its input**: an output that
names the input file, also through a link, is an error, so write to a new name and replace the input yourself when you
are satisfied.

**Output.** A command prints a report on the standard output and no banner, so the output can be piped.
`--silent` hides it, and `--log <file>` also writes it to a file.

**Exit codes.** `0` means success. `1` means a failure: a bad argument, a missing or malformed file, a wrong
password, a file that cannot be written, or, for `verify`, `check-ua`, and `check-pdfa`, a check that did not pass
([[#no-such-command]]). Errors print as `Error: <message>` on the standard error. `help` has its own codes; see
[[command-line]].
