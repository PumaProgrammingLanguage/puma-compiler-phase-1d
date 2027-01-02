# Installing Puma 0.3.0 — Linux ARM64

This package is for native ARM64 Linux. It contains the compiler, headers, and Linux ARM64 Puma Standard Library archives. The installer checks that the OS and processor match this package.

## Prerequisites

Install the .NET 10 runtime for ARM64 Linux and `clang++` with your distribution's native linker/build tools. The installer does not download packages or require administrator access. If needed, set `PUMA_CLANGXX` to the full path of `clang++`.

## Install

1. Extract the complete package and keep all files and folders together.
2. From a terminal in the extracted folder, run `bash Install-Puma.sh`.
3. The installer validates `lib/linux-arm64/Release`, installs the headers and matching libraries for the current user, then builds and runs a Puma verification program.
4. The default installation is `~/.local/share/puma/0.3.0`; the `puma` launcher is placed in `~/.local/bin`. Add that directory to `PATH` if needed, open a new terminal, and run `puma --version`.

Set `PUMA_INSTALL_DIR` or `PUMA_BIN_DIR` to choose different install or launcher locations. Existing destinations are never overwritten.

## Compile a program

Create `hello.puma`:

```
use
    PumaConsole
start
    WriteLn("Hello, World!")
```

Run `puma hello.puma -o hello`, then execute it with `./hello`. The compiler also writes `hello.cpp` and `hello.hpp` beside the source file. The installed launcher configures `PUMA_STDLIB_ROOT` for the Linux ARM64 standard library.

## Uninstall

Remove `~/.local/share/puma/0.3.0` and the `~/.local/bin/puma` symlink. .NET and system build tools are not removed.
