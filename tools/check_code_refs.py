#!/usr/bin/env python3
"""Robots Rework: class / key / texture / DefOf cross-checker (companion of check_defs.py).

Checks
  1. Every type named in XML (Class= attributes, thingClass, driverClass, giverClass, workerClass, needClass,
     hediffClass, compClass, tabWindowClass, thoughtClass, ...) exists, either in Source/ (namespace AIRobot) or in the
     vanilla 1.7 decompile, and derives from the base type the attribute needs (where known).
  2. Every translation key used in C# (".Translate()" and friends, plus *Key fields and RR_/AIRobot_ literals) exists
     in Languages/English/Keyed (this mod) or in vanilla Core/Biotech Keyed. Prefix literals ("RR_State_" + x)
     must have at least one matching key.
  3. Every def name literal in C# (GetNamed*, "AIRobot_*" / "RPP_*" strings that are not keys) resolves to a def.
  4. Every [DefOf] field of AIRobotDefOf has a def of that type and name in Defs/ (or vanilla).
  5. Every ContentFinder<Texture2D>.Get path resolves to Textures/.

Usage: tools/check_code_refs.py [--decompile DIR] [--vanilla DIR]
  --decompile: C# decompile of the game's Assembly-CSharp, default $RW17_DECOMPILE
  --vanilla:   the game's Data folder, default $RW17_DATA
Exit 1 on any failure or when a folder is missing.
"""
import argparse
import glob
import os
import re
import sys
from collections import defaultdict

from lxml import etree

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))

CLASS_RE = re.compile(r"\b(?:class|struct|interface)\s+(\w+)(?:<[^>{]*>)?\s*(?::\s*([^{]*?))?\s*(?:where\b[^{]*)?\{", re.S)

# element tag -> expected vanilla base type (None = just must exist)
TAG_BASE = {
    "thingClass": "Thing",
    "driverClass": "JobDriver",
    "giverClass": "WorkGiver",
    "needClass": "Need",
    "hediffClass": "Hediff",
    "compClass": "ThingComp",
    "tabWindowClass": "MainTabWindow",
    "thoughtClass": "Thought",
    "workerClass": None,   # PawnColumnWorker / StatWorker / ... depends on the def type
    "columnWorker": "PawnColumnWorker",
    "graphicClass": "Graphic",
    "pawnTableClass": None,
    "inspectorTabs": "InspectTabBase",
    "placeWorkers": "PlaceWorker",
}
DEF_TYPE_BASE = {
    ("PawnColumnDef", "workerClass"): "PawnColumnWorker",
    ("PawnTableDef", "workerClass"): "PawnTable",
    ("ThinkTreeDef", None): "ThinkNode",
    ("WorkGiverDef", "giverClass"): "WorkGiver",
}


def game_folder(value, option, variable, probe):
    """Stops the check when its folder (from the option or the environment variable) is missing; there is no default."""
    if not value:
        sys.exit("%s: set %s or pass %s (see BUILDING.md)" % (os.path.basename(__file__), variable, option))
    if not os.path.exists(os.path.join(value, probe)):
        sys.exit("%s: %s=%s holds no %s" % (os.path.basename(__file__), variable, value, probe))


def read(path):
    with open(path, encoding="utf-8", errors="replace") as f:
        return f.read()


def strip_cs(text):
    text = re.sub(r"/\*.*?\*/", "", text, flags=re.S)
    return re.sub(r"(?<!:)//[^\n]*", "", text)


def build_class_map(roots):
    """name -> (base name or None, source label)."""
    out = {}
    for root, label in roots:
        for p in glob.glob(os.path.join(root, "**", "*.cs"), recursive=True):
            txt = strip_cs(read(p))
            for m in CLASS_RE.finditer(txt):
                name, bases = m.group(1), m.group(2)
                base = None
                if bases:
                    first = bases.split(",")[0].strip()
                    base = re.sub(r"<.*", "", first).split(".")[-1].strip() or None
                prev = out.get(name)
                if prev is not None and prev[1] == label and base is None:
                    continue  # another part of a partial class without a base list
                if prev is None or label == "mod":
                    out[name] = (base, label, bases or "")
    return out


