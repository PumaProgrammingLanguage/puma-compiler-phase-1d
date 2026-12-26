# Puma alpha examples

On Windows, use an x64 Visual Studio developer command prompt with the current `puma` compiler on `PATH` and the Puma runtime installed. If `where puma` finds an older compiler, see [Publish and install](../INSTALL.md#publish-and-install).

From this directory, run the matching `.bat` file to build an example, then run its `.exe`. For example:

```cmd
ControlFlow.bat
ControlFlow.exe
```

Standard strings support interpolation and formatting with or without the explicit `str` suffix. The `fstr` suffix is not supported; `vstr` remains available for verbatim strings.

Backslash escapes `\\`, `\u`, `\U`, `\x`, and octal escapes are not supported. Use `vstr` for literal backslashes, `20AC hex char` for a Unicode character, and digit-leading numeric literals such as `0FFFF hex` and `077 oct` for numbers. Numeric literals are expressions, not escapes inside strings.

| Example | Features exercised | Expected result or behavior |
| --- | --- | --- |
| `HelloWorld`, `HelloWorld02` | Implicit and explicit `start`, console calls, `use` | Greeting and interactive pause |
| `Assignments03`–`Assignments05` | Assignment, cast to `flt`, default and formatted interpolation | Prints computed values, then pauses |
| `String`, `StringFormatting` | String variables and all 14 supported numeric format codes, width, zero padding, precision | Prints strings and labeled numeric output |
| `StringIteration` | `for`/`in` over 1-, 2-, 3-, and 4-byte UTF-8 code points | Prints `A`, `¢`, `€`, and `😀`; code-point count `4` |
| `NumericExpressions` | Binary and hexadecimal literals, sized numeric types, explicit cast, compound assignment, arithmetic, bitwise and logical operators, conditional expression | Total `50`; ratio before increment `11.25` |
| `ControlFlow` | `if`/`else`, `while`, `continue`, `break`, `repeat`, `match`/`when` | Total `8`, two repeats, `match: two` |
| `FunctionsAndProperties` | Module property, constant parameter, default argument in a function body, nested calls, numeric and string returns | Default `7`, nested result `12`, one visit |
| `Enumerations` | Implicit, explicit, and computed enum values; cast and matching | Numeric values `6` and `10`; status `done` |
| `TextLiterals` | Character literals, hexadecimal character notation, UTF-8 byte count, verbatim strings, implicit and explicit `str`, escaped braces | Prints `A` and `€` (three UTF-8 bytes), plus strings, a literal path and braces |
| `NativeRange` | Importing a bundled C++ header, calling a native function, `for`/`in`, indexing | Second element `5`; sum `16` |
| `TypeMethods` | Importing Puma value and object types, constructing each, calling `SetCount` and `Next` | `ValueCounter result=8` and `ObjectCounter result=8` |
| `ObjectInheritance` | Two-level object inheritance through Base → Middle → Leaf, inherited properties/functions, and an overridden function | `Object inheritance result=8` |
| `GameDamageable` | A game trait with health behavior inherited by an enemy object | Prints attack, damage, healing, alive, and defeated status |
| [Relic Run](FullFeatureGameExample/README.md) | Multi-file game using records, traits, inheritance, value types, file I/O, native interop, control flow, and formatting | Playable turn-based adventure with rules on demand |

`NativeRange` uses the bundled `NativeRangeData.h`. `TypeMethods.bat` emits `ValueCounter.hpp`/`ValueCounter.cpp` and `ObjectCounter.hpp`/`ObjectCounter.cpp`, then builds and links `TypeMethods.exe` against both. `ObjectInheritance.bat` emits all three object inheritance headers and implementation files, then builds `ObjectInheritance.exe`. `GameDamageable.bat` emits the trait and enemy object headers and implementation files, then builds `GameDamageableExample.exe` against both. These examples use the normal Puma build toolchain and require no additional packages.

This is a native alpha smoke-test collection, not a complete language conformance suite. Relic Run demonstrates a record and the PumaFile text API; explicit object ownership and optional values are not demonstrated here. Parser acceptance or generated C++ alone does not count as native coverage.
