# Generate paired C++ headers and sources

## Description

For every `.cpp` file the Puma compiler generates, emit a sibling `.hpp` file with the same base name. Generate both artifacts from the same parsed and resolved Puma AST. Split declaration and definition emission in `Codegen.cs` rather than extracting declarations from generated C++ text.

The header must be usable on its own. It contains an include guard, its interface dependencies, exported declarations, and complete type definitions required by consumers. The source includes its own header first and contains implementation bodies and storage definitions. A start-only program still gets a guarded header, even if it exports nothing.

Both normal and emit-only modes write the pair. Resolved Puma imports refer to generated `.hpp` files; explicit native header imports remain unchanged. Compiling and linking imported sources is separate from header generation.

## Task list

1. [x] Extend `CodeGenerationResult` to return `HeaderCode`, `SourceCode`, and `RequiredRuntimeLibraries`. Extract reusable name, type, and signature rendering for declarations and definitions.
2. [x] Split emission in `Codegen.cs`. Put exported declarations and complete class, struct, trait, record, and enum definitions where consumers need them in the header. Move ordinary function, method, and constructor bodies into the source. Preserve Puma access rules, emit default arguments only on declarations, and generate `main` only for `start`.
3. [x] Update `Program.cs` to write both sibling files through a shared path in normal and emit-only modes. Pass only the `.cpp` to Clang.
4. [x] Update `PumaImportResolver.cs` and the `.puma` include fallback in `Codegen.cs` to emit `.hpp` paths instead of `.h`. Leave explicit native includes unchanged.
5. [x] Add or update compiler unit tests. Use the existing `Counter` Puma fixture and compare both generated files against exact expected C++ text. Cover Puma imports, unchanged native includes, start-only and initialize-only output, and emit-only mode writing both artifacts.
6. [x] Compile a separate C++ consumer that includes only `Counter.hpp` and links against `Counter.cpp`. Run the full unit-test suite and record the results in `NOTES.md`.

## Status

All six tasks are complete. Exact-output tests cover the original `Counter` fixture, Puma and native imports, and start-only and initialize-only output. CLI tests verify that `-emit-c` writes both files and that normal mode passes only the generated `.cpp` to Clang. A separate C++ consumer that includes only `Counter.hpp` compiles, links against the object built from `Counter.cpp`, and runs successfully. The solution builds and all 536 compiler tests pass with no skips.
