---
title: verify
summary: Verify the signatures and timestamps of a PDF file.
tags:
  - reference
order: 11
see-also:
  - commands
  - info
examples:
  - name: unsigned
    kind: command
    language: shell
    description: A file without signatures fails. Exits 1.
    content: '{{tool}} verify sample.pdf'
    exit: 1
    expect: 'Verification failed: the document has no signatures'
  - name: missing-root
    kind: command
    language: shell
    description: A trust certificate that does not exist is an error. Exits 1.
    content: '{{tool}} verify sample.pdf --trust missing.cer'
    exit: 1
    expect: 'File not found'
---
`{{tool}} verify <file> [--trust <root.cer>]... [--password <text>]` checks every signature and document timestamp
of a file and prints one block for each:

- the **field** name and the kind (approval, certification, or document timestamp);
- the **signer** (the subject of the certificate), the **time**, and the **SubFilter** (the signature format);
- **Intact**: whether the signed bytes and the signature are unchanged and consistent;
- **Trusted**: whether the certificate chain leads to a trust root you gave (see below);
- **Coverage**: whether the signature covers the whole file or an earlier revision, and how **later changes** are
  classified (none, form filling, annotations, signatures, other) and whether they are permitted;
- the **timestamp** of the signature, when it has one, and any issues found.

The report ends with whether the verification was complete for the whole document.

**Trust.** `--trust <file>` names a certificate file (DER, or PEM with one or more certificates) that is accepted as a
trust root; repeat the option for several. With at least one, the chain of every signer must lead to exactly those
roots; revocation is not checked. Without `--trust`, trust is not evaluated and the report says so.

**Exit code.** 0 when every signature is intact (and trusted, when `--trust` is given) and the verification was
complete. Otherwise 1 with a `Verification failed:` line: a file with no signature at all, an incomplete
verification, a signature that is not intact, or a signature that is not trusted ([[#unsigned]]).
