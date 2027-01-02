[CmdletBinding()]
param(
	[string]$InstallDirectory = (Join-Path $env:LOCALAPPDATA 'Puma\0.3.0'),
	[switch]$NoPath,
	[switch]$NoDownload
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version 2

if ($PSScriptRoot -notmatch 'PumaSDK-Installer-win-(x64|arm64)-') {
	throw 'Run this installer from a Windows PumaSDK-Installer-win-x64 or win-arm64 package.'
}
$TargetArchitecture = $Matches[1]
$ToolchainComponent = if ($TargetArchitecture -eq 'arm64') { 'Microsoft.VisualStudio.Component.VC.Tools.ARM64' } else { 'Microsoft.VisualStudio.Component.VC.Tools.x86.x64' }

function Assert-Payload {
	$required = @(
		'Puma.dll', 'Puma.deps.json', 'Puma.runtimeconfig.json',
		'include\PumaType\String.hpp', 'include\PumaType\Character.hpp',
		'include\PumaType\Object.hpp', 'include\PumaConsole\Console.hpp',
		'include\PumaFile\Text.hpp', 'include\PumaFile\Directory.hpp',
		("lib\win-$TargetArchitecture\Release\PumaType.lib"), ("lib\win-$TargetArchitecture\Release\PumaConsole.lib"),
		("lib\win-$TargetArchitecture\Release\PumaFile.lib")
	)
	if ($TargetArchitecture -eq 'x64') { $required += 'Puma.exe' }
	foreach ($item in $required) {
		if (-not (Test-Path -LiteralPath (Join-Path $PSScriptRoot $item) -PathType Leaf)) {
			throw "Missing installer payload: $item. Copy the Release compiler and complete standard library into the staging folder."
		}
	}
}

function Test-DotNetRuntime {
	$dotnet = Join-Path $env:ProgramFiles 'dotnet\dotnet.exe'
	if (-not (Test-Path -LiteralPath $dotnet -PathType Leaf)) { return $false }
	$runtimes = & $dotnet --list-runtimes
	return ($LASTEXITCODE -eq 0 -and @($runtimes | Where-Object { $_ -match '^Microsoft\.NETCore\.App 10\.' }).Count -gt 0)
}

function Get-VisualStudio {
	$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
	if (-not (Test-Path -LiteralPath $vswhere -PathType Leaf)) { return $null }
	$paths = @(& $vswhere -latest -products '*' -requires $ToolchainComponent -property installationPath)
	if ($LASTEXITCODE -ne 0) { throw 'Visual Studio toolchain discovery failed.' }
	if ($paths.Count -eq 0) { return $null }
	$devcmd = Join-Path $paths[0] 'Common7\Tools\VsDevCmd.bat'
	if (Test-Path -LiteralPath $devcmd -PathType Leaf) { return $devcmd }
	return $null
}

function Get-Clang([string]$DevCmd) {
	$candidates = @()
	if ($env:PUMA_CLANGXX) { $candidates += $env:PUMA_CLANGXX }
	$candidates += (Join-Path $env:ProgramFiles 'LLVM\bin\clang++.exe')
	$command = Get-Command 'clang++.exe' -ErrorAction SilentlyContinue
	if ($command) { $candidates += $command.Source }
	if ($DevCmd) {
		$instance = Split-Path (Split-Path (Split-Path $DevCmd))
		$candidates += (Join-Path $instance ("VC\Tools\Llvm\$TargetArchitecture\bin\clang++.exe"))
		$candidates += (Join-Path $instance 'VC\Tools\Llvm\bin\clang++.exe')
	}
	foreach ($path in $candidates) {
		if (Test-Path -LiteralPath $path -PathType Leaf) { return (Resolve-Path -LiteralPath $path).Path }
	}
	return $null
}

function Test-WindowsSdk {
	$roots = Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots' -Name KitsRoot10 -ErrorAction SilentlyContinue
	if (-not $roots) { return $false }
	$include = Join-Path $roots.KitsRoot10 'Include'
	if (-not (Test-Path -LiteralPath $include -PathType Container)) { return $false }
	foreach ($version in Get-ChildItem -LiteralPath $include -Directory) {
		$lib = Join-Path $roots.KitsRoot10 ("Lib\" + $version.Name)
		if ((Test-Path -LiteralPath (Join-Path $version.FullName 'um\Windows.h') -PathType Leaf) -and
			(Test-Path -LiteralPath (Join-Path $version.FullName 'ucrt\stdio.h') -PathType Leaf) -and
			(Test-Path -LiteralPath (Join-Path $lib "um\$TargetArchitecture\kernel32.lib") -PathType Leaf) -and
			(Test-Path -LiteralPath (Join-Path $lib "ucrt\$TargetArchitecture\ucrt.lib") -PathType Leaf)) { return $true }
	}
	return $false
}

function Install-Package([string]$Id, [string]$Override = '') {
	if ($NoDownload) { throw "Missing prerequisite $Id; downloads are disabled." }
	$winget = Get-Command 'winget.exe' -ErrorAction SilentlyContinue
	if (-not $winget) { throw 'Windows Package Manager (winget) is required to install missing prerequisites. Install App Installer, then retry.' }
	Write-Host "Missing prerequisite: $Id. This will download and install software from the winget source and accept its package and source agreements."
	if ((Read-Host 'Continue? [y/N]') -notmatch '^(y|yes)$') { throw "Installation of $Id was cancelled." }
	$arguments = @('install', '--id', $Id, '--exact', '--source', 'winget', '--architecture', $TargetArchitecture, '--silent', '--accept-package-agreements', '--accept-source-agreements', '--disable-interactivity')
	if ($Override) { $arguments += @('--override', $Override) }
	& $winget.Source @arguments
	if ($LASTEXITCODE -ne 0) { throw "Installation of $Id failed with exit code $LASTEXITCODE. Check the installer output; a reboot may be required." }
}

function Install-BuildTools([string]$ExistingDevCmd, [bool]$NeedsSdk) {
	if ($NoDownload) { throw "MSVC $TargetArchitecture tools or Windows SDK are missing; downloads are disabled." }
	$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
	$instance = $null
	if ($ExistingDevCmd) {
		$instance = Split-Path (Split-Path (Split-Path $ExistingDevCmd))
	} elseif (Test-Path -LiteralPath $vswhere -PathType Leaf) {
		$instances = @(& $vswhere -latest -products Microsoft.VisualStudio.Product.BuildTools -version '[17.0,18.0)' -property installationPath)
		if ($LASTEXITCODE -ne 0) { throw 'Visual Studio Build Tools discovery failed.' }
		if ($instances.Count -gt 0) { $instance = $instances[0] }
	}
	if ($instance) {
		$setup = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\setup.exe'
		if (-not (Test-Path -LiteralPath $setup -PathType Leaf)) { throw 'Visual Studio setup.exe was not found; repair the Visual Studio Installer and retry.' }
		Write-Host "Visual Studio at $instance needs additional components. Setup will download and install them and may request administrator permission."
		if ((Read-Host 'Continue? [y/N]') -notmatch '^(y|yes)$') { throw 'Visual Studio component installation was cancelled.' }
		$arguments = @('modify', '--installPath', ('"' + $instance + '"'), '--passive', '--wait', '--norestart')
		if (-not $ExistingDevCmd) { $arguments += @('--add', $ToolchainComponent) }
		if ($NeedsSdk) { $arguments += @('--add', 'Microsoft.VisualStudio.Component.Windows11SDK.26100') }
		$result = Start-Process -FilePath $setup -ArgumentList $arguments -Verb RunAs -Wait -PassThru
		if ($result.ExitCode -ne 0) { throw "Visual Studio component installation returned $($result.ExitCode). Check setup output; a reboot may be required." }
	} else {
		$options = "--passive --wait --norestart --add Microsoft.VisualStudio.Workload.VCTools --add $ToolchainComponent"
		if ($NeedsSdk) { $options += ' --add Microsoft.VisualStudio.Component.Windows11SDK.26100' }
		Install-Package 'Microsoft.VisualStudio.2022.BuildTools' $options
	}
}

function Assert-SafeCommandPath([string]$Path) {
	if ($Path -match '["%!\r\n]') { throw "Unsupported character in toolchain path: $Path" }
}

try {
	$nativeArchitecture = [Runtime.InteropServices.RuntimeInformation]::OSArchitecture.ToString().ToLowerInvariant()
	if ($nativeArchitecture -ne $TargetArchitecture) {
		throw "This package targets Windows $TargetArchitecture but the operating system is $nativeArchitecture. Use the matching installer package."
	}
	Assert-Payload
	$destination = [IO.Path]::GetFullPath($InstallDirectory)
	if (Test-Path -LiteralPath $destination) { throw "Installation destination already exists: $destination. Choose a new directory; existing files will not be overwritten." }

	if (-not (Test-DotNetRuntime)) { Install-Package 'Microsoft.DotNet.Runtime.10' }
	if (-not (Test-DotNetRuntime)) { throw ".NET 10 $TargetArchitecture runtime was not detected after installation." }
	if ($TargetArchitecture -eq 'x64') {
		& (Join-Path $PSScriptRoot 'Puma.exe') --version
	} else {
		& (Join-Path $env:ProgramFiles 'dotnet\dotnet.exe') (Join-Path $PSScriptRoot 'Puma.dll') --version
	}
	if ($LASTEXITCODE -ne 0) { throw 'The staged compiler could not run with the installed .NET runtime.' }

	$devcmd = Get-VisualStudio
	$hasSdk = Test-WindowsSdk
	if (-not $devcmd -or -not $hasSdk) {
		Install-BuildTools $devcmd (-not $hasSdk)
		$devcmd = Get-VisualStudio
		$hasSdk = Test-WindowsSdk
	}
	if (-not $devcmd -or -not $hasSdk) { throw "Visual Studio $TargetArchitecture C++ build tools or a complete Windows SDK were not found. Repair them, then retry." }

	$clang = Get-Clang $devcmd
	if (-not $clang) {
		Install-Package 'LLVM.LLVM'
		$clang = Get-Clang $devcmd
	}
	if (-not $clang) { throw 'clang++ was not found after installation. Restart and retry, or set PUMA_CLANGXX to its full path.' }
	Assert-SafeCommandPath $devcmd
	Assert-SafeCommandPath $clang

	New-Item -ItemType Directory -Path $destination -ErrorAction Stop | Out-Null
	$compilerDirectory = Join-Path $destination 'compiler'
	New-Item -ItemType Directory -Path $compilerDirectory -ErrorAction Stop | Out-Null
	$compilerFiles = @('Puma.dll', 'Puma.deps.json', 'Puma.runtimeconfig.json')
	if ($TargetArchitecture -eq 'x64') { $compilerFiles += 'Puma.exe' }
	foreach ($item in $compilerFiles) {
		Copy-Item -LiteralPath (Join-Path $PSScriptRoot $item) -Destination $compilerDirectory -ErrorAction Stop
	}
	Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'include') -Destination $destination -Recurse -ErrorAction Stop
	Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'lib') -Destination $destination -Recurse -ErrorAction Stop
	$launcher = @(
		'@echo off',
		'setlocal',
		'set "PUMA_STDLIB_ROOT=%~dp0"',
		('set "PUMA_TARGET_ARCH=' + $TargetArchitecture + '"'),
		'set "PATH=%ProgramFiles(x86)%\Microsoft Visual Studio\Installer;%PATH%"',
		('set "PUMA_CLANGXX=' + $clang + '"'),
		('call "' + $devcmd + '" -no_logo -arch=' + $TargetArchitecture + ' -host_arch=' + $nativeArchitecture + ' >nul'),
		'if errorlevel 1 exit /b %errorlevel%',
		(if ($TargetArchitecture -eq 'x64') { '"%~dp0compiler\Puma.exe" %*' } else { '"%ProgramFiles%\dotnet\dotnet.exe" "%~dp0compiler\Puma.dll" %*' }),
		'exit /b %errorlevel%'
	)
	[IO.File]::WriteAllLines((Join-Path $destination 'puma.cmd'), $launcher, [Text.Encoding]::Default)

	$probe = Join-Path ([IO.Path]::GetTempPath()) ('PumaInstall-' + [Guid]::NewGuid().ToString('N'))
	New-Item -ItemType Directory -Path $probe | Out-Null
	try {
		$source = Join-Path $probe 'verify.puma'
		$program = @'
use
	PumaFile.Text
start
	path = "puma-verify.txt" vstr
	file = PumaFile.Text()
	message = "Puma installer verification"
	if file.Open(path, PumaFile.Text.OpenMode.WRITE_NEW)
		file.WriteLn(message)
		file.Close()
	WriteLn(message)
'@
		[IO.File]::WriteAllText($source, $program + "`n")
		$exe = Join-Path $probe 'verify.exe'
		Push-Location -LiteralPath $probe
		try {
			& (Join-Path $destination 'puma.cmd') $source '-o' $exe
			if ($LASTEXITCODE -ne 0 -or -not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw 'Installed compiler could not compile and link the verification program. Check clang++, MSVC, Windows SDK, and library compatibility.' }
			$output = & $exe
			if ($LASTEXITCODE -ne 0 -or $output -notcontains 'Puma installer verification') { throw 'The compiled verification program failed.' }
			if (-not (Test-Path -LiteralPath 'puma-verify.txt' -PathType Leaf) -or (Get-Content -LiteralPath 'puma-verify.txt' -Raw).Trim() -ne 'Puma installer verification') { throw 'Standard-library file verification failed.' }
		}
		finally { Pop-Location }
	}
	finally {
		foreach ($name in @('verify.puma', 'verify.cpp', 'verify.hpp', 'verify.exe', 'verify.obj', 'verify.pdb', 'verify.ilk', 'puma-verify.txt')) {
			$file = Join-Path $probe $name
			if (Test-Path -LiteralPath $file -PathType Leaf) { Remove-Item -LiteralPath $file -Force }
		}
		if (@(Get-ChildItem -LiteralPath $probe -Force).Count -eq 0) { Remove-Item -LiteralPath $probe }
	}

	if (-not $NoPath) {
		$key = [Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('Environment', $true)
		if (-not $key) { throw 'Cannot open the user environment registry key to update PATH.' }
		try {
			$userPath = [string]$key.GetValue('Path', '', [Microsoft.Win32.RegistryValueOptions]::DoNotExpandEnvironmentNames)
			$parts = @($userPath -split ';' | Where-Object { $_ })
			if ($parts -notcontains $destination) {
				$newPath = (@($destination) + $parts) -join ';'
				$key.SetValue('Path', $newPath, [Microsoft.Win32.RegistryValueKind]::ExpandString)
			}
		}
		finally { $key.Dispose() }
	}
	Write-Host "Puma installed and verified at $destination."
	if (-not $NoPath) { Write-Host 'Open a new command prompt and run puma --version. If another Puma installation is found first, run the installed puma.cmd by its full path.' }
}
catch {
	Write-Error $_
	exit 1
}
