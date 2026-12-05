# ZeroPsp.Sdk Agent Guidelines

This repository implements **ZeroPsp.Sdk**, a clean-room PlayStation Portable (PSP) SDK for **Zero C#** (`onurgumus/zero-csharp`) modeled after `rust-psp`, with zero dependency on `pspsdk` or `psp-gcc`.

Canonical implementation plan: `docs/implementation-plan.md`.

---

## 1. Non-Negotiable Repository Rules

- **Do NOT commit changes.** Never run `git commit`, `git push`, or amend commits. Leave all changes uncommitted in the working tree.
- **No Measurements Out of Thin Air:** Never invent, extrapolate, or claim build results, test results, PPSSPP boot outcomes, binary sizes, or performance numbers without running an actual reproducible command on this machine and recording the exact command, environment, SDK/runtime, and observed output.
- **Clean-Room Purity:** Never depend on `pspsdk`, `psp-gcc`, or GPL-encumbered headers/libraries. All binary formats (ELF/PRX, `PARAM.SFO`, `EBOOT.PBP`), MIPS32 Allegrex assembly (`crt0.s`, syscall stubs, `vfpu_math.s`), linker scripts (`psp.ld`), NID bindings, and GE command lists must be clean-room implementations in C#, MSBuild, and LLVM-compatible MIPS assembly.
- **No Reflection Fallback / No AOT Warning Suppression:**
  - Never suppress a trimming or Native AOT warning. No `UnconditionalSuppressMessage`, no `#pragma` for `IL*` warnings, and no `<NoWarn>` for trim/AOT diagnostics in runtime libraries or generated code.
  - No reflection-based discovery, `MethodInfo.Invoke`, `DynamicInvoke`, or runtime code emission in runtime libraries (`ZeroPsp.Sys`, `ZeroPsp.Gu`, `ZeroPsp.Gum`, `ZeroPsp.Core`).
- **Priority Order:** Binary/ABI & hardware correctness -> clean-room purity -> predictable memory/arena/VRAM ownership -> Native AOT / Zero C# compatibility.
- **General-Purpose Solutions:** Implement the real algorithm and binary formats for all valid inputs; never hard-code values to pass specific tests.
- **Clean Up Temporary Files:** Remove any temporary scripts or scratch files created during iteration before finishing.

---

## 2. C# 15 Coding Guidelines

- **Always use C# 15** (`<LangVersion>15</LangVersion>` or latest .NET 11 SDK defaults) for runtime, tool, sample, and test projects.
  - Exception: Roslyn incremental source generators/analyzers targeting `netstandard2.0` (`ZeroPsp.Generators`) must use the C# 12-compatible subset supported by `netstandard2.0`.
- **Prefer modern C# 15 syntax where clearer:**
  - Collection expressions (`[]`), pattern matching, switch expressions, range expressions, `params` collections, `field` keyword on properties when it removes a manual backing field, `extension` members where appropriate, and UTF-8 string literals (`"..."u8`).
- **Nullability & Argument Validation:**
  - Nullable reference types enabled everywhere (`<Nullable>enable</Nullable>`).
  - Declare variables non-nullable and validate at public/internal entry points.
  - Always use `is null` or `is not null` instead of `== null` or `!= null`.
  - Trust C# null annotations; do not add redundant null checks when the type system guarantees non-null.
  - Always prefer `string.IsNullOrWhiteSpace(...)` over `string.IsNullOrEmpty(...)`.
  - Always prefer `ArgumentException.ThrowIfNullOrWhiteSpace(...)` for string parameter checks.
  - Always prefer `ArgumentNullException.ThrowIfNull(...)` for reference parameter checks.
- **Defense-in-Depth & Fail-First:** Validate all failure modes (bounds, alignment, binary magic/headers, null/empty, hardware limits) before executing work or allocating proportional to untrusted input.
- **Avoid Unnecessary Abstractions:** Do not generate interfaces for dependency injection unless strictly necessary.

---

## 3. Formatting & Code Organization

All C# code must conform to `.editorconfig`:

- **Namespaces & Usings:**
  - Prefer **normal block-scoped namespace declarations** (`namespace ZeroPsp.Core { ... }`), **NOT** file-scoped namespaces.
  - Use single-line `using` directives, sorted with `System.*` first and groups separated.
- **Braces & Returns:**
  - Always insert a **newline before the opening curly brace** (Allman style) of any code block (`if`, `for`, `while`, `foreach`, `using`, `try`, classes, methods, namespaces, etc.).
  - Ensure that the **final `return` statement** of a method is on its own line.
- **Member Organization (`#region`):**
  - Organize class/struct members into `#region` blocks in this exact order:
    1. `#region Fields`
    2. `#region Properties`
    3. `#region Constructors`
    4. `#region Public Methods`
    5. `#region Protected Methods` (when present)
    6. `#region Internal Methods` (when present)
    7. `#region Private Methods`
  - Surround `#region` and `#endregion` directives with blank lines.
  - Order members by visibility: `public` first, then `protected`, `internal`, `private`.
  - Order fields, properties, and methods **alphabetically** within their visibility group.
- **Idioms & Names:**
  - Use `nameof(...)` instead of string literals when referring to member names.
  - Use explicit types (`var` disabled per `.editorconfig`).
- **XML Documentation Comments:**
  - Write extensive XML doc comments for all public and significant internal APIs.
  - Include `<example>` and `<code>` blocks where applicable.
  - Only `<param>` tags should be on the same line as their content.
  - Place `<remarks>` as the **last** XML doc tag before the member declaration.
  - Document what exists now, not removed/historical behavior.

---

## 4. Testing & Verification Rules

- **Always specify `-c Release` or `-c Debug`** on every `dotnet` build/test/run command.
- **No Mocking:** Do not use mocking frameworks in tests. Use real implementations, explicit fakes/stubs against frozen contracts, and real binary round-trip verification (ELF -> PRX, SFO write/parse, PBP pack/unpack, GE packet encoding, Roslyn `CSharpGeneratorDriver` compilation checks).
- **No Arrange/Act/Assert Comments:** Do not emit `// Arrange`, `// Act`, or `// Assert` comments.
- **Exact Assertions:**
  - Assert complete expected values (exact string, exact byte sequence, exact binary layout/offsets, exact generated source/assembly, exact exception type/message).
  - Do not use weak partial checks (`.Contain(...)`, `.StartWith(...)`, `.EndWith(...)`, or length-only checks) where an exact assertion is feasible.
  - Prefer `.NotBeNullOrWhiteSpace()` over `.NotBeNullOrEmpty()`.
- **No Coverage-Only Tests:** Every test must verify real caller-visible behavior, binary format invariants, or an internal precondition.
- **Honest Environment Reporting:** Report passed, failed, skipped, and untested counts separately. If native external tools (such as `clang`, `ld.lld`, or `PPSSPPHeadless`) are not installed on the host, do not fake or skip-as-pass their execution; test all C#/MSBuild/generator/binary logic deterministically and explicitly note any unavailable host tools.

---

## 5. Windows Build & Shell Notes

- **NEVER redirect output to `nul` on Windows.** Use `> $null` in PowerShell or `> NUL` in cmd.
- Always specify `-c Release` or `-c Debug` on `dotnet` commands.
- Keep work strictly within your assigned files/work package when running alongside other agents.
