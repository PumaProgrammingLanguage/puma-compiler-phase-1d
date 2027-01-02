# Installing Puma 0.3.0 — Windows x64

This package targets native x64 Windows and includes the matching x64 Puma Standard Library. The installer checks the package architecture, standard-library files, .NET runtime, Clang, MSVC tools, and Windows SDK; it builds and runs a Puma verification program before finishing.

## Install

1. Extract the complete downloaded ZIP file. Keep all extracted files and folders together.

2. In the extracted folder, double-click `Install-Puma.cmd` or run `Install-Puma.cmd` from the command line.

3. Follow the prompts. If a required component is missing, the installer asks before downloading it. Internet access, Windows Package Manager (`winget`), and administrator approval may be needed.

4. Wait for the installer to report that Puma was installed and verified. Press a key to close the window.

5. Open a new Command Prompt and run:

```
puma --version
```

The installer checks for the .NET 10 x64 runtime, Clang, MSVC x64 C++ build tools, and the Windows SDK. It tests the installation by compiling and running a small program with the standard library in `lib\win-x64\Release`. The default installation folder is `%LOCALAPPDATA%\Puma\0.3.0`.

## Compile a program

Create a file named `hello.puma` containing:

```
PumaConsole.WriteLn("Hello, World!");
```

In Command Prompt, change to the directory containing the file and run:

```
puma hello.puma -o hello.exe
hello.exe
```

The compiler also creates `hello.cpp` and `hello.hpp` beside your source file.

## Troubleshooting

- If the installer reports a missing payload, extract the complete ZIP again and keep its contents together.

- If a prerequisite cannot be installed, check the displayed error. Installing a missing component may require internet access, `winget`, administrator approval, or a restart; then retry.

- The installer does not overwrite an existing destination. If installation failed after copying files, remove the incomplete installation folder before retrying.

- If `puma` is not recognized, open a new Command Prompt. You may need to sign out and back in for the PATH change to take effect.

- If `puma --version` reports an older version, run `where puma` to see which installation is found first, or run `%LOCALAPPDATA%\Puma\0.3.0\puma.cmd` directly.

## Uninstall

Delete `%LOCALAPPDATA%\Puma\0.3.0` and remove that folder from your user PATH using Windows environment variable settings. The installer does not register an uninstaller. Shared prerequisites such as .NET, Clang, and Visual Studio build tools are not removed.
