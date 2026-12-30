# Copilot Instructions

## Project Guidelines
- Properties in the Puma parser must be declared/initialized by assignment (use `name = Type`, not `name Type`).
- Properties are private by default; private in Puma maps to protected in C++; public in Puma maps to public in C++; traits never have inheritance.
- If a module/type/trait section is missing but other sections exist, the default file type is module. 
- If a file has sections, there should be no code outside the sections. 
- If a file has no sections, the whole file defaults to the start section.
- Use `PUMA_STDLIB_ROOT` as the configured root for Puma standard libraries (lib and include). Install the compiler executable and required .NET files into `PUMA_STDLIB_ROOT` only when publishing, not during normal builds.
- Puma standard-library String and Character `ToUTF8()` return non-NUL-terminated UTF-8 byte pointers. Always use `Size()` for byte length; do not assume NUL termination or use `strlen`/C-string APIs on these pointers.
- Puma types declared with `is value` are value types and must emit C++ structs, not C++ classes or inheritance from a C++ `value` base. Preserve Puma property access rules in structs: default and private map to C++ protected, and public maps to C++ public. Public members can use implicit struct access when no protected block precedes them, as in the Counter fixture.
- For generated Puma C++ include guards, put the sanitized original file base name first, then `_PUMA_`, then an eight-character hexadecimal hash (for example `ASSIGNMENTS03_PUMA_6FE6F9F0`).
- For generated C++, place a real newline immediately after each complete `#line` directive so the mapped code starts on the next physical line; the user's `\n` denotes an end of line.

## Naming Conventions
- Name compiler-generated string-conversion temporaries `puma_tmp_str_<number>`, using deterministic numbering per independent emission scope and collision checks against user declarations/parameters. Align regression expectations with the established naming convention rather than changing the compiler naming scheme. Preserve user-written identifiers and avoid C++ reserved double-underscore names.

## Task Management
- Break large tasks into smaller tasks that can be completed in one session, then continue iteratively. 
- Prioritize parser/lexer work first; do codegen unit tests last.
- Keep task completion bounded: do not add new tasks unless necessary to complete the requested task; document optional suggestions in a separate document rather than expanding the task checklist.
- Do as many small tasks as possible each session, then report remaining tasks.
- Do not commit or push changes automatically. At the end of each work session, list what changed and instruct the user to commit and push; the user handles Git commits and pushes to reduce credit usage.
- For the Puma C++ header generation checklist, implement one task at a time, then provide a suggested commit message and stop so the user can commit manually.

## Implementation Options
- When presenting implementation options, proceed with the recommended option by default rather than repeatedly asking the user to choose, unless a genuine blocker or required approval prevents proceeding.

## Unit Testing
- Never hard-code a generated C++ include-guard hash in a test. Use the `GUARD` placeholder with a shared assertion that accepts any eight uppercase hex digits, validates the expected sanitized filename prefix and consistent use across `#ifndef`, `#define`, and `#endif`, and compares the rest of the expected output exactly. Apply this to all future generated-header tests.
- When adding compiler regression tests from user-provided examples, preserve both the supplied Puma input and expected C++ output as requested rather than correcting their semantics. For the StringVariableWriteLn regression, retain the original Puma input, including `WriteLn(s)`, and expect `auto s = PumaType::String("The value of z is 5", (size_t)(sizeof("The value of z is 5") - 1));` in the C++ output. Leave the test unrun pending user review.
- Use the namespaced `PumaType::String` C++ API in unit-test expectations, not `PumaTypeString`.
- For Puma numeric interpolation coverage, remove the invalid `{x:f}` fixture with integer `x`; retain the corrected, type-appropriate regression with `{x:02d}`, `{y:.2f}`, and `{z:0.3g}` instead of restoring the removed fixture.

## Specification Reference
- The external specification text file is located at `%USERPROFILE%\source\repos\Puma Programming Language Specification.txt`.

## Version Control
- Always commit `.github/upgrades/scenarios/new-dotnet-version_7f6cdd/scenario.json` when it is modified, alongside related changes.

## C++ API Updates
- The updated PumaFile C++ API uses `PumaFile::Text::Open()` and `PumaFile::Text::Close()`, with capital O and C.

## Documentation Guidelines
- For `doc/LineCounts.md`, align the Markdown table delimiters so each column has a consistent width across rows, and right-align numeric cells.
- Classify all files under `doc/`, root-level Markdown files, and root-level LICENSE and `index.html` as Documentation; Markdown outside the root and `doc/` belongs in Other unless separately classified.