#!/usr/bin/env python3
"""Robots Rework: XML field checker.

RimWorld's DirectXmlToObject logs "XML error: <x> doesn't correspond to any field in type Y" for every XML element that
names no field of its target type. This script walks every Def in Defs/ the way the loader does (def class from the
tag or Class= attribute, inherited through ParentName; nested element types from the declared field types; <li> items
from the list's generic argument or a Class= attribute) and reports elements that match no field of the C# type
(this mod's Source/ or the vanilla decompile). It is an approximation (properties with setters, LoadAlias and custom
Loader methods are not modelled; those are listed as "unknown type" and skipped), but every hit is worth reading.

Usage: tools/check_xml_fields.py [--decompile DIR] [--vanilla DIR] [--verbose]
  --decompile: C# decompile of the game's Assembly-CSharp, default $RW17_DECOMPILE
  --vanilla:   the game's Data folder, default $RW17_DATA
Exit 1 when something is reported or a folder is missing.
"""
import argparse
import glob
import os
import re
import sys
from collections import defaultdict

from lxml import etree

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))

PRIMS = {"int", "float", "bool", "string", "double", "long", "short", "byte", "uint", "ushort", "Type", "IntRange", "FloatRange",
         "IntVec2", "IntVec3", "Vector2", "Vector3", "Color", "ColorInt", "CurvePoint", "SimpleCurve", "FloatRange", "QualityRange",
         "Rot4", "Rot4?", "TaggedString", "NamedArgument", "LayerHeight", "Texture2D", "Material", "Graphic", "Type", "IntRange?"}
SKIP_TYPES = {"object", "XmlNode", "Dictionary", "HashSet", "Action", "Func"}


def game_folder(value, option, variable, probe):
    """Stops the check when its folder (from the option or the environment variable) is missing; there is no default."""
    if not value:
        sys.exit("%s: set %s or pass %s (see BUILDING.md)" % (os.path.basename(__file__), variable, option))
    if not os.path.exists(os.path.join(value, probe)):
        sys.exit("%s: %s=%s holds no %s" % (os.path.basename(__file__), variable, value, probe))


def read(p):
    with open(p, encoding="utf-8", errors="replace") as f:
        return f.read()


def strip_cs(t):
    t = re.sub(r"/\*.*?\*/", "", t, flags=re.S)
    t = re.sub(r"(?<!:)//[^\n]*", "", t)
    return re.sub(r'"(?:\\.|[^"\\])*"', '""', t)



def parse_classes(root, out):
    for p in glob.glob(os.path.join(root, "**", "*.cs"), recursive=True):
        t = strip_cs(read(p))
        i = 0
        n = len(t)
        stack = []  # (name, bodyDepth)
        depth = 0
        # tokenise at brace level
        pos = 0
        for m in re.finditer(r"[{};]", t):
            ch = m.group()
            chunk = t[pos:m.start()]
            pos = m.end()
            if ch == "{":
                cm = re.search(r"\b(?:class|struct)\s+(\w+)(?:<[^>]*>)?\s*(?::\s*([^{]*?))?\s*(?:where\b[^{]*)?$", chunk.strip(), re.S)
                depth += 1
                if cm:
                    name = cm.group(1)
                    base = None
                    if cm.group(2):
                        b = cm.group(2).split(",")[0].strip()
                        base = re.sub(r"<.*", "", b).split(".")[-1]
                    entry = out.setdefault(name, {"base": None, "fields": {}, "interfaces": ""})
                    if base:
                        entry["base"] = base
                    if cm.group(2):
                        entry["interfaces"] += cm.group(2)
                    stack.append((name, depth))
                else:
                    stack.append((None, depth))
            elif ch == "}":
                if stack:
                    stack.pop()
                depth -= 1
            else:  # ';'
                if stack and stack[-1][0] and stack[-1][1] == depth:
                    s = chunk.strip()
                    s = re.sub(r"\[[^\]]*\]", "", s).strip()
                    fm = re.match(r"^(?:(?:public|private|protected|internal|static|readonly|new|const|volatile)\s+)*"
                                  r"([A-Za-z_][\w.<>,\[\]? ]*?)\s+(\w+)\s*(?:=.*)?$", s, re.S)
                    if fm and "(" not in s.split("=")[0] and not s.startswith(("return", "using", "namespace", "throw", "break", "continue")):
                        if not re.search(r"\bstatic\b", s.split("=")[0]) or "const" in s:
                            if not re.search(r"\b(const|static)\b", s.split("=")[0]):
                                out[stack[-1][0]]["fields"][fm.group(2)] = fm.group(1).strip()
    return out


