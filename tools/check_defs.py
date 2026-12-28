#!/usr/bin/env python3
"""Robots Rework: def reference checker.

Lists every defName reference found in this mod's Defs/ and Patches/ and confirms that it exists
  - in this mod's Defs,
  - in vanilla Data (Core + hard dependencies; a DLC counts only when the reference, or one of its XML
    ancestors, carries a matching MayRequire / MayRequireAnyOf attribute),
  - or only inside a gated patch (PatchOperationFindMod / a PatchOperationConditional on another mod's def).

It also checks ParentName resolution, duplicate defNames, texture paths and that a few critical
inheritance results hold (mech work type lists, research gating, no bench for the generated station recipes).

Usage:  tools/check_defs.py [--verbose] [--vanilla DIR]     DIR = the game's Data folder, default $RW17_DATA
Exit code 1 when anything is unresolved or the folder is missing.
"""
import argparse
import os
import re
import sys
from collections import defaultdict

from lxml import etree

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
DLC_PACKAGE = {
    "Core": "Ludeon.RimWorld",
    "Royalty": "Ludeon.RimWorld.Royalty",
    "Ideology": "Ludeon.RimWorld.Ideology",
    "Biotech": "Ludeon.RimWorld.Biotech",
    "Anomaly": "Ludeon.RimWorld.Anomaly",
    "Odyssey": "Ludeon.RimWorld.Odyssey",
}
# hard dependencies of the mod (About.xml): always allowed without MayRequire
HARD_DEPS = {"Core", "Biotech"}

# Defs that this mod expects other slices to provide (reported as "pending", not as unresolved,
# when the providing file does not exist yet).
EXTERNAL_SLICE = {
    ("ThinkTreeDef", "X2_AIRobot"): "jobs slice (Defs/ThinkTreeDefs)",
    ("ThinkTreeDef", "X2_AIRobotConstant"): "jobs slice (Defs/ThinkTreeDefs)",
}

# ------------------------------------------------------------------------------------------------
# reference rules
# leaf element tag -> def type (the element's text is a defName)
TAG_RULES = {
    "race": "ThingDef",  # only inside PawnKindDef (see owner check below)
    "workType": "WorkTypeDef",
    "workTypeDef": "WorkTypeDef",
    "skillDef": "SkillDef",
    "workSkill": "SkillDef",
    "workSpeedStat": "StatDef",
    "tab": "ResearchTabDef",
    "minifiedDef": "ThingDef",
    "spawnThingDef": "ThingDef",
    "destroyedDef": "ThingDef",
    "unfinishedThingDef": "ThingDef",
    "filthLeaving": "ThingDef",
    "requiredResearchBuilding": "ThingDef",
    "researchPrerequisite": "ResearchProjectDef",
    "body": "BodyDef",
    "thinkTreeMain": "ThinkTreeDef",
    "thinkTreeConstant": "ThinkTreeDef",
    "renderTree": "PawnRenderTreeDef",
    "fleshType": "FleshTypeDef",
    "thingDef": "ThingDef",
    "soundWorking": "SoundDef",
    "soundInteract": "SoundDef",
    "soundDrop": "SoundDef",
    "soundImpactDefault": "SoundDef",
    "soundMeleeHitPawn": "SoundDef",
    "soundMeleeHitBuilding": "SoundDef",
    "soundMeleeMiss": "SoundDef",
    "effectWorking": "EffecterDef",
    "repairEffect": "EffecterDef",
    "constructEffect": "EffecterDef",
    "terrainAffordanceNeeded": "TerrainAffordanceDef",
    "spawnedConceptLearnOpportunity": "ConceptDef",
    "linkedBodyPartsGroup": "BodyPartGroupDef",
    "designationCategory": "DesignationCategoryDef",
    "techLevel": None,  # enum
    "needClass": None,
}
# (parent tag) -> def type for <li> children
LI_RULES = {
    "thingCategories": "ThingCategoryDef",
    "categories": "ThingCategoryDef",
    "recipeUsers": "ThingDef",
    "researchPrerequisites": "ResearchProjectDef",
    "prerequisites": "ResearchProjectDef",
    "requiredResearchFacilities": "ThingDef",
    "thingDefs": "ThingDef",
    "mechEnabledWorkTypes": "WorkTypeDef",
    "capacities": "ToolCapacityDef",
    "groups": "BodyPartGroupDef",
    "tags": None,  # body part tags (BodyPartTagDef) or trade tags: checked by owner below
    "enablesNeeds": "NeedDef",
    "disablesNeeds": "NeedDef",
    "allow": "WorkGiverDef",
    "fixedBillGiverDefs": "ThingDef",
    "linkableFacilities": "ThingDef",
    "placeWorkers": None,
    "inspectorTabs": None,
    "specialProducts": None,
    "mods": None,
    "backstoryCategories": None,  # plain category strings
    "weaponTags": None,
    "apparelTags": None,
    "tradeTags": None,
    "points": None,
    "operations": None,
}
# children of these containers are named after the def: <Steel>5</Steel>
NAMED_CHILD_RULES = {
    "statBases": "StatDef",
    "statOffsets": "StatDef",
    "skillRequirements": "SkillDef",
    "mechWorkTypePriorities": "WorkTypeDef",
    "costList": "ThingDef",
    "butcherProducts": "ThingDef",
    "smeltProducts": "ThingDef",
    "products": "ThingDef",
    "robotRepairCosts": "ThingDef",
}
# element texts that are never def references
NOT_DEF_TAGS = {"defName", "label", "description", "labelShort", "generalTitle", "generalDescription",
                "customLabel", "reportString", "jobString", "verb", "gerund", "pawnLabel", "gerundLabel",
                "texPath", "uiIconPath", "graphicClass", "shaderType", "thingClass", "category", "altitudeLayer",
                "passability", "drawerType", "tickerType", "stackLimit", "selectable", "rotatable", "giverClass",
                "driverClass", "compClass", "hediffClass", "thoughtClass", "tradeTag", "price", "height", "depth",
                "intelligence", "foodType", "nameCategory", "passion", "commonality", "secondaryGraphicPath",
                "resourceReadoutPriority", "tradeability", "hasTooltip", "fillPercent", "pathCost", "size",
                "tag", "li"}


