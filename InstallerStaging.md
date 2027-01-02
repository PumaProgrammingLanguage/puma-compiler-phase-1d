# SDK installer staging folders

Each distributable folder is named `PumaSDK-Installer-<os>-<arch>-v<compiler-version>`. The OS and processor in that name must match the standard-library build included in the same folder:

```text
PumaSDK-Installer-linux-x64-v0_3_0\
  include\PumaType, PumaConsole, PumaFile\
  lib\linux-x64\Release\libPumaType.a, libPumaConsole.a, libPumaFile.a
```

Use the corresponding `linux-arm64`, `osx-x64`, `osx-arm64`, `win-x64`, or `win-arm64` library directory and preserve its archive format (`.a` on Linux/macOS, `.lib` on Windows). Include the complete required headers and the portable managed compiler files `Puma.dll`, `Puma.deps.json`, and `Puma.runtimeconfig.json` in every package. Only the Windows x64 package needs the `Puma.exe` x64 apphost; other packages launch the DLL using their platform's .NET host. Refresh the compiler files after changing compiler code; publishing does not refresh these staged package directories automatically.

Windows packages use `Install-Puma.cmd` and `Install-Puma.ps1`; the PowerShell installer checks the folder's architecture, installs the matching native libraries, and verifies a compiled program. Linux and macOS packages use `Install-Puma.sh`, which checks the host OS/architecture, installs user-local files, and verifies a compiled program. Each package's `INSTALL.md` lists its prerequisites and commands. Keep each package folder intact when distributing it; the compiler is not a standalone executable.

The repository's ignore rules exclude native `Release` directories, so a Git checkout alone may not contain all staged libraries. Verify that each package contains the correct OS/architecture archives before distributing it.
