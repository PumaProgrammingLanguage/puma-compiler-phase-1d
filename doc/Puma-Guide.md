# Puma Language Guide (Compiler v0.3.0)

This guide describes the Puma language features implemented by the v0.3.0 compiler in this repository. Puma uses an indentation-based syntax and the compiler translates source files to C++ before invoking `clang++`. The language specification describes a broader design than this compiler version implements: syntax accepted by the parser is not necessarily implemented in generated code or available in a runtime library.

For installing the compiler and building programs, start with [Getting Started](Getting-Started.md). For the full design, see the [Puma language specification](Puma%20Programming%20Language%20Specification.txt), the [specification summary](Puma-Programming-Language-Specification-Summary.md), and the [implementation discrepancy report](Puma-Specification-Implementation-Discrepancies.md). Runnable samples are in [ExampleCode](../ExampleCode/README.md).

## Source files and sections

Puma source files are UTF-8 text files with the `.puma` extension. Indentation defines statement blocks; statements normally end at the end of their line. Use `//` for a single-line comment. The compiler also supports `/. ... ./` multiline comments.

Files may contain these sections in this order:

1. `use` — imports
2. One of `module`, `type`, or `trait` — the file's principal declaration
3. `enums`
4. `records`
5. `properties`
6. One of `start` or `initialize`
7. `finalize`
8. `functions`

Sections are optional. If a file has no sections, its contents are treated as the program's start code. If a file has sections but no `module`, `type`, or `trait` section, it defaults to a module. Once a file uses explicit sections, put its code inside them. A file can define only one module, type, or trait, but it may contain multiple enums and records. Sections must follow the order above.

A small console program can use a `start` section:

```puma
use
	PumaConsole

start
	WriteLn("Hello, World!")
	Pause()
```

An application has a single `start` entry section in a module. Module `initialize` sections run before `start`; type and trait initialization runs when an instance is created. `finalize` is intended for cleanup. See [Getting Started](Getting-Started.md) for build commands and multi-file projects.

## Modules, types, and traits

A module groups functions and properties under a name. Modules are not instantiated. A type defines an instantiable value or object; a trait is reusable behavior that a type can include. A file has at most one principal declaration.

```puma
module
	Arithmetic

functions
	Add(left int, right int) int
		return left + right
```

A value type is assigned by value and is emitted as a C++ `struct`. An object type is assigned by reference and is emitted as a C++ class. A type can inherit one base type and may declare traits; examples exercise value and object types, inheritance, and overridden methods.

```puma
type Counter is value

properties
	Count = 0 int

functions
	Increment()
		Count += 1
```