class Ref:
    __slots__ = ("where", "dtype", "name", "mayrequire")

    def __init__(self, where, dtype, name, mayrequire):
        self.where = where
        self.dtype = dtype
        self.name = name
        self.mayrequire = mayrequire


def game_folder(value, option, variable, probe):
    """Stops the check when its folder (from the option or the environment variable) is missing; there is no default."""
    if not value:
        sys.exit("%s: set %s or pass %s (see BUILDING.md)" % (os.path.basename(__file__), variable, option))
    if not os.path.exists(os.path.join(value, probe)):
        sys.exit("%s: %s=%s holds no %s" % (os.path.basename(__file__), variable, value, probe))


def mayrequire_of(el):
    """Package ids from MayRequire / MayRequireAnyOf on el or any ancestor (lower-cased)."""
    out = set()
    while el is not None:
        for attr in ("MayRequire", "MayRequireAnyOf"):
            v = el.get(attr)
            if v:
                for p in v.split(","):
                    out.add(p.strip().lower())
        el = el.getparent()
    return out


def rel(path):
    return os.path.relpath(path, REPO)


# ------------------------------------------------------------------------------------------------
def load_defs(root_dir, source_label):
    """Return (defs, names, files). defs: {(type, defName): (source, file, mayrequire)}; names: {(type, Name): file}."""
    defs = {}
    names = {}
    dup = []
    for dirpath, _, files in os.walk(root_dir):
        for fn in sorted(files):
            if not fn.endswith(".xml"):
                continue
            path = os.path.join(dirpath, fn)
            try:
                tree = etree.parse(path)
            except etree.XMLSyntaxError as e:
                print("XML ERROR %s: %s" % (rel(path) if path.startswith(REPO) else path, e))
                continue
            r = tree.getroot()
            if r.tag != "Defs":
                continue
            for el in r:
                if not isinstance(el.tag, str):
                    continue
                dn = el.find("defName")
                if dn is not None and dn.text:
                    key = (el.tag, dn.text.strip())
                    if key in defs and source_label == "mod":
                        dup.append((key, defs[key][1], path))
                    defs[key] = (source_label, path, mayrequire_of(el))
                nm = el.get("Name")
                if nm:
                    names[(el.tag, nm)] = path
    return defs, names, dup


