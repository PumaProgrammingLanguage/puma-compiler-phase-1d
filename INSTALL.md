# Installing the Puma Compiler 0.3.0

## Deployment model

Puma is published as a framework-dependent `win-x64` application. The installation contains the compiler executable, `Puma.dll`, and the `.deps.json` and `.runtimeconfig.json` files required by the .NET host. It does not bundle the .NET runtime.

Install the .NET 10 runtime for Windows x64 before running the compiler.

## Install from a staged package

On x64 Windows, run `Install-Puma.cmd` from the complete `install` folder; see the [installer staging guide](InstallerStaging.md). Keep the Release compiler files and the standard-library `include` and `lib` folders beside the installer. A source checkout alone may not contain the staged libraries because Git ignores `lib\x64\Release`.

The console installer checks for the .NET 10 x64 runtime, MSVC x64 build tools, Windows SDK, and `clang++`. It asks before using Windows Package Manager (`winget`) to install missing prerequisites or modifying an existing Visual Studio installation; internet access and administrator approval may be needed. It verifies the installed compiler by compiling and running a program using PumaType, PumaConsole, and PumaFile. A failed verification is reported rather than configuring PATH.

The default installation is `%LOCALAPPDATA%\Puma\0.3.0`. It adds this directory to the current user's PATH and provides `puma.cmd`, which sets the standard-library root and initializes the Visual Studio x64 environment for each compilation. Open a new command prompt and run `puma --version`; if the PATH change is not visible, sign out and back in. An older installation earlier on the system PATH may take precedence; use `where puma` or run the new `puma.cmd` by its full path.

The installer does not overwrite an existing destination. To use a different empty destination, run:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\install\Install-Puma.ps1 -InstallDirectory "$env:LOCALAPPDATA\Puma\custom"
```

`-NoDownload` fails instead of installing missing prerequisites; `-NoPath` leaves the user PATH unchanged. If installation fails after copying files, the reported destination remains for inspection and must be removed or replaced with a different destination before retrying. The installer does not currently register an uninstaller; remove its installation directory and its user PATH entry manually. Shared prerequisites are not removed.

## Build without installing

Normal Visual Studio and command-line builds produce compiler artifacts without changing the installed compiler:

	dotnet build Puma.csproj -c Release

## Publish and install

Publishing automatically installs the complete publish output, including `Puma.exe`, `Puma.dll`, and required .NET host metadata, into the folder configured by `PUMA_STDLIB_ROOT`. From the repository root, run:

	dotnet publish Puma.csproj -c Release

The existing explicit publish-and-install target also remains available:

	dotnet msbuild Puma.csproj -t:PublishAndInstallPumaCompiler -p:Configuration=Release

The destination is an explicit `PumaInstallDirectory` override first, then `PUMA_STDLIB_ROOT`, or `%USERPROFILE%\Puma` when the variable is unset. Installation preserves separately installed runtime headers and libraries. Restart Visual Studio after changing the persistent environment variable so publishing inherits the new value. To use a different destination, set `PumaInstallDirectory`:

	dotnet msbuild Puma.csproj -t:PublishAndInstallPumaCompiler -p:Configuration=Release -p:PumaInstallDirectory=C:\Tools\Puma

To compile Puma programs that use standard libraries, set `PUMA_STDLIB_ROOT` to the installed root containing `include\` and `lib\x64\Release\`. This root applies to all Puma standard libraries, including PumaType, PumaConsole, and PumaFile, and may be separate from the compiler source project. For example, if the libraries are installed in the `Puma` folder under your user profile, run:

	$env:PUMA_STDLIB_ROOT = Join-Path $env:USERPROFILE 'Puma'

The repository also provides an [installer staging guide](InstallerStaging.md) for compiler files and standard-library files copied from the separate library project. Publishing does not refresh this staging folder automatically.

For a persistent user setting, use `[Environment]::SetEnvironmentVariable('PUMA_STDLIB_ROOT', (Join-Path $env:USERPROFILE 'Puma'), 'User')` and restart Visual Studio or open a new terminal so child compiler and test processes inherit it. If the libraries are installed elsewhere, use their actual root instead.

When the variable is unset or blank, the compiler searches beside its executable for `include\` and `lib\x64\Release\`. An invalid configured root reports an error rather than silently selecting another installation. `PUMA_HOME` and the standard-library source-tree layout are no longer used for runtime discovery. Native builds link the Release libraries.

## Verify a publish installation

Open a new PowerShell session and run:

	$installRoot = if ($env:PUMA_STDLIB_ROOT) { $env:PUMA_STDLIB_ROOT } else { "$env:USERPROFILE\Puma" }
	& "$installRoot\Puma.exe" --version

If you used an explicit `PumaInstallDirectory` override, use that folder instead. The command should print the Puma compiler version and return exit code `0`. For the staged installer, use `puma --version` as described above.
