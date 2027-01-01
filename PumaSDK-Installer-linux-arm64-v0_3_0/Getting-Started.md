# Getting Started with Puma

This guide introduces the Puma source layout and shows how to build a single-file program and a multi-file project with the current compiler. Puma source files use the `.puma` extension. The compiler translates Puma to C++ and invokes `clang++` to build native Windows executables.

Puma and its compiler are still evolving. For the features implemented in v0.3 and their limitations, see the [Puma Language Guide](https://github.com/PumaProgrammingLanguage/puma-compiler-phase-1d/blob/main/doc/Puma-Guide.md). For the complete language design, see the [Puma Programming Language Specification](https://github.com/PumaProgrammingLanguage/puma-compiler-phase-1d/blob/main/doc/Puma%20Programming%20Language%20Specification.md) and its [summary](https://github.com/PumaProgrammingLanguage/puma-compiler-phase-1d/blob/main/doc/Puma-Programming-Language-Specification-Summary.md). Runnable samples are in [`ExampleCode`](https://github.com/PumaProgrammingLanguage/puma-compiler-phase-1d/blob/main/ExampleCode/README.md).

## Prerequisites

For the commands below, use an x64 Visual Studio Developer Command Prompt and have these available:

- The Puma compiler (`puma`) on `PATH`.

- `clang++` on `PATH` (or configure its location with `PUMA_CLANGXX`).

- The .NET 10 runtime required by the compiler installation.

- The Puma standard library when the program imports it. Set `PUMA_STDLIB_ROOT` to the installed root containing `include\` and `lib\x64\Release\`. The standard library is needed by examples that use `PumaConsole`, `PumaFile`, or other runtime libraries.

See [INSTALL.md](INSTALL.md) for installing the compiler and configuring the standard library. Check which compiler will run with `where puma`, and check its version with `puma --version`.

## A first program

Create a file named `HelloWorld.puma`:

```
// A file without sections is treated as the start section.
PumaConsole.WriteLn("Hello, World!")
PumaConsole.Pause()
```

Build it from the directory containing the file:

```
puma HelloWorld.puma -o HelloWorld.exe
```

Run the program:

```
HelloWorld.exe
```

Puma also accepts a `start` section explicitly:

```
use
    PumaConsole

start
    WriteLn("Hello, World!")
    Pause()
```

Indentation defines blocks. Statements end at the end of each line, and `//` starts a single-line comment. If a file uses sections, put its declarations and statements inside the appropriate sections; do not put additional code outside them. Common sections include `use`, `module`/`type`/`trait`, `enums`, `records`, `properties`, `start`, and `functions`.

A module file can, for example, declare a function like this:

```
module
    Greeting

functions
    SayHello()
        WriteLn("Hello from Greeting")
```

Properties use assignment syntax, such as `count = 0 int` or `name = String("Puma")`. Functions declare parameter types and may declare a return type, as in `Add(left int, right int) int`. See the examples and specification for additional syntax and the current support boundaries.

## Building a single-file project

A single-file program is built in one compiler invocation:

```
puma MyProgram.puma -o MyProgram.exe
```

The compiler writes `MyProgram.cpp` and `MyProgram.hpp` next to the Puma source, then invokes `clang++` to build the executable. Generated C++ files are build outputs; make changes in the `.puma` source instead. To generate C++ without compiling it, use:

```
puma -emit-c MyProgram.puma
```

The output files are still written beside the source. `puma --help` lists the compiler's command-line options.

## Organizing a multi-file project

Put related Puma files in the same project directory. A file can import another Puma source file in its `use` section. Imported source paths are resolved relative to the importing file. For example, `RelicRun.puma` imports source files and a native header:

```
use
    PumaConsole
    CombatMath as Combat
    Hero.puma
```

`CombatMath.puma` declares the `CombatMath` module; the alias lets the program call its functions through `Combat`. `Hero.puma` is a source-file import. Generated headers are included for imports, but each Puma source file also needs its generated C++ implementation compiled and linked into the executable.

A typical project directory looks like this:

```
MyProject/
    Main.puma
    Helpers.puma
    Build.bat
```

For each source file in the application that is not the entry-point file, first generate its `.cpp` and `.hpp` files. Then invoke puma on the entry-point file and pass the generated `.cpp` files as compiler arguments:

```
puma -emit-c Helpers.puma
puma Main.puma Helpers.cpp -o MyProject.exe
```

The last command generates Main.cpp and Main.hpp then compiles `Main.cpp`, and compiles and links `Helpers.cpp`. Include every imported Puma source's generated `.cpp` in that final command. If the project imports other Puma files, generate those too; run `-emit-c` on them before compiling the entry point so their generated headers are present. For larger projects, put these commands in a build script and stop if any command fails.

Run the executable from the project directory:

```
MyProject.exe
```

The compiler accepts only one `.puma` source file per invocation. Additional source arguments in the final build command are generated C++ files passed through to `clang++`, not extra Puma entry points. The multi-file workflow used by the repository's game example is in [`ExampleCode/FullFeatureGameExample/Build.bat`](https://github.com/PumaProgrammingLanguage/puma-compiler-phase-1d/blob/main/ExampleCode/FullFeatureGameExample/Build.bat) and its [README](https://github.com/PumaProgrammingLanguage/puma-compiler-phase-1d/blob/main/ExampleCode/FullFeatureGameExample/README.md).

### Building with object files

As an alternative, compile each Puma file separately to an object file and link the objects into the executable. This allows unchanged objects to be reused in incremental builds instead of recompiling every C++ source. From an x64 Visual Studio Developer Command Prompt, the following commands build the `Main.puma` and `Helpers.puma` project above, assuming neither file requires a Puma runtime library:

```
puma Helpers.puma -c -o Helpers.obj

puma Main.puma -c -o Main.obj
clang++ --target=x86_64-pc-windows-msvc -fms-runtime-lib=dll Main.obj Helpers.obj -o MyProject.exe
```

Each `puma <file>.puma -c` invocation generates that file's `.cpp` and `.hpp` and compiles the generated `.cpp` to an object in the same command; a separate `-emit-c` step is not needed. Compile imported Puma files first so their generated headers exist before compiling files that include them. `puma` passes `-c` to `clang++` to compile without linking. Include an object for every required Puma source in the final link. Use the same `clang++` configured for Puma; if using `PUMA_CLANGXX`, invoke `"%PUMA_CLANGXX%"` instead of `clang++` in the link command.

When any object uses the Puma runtime, the final `clang++` link must also include the runtime libraries required by **all** the objects, not just the entry point. For example, a project using PumaConsole and PumaType can link with:

```
clang++ --target=x86_64-pc-windows-msvc -fms-runtime-lib=dll Main.obj Helpers.obj "%PUMA_STDLIB_ROOT%\lib\x64\Release\PumaConsole.lib" "%PUMA_STDLIB_ROOT%\lib\x64\Release\PumaType.lib" -o MyProject.exe
```

Add other required libraries, such as `PumaFile.lib`, and any native libraries as needed. Puma normally selects runtime libraries for the file being compiled, but the standalone `clang++` link does not do that automatically. During `puma -c`, Clang may warn that those library inputs and search paths are unused because no linking occurs; they are still needed in the final link.

For incremental builds, regenerate changed sources and rebuild affected objects, including files that depend on changed generated headers; then relink. Changes to compiler options or dependencies can also require rebuilding. Use a build script or build system to track these dependencies and stop on errors rather than blindly rerunning every command above.

## Useful next steps

- See [https://github.com/PumaProgrammingLanguage/puma-compiler-phase-1d/tree/main/ExampleCode](https://github.com/PumaProgrammingLanguage/puma-compiler-phase-1d/tree/main/ExampleCode) for small examples.

- Read the [Puma Programming Language Specification](https://github.com/PumaProgrammingLanguage/puma-compiler-phase-1d/blob/main/doc/Puma%20Programming%20Language%20Specification.pdf) for language details.

- Consult [INSTALL.md](INSTALL.md) if the compiler cannot find `clang++` or the Puma runtime libraries.
