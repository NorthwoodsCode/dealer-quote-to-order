# ADR-0006: Hand-written X12 instead of a library

Status: draft (M3, 2026-12-11; finalized in M5).

## Context

The EDI lane needs to read one transaction set (850) and write four (997, 855, 856, 810) in X12
004010 for one synthetic trading partner, offline, and the same code has to run in the browser
preview through WebAssembly. The repository exists to show integration skill, and the approved
stack lists no EDI package.

## Decision

`src/Edi` is a small, dependency-free library: a delimiter-aware segment reader whose core loop is
hand-written, an envelope validator that returns X12 error codes, an 850 reader, a profile-driven
mapper and four writers that build segments from records and wrap them in ISA/GS envelopes with
the partner's delimiters and our control numbers. Golden-file tests pin every output byte for every
fixture, and the partner is configuration (`edi/partners/{id}.json` plus a cross-reference file).

## Consequences

- We own the envelope rules, the codes and the layouts; the tests are the specification of what we
  accept and emit, and they run in the browser as well as on the server.
- The library covers what the demo needs and nothing else: no 999, no TA1, no 004010 segment
  dictionary beyond the segments the five documents use. A new transaction set is a new writer.
- Adding a dependency would have needed approval and would not have run unchanged in WebAssembly.
- The core loop (`SegmentReader.Split`), the check digit and the report query were planned as
  Brandon's hand-written zones; stop one committed their interfaces, docs and failing tests. On
  2026-12-11 Brandon waived the rule for M3 and the bodies were written by the tool against those
  tests; see `docs/DECISIONS.md`.

## Alternatives rejected

- An X12 NuGet library: outside the approved stack, heavier than the five documents need, and it
  would hide the parsing the lane is meant to show.
- A translator product or managed EDI service: not offline, not ours, and nothing to read in the
  repository.
- Regular expressions for tokenizing: fragile with partner-chosen delimiters and line breaks; the
  single-pass loop is shorter and reads the delimiters from the ISA.
