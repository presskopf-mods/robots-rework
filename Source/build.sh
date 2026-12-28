#!/usr/bin/env bash
# Build Robots Rework with the .NET SDK, deterministically and without the game (BUILDING.md).
#
#   Source/build.sh            build and move the DLL into 1.7/Assemblies
#   Source/build.sh --verify   build only, and fail unless the DLL in 1.7/Assemblies is byte-identical to the build
#
# Any compiler, analyzer or MSBuild warning fails the build. The DLL is moved into place with an atomic rename, so a running
# game keeps its mapping of the old file. A mod folder that the game is played from (marker file .live-tree) is refused.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd -P)"
die() { echo "build.sh: $*" >&2; exit 1; }
verify=0
case "${1:-}" in "") ;; --verify) verify=1 ;; *) die "unknown argument $1" ;; esac
[[ ! -e "$ROOT/.live-tree" ]] || die "refusing to build in the live mod folder (.live-tree); use a worktree"

export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1 DOTNET_CLI_UI_LANGUAGE=en
# The SDK named in global.json: $DOTNET if set, else dotnet on PATH.
DOTNET="${DOTNET:-$(command -v dotnet || true)}"
[[ -n "$DOTNET" ]] || die "no dotnet found; put it on PATH or set DOTNET"
export DOTNET_ROOT="$(dirname "$(readlink -f "$DOTNET")")"
cd "$ROOT"   # global.json pins the SDK, Mod.slnx names the project; dotnet looks for both here

rm -rf Source/obj Source/bin
log="$(mktemp)"
trap 'rm -f "$log"' EXIT
if ! { "$DOTNET" restore --locked-mode && "$DOTNET" build --no-restore --configuration Release -warnaserror --disable-build-servers; } >"$log" 2>&1; then
  sort -u "$log" >&2
  die "build failed"
fi
OUT=Source/obj/Release/net10.0/RobotsRework.dll   # what the compiler wrote, not the copy under bin
DEST=1.7/Assemblies/RobotsRework.dll
[[ -f "$OUT" ]] || die "the build produced no DLL"

sha() { local h; h="$(sha256sum -- "$1")" || die "no SHA-256 for $1"; printf '%s' "${h%% *}"; }
built="$(sha "$OUT")"
echo "Built RobotsRework.dll: sha256 $built"
if [[ $verify -eq 1 ]]; then
  committed="$(sha "$DEST")"
  [[ "$committed" == "$built" ]] || die "$DEST is $committed, not this build"
  echo "$DEST matches the build"
  exit 0
fi
mkdir -p "$(dirname "$DEST")"
cp -f "$OUT" "$DEST.new"
chmod 0644 "$DEST.new"
mv -fT "$DEST.new" "$DEST"
echo "Installed $DEST"