def load_vanilla(vroot):
    defs = {}
    names = {}
    for dlc in DLC_PACKAGE:
        d = os.path.join(vroot, dlc, "Defs")
        if not os.path.isdir(d):
            continue
        dd, nn, _ = load_defs(d, dlc)
        for k, v in dd.items():
            defs.setdefault(k, []).append(v)
        for k, v in nn.items():
            names.setdefault(k, []).append((dlc, v))
    return defs, names


def texture_index(vroot):
    stems = set()
    roots = [os.path.join(REPO, "Textures")]
    for dlc in DLC_PACKAGE:
        roots.append(os.path.join(vroot, dlc, "Textures"))
    for tr in roots:
        for dirpath, _, files in os.walk(tr):
            for fn in files:
                if fn.lower().endswith((".png", ".jpg", ".psd")):
                    p = os.path.relpath(os.path.join(dirpath, fn), tr)
                    stems.add(os.path.splitext(p)[0].replace(os.sep, "/"))
    return stems


# ------------------------------------------------------------------------------------------------
def collect_refs(path, tree):
    """Yield Ref objects for the def reference in one Defs file."""
    r = tree.getroot()
    refs = []
    unclassified = []
    for top in r:
        if not isinstance(top.tag, str):
            continue
        dn = top.find("defName")
        owner = "%s %s" % (top.tag, dn.text.strip() if dn is not None and dn.text else (top.get("Name") or "?"))
        loc = "%s: %s" % (rel(path), owner)
        pn = top.get("ParentName")
        if pn:
            refs.append(Ref(loc + " ParentName", "@" + top.tag, pn, mayrequire_of(top)))
        for el in top.iter():
            if not isinstance(el.tag, str) or el is top:
                continue
            text = (el.text or "").strip()
            has_children = any(isinstance(c.tag, str) for c in el)
            parent = el.getparent()
            ptag = parent.tag if parent is not None else None
            if has_children or not text:
                continue
            mr = mayrequire_of(el)
            dtype = None
            matched = False
            if ptag in NAMED_CHILD_RULES and el.tag != "li":
                # <Steel>5</Steel>: the NAME is the reference
                refs.append(Ref(loc + " <%s><%s>" % (ptag, el.tag), NAMED_CHILD_RULES[ptag], el.tag, mr))
                continue
            if el.tag == "li" and ptag in LI_RULES:
                dtype = LI_RULES[ptag]
                matched = True
                if ptag == "tags" and top.tag == "BodyPartDef":
                    dtype = "BodyPartTagDef"
                if ptag == "tags":
                    matched = top.tag == "BodyPartDef"
            elif el.tag == "parent" and top.tag == "ThingCategoryDef":
                dtype, matched = "ThingCategoryDef", True
            elif el.tag in TAG_RULES:
                dtype = TAG_RULES[el.tag]
                matched = dtype is not None
                if el.tag == "race" and top.tag != "PawnKindDef":
                    matched = False
                if el.tag == "thingDef" and ptag == "li":
                    matched = True
            elif el.tag == "def" and ptag in ("li", "corePart") or el.tag == "def":
                # <def> inside body parts / lifeStageAges
                gp = parent.getparent() if parent is not None else None
                if top.tag == "BodyDef":
                    dtype, matched = "BodyPartDef", True
                elif ptag == "li" and gp is not None and gp.tag == "lifeStageAges":
                    dtype, matched = "LifeStageDef", True
            if matched and dtype:
                refs.append(Ref(loc + " <%s>" % el.tag, dtype, text, mr))
            elif el.tag not in NOT_DEF_TAGS and re.fullmatch(r"[A-Za-z][A-Za-z0-9_]*", text):
                unclassified.append((loc + " <%s>" % el.tag, text))
    return refs, unclassified


