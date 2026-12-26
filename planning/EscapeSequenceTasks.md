# Escape Sequence and Radix Literal Tasks

Work through the phases in order using test-driven development. For each small behavior, write or update a focused test first, run it against the current compiler, implement the smallest complete fix, rerun it, and refactor without changing behavior. A test may already pass when the behavior is supported; record that baseline rather than forcing a failure. Mark tasks complete only after their tests pass. Ordinary `str` interpolation and supported control-character escapes must continue to work.

## 1. Lexer and parser: tests first

- [x] Add negative lexer/parser tests for `\\`, `\uNNNN`, `\UNNNNNNNN`, `\xNNNN`, and octal escapes such as `\077` in ordinary strings and character literals. Cover malformed forms, clear location-aware diagnostics, and lexer/parser reuse after errors.
- [x] Add positive tests for remaining supported escapes and interpolation. Verify `vstr` retains literal backslashes and that source-line continuation remains distinct from literal escape handling.
- [x] Add tests for digit-leading hexadecimal and octal numbers, including `0FFFF hex` and `077 oct`, invalid digits, and forms requiring a leading zero. These are numeric literals, not escapes embedded in strings.
- [x] Add tests for `NNNN hex char` and longer forms such as `0001F600 hex char`: digit-leading rules, leading zeroes, Unicode boundary values, surrogates, and values above `10FFFF hex`.
- [x] Cover assignments, properties, function arguments, return expressions, parameter defaults, interpolated expressions where applicable, and source spans. Run each new focused test against the current compiler and record whether it fails as expected or already passes.

Baseline: the initial focused run passed 7 of 15 cases. All seven discontinued-escape cases failed; radix and Unicode boundary cases passed. A continuation test also failed because its expected C++ did not match existing code generation; its expectation was corrected. Additional context and boundary cases were added after the initial fix and passed.

## 2. Lexer and parser: implementation

- [x] For each failing test, implement or fix lexer/parser handling and diagnostics, then rerun the focused test. Reject discontinued escapes rather than passing them through to C++; preserve supported escapes, interpolation, literal backslashes in `vstr`, source-line continuation, and correct radix and Unicode validation.
- [x] Rerun the affected lexer, parser, radix-literal, and string tests together; fix regressions before continuing.

## 3. Code generation and runtime: tests first

- [x] Add exact generated-C++ and native execution tests for supported character literals, hexadecimal characters, numeric radix values, UTF-8 byte lengths, and literal backslashes in `vstr`. Do not assume `ToUTF8()` pointers are NUL-terminated.
- [x] Update existing tests that accept discontinued Puma escape syntax: replace their inputs with supported equivalents while retaining behavioral assertions. Preserve C++ escape sequences in generated-output expectations where required by C++. Run the affected tests and record the baseline.

The affected-test run initially passed 153 of 154 cases: a newly written verbatim test expected a literal-return behavior that the existing generator does not provide. The test was corrected to exercise a property initializer and then passed its exact-output and native byte assertions. The combined affected run subsequently passed 170 of 170 cases.

## 4. Code generation, examples, and documentation

- [x] Make the smallest compiler changes needed to pass the new tests. Remove or update character-escape emission paths made unreachable by the lexer changes, but retain backslash escaping required by generated C++. Rerun the focused tests after each change.
- [x] Update affected Puma examples and directly related documentation, preserving intended runtime values. Explain that `\\` is unsupported and discouraged, and that numeric and character radix literals cannot be embedded directly in a string literal. Existing example sources required no changes.

## 5. Final validation

- [x] Run the targeted lexer, parser, radix-literal, character, string-interpolation, and affected example tests; fix related failures and rerun them.
- [x] Build and run the relevant examples with the newly built compiler; verify their output and exit codes.
- [x] Build the solution and run the complete unit-test suite. Fix related failures, rerun affected tests, and record final results. Report unrelated or environment-blocked failures explicitly.

Final validation: solution build succeeded; all 603 tests passed. `TextLiterals`, `NumericExpressions`, and `StringFormatting` built and ran with the newly built compiler and produced their expected output. The installed compiler was not changed.