def chain_fields(cmap, name):
    seen = set()
    fields = {}
    cur = name
    while cur and cur not in seen and cur in cmap:
        seen.add(cur)
        for k, v in cmap[cur]["fields"].items():
            fields.setdefault(k, v)
        cur = cmap[cur]["base"]
    return fields, (cur is None or cur in seen or cur in cmap)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--decompile", default=os.environ.get("RW17_DECOMPILE"))
    ap.add_argument("--vanilla", default=os.environ.get("RW17_DATA"))
    ap.add_argument("--verbose", action="store_true")
    args = ap.parse_args()
    game_folder(args.decompile, "--decompile", "RW17_DECOMPILE", os.path.join("Verse", "ThingDef.cs"))
    game_folder(args.vanilla, "--vanilla", "RW17_DATA", os.path.join("Core", "Defs"))

    cmap = {}
    parse_classes(args.decompile, cmap)
    parse_classes(os.path.join(REPO, "Source"), cmap)
    # a few vanilla field names are inherited from Def
    problems = []
    skipped = defaultdict(int)
    checked = 0

    parser = etree.XMLParser(remove_comments=True)
    defs_by_name = {}
    all_defs = []
    for p in sorted(glob.glob(os.path.join(REPO, "Defs", "**", "*.xml"), recursive=True)):
        root = etree.parse(p, parser).getroot()
        for el in root:
            if isinstance(el.tag, str):
                all_defs.append((os.path.relpath(p, REPO), el))
                if el.get("Name"):
                    defs_by_name[(el.tag, el.get("Name"))] = el

    # defNames by def type: this mod + vanilla Data (all DLCs; MayRequire-gated references are skipped below)
    names_by_type = defaultdict(set)
    for _, d in all_defs:
        dn = d.findtext("defName")
        if dn:
            names_by_type[d.tag].add(dn.strip())
    for vp in glob.glob(os.path.join(args.vanilla, "*", "Defs", "**", "*.xml"), recursive=True):
        try:
            vroot = etree.parse(vp, parser).getroot()
        except Exception:
            continue
        for d in vroot:
            if isinstance(d.tag, str):
                dn = d.findtext("defName")
                if dn:
                    names_by_type[d.tag].add(dn.strip())

    def is_a(sub, sup):
        seen = set()
        cur = sub
        while cur and cur not in seen:
            if cur == sup:
                return True
            seen.add(cur)
            cur = cmap.get(cur, {}).get("base")
        return False

    def check_def_ref(text, ftype, where, el):
        """text must name a def of (a subtype of) ftype; skipped under MayRequire."""
        nonlocal def_refs
        anc = el
        while anc is not None:
            if anc.get("MayRequire") or anc.get("MayRequireAnyOf"):
                return
            anc = anc.getparent()
        if ftype not in cmap or not is_a(ftype, "Def"):
            return
        def_refs += 1
        for typ, names in names_by_type.items():
            if text in names and is_a(typ, ftype):
                return
        problems.append("%s: <%s>%s</%s> is no %s" % (where, el.tag, text, el.tag, ftype))

    def_refs = 0

    def def_class(el):
        cur = el
        for _ in range(12):
            if cur.get("Class"):
                return cur.get("Class").split(".")[-1]
            pn = cur.get("ParentName")
            if not pn:
                break
            nxt = defs_by_name.get((cur.tag, pn))
            if nxt is None:
                break
            cur = nxt
        return el.tag

    def generic_arg(typ):
        m = re.match(r"(?:List|IList|HashSet)<\s*([\w.]+)\s*>", typ)
        return m.group(1).split(".")[-1] if m else None

    def walk(el, typ, where):
        nonlocal checked
        if typ not in cmap:
            skipped[typ] += 1
            return
        fields, complete = chain_fields(cmap, typ)
        if not complete:
            skipped[typ + "(chain)"] += 1
            return
        for ch in el:
            if not isinstance(ch.tag, str):
                continue
            checked += 1
            name = ch.tag
            if name == "li":
                continue
            if name not in fields:
                problems.append("%s: <%s> is no field of %s" % (where, name, typ))
                continue
            ftyp = fields[name]
            gen = generic_arg(ftyp)
            if not gen and not len(ch) and (ch.text or "").strip():
                check_def_ref((ch.text or "").strip(), re.sub(r"\?$", "", ftyp).split(".")[-1], where, ch)
            if gen:
                for li in ch:
                    if not isinstance(li.tag, str) or li.tag != "li":
                        continue
                    if not len(li) and not li.get("Class") and (li.text or "").strip():
                        check_def_ref(li.text.strip(), gen, where + "/" + name, li)
                    ity = li.get("Class").split(".")[-1] if li.get("Class") else gen
                    if len(li) and ity in cmap:
                        walk(li, ity, where + "/" + name + "/li")
                continue
            ft = re.sub(r"\?$", "", ftyp).split(".")[-1]
            if ft in PRIMS or ft in SKIP_TYPES or not len(ch):
                continue
            if ch.get("Class"):
                ft = ch.get("Class").split(".")[-1]
            if ft in cmap and len(ch):
                walk(ch, ft, where + "/" + name)

    for rel, el in all_defs:
        typ = def_class(el)
        walk(el, typ, "%s [%s %s]" % (rel, el.tag, el.findtext("defName") or el.get("Name") or "?"))

    print("Robots Rework XML field check: %d elements checked against %d known types; %d typed def references resolved" % (checked, len(cmap), def_refs))
    if not checked:
        problems.append("no element was checked: is the decompile complete?")
    if args.verbose and skipped:
        print("  skipped types: " + ", ".join("%s x%d" % kv for kv in sorted(skipped.items())))
    uniq = sorted(set(problems))
    if uniq:
        print("\nREPORTED (%d):" % len(uniq))
        for x in uniq:
            print("  -", x)
        return 1
    print("OK: no unknown fields.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