def resolve(ref, mod_defs, van_defs, mod_names, van_names, texture=None):
    """Return ('mod'|'vanilla:<DLC>'|'pending:<slice>'|None, detail)."""
    typ = ref.dtype
    foreign = sorted(p for p in ref.mayrequire if not p.startswith("ludeon.rimworld"))
    if foreign:
        # guarded by MayRequire on another mod: nothing to verify locally, the game skips it when absent
        return "gated:" + ",".join(foreign), ""
    if typ.startswith("@"):  # ParentName -> abstract Name of the same type
        t = typ[1:]
        if (t, ref.name) in mod_names:
            return "mod", ""
        for dlc, _ in van_names.get((t, ref.name), []):
            return ok_dlc(dlc, ref)
        return None, "no abstract %s Name='%s'" % (t, ref.name)
    if (typ, ref.name) in mod_defs:
        return "mod", ""
    cand = van_defs.get((typ, ref.name))
    if cand:
        # prefer an allowed source
        for src, _, _ in cand:
            allowed, why = dlc_allowed(src, ref)
            if allowed:
                return "vanilla:" + src, ""
        return None, "exists only in %s: needs MayRequire=\"%s\" (or the DLC is not a hard dependency)" % (
            ",".join(sorted({c[0] for c in cand})), DLC_PACKAGE[cand[0][0]])
    if (typ, ref.name) in EXTERNAL_SLICE:
        return "pending:" + EXTERNAL_SLICE[(typ, ref.name)], ""
    return None, "not found"


def dlc_allowed(dlc, ref):
    if dlc in HARD_DEPS:
        return True, ""
    pkg = DLC_PACKAGE[dlc].lower()
    if pkg in ref.mayrequire:
        return True, ""
    return False, ""


def ok_dlc(dlc, ref):
    a, _ = dlc_allowed(dlc, ref)
    if a:
        return "vanilla:" + dlc, ""
    return None, "abstract parent only in %s, needs MayRequire" % dlc


# ------------------------------------------------------------------------------------------------
def check_patches(patch_dir, mod_defs, van_defs, report):
    """Scan Patches/*.xml. Returns (checked_xpath_refs, gated_refs)."""
    gated = defaultdict(set)  # (type, name) -> {patch file}
    n_checked = 0
    for fn in sorted(os.listdir(patch_dir)):
        if not fn.endswith(".xml"):
            continue
        path = os.path.join(patch_dir, fn)
        tree = etree.parse(path)
        report["xmllint"].append(rel(path))

        def walk(op, gated_ctx):
            nonlocal n_checked
            cls = op.get("Class") or ""
            xp = op.find("xpath")
            mods_gate = cls == "PatchOperationFindMod"
            cond_gate = False
            if cls == "PatchOperationConditional" and xp is not None and xp.text:
                # gated when its xpath tests for a def that is not this mod's and not vanilla
                tested = re.findall(r'(\w+)\[defName="([^"]+)"\]', xp.text)
                if tested and not any(("ThingDef", n) in mod_defs for _, n in tested):
                    t0, n0 = tested[0]
                    if (t0, n0) not in mod_defs and (t0, n0) not in van_defs:
                        cond_gate = True
            if mods_gate:
                gated_ctx = True
            if xp is not None and xp.text:
                # every defName="X" in the xpath, with the element type before the bracket
                for m in re.finditer(r'(\w+)\[((?:[^\]]|\n)*)\]', xp.text):
                    t = m.group(1)
                    for n in re.findall(r'defName="([^"]+)"', m.group(2)):
                        key = (t, n)
                        n_checked += 1
                        if key in mod_defs or key in van_defs:
                            continue
                        if gated_ctx or cond_gate:
                            gated[key].add(fn)
                        else:
                            report["unresolved"].append(("%s xpath" % rel(path), key, "not found and not gated"))
            val = op.find("value")
            if val is not None:
                # defs named inside <value> (e.g. <li>HaulingUrgent</li>): informational, listed as gated
                for el in val.iter():
                    if not isinstance(el.tag, str):
                        continue
                    t = (el.text or "").strip()
                    if el.tag == "li" and t and re.fullmatch(r"[A-Z][A-Za-z0-9_]*", t) and el.getparent().tag == "value":
                        key = ("WorkTypeDef", t)
                        if key in mod_defs or key in van_defs:
                            continue
                        if gated_ctx or cond_gate:
                            gated[key].add(fn)
                    elif el.getparent() is not None and el.getparent().tag == "value" and el.tag not in ("li", "requiresMechanitor", "thingCategories"):
                        key = ("WorkTypeDef", el.tag)
                        if key in mod_defs or key in van_defs:
                            continue
                        if gated_ctx or cond_gate:
                            gated[key].add(fn)
            for child in op:
                if isinstance(child.tag, str) and child.tag in ("match", "nomatch"):
                    walk(child, gated_ctx or cond_gate)
                elif isinstance(child.tag, str) and child.tag == "operations":
                    for sub in child:
                        if isinstance(sub.tag, str):
                            walk(sub, gated_ctx or cond_gate)

        for op in tree.getroot().findall("Operation"):
            walk(op, False)
    return n_checked, gated


