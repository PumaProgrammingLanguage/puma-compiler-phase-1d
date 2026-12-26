# Puma Specification Fix Task List

Use the three checkboxes on each task to record its status. Check only one status unless work is already completed and also tagged as Fix now or Fix later.

## Fix Now

### Keyword and Syntax Mismatches

- Decide whether the specification or compiler is authoritative for the immutable modifier [ ] Fix now [ ] Fix later [ ] Fixed
- Add `constant` support to the lexer and parser [ ] Fix now [ ] Fix later [ ] Fixed
- Preserve `const` compatibility if `constant` is added as an alias [ ] Fix now [ ] Fix later [ ] Fixed
- Update unit tests to cover both `constant` and `const` [ ] Fix now [ ] Fix later [ ] Fixed
- Update examples that use `const` if the supported keyword becomes `constant` [ ] Fix now [ ] Fix later [ ] Fixed
- Add `internal` to the reserved-word and modifier lists [ ] Fix now [ ] Fix later [ ] Fixed
- Implement `internal` parsing and access rules for properties, functions, enums, and records [ ] Fix now [ ] Fix later [ ] Fixed
- Add unit tests for `public`, `private`, and `internal` combinations [ ] Fix now [ ] Fix later [ ] Fixed
- Add an example demonstrating `internal` access [ ] Fix now [ ] Fix later [ ] Fixed

### Error and Exception Handling

- Replace comment-only `error` codegen with real C++ exception emission [ ] Fix now [ ] Fix later [ ] Fixed
- Replace comment-only `catch` codegen with real C++ catch emission [ ] Fix now [ ] Fix later [ ] Fixed
- Define the runtime representation of Puma error descriptions [ ] Fix now [ ] Fix later [ ] Fixed
- Define catch parameters and how catch parameters receive error descriptions [ ] Fix now [ ] Fix later [ ] Fixed
- Validate that every `error` has a catch [ ] Fix now [ ] Fix later [ ] Fixed
- Validate that functions calling error-producing functions catch those errors [ ] Fix now [ ] Fix later [ ] Fixed
- Reject uncaught errors or exceptions during compilation [ ] Fix now [ ] Fix later [ ] Fixed
- Add unit tests for throwing, catching, and propagation [ ] Fix now [ ] Fix later [ ] Fixed
- Add a runtime test for successful catch behavior [ ] Fix now [ ] Fix later [ ] Fixed
- Add a runtime test for uncaught-error rejection [ ] Fix now [ ] Fix later [ ] Fixed

### Loop Behavior

- Implement nested-loop depth for `break` [ ] Fix now [ ] Fix later [ ] Fixed
- Implement nested-loop depth for `continue` [ ] Fix now [ ] Fix later [ ] Fixed
- Add unit tests for `break <depth>` [ ] Fix now [ ] Fix later [ ] Fixed
- Add unit tests for `continue <depth>` [ ] Fix now [ ] Fix later [ ] Fixed
- Add runtime tests for nested-loop control [ ] Fix now [ ] Fix later [ ] Fixed
- Decide whether `forall` will be parallel in the current release [ ] Fix now [ ] Fix later [ ] Fixed
- If parallel, emit and test a real parallel implementation [ ] Fix now [ ] Fix later [ ] Fixed
- If deferred, mark `forall` as deferred in the specification and reserve-word status documentation [ ] Fix now [ ] Fix later [ ] Fixed
- Add a unit test that proves `forall` behavior rather than ordinary range-for emission [ ] Fix now [ ] Fix later [ ] Fixed

### Traits and Has Statements

- Replace simplified `has trait` C++ textual checks with a complete runtime trait check [ ] Fix now [ ] Fix later [ ] Fixed
- Define the generated C++ trait representation [ ] Fix now [ ] Fix later [ ] Fixed
- Validate trait checks against the object's inheritance and trait list [ ] Fix now [ ] Fix later [ ] Fixed
- Add runtime tests for objects with traits [ ] Fix now [ ] Fix later [ ] Fixed
- Add runtime tests for objects without traits [ ] Fix now [ ] Fix later [ ] Fixed
- Add runtime tests for null optional references with `has trait` [ ] Fix now [ ] Fix later [ ] Fixed

