---
name: anti-slop
description: >-
  Enforces concise, pragmatic engineering across code, documentation, PRs, and issues.
  Use when writing or refactoring features, fixing bugs, reviewing code, or drafting
  technical docs and GitHub issues for this repository.
---

# Anti-Slop

Write only what the problem requires. Prefer direct, readable software over defensive ceremony and verbose prose.

## Code

- **No speculative abstractions:** Do not add interfaces, wrappers, factories, or helpers used in only one place unless a real seam requires it (e.g. an external I/O port like `IDocumentExtractor`).
- **Delete dead code:** Remove unused components, template leftovers, commented-out blocks, and unreachable branches instead of keeping them "just in case".
- **Keep functions direct:** Inline trivial one-liners; extract only when reuse or clarity genuinely improves.
- **No defensive clutter:** Validate at system boundaries (API input, file uploads, external responses). Trust internal domain types and invariants.
- **Comments explain why, not what:** Delete comments that restate the code. Keep short comments for non-obvious invariants or legal/domain rules.

## Docs, Issues & Messages

- **Short and scannable:** Use brief sentences or bullet points. Cut filler introductions, repeated summaries, and marketing adjectives.
- **State facts:** In issues and PRs, list the problem, concrete scope/acceptance criteria, and affected files. Skip 10-paragraph background essays.
- **Stay in scope for the MVP:** Do not invent extra features, settings screens, or flags that were not requested. Log future improvements as concise issues.

## Verification

- Run the real build, linter, formatter, and tests after changes.
- Fix root causes instead of hiding symptoms with catch-all fallbacks.
