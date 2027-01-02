#!/usr/bin/env bash
set -eu
set -o pipefail

script_dir=$(CDPATH= cd -- "$(dirname "${BASH_SOURCE[0]}")" && pwd)
package_name=$(basename "$script_dir")
case "$package_name" in
	PumaSDK-Installer-linux-x64-v0_3_0) package_os=linux; package_arch=x64 ;;
	PumaSDK-Installer-linux-arm64-v0_3_0) package_os=linux; package_arch=arm64 ;;
	PumaSDK-Installer-osx-x64-v0_3_0) package_os=osx; package_arch=x64 ;;
	PumaSDK-Installer-osx-arm64-v0_3_0) package_os=osx; package_arch=arm64 ;;
	*) printf 'Run this installer from a supported PumaSDK-Installer-linux/osx package.\n' >&2; exit 1 ;;
esac

case "$(uname -s)" in
	Linux) host_os=linux ;;
	Darwin) host_os=osx ;;
	*) printf 'This installer supports Linux and macOS only.\n' >&2; exit 1 ;;
esac
case "$(uname -m)" in
	x86_64|amd64) host_arch=x64 ;;
	aarch64|arm64) host_arch=arm64 ;;
	*) printf 'Unsupported processor architecture: %s\n' "$(uname -m)" >&2; exit 1 ;;
esac
if [ "$package_os" != "$host_os" ] || [ "$package_arch" != "$host_arch" ]; then
	printf 'This package targets %s-%s, but this computer is %s-%s. Use the matching installer package.\n' "$package_os" "$package_arch" "$host_os" "$host_arch" >&2
	exit 1
fi

for item in Puma.dll Puma.deps.json Puma.runtimeconfig.json include/PumaType/String.hpp include/PumaConsole/Console.hpp include/PumaFile/Text.hpp; do
	if [ ! -f "$script_dir/$item" ]; then
		printf 'Missing installer payload: %s\n' "$item" >&2
		exit 1
	fi
done
for library in lib/"$host_os-$host_arch"/Release/libPumaType.a lib/"$host_os-$host_arch"/Release/libPumaConsole.a lib/"$host_os-$host_arch"/Release/libPumaFile.a; do
	if [ ! -f "$script_dir/$library" ]; then
		printf 'Missing matching standard-library archive: %s\n' "$library" >&2
		exit 1
	fi
done

if ! command -v dotnet >/dev/null 2>&1 || ! dotnet --list-runtimes | grep -qE '^Microsoft\.NETCore\.App 10\.'; then
	printf 'The .NET 10 runtime for %s is required. Install it, then run this installer again.\n' "$host_arch" >&2
	exit 1
fi
clangxx=${PUMA_CLANGXX:-clang++}
if ! command -v "$clangxx" >/dev/null 2>&1; then
	printf 'clang++ is required. Install the platform C++ build tools or set PUMA_CLANGXX, then retry.\n' >&2
	exit 1
fi
clangxx=$(command -v "$clangxx")

install_dir=${PUMA_INSTALL_DIR:-"$HOME/.local/share/puma/0.3.0"}
bin_dir=${PUMA_BIN_DIR:-"$HOME/.local/bin"}
if [ -e "$install_dir" ]; then
	printf 'Installation destination already exists: %s. Remove it or set PUMA_INSTALL_DIR to a new directory.\n' "$install_dir" >&2
	exit 1
fi
if [ -e "$bin_dir/puma" ] || [ -L "$bin_dir/puma" ]; then
	printf 'The launcher already exists: %s/puma. Remove it or set PUMA_BIN_DIR to a different directory.\n' "$bin_dir" >&2
	exit 1
fi

stage=$(mktemp -d "${TMPDIR:-/tmp}/puma-install.XXXXXX")
cleanup() { rm -rf -- "$stage"; }
trap cleanup EXIT
mkdir -p "$stage/compiler"
cp "$script_dir/Puma.dll" "$script_dir/Puma.deps.json" "$script_dir/Puma.runtimeconfig.json" "$stage/compiler/"
cp -R "$script_dir/include" "$script_dir/lib" "$stage/"
cat > "$stage/puma" <<'LAUNCHER'
#!/usr/bin/env bash
set -e
launcher=${BASH_SOURCE[0]}
while [ -L "$launcher" ]; do
	launcher_dir=$(CDPATH= cd -- "$(dirname "$launcher")" && pwd)
	link=$(readlink "$launcher")
	case "$link" in /*) launcher=$link ;; *) launcher=$launcher_dir/$link ;; esac
done
install_root=$(CDPATH= cd -- "$(dirname -- "$launcher")" && pwd)
export PUMA_STDLIB_ROOT="$install_root"
export PUMA_TARGET_ARCH=__TARGET_ARCH__
. "$install_root/compiler-path.sh"
exec dotnet "$install_root/compiler/Puma.dll" "$@"
LAUNCHER
sed "s/__TARGET_ARCH__/$host_arch/" "$stage/puma" > "$stage/puma.tmp"
mv "$stage/puma.tmp" "$stage/puma"
chmod +x "$stage/puma"
printf 'export PUMA_CLANGXX=%q\n' "$clangxx" > "$stage/compiler-path.sh"

PUMA_STDLIB_ROOT="$stage" PUMA_TARGET_ARCH="$host_arch" dotnet "$stage/compiler/Puma.dll" --version
cat > "$stage/verify.puma" <<'PROGRAM'
use
	PumaConsole
start
	WriteLn("Puma installer verification")
PROGRAM
PUMA_STDLIB_ROOT="$stage" PUMA_TARGET_ARCH="$host_arch" PUMA_CLANGXX="$clangxx" dotnet "$stage/compiler/Puma.dll" "$stage/verify.puma" -o "$stage/verify"
if ! "$stage/verify" | grep -qF 'Puma installer verification'; then
	printf 'The compiled Puma verification program failed. Check clang++ and the native toolchain.\n' >&2
	exit 1
fi
rm -f "$stage/verify.puma" "$stage/verify.cpp" "$stage/verify.hpp" "$stage/verify"
mkdir -p "$(dirname "$install_dir")" "$bin_dir"
install_dir=$(CDPATH= cd -- "$(dirname "$install_dir")" && pwd)/$(basename "$install_dir")
bin_dir=$(CDPATH= cd -- "$bin_dir" && pwd)
mv "$stage" "$install_dir"
ln -s "$install_dir/puma" "$bin_dir/puma"
printf 'Puma installed and verified at %s.\n' "$install_dir"
case ":$PATH:" in *":$bin_dir:"*) ;; *) printf 'Add %s to PATH, then open a new terminal and run: puma --version\n' "$bin_dir" ;; esac