### Ownership and Object Lifecycle

- Review the implemented owner, borrower, co-owner, and `own` behavior against the specification [ ] Fix now [ ] Fix later [ ] Fixed
- Document which ownership behaviors are complete and which are dynamic or deferred [ ] Fix now [ ] Fix later [ ] Fixed
- Add tests for reassignment from a co-owner [ ] Fix now [ ] Fix later [ ] Fixed
- Add tests for deleting the last co-owner [ ] Fix now [ ] Fix later [ ] Fixed
- Add tests for borrower scope and reassignment [ ] Fix now [ ] Fix later [ ] Fixed
- Add tests for owner scope exit and reassignment [ ] Fix now [ ] Fix later [ ] Fixed
- Add tests for return ownership handoff [ ] Fix now [ ] Fix later [ ] Fixed
- Verify optional-object cleanup behavior [ ] Fix now [ ] Fix later [ ] Fixed

### Documentation and Test Alignment

- Update reserved-word documentation to match implemented keywords [ ] Fix now [ ] Fix later [ ] Fixed
- Add the current implementation status to the specification summary [ ] Fix now [ ] Fix later [ ] Fixed
- Remove or mark unsupported syntax in examples [ ] Fix now [ ] Fix later [ ] Fixed
- Align packed-record wording between `pack` and `packed` [ ] Fix now [ ] Fix later [ ] Fixed
- Correct any specification/compiler typos that affect implementation decisions [ ] Fix now [ ] Fix later [ ] Fixed
- Rebuild the specification discrepancy report after fixes [ ] Fix now [ ] Fix later [ ] Fixed

## Fix in the Future

### Numeric Types and Casting

- Determine whether 128-bit numeric types are required for Version 1.x [ ] Fix now [ ] Fix later [ ] Fixed
- Add `int128` and `uint128` to the conversion model [ ] Fix now [ ] Fix later [ ] Fixed
- Add `flt128` and `fix128` to the conversion model [ ] Fix now [ ] Fix later [ ] Fixed
- Map supported 128-bit types to C++ or runtime representations [ ] Fix now [ ] Fix later [ ] Fixed
- Add implicit/explicit conversion tables for 128-bit types [ ] Fix now [ ] Fix later [ ] Fixed
- Add unit tests for 128-bit literals and conversions [ ] Fix now [ ] Fix later [ ] Fixed
- Add runtime tests for 128-bit operations [ ] Fix now [ ] Fix later [ ] Fixed

### Parallelism

- Define the memory-safety rules for `forall` [ ] Fix now [ ] Fix later [ ] Fixed
- Choose the runtime threading or parallel-loop implementation [ ] Fix now [ ] Fix later [ ] Fixed
- Define loop-variable capture and mutation rules [ ] Fix now [ ] Fix later [ ] Fixed
- Define behavior for exceptions and caught errors inside `forall` [ ] Fix now [ ] Fix later [ ] Fixed
- Define ordering and synchronization guarantees [ ] Fix now [ ] Fix later [ ] Fixed
- Add multi-threaded runtime tests [ ] Fix now [ ] Fix later [ ] Fixed

### Advanced Memory Management

- Implement lifetime anchors for cases where local/global variables cannot own objects safely [ ] Fix now [ ] Fix later [ ] Fixed
- Implement dynamic ownership backing flags [ ] Fix now [ ] Fix later [ ] Fixed
- Define when dynamic ownership is allowed [ ] Fix now [ ] Fix later [ ] Fixed
- Make dynamic ownership a compiler-selected fallback only [ ] Fix now [ ] Fix later [ ] Fixed
- Add lifetime-anchor unit tests [ ] Fix now [ ] Fix later [ ] Fixed
- Add dynamic-ownership unit tests [ ] Fix now [ ] Fix later [ ] Fixed
- Add runtime tests for lifetime-anchor cleanup [ ] Fix now [ ] Fix later [ ] Fixed
- Add runtime tests for dynamic-ownership reassignment [ ] Fix now [ ] Fix later [ ] Fixed