def derives_from(name, target, cmap, seen=None):
    seen = seen or set()
    cur = name
    while cur and cur not in seen:
        if cur == target:
            return True
        seen.add(cur)
        entry = cmap.get(cur)
        if not entry:
            return False
        # interfaces in the list also count
        if target in [b.strip().split(".")[-1] for b in entry[2].split(",")]:
            return True
        cur = entry[0]
    return False


def all_xml(dirs):
    for d in dirs:
        for p in sorted(glob.glob(os.path.join(REPO, d, "**", "*.xml"), recursive=True)):
            yield p


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--decompile", default=os.environ.get("RW17_DECOMPILE"))
    ap.add_argument("--vanilla", default=os.environ.get("RW17_DATA"))
    args = ap.parse_args()
    game_folder(args.decompile, "--decompile", "RW17_DECOMPILE", os.path.join("Verse", "ThingDef.cs"))
    game_folder(args.vanilla, "--vanilla", "RW17_DATA", os.path.join("Core", "Defs"))

    failures = []
    notes = []

    src_root = os.path.join(REPO, "Source")
    cmap = build_class_map([(args.decompile, "vanilla"), (src_root, "mod")])
    mod_types = {n for n, (b, lab, bs) in cmap.items() if lab == "mod"}

    # --- 1. class references in XML ------------------------------------------------------------------
    refs = []  # (file, deftype, tag, class, base)
    for p in all_xml(["Defs", "Patches"]):
        tree = etree.parse(p)
        for el in tree.iter():
            if not isinstance(el.tag, str):
                continue
            cls = el.get("Class")
            deftype = None
            anc = el
            while anc is not None and anc.getparent() is not None and anc.getparent().getparent() is not None:
                anc = anc.getparent()
            if anc is not None and anc.tag != "Defs":
                deftype = anc.tag
            tag = el.tag
            if cls:
                refs.append((os.path.relpath(p, REPO), deftype, "Class@" + tag, cls, None))
            text = (el.text or "").strip()
            if len(el) == 0 and text and tag in TAG_BASE:
                refs.append((os.path.relpath(p, REPO), deftype, tag, text, TAG_BASE[tag]))
            if tag == "li" and len(el) == 0 and text:
                parent = el.getparent().tag if el.getparent() is not None else ""
                if parent in ("inspectorTabs", "placeWorkers"):
                    refs.append((os.path.relpath(p, REPO), deftype, parent, text, TAG_BASE[parent]))
            if len(el) == 0 and re.fullmatch(r"AIRobot\.\w+", text) and tag not in TAG_BASE:
                refs.append((os.path.relpath(p, REPO), deftype, tag, text, None))

    nrefs = 0
    seen_ok = defaultdict(int)
    for f, deftype, tag, cls, base in refs:
        nrefs += 1
        simple = cls.split(".")[-1]
        if cls.startswith("AIRobot."):
            if simple not in mod_types:
                failures.append("%s: %s %s -> type %s not found in Source/" % (f, tag, cls, cls))
                continue
        elif cls.startswith(("Verse.", "RimWorld.")) or "." not in cls:
            # PatchOperation classes etc. live in Verse
            if simple not in cmap:
                failures.append("%s: %s %s -> type not found in the vanilla decompile" % (f, tag, cls))
                continue
        else:
            notes.append("%s: %s %s -> foreign namespace (not checked)" % (f, tag, cls))
            continue
        # base type check
        expected = base
        if tag.startswith("Class@") and deftype in ("ThinkTreeDef",):
            expected = None  # nodes checked below
        if (deftype, tag) in DEF_TYPE_BASE:
            expected = DEF_TYPE_BASE[(deftype, tag)]
        if tag == "Class@li" or tag.startswith("Class@"):
            # context-specific: think tree nodes and comps
            if deftype == "ThinkTreeDef":
                expected = "ThinkNode"
        if expected and not derives_from(simple, expected, cmap):
            failures.append("%s: %s %s does not derive from %s" % (f, tag, cls, expected))
            continue
        seen_ok[tag] += 1
    # comp/ModExtension classes under ThingDef Class@li: check CompProperties_/DefModExtension by name
    for f, deftype, tag, cls, base in refs:
        simple = cls.split(".")[-1]
        if tag == "Class@li" and cls.startswith("AIRobot."):
            if not (derives_from(simple, "DefModExtension", cmap) or derives_from(simple, "ThinkNode", cmap)
                    or derives_from(simple, "StatPart", cmap)
                    or derives_from(simple, "JobGiver_RobotLeaveLord", cmap)):
                failures.append("%s: li Class %s has an unexpected base" % (f, cls))

    # --- def names in the mod -------------------------------------------------------------------------
    mod_defs = defaultdict(set)
    for p in all_xml(["Defs"]):
        tree = etree.parse(p)
        for d in tree.getroot():
            if not isinstance(d.tag, str):
                continue
            dn = d.find("defName")
            if dn is not None and dn.text:
                mod_defs[d.tag].add(dn.text.strip())
    all_mod_def_names = set().union(*mod_defs.values())

    vanilla_names = defaultdict(set)
    for p in glob.glob(os.path.join(args.vanilla, "**", "Defs", "**", "*.xml"), recursive=True):
        try:
            root = etree.parse(p).getroot()
        except Exception:
            continue
        for d in root:
            if isinstance(d.tag, str):
                dn = d.find("defName")
                if dn is not None and dn.text:
                    vanilla_names[d.tag].add(dn.text.strip())
    all_vanilla = set().union(*vanilla_names.values())

    # --- 2. Keyed keys ----------------------------------------------------------------------------------
    mod_keys = {}
    for p in glob.glob(os.path.join(REPO, "Languages", "English", "Keyed", "*.xml")):
        for el in etree.parse(p).getroot():
            if isinstance(el.tag, str):
                if el.tag in mod_keys:
                    failures.append("duplicate Keyed key %s in %s and %s" % (el.tag, mod_keys[el.tag], os.path.basename(p)))
                mod_keys[el.tag] = os.path.basename(p)
    van_keys = set()
    for p in glob.glob(os.path.join(args.vanilla, "*", "Languages", "English", "Keyed", "*.xml")):
        for el in etree.parse(p).getroot():
            if isinstance(el.tag, str):
                van_keys.add(el.tag)
    # keys are also defined in the other languages -> report keys missing from English
    lang_extra = defaultdict(set)
    for p in glob.glob(os.path.join(REPO, "Languages", "*", "Keyed", "*.xml")):
        lang = p.split(os.sep)[-3]
        if lang == "English":
            continue
        for el in etree.parse(p).getroot():
            if isinstance(el.tag, str) and el.tag not in mod_keys:
                lang_extra[lang].add(el.tag)

    used_keys = defaultdict(set)   # key -> files
    prefix_keys = defaultdict(set)
    literal_defs = defaultdict(set)
    texture_refs = []
    lit_re = re.compile(r'"([A-Za-z_][A-Za-z0-9_.]*)"')
    for p in sorted(glob.glob(os.path.join(src_root, "**", "*.cs"), recursive=True)):
        rel = os.path.relpath(p, REPO)
        txt = strip_cs(read(p))
        for m in re.finditer(r'"([A-Za-z_][A-Za-z0-9_]*)"\s*\.\s*(?:Translate|TranslateSimple|TryTranslate|Translate\w*)\s*\(', txt):
            used_keys[m.group(1)].add(rel)
        for m in re.finditer(r'"((?:AIRobot|RR)_[A-Za-z0-9_]*)"', txt):
            k = m.group(1)
            if k.endswith("_"):
                prefix_keys[k].add(rel)
            else:
                # only count as key candidate when it resolves to a key; defs checked below
                used_keys.setdefault(k, set()).add(rel) if (k in mod_keys or k.startswith("RR_")) else literal_defs[k].add(rel)
        for m in re.finditer(r'(?:Key|Label|Desc|Tip)\w*\s*=>?\s*"([A-Za-z_][A-Za-z0-9_]*)"', txt):
            used_keys[m.group(1)].add(rel)
        for m in re.finditer(r'(?:GetNamed|GetNamedSilentFail)\("([^"]+)"\)', txt):
            literal_defs[m.group(1)].add(rel)
        for m in re.finditer(r'ContentFinder<Texture2D>\.Get\("([^"]+)"', txt):
            texture_refs.append((rel, m.group(1)))

    for k, files in sorted(used_keys.items()):
        if k in mod_keys or k in van_keys:
            continue
        if k in all_mod_def_names or k in all_vanilla:
            continue  # it was a def name, not a key
        if re.fullmatch(r"[A-Za-z0-9_]+", k) and not (k.startswith(("RR_", "AIRobot_")) or k[0].isupper()):
            continue
        failures.append("Keyed key '%s' used in %s is not defined in Languages/English/Keyed (nor vanilla)" % (k, ", ".join(sorted(files))))
    for pre, files in sorted(prefix_keys.items()):
        n = sum(1 for k in mod_keys if k.startswith(pre))
        if n == 0:
            failures.append("Key prefix '%s' (%s) matches no Keyed key" % (pre, ", ".join(sorted(files))))
        else:
            notes.append("prefix %s -> %d keys" % (pre, n))

    # --- 3. def name literals -----------------------------------------------------------------------------
    for name, files in sorted(literal_defs.items()):
        if name in all_mod_def_names or name in all_vanilla or name in mod_keys:
            continue
        if name in ("AIRobots",):
            if name in mod_defs.get("PawnTableDef", ()):
                continue
        failures.append("def name literal '%s' (%s) resolves to no def" % (name, ", ".join(sorted(files))))

    # --- 4. DefOf --------------------------------------------------------------------------------------------
    defof = read(os.path.join(src_root, "Defs", "AIRobotDefOf.cs"))
    defof_fields = re.findall(r"public static (\w+) (\w+);", defof)
    for typ, name in defof_fields:
        dtype = typ
        if name not in mod_defs.get(dtype, ()) and name not in vanilla_names.get(dtype, ()):
            failures.append("AIRobotDefOf.%s (%s) has no def" % (name, typ))

    # --- 5. texture literals --------------------------------------------------------------------------------
    for rel, path in texture_refs:
        base = os.path.join(REPO, "Textures", path)
        if not (os.path.exists(base + ".png") or os.path.exists(base + ".jpg")):
            failures.append("%s: texture '%s' not found under Textures/" % (rel, path))

    print("Robots Rework code-reference check")
    print("  XML class references checked: %d (%s)" % (nrefs, ", ".join("%s=%d" % kv for kv in sorted(seen_ok.items()))))
    print("  mod types: %d; mod Keyed keys: %d; C# key literals: %d; prefix keys: %d; def literals: %d; DefOf fields: %d; texture literals: %d"
          % (len(mod_types), len(mod_keys), len(used_keys), len(prefix_keys), len(literal_defs), len(defof_fields), len(texture_refs)))
    for lang, ks in sorted(lang_extra.items()):
        print("  note: %s has %d Keyed keys that English lacks (obsolete, harmless)" % (lang, len(ks)))
    for n in notes:
        print("  note:", n)
    if failures:
        print("\nFAILURES (%d):" % len(failures))
        for x in failures:
            print("  -", x)
        return 1
    print("\nOK: no failures.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
