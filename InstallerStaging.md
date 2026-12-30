# Installer staging folder

Place the standard-library files from the separate Puma Standard Library project here:

```text
install\
  include\
	PumaType\
	PumaConsole\
	PumaFile\
  lib\
	x64\
	  Release\
		PumaType.lib
		PumaConsole.lib
		PumaFile.lib
```

Copy the complete required headers and compatible x64 Release libraries, preserving their directory structure. The folder also needs the Release compiler artifacts `Puma.exe`, `Puma.dll`, `Puma.deps.json`, and `Puma.runtimeconfig.json`. Refresh these manually after a new Release build; compiler publishing does not update this folder automatically.

Run `Install-Puma.cmd` from the `install` folder to install the staged files for the current Windows user. It detects prerequisites, asks before downloading missing components, and verifies a native Puma build. See [INSTALL.md](INSTALL.md) for prerequisites, installer options, and uninstall instructions. Keep the entire staging folder together when distributing it; it is not a standalone executable.

The repository's existing ignore rules exclude `x64` and `Release` directories, including the staged libraries, so a Git checkout alone is not a complete installer package. Header files copied into `include` and compiler artifacts may appear as untracked files in Git.
