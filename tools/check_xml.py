#!/usr/bin/env python3
"""Robots Rework: check that every XML file of the mod is well-formed.

Scans LoadFolders.xml and every *.xml in About/, Defs/, Languages/ and Patches/. About/About.xml and LoadFolders.xml must
exist.
Standard library only. Exit code 0 when all files parse, 1 otherwise.
"""
import sys
import xml.etree.ElementTree as ET
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
FOLDERS = ("About", "Defs", "Languages", "Patches")
REQUIRED = ("About/About.xml", "LoadFolders.xml")


def main():
    failures = 0
    for rel in REQUIRED:
        if not (ROOT / rel).is_file():
            failures += 1
            print(f"FAIL required file missing: {rel}")
    count = 0
    for path in sorted([*ROOT.glob("*.xml"), *(p for folder in FOLDERS for p in (ROOT / folder).rglob("*.xml"))]):
        rel = path.relative_to(ROOT)
        count += 1
        try:
            ET.parse(path)
        except ET.ParseError as err:
            failures += 1
            print(f"FAIL {rel}: {err}")
    print(f"{count} XML files checked, {failures} failed")
    return 1 if failures else 0


if __name__ == "__main__":
    sys.exit(main())
