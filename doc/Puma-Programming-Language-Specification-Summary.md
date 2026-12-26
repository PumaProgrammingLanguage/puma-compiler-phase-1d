# Puma Programming Language Specification Summary

## Document Information

- Specification: Puma Programming Language Specification
- Author: Anthony Burchfield
- Version: 1.12
- Revision date: December 2026
- Source text: `doc/Puma Programming Language Specification.txt`
- PDF source: `doc/Puma Programming Language Specification.pdf`

## Purpose and Goals

Puma is a general-purpose, high-level programming language that supports both procedural and object-oriented paradigms. It prioritizes:

1. Safety
2. Organization
3. Maintainability
4. Readability
5. Reliability
6. Efficiency

Puma aims to reduce maintainability problems through static typing, clear source organization, compiler-managed memory, non-nullable references, and limited punctuation. Features that conflict with these goals are omitted.

## Language Paradigms

Puma is:

- Static and type-safe
- Lexically scoped
- Imperative and procedural
- Object-oriented
- Supportive of value and reference semantics
- Supportive of polymorphism and dynamic generics

## Core Rules

1. Syntax must remain readable and avoid unnecessary or conspicuous punctuation.
2. Every exception thrown explicitly must be caught.
3. References are non-nullable by default.
4. Nullable references must be checked before dereferencing.
5. Puma does not support branching or switching based on runtime type.
6. Defaults should improve ease of use, although properties default to private.
7. One type definition is normally allowed per file.
8. Basic types cannot be inherited; other types may be inherited.
9. Base methods have default behavior and may be overridden with `override`; `virtual` is unsupported.
10. Every feature must support safe, organized, and maintainable code.
11. `self` provides the current object reference for assignment and function arguments without explicit dereferencing.

## Unsupported Features

Puma deliberately excludes:

- Branching or switching on type
- Base types with no default behavior
- Static generic syntax
- Sealed types

Puma uses dynamic generics instead of static generic syntax and favors polymorphism over type branching.

## Source Files and Syntax

Puma source files:

- Use UTF-8 encoding
- Use the `.puma` file extension
- Use off-side-rule, indentation-based blocks
- End statements at end-of-line (EOL)
- Use a trailing backslash for continued statements
- Treat CR, LF, CR-LF, and Unicode NEL as EOL forms
- Append an EOL automatically if the file omits it

Comments are written with:

- `//` for a single-line comment
- `/. ... ./` for a multiline comment

A section ends at the next section or EOF. A file containing only comments is empty.

## File Sections

Source files may contain these sections in order:

1. `use`
2. `type`, `trait`, or `module`
3. `enums`
4. `records`
5. `properties`
6. `initialize` or `start`
7. `finalize`
8. `functions`

Sections are optional.

## `use` Section

The `use` section imports namespaces or source and library files.

Supported imports include:

- Namespaces
- Namespace aliases using `as`
- Puma source files
- C source or header files
- Prebuilt `.lib` or `.a` files

## Types

A type definition selects a base type and may include traits:

```puma
type Name is BaseType

type Name is BaseType has TraitOne, TraitTwo
```

Puma has two fundamental base kinds:

- `value`: data is assigned and passed by value
- `object`: data is assigned and passed by reference

A value type inherits a value type or `value`. An object type inherits an object type or `object`.

## Traits

Traits define reusable behavior that types can inherit.

Traits:

- Cannot inherit base types or traits
- Cannot be instantiated
- May be checked with `has trait`

## Modules

Modules group static procedures and static data within a namespace.

Modules:

- Cannot inherit
- Cannot be instantiated
- Provide the required location for a program's `start` section

Only one type, trait, or module definition is intended per source file.

## Enums

Enums are value types containing named constants.

- Members can receive explicit constant assignments
- Unassigned members are assigned sequentially beginning at zero
- Enum values cannot be changed in `initialize`
- Enums default to public access

## Records

Records are value types composed of named members.

- Multiple records can exist in one file
- Records default to public access
- Record literals contain ordered values, such as `(1, "Name", true)`
- `pack <unsigned-integer>` requests a packed record layout

