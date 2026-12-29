# ~~***Puma Programming Language Guide**

~~***Compiler v0.3.0 *· Aligned with Puma Programming Language Specification v1.12 *(December 2026)**


## ~~***1. Quick Start & Philosophy**

~~***Puma is a statically typed, type-safe, general-purpose language designed around six core goals: safety, organization, maintainability, readability, reliability, and efficiency. It blends procedural and object-oriented programming while keeping syntax minimal—using indentation instead of braces, avoiding unnecessary punctuation, and favoring defaults that make code cleaner and easier to read.**


~~*In **v0.3.0**, the Puma compiler translates .puma *source files to C++ before invoking clang++ *to produce an executable. Because the language specification outlines a broader long-term design than v0.3.0 currently implements, this guide highlights both how the language works and where v0.3.0 stops short.


### ~~***Your First Program**

~~***A minimal Puma console application:**


~~***`WriteLn(“Hello, World!”)`**


Same application with ~~***PumaConsole import, *start *section and a pause after the write line:**


~~***use**

~~    ***PumaConsole**


~~***start**

~~    ***WriteLn("Hello, World!")**

~~    ***Pause()**


~~***For compiler installation and build commands, consult Getting-Started.md. For full design rules, see the *Puma Programming Language Specification*, the specification summary, and the implementation discrepancy report. Runnable examples are found in ExampleCode/ with a full game app in ExampleCode/FullFeatureGameExample/**



## ~~***2. Program Structure & Life-cycle**

~~***Puma source files are UTF-8 text files with the .puma *extension. The language uses indentation (the off-side rule) to define statement blocks, and statements normally end at the end of the line. A ‘\\’ is used to a single statement to span multiple lines. Single-line comments and multi-line comments are supported.**

- ~~***Single-line comments: start with // and run to the end of the line.**

- ~~***Multi-line / inline comments: enclosed in /. ... ./ and may span lines or appear mid-line.**


### ~~***The Eight-Section File Layout**

~~***A .puma *file may contain up to eight optional sections. If multiple sections are defined in the source file, they must appear in this exact order:**

1. ~~***use — Imports (Puma files, name-spaces, C++ headers)**

2. ~~***module, type, or trait — The file's primary declaration (at most one per file)**

3. ~~***enums — Enumeration definitions**

4. ~~***records — Record definitions**

5. ~~***properties — Module, type, or trait fields**

6. ~~***start or initialize — Application entry point or type or module initialization**

7. ~~***finalize — Cleanup and tear-down logic**

8. ~~***functions — Functions, methods, and delegates**


- ~~***Implicit defaults: If a file has no section keywords at all, its content is treated as an implicit start section (useful for quick scripting). If a Puma file omits module, type, or trait, tf default to a module.**

- ~~***Plural sections: Although each Puma file defines only one module, type, or trait, it may declare multiple enums, records, properties and functions inside the section they belong.**


### ~~***Execution Life-cycle**

~~***An application has a single start *section inside a single module. Other modules can have initialize *sections that execute before start. Module finalize *sections run when the program exits. For types and traits, initialize *runs when an instance is created and finalize *runs when it is destroyed.**


## ~~***3. Core Data: Types, Literals, Strings & Composites**

### ~~***Built-In Scalar Types**

~~***Puma provides signed and unsigned integers, floating-point numbers, fixed-point numbers, boolean, Unicode characters, and Unicode strings. UTF-8 encoding is used for all characters and strings.**



| ~~***Category** | ~~***Keywords ** | ~~***Alias / Notes** |
| - | - | - |
| ~~***Signed integers** | ~~***int8, int16, int32, int64** | ~~***int** ***is an alias for int64** |
| ~~***Unsigned integers** | ~~***uint8, uint16, uint32, uint64** | ~~***uint** ***is an alias for uint64** |
| ~~***Floating-point** | ~~***flt32, flt64** | ~~***flt** ***is an alias for flt64** |
| ~~***Fixed-point** | ~~***fix32, fix64** | ~~***fix** ***is an alias for fix64** |
| ~~***Boolean** | ~~***bool** | ~~***Literals: true, false** |
| ~~***Character** | ~~***char** | ~~***Single Unicode code point (4-byte storage)** |
| ~~***String** | ~~***str** | ~~***UTF-8 string; vstr** ***for unformated strings** |






~~***Numeric literals accept decimal, hexadecimal (hex), octal (oct), and binary (bin) markers, plus explicit type suffixes:**


~~***count = 10 int**

~~***mask = 1010 bin**

~~***color = FF hex**

~~***mode = 77 oct**

~~***ratio = 1.25 flt**


~~***Numeric base markers are literal syntax rather than string escape sequences. The compiler checks implicit numeric conversions; use explicit casts when a conversion is not implicit.**


### ~~***Strings and Characters**

~~***Ordinary str *literals are UTF-8 and support brace interpolation, including numeric width, padding, precision, and format codes such as \{count:04d\}, \{ratio:.2f\}, and \{value:0.3g\} *(use \{\{ *and \}\} *for literal braces). The str and *fstr suffixes are obsolete; **


~~***name = "Puma"**

~~***WriteLn("Hello, \{name\}!")**


~~*Use vstr suffix *for verbatim strings without interpolation or escape conversion:


~~***path = "C:\\work\\puma" vstr**


~~***In v0.3.0, string escape support is limited: \\\\, \\u, \\U, \\x, and octal escapes are not supported as string escapes. Supported escape sequences:**


~~***. For code points, use character literals or numeric character notation (see TextLiterals.puma)**

~~***. The ToUTF8() *API on Character *and String *exposes non-NUL-terminated UTF-8 bytes—always use Size() *for byte count rather than C string functions.  Size() is always in bytes and Length() is in element count.**


### ~~***Enums and Records**

- ~~***Enums define named constant values with implicit (zero-based auto-incrementing) or explicit member initialization.**

- ~~***Records define grouped properties; multiple records may appear in one records section, and record pack syntax is recognized.**

- ~~***Containers: While indexing works in supported contexts (strings); full Puma array, list, map, and sequence-literal containers are not established in v0.3.0. Example code might use C++ arrays. Future versions of the Puma standard library will support Array, List and a key-value pair.**

~~***See Enumerations.puma *and the multi-file RelicRun.puma *sample for working examples.**




## ~~***4. Expressions & Control Flow**

### ~~***Operators**

~~***Puma supports grouping (), member access ., function calls f(), indexing a\[i\], numeric casts, and these operator families:**

- ~~***Arithmetic: +, -, \*, /, %**

- ~~***Bit shifts: \<\<, \>\>**

- ~~***Bit-wise: &, ^, |, unary ~**

- ~~***Comparisons: \<, \>, \<=, \>=, ==, !=**

- ~~***Logical: not, and, or**

- ~~***Increment / decrement: ++, --**

- ~~***Conditional expression: value if condition else other\_value**

- ~~***Pairs and ranges: :, ..**

- ~~***Assignment & compound assignment: =, +=, -=, \*=, /=, %=, &=, |=, ^=, \<\<=, \>\>=**

~~***Comma-separated multi-expressions are supported. **


### ~~***Branching, Loops, and Matching**

~~***Indented control-flow statements include if */ else if */ else, while, repeat, for */ in, match */ when, break, and continue. Loops can iterate over supported ranges, strings, and native ranges from C++ interop.**