A trait is declared with `trait Name`. Traits are not instantiated. Trait and `has trait` behavior is not a complete general-purpose runtime dispatch system in v0.3; see [Known limitations](#known-limitations).

## Properties, variables, and functions

Properties belong to a module or type. Declare them with assignment syntax, not just a name and type:

```puma
properties
	Count = 0 int
	Label = "items"
```

Properties are private by default. `public` may be used where a property or function needs public access. Functions are public by default. Current access syntax does not include the specification's `internal` modifier.

Local variables are generally introduced by assignment, with their type inferred from the assigned value. Numeric literals can have an explicit type suffix, such as `0 int16` or `1.5 flt32`. Function parameters have declared types; functions may also declare a return type and default parameter values:

```puma
functions
	Add(left int, right int = 1) int
		return left + right
```

Delegate declarations can be written in a `functions` section, for example `Handler(value int) delegate`. The v0.3 compiler emits these as C++ function-pointer typedefs with a `void` return; other delegate return behavior is not established.

Methods are functions declared within a type. `initialize` sections provide object initialization and may have parameters. `start` is the application's entry section. Only one `start` or `initialize` section is permitted per file, so multiple `initialize` overloads are not available. The compiler supports `const` for immutable parameters and related mutability checks; the specification spelling `constant` is not accepted by this compiler version. `readonly` and `readwrite` are also recognized for object access patterns.

## Built-in values and literals

The compiler's supported numeric families are signed and unsigned 8-, 16-, 32-, and 64-bit integers; 32- and 64-bit floating-point values; and 32- and 64-bit fixed-point values. Convenient spellings include `int` for `int64`, `uint` for `uint64`, `flt` for `flt64`, and `fix` for `fix64`. `bool` values are `true` and `false`. `char` represents a Unicode code point, and `str` is the UTF-8 string type.

Numeric literals support decimal, hexadecimal, octal, and binary forms. For example:

```puma
count = 10 int
mask = 1010 bin
color = 0FF hex
mode = 077 oct
ratio = 1.25 flt
```

The numeric base markers are literal syntax; they are not escape sequences inside strings. Explicit numeric casts and type suffixes are supported, and the compiler checks whether implicit numeric conversions are valid. Use explicit casts when a conversion is not implicit.

## Expressions and operators

Expressions support grouping, member access, function calls, indexing, numeric casts, and the following operator families:

- Arithmetic: `+`, `-`, `*`, `/`, `%`
- Shifts: `<<`, `>>`
- Bitwise: `&`, `^`, `|`, and unary `~`
- Comparisons: `<`, `>`, `<=`, `>=`, `==`, `!=`
- Logical: `not`, `and`, `or`, and `!`
- Increment/decrement: `++`, `--`
- Conditional expression: `value if condition else other`
- Pair and range expressions: `:` and `..`
- Assignment and compound assignment, including `+=`, `-=`, `*=`, `/=`, `%=`, `&=`, `|=`, `^=`, `<<=`, and `>>=`

Puma also supports comma-separated multi-expressions in the contexts implemented by the compiler. The parser rejects repeated consecutive relational operators, repeated equality operators, repeated pair/range operators, and repeated consecutive unary operators; use explicit grouping to make the intended expression clear. Assignment statements accept one assignment operator.

Example:

```puma
sum = 0
for value in 1..5
	sum += value
```

## Branching, loops, and matching

The implemented statement forms include `if` / `else if` / `else`, `while`, `repeat`, `for` / `in`, `match` / `when`, `break`, and `continue`. Blocks are indented. A loop may iterate over supported ranges, strings (by Unicode character), and native ranges supplied through C++ interop.

```puma
if count > 0
	WriteLn("positive")
else
	WriteLn("zero or negative")

match count
	when 0
		WriteLn("none")
	when 1
		WriteLn("one")
```

`match` emits a C++ switch for supported cases. `for` and loop control are exercised by the runnable examples. The `forall` keyword is not parallelized in v0.3; it emits an ordinary range loop. An optional nesting-depth value on `break` or `continue` is not implemented.

## Enums and records

Enums provide named values and support implicit or explicit member initializers. Records generate value-like C++ structs; multiple records may be declared in a `records` section. Record packing syntax is recognized. Index expressions are supported in applicable contexts, including native ranges, but that does not imply support for Puma array, list, map, or sequence-literal containers; those are not established in v0.3. See the [Enumerations example](../ExampleCode/Enumerations.puma) and the multi-file [Relic Run example](../ExampleCode/FullFeatureGameExample/RelicRun.puma).

## Strings and characters

Ordinary strings use UTF-8 and support interpolation. Put a variable, property, or supported expression in braces:

```puma
name = "Puma"
WriteLn("Hello, {name}!")
```

Numeric interpolation supports width, padding, precision, and format codes, for example `{count:04d}`, `{ratio:.2f}`, and `{value:0.3g}`. Literal braces can be escaped as `{{` and `}}`. The supported numeric format codes are limited; unsupported formats are diagnosed. The `str` suffix is optional for ordinary strings. The `fstr` suffix is not supported.

Use `vstr` when the string should be treated verbatim, without interpolation or escape conversion:

```puma
path = "C:\work\puma" vstr
```

The implementation has a limited escape set; `\\`, `\u`, `\U`, `\x`, and octal escapes are not supported as string escapes. For code points, use Puma character literals or numeric character notation as shown in [TextLiterals.puma](../ExampleCode/TextLiterals.puma). A Puma `Character` and `String`'s `ToUTF8()` APIs expose non-NUL-terminated UTF-8 bytes; use `Size()` for byte length rather than C string functions.

## Imports and native interoperability

A `use` section can import Puma source files, namespace-style Puma modules, and native headers. Imports may use an alias:

```puma
use
	PumaConsole
	CombatMath as Combat
	Hero.puma
```

Puma source imports are resolved relative to the importing file. The compiler resolves imported symbols, emits paired `.hpp` and `.cpp` files, and uses generated headers for dependencies. Build each imported Puma file's generated `.cpp` implementation and link it with the entry-point build; consult [Getting Started](Getting-Started.md) or the [multi-file Build.bat](../ExampleCode/FullFeatureGameExample/Build.bat).

Native C++ headers and functions can be used through imports, subject to the signatures and libraries available to the build. Phase 1 is a Puma-to-C++ compiler, not a direct LLVM IR compiler. Runtime facilities such as console, strings, characters, and file operations are supplied by Puma runtime libraries; they are not all intrinsic language features. For example, `PumaConsole` and `PumaFile.Text` require the corresponding installed runtime headers and libraries.

## Ownership and optional references

The compiler includes ownership-related analysis and emits cleanup code for supported object patterns. This is an evolving implementation area; do not assume every lifetime, dynamic ownership, or memory-safety rule in the broader specification is fully implemented in v0.3.

Optional references and `has` checks have parser and code-generation coverage, but `has` / `has trait` should be treated as partial rather than a complete nullable-reference and trait-dispatch runtime. Validate the specific use case with the current compiler and runtime.

## Known limitations and non-features in v0.3

The following distinction matters: a keyword being reserved or accepted by the parser does not mean the feature runs correctly in a generated program.

- **Not implemented as runtime features:** `yield`, `error`, and `catch` are emitted as comments in the tested code paths. They do not provide generators or exception handling.
- **Partial:** `forall` is an ordinary loop, not parallel execution. `break` / `continue` depth is ignored. Optional-reference and trait checks, ownership/lifetime behavior, and some `match` behavior are not a complete realization of the specification.
- **Not supported as specified:** `constant` (the compiler uses `const`), `internal` access, and 128-bit integer/floating/fixed-point types. Their appearance in the specification or lexer does not make them usable features.
- **Not established in v0.3:** Puma array/list/map and sequence literals, and base-constructor or base-method calls such as `base(self)`. The specification describes these forms, but current implementation evidence does not establish working compiler and runtime support.
- **Not available as language/compiler features:** static generic syntax, complete dynamic-generic semantics, runtime type switching / `TypeOf`, and direct LLVM IR generation.
- **Runtime/library-dependent:** HTML display, file, console, and other library services require separately available libraries. A library API described in the specification is not necessarily included in this compiler repository or its installed runtime.

For the implementation's more detailed feature-by-feature differences, see the [implementation discrepancy report](Puma-Specification-Implementation-Discrepancies.md). For runnable examples of supported v0.3 behavior, start at [ExampleCode](../ExampleCode/README.md).