Gaps in a packed record must be smaller than the supplied packing value.

## Properties

Properties belong to the type or module defined in the file.

Property declarations must use assignment syntax:

```puma
PropertyName = ConstantExpression
PropertyName = Type
PropertyName = Constructor(argument)
```

Property defaults:

- Private access
- Mutable object references
- All-zero bytes when not initialized
- Compile-time initialization in `properties`
- Runtime initialization in `initialize` or `start`

## Access Modifiers

Puma supports:

- `private`: available inside the defining type/file and derived types
- `public`: available throughout the application
- `internal`: available within a library

Access modifiers can combine, such as `internal private` or `internal public`. Use of the default is recommended:

- Properties default to private
- Functions default to public
- Enums and records default to public

## Mutability Modifiers

### `readonly`

The variable cannot modify the referenced object, but the variable may be reassigned. An assigned readonly object remains readonly unless reassigned with `readwrite`.

### `readwrite`

Allows the destination variable to receive mutable access while leaving the original variable read-only.

### `constant`

Declares the variable and, for objects, the associated object as immutable.

- Constant value types are copied as mutable values unless declared constant
- Constant object types receive a mutable deep copy unless the destination is also constant or readonly

Mutability modifiers apply to variables and properties. Object variables are mutable by default.

## Optional References

References are non-nullable unless declared `optional`.

- Optional references may only be dereferenced in `has` statements
- Dereferencing an optional reference elsewhere is a compiler error
- Optional value types are boxed

## Initialization

### `initialize`

- Runs when a type or trait object is created
- May have multiple overloads with different parameter lists
- Is used to initialize properties and resources
- Module initialize sections execute before `start`
- Defaults to public access

### `start`

- Runs once as the application entry routine
- Must exist only inside a module file
- May optionally receive a string array
- Runs after module initialize sections

Every application must contain a module source file that provides `start`.

### `finalize`

Runs when a type or trait object is destroyed and is used to release resources.

## Functions and Methods

Functions are routines callable from other routines or recursively. Functions contained in types are methods.

A function declaration includes:

- A function name
- Optional comma-separated parameters
- An optional return type
- A body consisting of a statement block or a single statement

Parameters receive values or references and may have default values. Value types are passed by value; object types are passed by reference.

Functions default to public access.

## Delegates

Delegates declare references to functions or methods.

- Defined in a functions section
- Include an optional parameter list
- Have no statement block
- End at EOL
- Default to public access

## Statements

Puma statements include:

- Assignment
- Function calls
- `if`, `else if`, and `else`
- `match` and `when`
- `while`, `for`, `forall`, and `repeat`
- `break` and `continue`
- `error` and `catch`
- `has`
- `has trait`

Compound statements may use an indented block or a single statement on the header line.

## Expression Operators

Puma supports:

- Grouping and member access
- Function calls and indexing
- Postfix `++` and `--`
- Unary `!`, `-`, `~`, `&`, `++`, and `--`
- Range and pair expressions
- Arithmetic, shift, and bitwise operations
- Relational and equality operations
- `not`, `and`, and `or`
- Conditional expressions
- Record or multi-value expressions
- Assignment and compound assignment

Operator precedence proceeds from grouping and member access through arithmetic, relational, logical, conditional, multi-expression, and assignment operations.

## Branch Statements

### `if` and `else`

- `if` and `else if` require Boolean expressions
- `else` provides the fallback branch
- Bodies use indentation or a single statement

### `match`

`match` compares an expression against one or more `when` constant expressions.

## Loop Statements

### `while`

Repeats until its Boolean condition becomes false.

### `for`

Iterates through an entire container.

### `forall`

Executes parallelized iterations of a container. The specification currently says `forall` may be implemented in a future release.

### `repeat`

Repeats indefinitely until a `break` statement executes.

`break` and `continue` can include an integer depth for nested loops.

## Error Handling

Puma uses `error` and `catch`.

