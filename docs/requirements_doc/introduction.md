# Introduction

This document contains the requirements for the PdfKit project.

## Purpose

PdfKit is a foundational .NET library for reading, building, modifying, extracting content from, and digitally signing
PDF files, with a companion `pdfkit` dotnet tool for command-line PDF manipulation. The library reads, creates, edits,
merges, and saves PDF documents, builds page content, parses and edits existing content, interprets content, extracts
the text and images of pages, reads and writes XMP metadata, reads annotations and links, and reads the logical
structure of tagged documents today, and writes tagged PDF: the elements a caller describes, tagged page and form
content, artifacts, links, and the bookkeeping of a valid Tagged PDF, with PDF/UA identification and a checker. A
companion layout analysis library groups the letters of a page into words, lines,
and blocks, detects columns, figures, and running headers and footers, and orders blocks and figures for reading, using
the tagged structure where it is usable. A companion signing library signs documents by incremental update (PAdES
baseline and adbe.pkcs7.detached signatures, certification, field locks, sequential signers, local or external signers,
and RFC 3161 timestamps) and verifies their signatures and timestamps. The requirements below cover these capabilities
and the tool's standard options, built-in help, and self-validation. Long-term validation data, and
the PDF commands of the tool are planned.

## Scope

This requirements document covers:

- Library API and functionality (PdfKitCore)
- Layout analysis library API and functionality (PdfKitLayout)
- Digital signature library API and functionality (PdfKitSigning)
- Command-line tool behavior and built-in help (PdfKitTool)
- Self-validation framework
- Test result output formats
- Multi-platform support
- Documentation generation
- CI/CD integration

## Audience

This document is intended for:

- Software developers working on PdfKit
- Quality assurance teams validating requirements
- Project stakeholders reviewing project scope
- Users understanding the capabilities of the library and the tool