# ------------------------------------------------------------------------------------------------
def structural_checks(defs_dir, mod_defs, report):
    """Resolve the inheritance of robots/stations/recipes the way RimWorld does (parent chain, list
    concatenation) and verify what this mod relies on."""
    parser = etree.XMLParser(remove_comments=True)
    nodes = {}  # (type, Name) or (type, defName) -> element
    by_name = {}
    all_els = []
    for dirpath, _, files in os.walk(defs_dir):
        for fn in sorted(files):
            if fn.endswith(".xml"):
                try:
                    r = etree.parse(os.path.join(dirpath, fn), parser).getroot()
                except etree.XMLSyntaxError:
                    continue  # reported by the reference pass
                for el in r:
                    if isinstance(el.tag, str):
                        all_els.append(el)
                        if el.get("Name"):
                            by_name[(el.tag, el.get("Name"))] = el
    # Construction reads WorkToBuild (default 1); WorkToMake counts for items only.
    for el in all_els:
        if el.tag == "ThingDef" and el.find("designationCategory") is not None:
            stats = el.find("statBases")
            if stats is None or stats.find("WorkToBuild") is None or stats.find("WorkToMake") is not None:
                report["structure"].append("%s can be built but sets WorkToMake or no WorkToBuild" % (el.findtext("defName") or el.get("Name")))
    by_def = {}
    for el in all_els:
        dn = el.find("defName")
        if dn is not None:
            by_def[(el.tag, dn.text.strip())] = el

    def chain(el):
        c = [el]
        while c[-1].get("ParentName"):
            p = by_name.get((c[-1].tag, c[-1].get("ParentName")))
            if p is None:
                return c  # vanilla parent, not followed
            c.append(p)
        return c

    def lst(el, *path):
        """Concatenate list items along the chain (parent first)."""
        out = []
        for e in reversed(chain(el)):
            cur = [e]
            for p in path:
                nxt = []
                for x in cur:
                    nxt.extend(x.findall(p))
                cur = nxt
            for x in cur:
                for ch in x:
                    if isinstance(ch.tag, str):
                        out.append((ch.text or "").strip() if ch.tag == "li" else ch.tag)
        return out

    def first(el, *path):
        for e in chain(el):
            x = e
            for p in path:
                x = x.find(p) if x is not None else None
            if x is not None and x.text:
                return x.text.strip()
        return None

    problems = report["structure"]
    robots = [(k, e) for k, e in by_def.items() if k[0] == "ThingDef" and e.get("Class") == "AIRobot.X2_ThingDef_AIRobot"]
    stations = [(k, e) for k, e in by_def.items() if k[0] == "ThingDef" and e.get("Class") == "AIRobot.X2_ThingDef_AIRobot_Building_RechargeStation"]
    report["counts"]["robots"] = len(robots)
    report["counts"]["stations"] = len(stations)
    skill = {"I": "4", "II": "8", "III": "13", "IV": "16", "V": "20"}
    for (t, name), el in robots:
        enabled = lst(el, "race", "mechEnabledWorkTypes")
        prios = lst(el, "race", "mechWorkTypePriorities")
        if len(enabled) != len(set(enabled)):
            problems.append("%s: duplicate entries in mechEnabledWorkTypes %s" % (name, enabled))
        if sorted(enabled) != sorted(prios):
            problems.append("%s: mechEnabledWorkTypes %s != mechWorkTypePriorities %s" % (name, sorted(enabled), sorted(prios)))
        if "Research" in enabled or "Research" in prios:
            problems.append("%s: Research must not be a robot work type (it was priority 0 = never done)" % name)
        legacy = lst(el, "robotWorkTypes")  # <li> children are compound -> names via workTypeDef below
        legacy_w = [x.findtext("workTypeDef") for e in reversed(chain(el)) for x in e.findall("robotWorkTypes/li")]
        for w in legacy_w:
            if w not in enabled:
                problems.append("%s: legacy robotWorkType %s missing from mechEnabledWorkTypes" % (name, w))
        sk = first(el, "race", "mechFixedSkillLevel")
        tier = name.rsplit("_", 1)[-1]
        if tier not in skill:
            tier = "I"
        if sk != skill[tier]:
            problems.append("%s: mechFixedSkillLevel %s, expected %s" % (name, sk, skill[tier]))
        if first(el, "race", "needsRest") != "false":
            problems.append("%s: race.needsRest is not false" % name)
        if first(el, "race", "fleshType") != "Mechanoid":
            problems.append("%s: fleshType is not Mechanoid" % name)
        if any(c.tag == "verbs" for e in chain(el) for c in e):
            problems.append("%s: still has def-level <verbs>" % name)
        if any("CompOverseerSubject" in (c.text or "") + str(c.attrib) for e in chain(el) for c in e.iter()):
            problems.append("%s: has CompOverseerSubject" % name)
        if first(el, "thingClass") != "AIRobot.X2_AIRobot":
            problems.append("%s: thingClass %s" % (name, first(el, "thingClass")))
    for (t, name), el in stations:
        for e in chain(el):
            if e.find("recipeMaker/recipeUsers") is not None:
                problems.append("%s: recipeMaker with recipeUsers in chain (%s)" % (name, e.get("Name") or e.findtext("defName")))
        if first(el, "thingClass") != "AIRobot.X2_Building_AIRobotRechargeStation":
            problems.append("%s: thingClass %s" % (name, first(el, "thingClass")))
        sell = None
        for e in chain(el):
            s = e.find("statBases/SellPriceFactor")
            if s is not None:
                sell = s.text
                break
        if sell != "0.30":
            problems.append("%s: SellPriceFactor %s" % (name, sell))
        for need in ("rechargeEfficiency", "secondaryGraphicPath", "spawnThingDef"):
            if first(el, need) is None:
                problems.append("%s: missing %s" % (name, need))
        if lst(el, "robotRepairCosts") == []:
            problems.append("%s: no robotRepairCosts" % name)
        spawn = first(el, "spawnThingDef")
        if ("ThingDef", spawn) not in by_def:
            problems.append("%s: spawnThingDef %s is not a robot def" % (name, spawn))
        rp = lst(el, "researchPrerequisites")
        if len(rp) != 2:
            problems.append("%s: researchPrerequisites %s (expected type + tier matrix)" % (name, rp))
        if first(el, "minifiedDef") != "AIRobot_MinifiedRechargeStation":
            problems.append("%s: minifiedDef" % name)
        if first(el, "tickerType") != "Normal":
            problems.append("%s: tickerType %s" % (name, first(el, "tickerType")))
    report["counts"]["recipes"] = 0
    for (t, name), el in by_def.items():
        if t != "RecipeDef":
            continue
        report["counts"]["recipes"] += 1
        if name.startswith("RPP_Production_") and name != "RPP_Production_Component" and "_Matrix_" not in name:
            rp = lst(el, "researchPrerequisites")
            if first(el, "researchPrerequisite"):
                problems.append("%s: uses singular researchPrerequisite" % name)
            if len(rp) != 2:
                problems.append("%s: researchPrerequisites %s (expected matrix + type)" % (name, rp))
            prods = [c.tag for p in el.findall("products") for c in p]
            if not prods or ("ThingDef", prods[0]) not in by_def:
                problems.append("%s: product %s is not a station def" % (name, prods))
    # every station has a recipe, a pawn kind, and a robot
    recipe_products = set()
    for (t, name), el in by_def.items():
        if t == "RecipeDef":
            for p in el.findall("products"):
                for c in p:
                    recipe_products.add(c.tag)
    for (t, name), _ in stations:
        if name not in recipe_products:
            problems.append("station %s has no RPP_Production recipe" % name)
    kinds = {k[1] for k in by_def if k[0] == "PawnKindDef"}
    for (t, name), _ in robots:
        if name not in kinds:
            problems.append("robot %s has no PawnKindDef" % name)
    # tier stat monotonicity (typos fixed in the rework)
    mono = {}
    for (t, name), el in robots:
        m = re.match(r"(?:AIRobot_(Hauler|Cleaner)|RPP_Bot_(\w+?))(?:_(II|III|IV|V|I))?$", name)
        if not m:
            problems.append("unexpected robot name %s" % name)
            continue
        typ = m.group(1) or m.group(2)
        tier = m.group(3) or "I"
        for s in el.findall("statBases/*"):
            if s.tag in ("MiningYield", "PlantHarvestYield", "DrugHarvestYield", "ConstructSuccessChance",
                         "MedicalSurgerySuccessChance"):
                mono.setdefault((typ, s.tag), {})[tier] = float(s.text)
    order = ["I", "II", "III", "IV", "V"]
    for (typ, stat), d in mono.items():
        vals = [d[t] for t in order if t in d]
        if len(vals) == 5 and not all(vals[i] <= vals[i + 1] for i in range(4)):
            problems.append("%s %s not monotonic: %s" % (typ, stat, vals))
        if len(vals) == 5 and typ in ("Builder", "Omni", "Kitchen") and stat in ("MiningYield", "DrugHarvestYield", "PlantHarvestYield"):
            # strictly rising from II on (the old typos had V <= IV, IV == III)
            if not all(vals[i] < vals[i + 1] for i in range(1, 4)):
                problems.append("%s %s not strictly rising: %s" % (typ, stat, vals))
    # modExtension allowlist references
    return robots, stations