- An `error` carries a string description
- Every explicitly thrown error must be caught
- Calling routines must catch errors from called routines
- Catch blocks must cover errors and exceptions
- Catch parameters may identify the error or exception using a string

## `has` Statements

`has` safely dereferences nullable references.

```puma
has variable
	// variable is safe to use here
```

The block is skipped when the reference is null. Multiple references may be checked together.

## `has trait` Statements

`has trait` checks whether an object has a trait and whether the reference is non-null.

The code executes only when both checks succeed.

## Identifiers

Identifiers begin with an alphabetic Unicode character and may continue with Unicode letters, decimal digits, or underscores.

Leading underscores are not allowed in camel case but are allowed in snake case for private identifiers.

## Naming Conventions

### Camel case

- Local variables and parameters: `lowerCamelCase`
- Public properties and functions: `UpperCamelCase`
- Private properties and functions: `lowerCamelCase`
- Types and traits: `UpperCamelCase`
- Constants: uppercase with no underscores

### Snake case

- Normal identifiers: `lower_snake_case`
- Constants: `UPPER_SNAKE_CASE`
- Private identifiers may begin with `_`
- Public identifiers do not begin with `_`

Reserved keywords are always lowercase.

## Basic Types

Puma basic types include:

- Signed and unsigned integers
- Floating-point numbers
- Fixed-point numbers
- Characters
- UTF-8 strings
- Booleans
- Enums
- Records

All basic types are value types except `str`, which is an immutable object type.

## Integer Types

Signed integer types:

- `int64` or `int`: 64-bit
- `int32`: 32-bit
- `int16`: 16-bit
- `int8`: 8-bit

Unsigned integer types:

- `uint64` or `uint`: 64-bit
- `uint32`: 32-bit
- `uint16`: 16-bit
- `uint8`: 8-bit

Unsigned integers support decimal, hexadecimal, octal, and binary literals.

## Real Types

Floating-point:

- `flt64` or `flt`: 64-bit
- `flt32`: 32-bit

Fixed-point:

- `fix64` or `fix`: 64-bit
- `fix32` or `fix32.2`: 32-bit

## Boolean and Character Types

`bool` values are `true` and `false`. Boolean expressions are required for `if` and `while` conditions.

`char` holds one UTF-8-encoded Unicode code point in a four-byte array. Combined characters should be stored as strings.

## String Types

Puma uses UTF-8 encoded strings. Strings use compact short-string storage or a count-and-pointer representation for long strings.

Long strings are immutable, so modifications produce a new string. Multiple modifications may be optimized into fewer operations.

Puma string escapes follow C-style escape conventions.

### Standard and interpolated strings

The `str` type is now both a standard string and a format/interpolated string.

Standard strings support escape sequences. Interpolation is supported by enclosing variables, properties, or function names in braces:

```puma
WriteLine("Age: {age}\n Height: {height:f0.2}")
```

At runtime, brace expressions call `ToString()` and may include C-style formatting parameters.

The specification no longer distinguishes `fstr` as a separate reserved string keyword in this revision.

### Verbatim strings

`vstr` literals disable formatting and escape conversion:

```puma
WriteLine("c:\directory\file.ext" vstr)
```

### Unicode validation

Invalid code points are not necessarily checked by the string type itself. Puma libraries should enforce valid ranges and replace invalid code points with U+FFFD.

Valid ranges include U+0000-U+D7FF and U+E000-U+10FFFF. Overlong encodings should be replaced. Noncharacters and plane-ending FE/FF code points are not required to be replaced.

## Base Type Methods

### Value type methods

- `Size()`
- `ToString()`
- `FromString()`
- `ToBytes()`
- `ToBytes(LITTLE_ENDIAN)`
- `ToObject()` for boxing

### Object type methods

- `Size()`
- `SizeReference()`
- `ToString()`
- `FromString()`
- `ToBytes()`
- `ToBytes(LITTLE_ENDIAN)`
- `Copy()` for a shallow copy
- `CopyAll()` for a deep copy
- `ToValue()` for unboxing
- `self` for assignment and function arguments

`self` cannot be dereferenced directly.

