# Installing Puma 0.3.0 — Windows ARM64

This package targets native ARM64 Windows and includes the matching ARM64 Puma Standard Library. The installer rejects a different OS architecture and verifies the compiler with the .NET 10 ARM64 runtime, Clang, ARM64 MSVC tools, and Windows SDK.

## Install

1. Extract the complete ZIP file and keep all files and folders together.
2. Double-click `Install-Puma.cmd` or run it from the extracted folder.
3. Review prerequisite prompts. Missing .NET, Visual Studio C++ tools, Windows SDK components, or Clang may be downloaded using `winget` and Visual Studio Installer; internet access and administrator approval may be needed.
4. Wait for the installer to report that Puma was installed and verified, then open a new Command Prompt and run `puma --version`.

The default installation folder is `%LOCALAPPDATA%\Puma\0.3.0`. The installed launcher uses `lib\win-arm64\Release` and sets the compiler target to ARM64. Existing destinations are not overwritten.

## Compile a program

Create `hello.puma`:

```
use
    PumaConsole
start
    WriteLn("Hello, World!")
```

In an ARM64 Visual Studio Developer Command Prompt, run:

```
puma hello.puma -o hello.exe
hello.exe
```

The compiler also creates `hello.cpp` and `hello.hpp` beside the source file.

## Troubleshooting

- If the installer reports a missing payload, extract the complete ZIP again and keep its contents together.
- If a prerequisite cannot be installed, check the displayed error; internet access, `winget`, administrator approval, or a restart may be required.
- If `puma` is not recognized, open a new Command Prompt or run `%LOCALAPPDATA%\Puma\0.3.0\puma.cmd` directly.
- If the installation failed after copying files, remove the incomplete destination before retrying.

## Uninstall

Delete `%LOCALAPPDATA%\Puma\0.3.0` and remove that directory from your user PATH. The installer does not remove shared .NET, Clang, or Visual Studio components.
