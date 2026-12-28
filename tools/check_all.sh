#!/usr/bin/env bash
# Robots Rework: check that the DLL matches its sources and run every static check (no game start). Exit code != 0 when any check fails.
#   tools/check_all.sh [--save PATH]     --save: also scan a save file for AIRobot classes and defNames
# Needs RW17_DATA (the game's Data folder) and RW17_DECOMPILE (C# decompile of Assembly-CSharp); see BUILDING.md.
# The CI runs only the parts without game data: check_xml.py, check_contract.py, check_assets.py, shell and Python syntax.
set -uo pipefail
HERE="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
ROOT="$(cd "$HERE/.." && pwd)"
SAVE_ARGS=()
if [[ "${1:-}" == "--save" && -n "${2:-}" ]]; then SAVE_ARGS=(--save "$2"); fi
rc=0
step() { echo; echo "== $1"; shift; "$@" || rc=1; }

step "build (zero warnings) and DLL check" "$ROOT/Source/build.sh" --verify
step "XML well-formed" python3 -I "$HERE/check_xml.py"
step "defName references" python3 -I "$HERE/check_defs.py"
step "class / key / texture references" python3 -I "$HERE/check_code_refs.py"
step "pictures: metadata, use, size" python3 -I "$HERE/check_assets.py"
step "XML fields and typed def references" python3 -I "$HERE/check_xml_fields.py"
step "save contract" python3 -I "$HERE/check_contract.py" "${SAVE_ARGS[@]}"
echo
[[ $rc -eq 0 ]] && echo "ALL CHECKS PASSED" || echo "SOME CHECKS FAILED"
exit $rc
