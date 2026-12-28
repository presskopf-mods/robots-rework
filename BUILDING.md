# Building Robots Rework

The mod ships one assembly for RimWorld 1.7, `1.7/Assemblies/RobotsRework.dll`. It is built with the .NET SDK; the game does not
have to be installed. The build is deterministic: the same sources, packages and SDK give a byte-identical DLL, independent of the
folder it is built in.

## Requirements

- .NET SDK **10.0.405**, pinned in `global.json` (no roll-forward), on `PATH` or named by the variable `DOTNET`.
- Two NuGet packages that hold only signatures, no code. Versions and checksums are fixed in `Source/packages.lock.json`:
  - [Krafs.Rimworld.Ref](https://www.nuget.org/packages/Krafs.Rimworld.Ref) **1.7.5041**, the version of the game it stands for
  - [Lib.Harmony.Ref](https://www.nuget.org/packages/Lib.Harmony.Ref) **3.0.0-rc.11**
- For the checks: Python 3; three of them also need `lxml` and the game.

## Build

```bash
Source/build.sh            # build and install the DLL into 1.7/Assemblies
Source/build.sh --verify   # build, and fail unless the DLL in 1.7/Assemblies is byte-identical
```

- Any compiler, analyzer or MSBuild warning fails the build. The shared settings and the few analyzer rules that are
  switched off, with their reasons, are in `Source/Directory.Build.props`.
- The script prints the SHA-256 of the DLL.
- `dotnet build --configuration Release` in this folder gives the same DLL in `Source/obj/Release/net10.0/`.
- The package contains only the mod's own DLL, never `0Harmony.dll` or any other assembly. `.oeffentlich-ci.toml` lists its files.
- A folder with the marker file `.live-tree` (a mod folder the game is played from) is refused.

## Checks

```bash
tools/check_all.sh         # verifies the DLL and runs every check below; no game start
```

The source tree holds no DLL: run `Source/build.sh` once before the first check.

The checks that need the game take two paths from the environment. There are no defaults; a missing or wrong path stops the check
with a message.

| Variable | What |
|---|---|
| `RW17_DATA` | The game's `Data` folder. |
| `RW17_DECOMPILE` | A C# decompile of the game's `Assembly-CSharp`, for example made with `ilspycmd -p`. |

| Check | Needs game data | What |
|---|---|---|
| `tools/check_xml.py` | no | every XML file is well-formed |
| `tools/check_contract.py` | no | types, saved keys and defNames that existing saves depend on |
| `tools/check_assets.py` | no | pictures: no metadata, no unused texture, size limits; `--strip` removes metadata |
| `tools/check_defs.py` | yes | every referenced defName, parent and texture exists |
| `tools/check_code_refs.py` | yes | types named in XML, translation keys and textures named in code |
| `tools/check_xml_fields.py` | yes | every XML element matches a field of its C# type |

`REUSE.toml` names authors and licence of every file ([REUSE](https://reuse.software)); `reuse lint` checks that none is missing.