Numerical types such as integers, floats, and fixed-point values inherit `number`, which inherits `value`. This enables dynamic generic numerical operations.

## Containers

Puma provides:

- Records: fixed ordered members
- Arrays: fixed-length containers
- Lists: variable-length arrays
- Maps: variable-length key/value arrays

Array indexing defaults to one-based but can be changed to zero-based indexing.

Container examples:

- Record: `(int, str, bool)` or `(1, "Name", true)`
- Array: `[int]`, `[int * 10 * 10]`, `[1, 2, 3, 4]`
- List: `{str}`, `{"One", "Two", "Three"}`
- Map: `{str : int}`, `{"One" : 1, "Two" : 2, "Three" : 3}`

## Sequence Initializers

Puma supports sequential ranges and initialization ranges:

- Sequential: `[1..10]`, `(1..10)`, `{1..10}`
- Initialization: `[0 * 10]`, `(0 * 10)`, `{0 * 10}`

Sequences can appear in containers and be iterated with loops.

## Casting

### Implicit casting

Value types may be implicitly widened when the value remains representable. Larger integers and sufficiently precise integer-to-floating-point conversions can cast implicitly.

Derived types may be implicitly cast to a base type.

### Explicit casting

Explicit casting follows an expression with a type keyword. Explicit conversion is supported among numerical types when valid.

Explicit casting from a base type to a derived type is unsupported.

## Boxing and Unboxing

- `object` casts a value type into an object type
- `value` casts an object type into a value type

Boxing and unboxing are valid wherever casting is allowed.

## Memory Management

Puma uses a compiler-managed ownership model:

- Owners are outermost variables or properties that reference an object
- Borrowers are inner-scope variables or parameters
- Co-owners are multiple outer-scope variables in the same scope that reference the same object
- Lifetime anchors provide backing-code ownership when normal variables cannot safely own the object
- Dynamic ownership uses runtime backing flags when static ownership is unsafe

An object is deallocated when its owner leaves scope or is reassigned. Borrowers do not deallocate objects owned elsewhere. Co-owners are checked together to deallocate shared objects once or deallocate all remaining objects as appropriate.

Dynamic ownership should be used only when static ownership forms are not safe.

The compiler evaluates memory-management options for each code section and may use different techniques in different sections.

## Display Support

Puma libraries can generate HTML displays for thin clients. Applications do not need to manage HTML directly.

Display update functions generate signals that run event handlers on the display thread.

## Libraries

Puma supports generated and prewritten libraries, including dynamically linked libraries.

Library areas include:

- UTF-8, XML, INI, and JSON files
- MySQL, NoSQL, and MongoDB databases
- Ethernet, UART, and USB ports
- File and operating-system services

Text encoding defaults:

- UTF-8: no byte order marker
- UTF-16 and UTF-32: big-endian with byte order markers
- Little-endian and marker-free UTF-16/UTF-32 forms are optional

## Coding Conventions

Puma supports camel-case and snake-case identifiers.

### Camel case

- Local variables and parameters use lower camel case
- Public properties, public functions, types, traits, and enums use upper camel case
- Private properties and private functions use lower camel case
- Constants use uppercase without underscores

### Snake case

- Identifiers use lowercase with underscores
- Constants use uppercase with underscores
- Private identifiers may use a leading underscore
- Public identifiers do not use leading underscores

## Example Language Shape

A Puma type file can combine:

- One `use` section
- One type or trait definition
- Enums and records
- Private or public properties
- Constructors in `initialize`
- Cleanup in `finalize`
- Public or private functions

A complete application includes a module file with `start`, which may construct and use object instances across traits and derived types.

## Specification Status

Version 1.12 is primarily a cleanup and clarification release:

- Wording was cleaned up in version 1.10
- Standard strings gained interpolation in version 1.11, making `fstr` unnecessary
- The `forall` loop description was modified in version 1.12 to define a parallel loop, while noting that implementation may be deferred

The document remains partly descriptive rather than fully formalized. Some grammar spellings and implementation details require resolution in future revisions or compiler implementation decisions.