# ------------------------------------------------------------------------------------------------
def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--vanilla", default=os.environ.get("RW17_DATA"))
    ap.add_argument("--verbose", action="store_true")
    args = ap.parse_args()
    game_folder(args.vanilla, "--vanilla", "RW17_DATA", os.path.join("Core", "Defs"))

    report = {"unresolved": [], "xmllint": [], "structure": [], "counts": defaultdict(int)}
    defs_dir = os.path.join(REPO, "Defs")
    patch_dir = os.path.join(REPO, "Patches")

    mod_defs, mod_names, dups = load_defs(defs_dir, "mod")
    van_defs, van_names = load_vanilla(args.vanilla)
    stems = texture_index(args.vanilla)

    for key, a, b in dups:
        report["unresolved"].append(("duplicate defName", key, "%s and %s" % (rel(a), rel(b))))

    total = 0
    by_src = defaultdict(int)
    pending = defaultdict(list)
    mayreq_gated = defaultdict(set)
    unclassified_all = []
    textures = []
    for dirpath, _, files in os.walk(defs_dir):
        for fn in sorted(files):
            if not fn.endswith(".xml"):
                continue
            path = os.path.join(dirpath, fn)
            try:
                tree = etree.parse(path)
            except etree.XMLSyntaxError as e:
                report["unresolved"].append((rel(path), ("xml", "syntax"), str(e)))
                continue
            report["xmllint"].append(rel(path))
            refs, uncl = collect_refs(path, tree)
            unclassified_all.extend(uncl)
            for el in tree.iter("texPath", "uiIconPath", "secondaryGraphicPath"):
                if el.text and el.text.strip():
                    textures.append((rel(path), el.text.strip(), el))
            for ref in refs:
                total += 1
                src, detail = resolve(ref, mod_defs, van_defs, mod_names, van_names)
                if src is None:
                    report["unresolved"].append((ref.where, (ref.dtype, ref.name), detail))
                elif src.startswith("gated:"):
                    mayreq_gated[src[6:]].add((ref.dtype, ref.name))
                    by_src["MayRequire-gated"] += 1
                elif src.startswith("pending:"):
                    pending[src[8:]].append((ref.dtype, ref.name))
                    by_src["pending"] += 1
                else:
                    by_src[src.split(":")[0] + (":" + src.split(":")[1] if ":" in src else "")] += 1

    # textures: Graphic_Multi needs _north/_east/_south, Graphic_Single the plain file; uiIconPath of vanilla
    # humanlike icon is a vanilla texture.
    bad_tex = []
    mod_prefixes = ("Things/AIRobot/", "Things/Building/AIRobot_RechargeStation/", "Things/Building/Production/RPP/",
                    "Things/Item/RPP/", "Things/Mote/", "Things/Building/AIPawnCreator")
    unverifiable = []
    for f, tex, el in textures:
        ok = tex in stems or (tex + "_south") in stems
        if not ok:
            if tex.startswith(mod_prefixes):
                bad_tex.append((f, tex))
            else:
                unverifiable.append((f, tex))  # vanilla textures live in the game's asset bundles
    for f, tex in bad_tex:
        report["unresolved"].append((f, ("Texture", tex), "no such texture in Textures/ or vanilla"))
    # all three directions for multi graphics inside the mod
    for f, tex, el in textures:
        if el.tag == "texPath" and (tex + "_south") in stems:
            for s in ("_north", "_east"):
                if (tex + s) not in stems:
                    report["unresolved"].append((f, ("Texture", tex + s), "missing direction of a Graphic_Multi"))

    n_xp, gated = check_patches(patch_dir, mod_defs, van_defs, report)
    robots, stations = structural_checks(defs_dir, mod_defs, report)

    # ---------------------------------------------------------------- output
    print("Robots Rework def check")
    print("  mod defs: %d (%d files), vanilla defs indexed: %d" % (len(mod_defs), len(report["xmllint"]), len(van_defs)))
    print("  robots %d, stations %d, recipes %d" % (report["counts"]["robots"], report["counts"]["stations"], report["counts"]["recipes"]))
    print("  def references checked in Defs: %d  (resolved: %s)" % (total, ", ".join("%s=%d" % kv for kv in sorted(by_src.items()))))
    print("  xpath def references checked in Patches: %d" % n_xp)
    print("  textures checked: %d (%d vanilla paths cannot be verified from files: %s)" % (
        len(textures), len(unverifiable), ", ".join(sorted({t for _, t in unverifiable})) or "-"))
    if pending:
        print("\nPENDING (provided by another slice; resolved when its files exist):")
        for s, items in pending.items():
            print("  %s: %s" % (s, ", ".join(sorted({"%s %s" % i for i in items}))))
    if mayreq_gated:
        print("\nMAYREQUIRE-GATED (element carries MayRequire for a mod; skipped by the game when absent):")
        for pkg, items in sorted(mayreq_gated.items()):
            print("  %s: %s" % (pkg, ", ".join(sorted("%s %s" % i for i in items))))
    if gated:
        print("\nGATED (only referenced inside FindMod/Conditional-gated patches, absent mods are fine):")
        for (t, n), files in sorted(gated.items()):
            print("  %-12s %-22s in %s" % (t, n, ", ".join(sorted(files))))
    if args.verbose:
        print("\nUNCLASSIFIED leaf identifiers that equal a known defName of some type (check the rule table):")
        known = {k[1] for k in list(mod_defs) + list(van_defs)}
        seen = set()
        for loc, t in unclassified_all:
            if t in known and (loc, t) not in seen:
                seen.add((loc, t))
                print("  %s = %s" % (loc, t))
    if report["structure"]:
        print("\nSTRUCTURE PROBLEMS:")
        for p in report["structure"]:
            print("  - " + p)
    if report["unresolved"]:
        print("\nUNRESOLVED:")
        for where, key, detail in report["unresolved"]:
            print("  - %s -> %s %s  (%s)" % (where, key[0], key[1], detail))
    bad = len(report["unresolved"]) + len(report["structure"])
    print("\n%s" % ("OK: no unresolved references." if not bad else "FAILED: %d problem(s)." % bad))
    return 1 if bad else 0


if __name__ == "__main__":
    sys.exit(main())