### Runtime and Library Features

- Define and implement `yield` semantics [ ] Fix now [ ] Fix later [ ] Fixed
- If `yield` remains in the specification, add parser and codegen support [ ] Fix now [ ] Fix later [ ] Fixed
- Add generator runtime tests if `yield` is supported [ ] Fix now [ ] Fix later [ ] Fixed
- Define complete HTML display and thin-client behavior [ ] Fix now [ ] Fix later [ ] Fixed
- Implement display update signals and event handlers [ ] Fix now [ ] Fix later [ ] Fixed
- Add display/runtime tests [ ] Fix now [ ] Fix later [ ] Fixed
- Define supported MySQL and NoSQL library APIs [ ] Fix now [ ] Fix later [ ] Fixed
- Define supported MongoDB library APIs [ ] Fix now [ ] Fix later [ ] Fixed
- Define Ethernet, UART, and USB library APIs [ ] Fix now [ ] Fix later [ ] Fixed
- Add library import tests for database and port features [ ] Fix now [ ] Fix later [ ] Fixed

### Base Types and Advanced Type Features

- Verify complete `self` behavior [ ] Fix now [ ] Fix later [ ] Fixed
- Verify `Size()`, `SizeReference()`, `ToString()`, `FromString()`, and byte conversion methods [ ] Fix now [ ] Fix later [ ] Fixed
- Verify shallow `Copy()` and deep `CopyAll()` behavior [ ] Fix now [ ] Fix later [ ] Fixed
- Verify `ToObject()` boxing and `ToValue()` unboxing at runtime [ ] Fix now [ ] Fix later [ ] Fixed
- Expand dynamic generic tests beyond numeric and inheritance scenarios [ ] Fix now [ ] Fix later [ ] Fixed
- Define complete polymorphism and trait-dispatch behavior [ ] Fix now [ ] Fix later [ ] Fixed
- Add runtime tests for derived-to-base and base-to-derived casting rules [ ] Fix now [ ] Fix later [ ] Fixed

### Deferred Language Features

- Decide whether `multithread` will be a keyword or removed [ ] Fix now [ ] Fix later [ ] Fixed
- Decide whether `multiprocess` will be a keyword or removed [ ] Fix now [ ] Fix later [ ] Fixed
- Define syntax and runtime behavior for `multithread` if retained [ ] Fix now [ ] Fix later [ ] Fixed
- Define syntax and runtime behavior for `multiprocess` if retained [ ] Fix now [ ] Fix later [ ] Fixed
- Decide whether reserve words `operator`, `get`, `set`, `with`, `implicit`, and `explicit` require implementation [ ] Fix now [ ] Fix later [ ] Fixed
- Implement or explicitly defer each operator/property-related keyword [ ] Fix now [ ] Fix later [ ] Fixed

## Verification Checklist

- Run the targeted unit-test project after fixes [ ] Fix now [ ] Fix later [ ] Fixed
- Run the complete `Puma.Tests` suite [ ] Fix now [ ] Fix later [ ] Fixed
- Build every example with the compiler [ ] Fix now [ ] Fix later [ ] Fixed
- Compile and run example runtime output [ ] Fix now [ ] Fix later [ ] Fixed
- Verify generated C++ headers and source include guards [ ] Fix now [ ] Fix later [ ] Fixed
- Verify `#line` directives and source mappings [ ] Fix now [ ] Fix later [ ] Fixed
- Recheck the specification against the implementation [ ] Fix now [ ] Fix later [ ] Fixed
- Update `Puma-Specification-Implementation-Discrepancies.md` [ ] Fix now [ ] Fix later [ ] Fixed
- Update `Puma-Programming-Language-Specification-Summary.md` [ ] Fix now [ ] Fix later [ ] Fixed
- Commit and push the completed fixes manually [ ] Fix now [ ] Fix later [ ] Fixed
