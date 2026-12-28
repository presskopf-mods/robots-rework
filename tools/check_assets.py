#!/usr/bin/env python3
"""Robots Rework: check the pictures that ship with the mod (About/ and Textures/).

  1. Every PNG holds only the chunks a picture needs (IHDR, PLTE, tRNS, IDAT, IEND): no texts, times or profiles.
  2. Every texture is named by a def, a patch or the code; `_north`, `_east`, `_south`, `_west` count for their base name.
     A picture without a direction next to one with `_north` counts as unused.
  3. About/ and Textures/ hold nothing but PNGs, About.xml and the number of the Workshop item, stay under 3 MB together and Preview.png under 1 MiB.

  check_assets.py            check only
  check_assets.py --strip    first remove every other chunk; the compressed picture data is copied byte for byte

Standard library only. Exit code 0 when everything holds, 1 otherwise.
"""
import re
import struct
import sys
import xml.etree.ElementTree as ET
import zlib
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
KEEP = {b"IHDR", b"PLTE", b"tRNS", b"IDAT", b"IEND"}
MAX_TOTAL = 3_000_000
MAX_PREVIEW = 1024 * 1024


def chunks(data):
    """(type, whole chunk) of a PNG; ValueError if the file is damaged or something follows the picture."""
    if data[:8] != b"\x89PNG\r\n\x1a\n":
        raise ValueError("not a PNG")
    pos, kind = 8, None
    while pos < len(data):
        if kind == b"IEND":
            raise ValueError("data after the end of the picture")
        length, kind = struct.unpack(">I4s", data[pos:pos + 8])
        end = pos + 12 + length
        if end > len(data) or zlib.crc32(data[pos + 4:end - 4]) != struct.unpack(">I", data[end - 4:end])[0]:
            raise ValueError("damaged chunk " + kind.decode("latin1"))
        yield kind, data[pos:end]
        pos = end
    if kind != b"IEND":
        raise ValueError("the picture has no end")


def names():
    """Every text of the defs and patches and every string literal of the code."""
    found = set()
    for folder in ("Defs", "Patches"):
        for path in (ROOT / folder).rglob("*.xml"):
            found.update((el.text or "").strip() for el in ET.parse(path).iter())
    for path in (ROOT / "Source").rglob("*.cs"):
        found.update(re.findall(r'"([^"\\\n]+)"', path.read_text(encoding="utf-8-sig")))
    return found


def main():
    strip = sys.argv[1:] == ["--strip"]
    if sys.argv[1:] and not strip:
        sys.exit(__doc__)
    failures, total, count, stripped, named = [], 0, 0, 0, names()
    # RimSort's texture cache (*.dds, ignored by Git) may lie next to the pictures and never ships.
    files = [p for d in ("About", "Textures") for p in sorted((ROOT / d).rglob("*")) if p.is_file() and p.suffix != ".dds"]
    for path in files:
        rel = path.relative_to(ROOT).as_posix()
        if path.suffix != ".png":
            total += path.stat().st_size
            if rel not in ("About/About.xml", "About/PublishedFileId.txt"):
                failures.append(f"{rel}: neither a PNG nor one of the two text files")
            continue
        count += 1
        data = path.read_bytes()
        try:
            parts = list(chunks(data))
        except (ValueError, struct.error) as err:
            failures.append(f"{rel}: {err}")
            continue
        extra = sorted({kind.decode("latin1") for kind, _ in parts if kind not in KEEP})
        if extra and strip:
            data = data[:8] + b"".join(raw for kind, raw in parts if kind in KEEP)
            path.write_bytes(data)
            stripped += 1
        elif extra:
            failures.append(f"{rel}: metadata {', '.join(extra)} (tools/check_assets.py --strip)")
        total += len(data)
        if rel.startswith("Textures/"):
            stem = rel[len("Textures/"):-len(".png")]
            if stem not in named and re.sub(r"_(north|east|south|west)$", "", stem) not in named:
                failures.append(f"{rel}: not used by any def, patch or code")
            elif path.with_name(path.stem + "_north.png").exists():
                failures.append(f"{rel}: never loaded, the game takes the pictures with a direction")
        if rel == "About/Preview.png" and len(data) >= MAX_PREVIEW:
            failures.append(f"{rel}: {len(data)} bytes, the limit is 1 MiB")
    if total >= MAX_TOTAL:
        failures.append(f"About/ and Textures/ hold {total} bytes, the limit is {MAX_TOTAL}")
    for failure in failures:
        print("FAIL " + failure)
    print(f"{count} pictures, {total} bytes with About.xml, {stripped} stripped, {len(failures)} problems")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
