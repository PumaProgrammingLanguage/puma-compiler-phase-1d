# ======================================= Puma 0.3.0 (In-Progress) Release Notes

Written by Anthony Burchfield

# Introduction

This document contains prerelease notes for the Puma frontend of the LLVM compiler. It summarizes features in versions 0.1.0, 0.2.0, and 0.3.0.

# What's New in Puma 0.3.0?

## Major New Features

- Added paired C++ header and source generation. Normal and `-emit-c` builds now emit sibling `.hpp` and `.cpp` files from one parsed Puma AST.
- Split declaration and implementation emission, including generated function, method, constructor, class, struct, record, trait, enum, and module definitions.
- Added usable include guards and interface-only headers. Guard names use the sanitized original filename, `_PUMA_`, and an eight-character uppercase hexadecimal hash.
- Updated direct Puma imports and namespace imports to resolve and include generated `.hpp` files while preserving explicit native header imports.
- Added C++ source-line mapping with `#line` directives for `.cpp` and `.hpp` output so Clang diagnostics identify the original Puma file and line.
- Preserved `const` function parameters in declarations and definitions, with reassignment validation.
- Added a generated-code disclaimer naming the Puma Programming Language compiler and warning that regeneration may overwrite manual changes.
- Added direct Puma value types that emit C++ `struct` declarations, preserve protected/private properties and public methods, and support inheritance and native consumer compilation.
- Added explicit and default string interpolation, including escaped braces, numeric formatting, UTF-8 String and Character conversions, and `vstr` verbatim strings.
- Added numeric format specifiers such as `{x:02d}`, `{y:.2f}`, and `{z:0.3g}`.
- Standardized compiler-generated string temporaries as collision-safe `puma_tmp_str_<number>` names.
- Added C++20 as the default compiler language standard and retained support for explicit Clang language-standard overrides.
- Added hexadecimal character literals, binary/octal/hexadecimal numeric literals, corrected UTF-8 Character behavior, and explicit UTF-8 string iteration.
- Added seven runnable alpha examples for numeric expressions, control flow, functions and properties, enumerations, text literals, native ranges, and imported value/object types.
- Added the multi-file `RelicRun` game example, with records, traits, inheritance, value types, file I/O, native interop, formatted output, and automated playthrough tests.
- Added native two-level object inheritance and damageable trait examples.
- Recalculated and documented project line-count history through the 0.3.0 release period.

## Features in Puma 0.2.0

- Completed the migration from text-based parser/codegen payloads to structured expression AST nodes for assignments, calls, properties, parameters, records, enums, and control-flow statements.
- Added location-aware source spans and AST-based diagnostic reporting throughout parser and code-generation paths.
- Added structured expression calls and arguments, including conditional, unary, cast, indexed, member, range/pair, and compound expressions.
- Added numeric function return-signature mapping, fixed-width integer dependencies, explicit floating-point widths, and standard C++ enum declarations.
- Added Character-runtime integration using namespaced UTF-8 APIs and native character return types, literals, parameters, assignments, and execution coverage.
- Added immutable `ExternalSymbol` metadata for resolved function/type names, function kind, and owned or borrowed result behavior.
- Added direct `.puma` import resolution, source-relative import paths, namespace and alias resolution, dependency traversal, cycle detection, and direct-export rules.
- Added imported inheritance and value/object classification across direct and dependency-provided type metadata.
- Removed capitalization-based constructor inference. Local declarations and explicit import metadata now determine type construction and ownership cleanup.
- Added runtime discovery through `PUMA_STDLIB_ROOT`, with executable-directory fallback and separate compiler/root installation support.
- Added installed PumaType, PumaConsole, and PumaFile runtime integration and native compilation, linking, and execution coverage.
- Updated console API emission for qualified and imported calls, including `PumaConsole::WriteLn`, `ReadLn`, and `Pause`.
- Added `PumaFile::Text::Open()` and `PumaFile::Text::Close()` support and runtime-backed file behavior coverage.
- Updated the compiler to .NET 10, added Release publishing, preserved runtime headers and libraries during installation, and aligned assembly/file/package version metadata to 0.2.0.
- Separated the compiler unit-test project into `Puma.Tests` and added native C++ compilation/link execution tests alongside exact-output regressions.
- Restored normal build-time compiler installation while retaining explicit publish/install targets and environment-root overrides.
- Added `PUMA_STDLIB_ROOT` documentation and valid/invalid root validation coverage.

## Features in Puma 0.1.0

- Established the initial Puma lexer, parser, and C++ code generator pipeline.
- Added .NET 10 as the compiler target framework and upgraded the Visual Studio upgrade workflow to the .NET 10 SDK.
- Added indented, section-based Puma source syntax with `use`, `enums`, `records`, `properties`, `initialize`, `start`, `finalize`, `functions`, `traits`, `objects`, `types`, and module declarations as appropriate.
- Added section ordering and optional-section validation, with default module/start behavior for files that omit explicit sections.
- Added properties declared by assignment and visibility/access behavior aligned with Puma and C++ semantics.
- Added records, enums, traits, functions, module properties, function parameters, default arguments, and `const` semantics.
- Added control-flow statements: `if`/`else`, `while`, `repeat`, `for`/`in`, `match`/`when`, `break`, `continue`, `has`, and `forall`/parallel-loop coverage.
- Added expression parsing for assignment, compound assignment, calls, casts, conditional expressions, comma expressions, ranges/pairs, arithmetic, bitwise, logical, relational, and equality operators.
- Added numeric primitives and conversion semantics, including explicit and implicit conversion validation and fixed-width integer support.
- Added String and Character runtime types and initial PumaType UTF-8 C++ implementations.
- Added `PumaConsole` output support with `WriteLn`, `ReadLn`, `Pause`, and Hello World generation paths.
- Added initial `PumaFile` runtime integration and separate native runtime library packaging.
- Added C++ code generation through Clang, native build/run smoke tests, source locations, runtime dependency discovery, and command-line pass-through arguments.
- Added `.bat` examples and initial unit-test coverage for lexer, parser, codegen, assignments, expressions, control flow, records, enums, properties, calls, conversions, and type behavior.

# New Issues Found

- Version 0.3.0 is an in-progress release; known implementation limitations are also documented in `NOTES.md`, `REMAINING_TASKS.md`, and the examples.

# Significant Known Problems

- Some specification constructs remain accepted or partially implemented without complete native runtime behavior.
- External C++ signature manifests and complete imported signature validation remain outside the current bounded implementation.
- Additional runtime ownership and native interoperability coverage remains subject to Puma standard-library updates.

# Additional Information

- The current compiler package version is `0.3.0`.
- The assembly and file versions are `0.3.0.0`.
- Release 0.3.0 is built against .NET 10 for `win-x64`.

