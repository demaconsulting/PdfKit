---
title: decrypt
summary: Write an unencrypted copy of a PDF file.
tags:
  - reference
order: 10
see-also:
  - commands
  - info
examples:
  - name: copy
    kind: command
    language: shell
    description: A file that is not encrypted is copied, and the command says so.
    content: '{{tool}} decrypt sample.pdf -o plain.pdf'
    expect: 'not encrypted'
  - name: missing
    kind: command
    language: shell
    description: A file that does not exist is an error. Exits 1.
    content: '{{tool}} decrypt missing.pdf --password secret -o plain.pdf'
    exit: 1
    expect: 'File not found'
---
`{{tool}} decrypt <file> --password <text> -o <out.pdf>` opens an encrypted file with its password and writes a
copy without encryption.

The password is the user or the owner password of the file. A missing or wrong password is an error with exit code
1 that points to `--password`. A file that is not encrypted needs no password; it is copied and the command says so
([[#copy]]). The output must not be the input.

Use this command only on files that you are allowed to open and change.