~~***sum = 0**

~~***for value in 1..5**

~~***    sum += value**


~~***if sum \> 10**

~~***    WriteLn("large")**

~~***else**

~~***    WriteLn("small")**



~~***match sum**

~~***    when 0**

~~***        WriteLn("none")**

~~***    when 15**

~~***WriteLn("expected")**


## ~~***5. Properties, Variables & Functions**

### ~~***Properties and Variables**

~~***Properties belong to a module, type, or trait and must be declared with assignment syntax rather than just a name and type:**


~~***properties**

~~***    Count = 0 int**

~~***    Label = "items"**


- ~~***Visibility defaults: Properties are private by default; functions are public by default. **

- ~~***Public properties: Declare properties as public for external access. **

- ~~***Local variables: Introduced by assignment, with their type inferred from the assigned value.**


### ~~***Functions, Methods, and Delegates**

~~***The example below is a functions that takes an two integer parameters. The second parameter has a default value of 1.  The return is also an integer:**


~~***functions**

~~***    Add(left int, right int = 1) int**

~~***        return left + right**



## ~~***6. Modules, Types & Traits**

### ~~***Modules**

~~***A module groups functions and properties under a common name space. Members are accessed via the module’s name. **


~~***module**

~~***    Arithmetic**


~~***functions**

~~***    Add(left int, right int) int**

~~***        return left + right**


~~***    Sub(left int, right int) int**

~~***        return left – right**


### ~~***Value Types vs. Object Types**

### ~~***The type section declares the file as a value or object type definition. These user defined types can be used to defined variables, properties, parameters and function return type.  A type inherits one base type (value or object) and optionally inherits multiple traits.**

- ~~***Value types are assigned by value and inherit value or another value type.**

- ~~***Object (reference) types are assigned by reference and inherit object or another object type.**


### Value Type Example

~~***type**

~~***    Counter is value**


~~***properties**

~~***    Count = 0 int**


~~***functions**

~~***    Increment()**

~~***        Count += 1**


~~***    Decrement()**

~~***        Count -= 1**


### Object Type Example


~~***type**

~~***    Game is object**


~~***properties**

~~***    TotalPoints = 0 int**


~~***functions**

~~***    PointsEarned(earned int)**

~~***        TotalPoints += earned**


### ~~***Traits**

~~***The trait sections declares the file as a trait definition.**


~~***Trait**

~~***    FirstPerson**


~~***properties**

~~***    // coordanates**

~~***    x = 0.0**

~~***    y = 0.0**


~~***functions**

~~***    Move(moveX flt, moveY flt)**

~~***        x += moveX**

~~***        y += moveY**


## ~~***7. Imports, C++ Interop & Ownership**

### ~~***Imports and Multi-File Builds**

~~***A use *section imports libraries, C++ headers, .puma files, with optional as *aliases:**


~~***use**

~~***    PumaConsole**

~~***    CombatMath as Combat**

~~***    Hero.puma**


The Puma standard libraries currently include the PumaConsole and PumaFile.  For PumaType define the puma types that have keywords to declare them.  Use the keywords for the builtin types, not the name in the PumaType libraries.


### ~~***Ownership and Optional References**

~~***The compiler includes ownership-related analysis and emits cleanup code for supported object patterns. Because this area is still evolving, do not assume every lifetime, dynamic ownership, or memory-safety rule from the specification is fully enforced in v0.3.0.**



## ~~***8. v0.3.0 Limitations & Spec Gaps**

~~***Features not supported in v0.3.0 of the Puma compiler.**


| ~~***Status** | ~~***Feature / Area** | ~~***v0.3.0 Behavior** |
| - | - | - |
| ~~***Not implemented** | ~~***yield, error, catch** | ~~***Emitted as comments in tested paths; no generators or exceptions** |
| ~~***Partial** | ~~***forall** | ~~***Compiles as a normal sequential range loop (not parallelized)** |
| ~~***Partial** | ~~***break** ***/ continue** ***depth** | ~~***Optional nesting-depth argument is ignored** |
| ~~***Partial** | ~~***has, has trait, ownership, match** | ~~***Incomplete relative to the full specification** |
| ~~***Not supported as specified** | ~~***constant, internal, 128-bit numeric types** | ~~***Use const** ***instead of constant; internal** ***and 128-bit types are unusable** |
| ~~***Not established** | ~~***Array / list / map / sequence literals; base(self)** | ~~***Present in the spec, not established as working in v0.3.0** |
| ~~***Not available** | ~~***Dynamic generics (polymorphism), LLVM IR** | ~~***V0.3.0 uses the C++ programming language as the intermediate language.** |
| ~~***Library-dependent** | ~~***HTML display, file, console APIs** | ~~***Require separately installed runtime libraries** |


~~***For feature-by-feature differences, see Puma-Specification-Implementation-Discrepancies.md. For verified v0.3.0 samples, start at ExampleCode/README.md.**

