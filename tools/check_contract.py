#!/usr/bin/env python3
"""Robots Rework: save-contract checker: what saves of the old mods and of this one depend on.

Confirms that every kept type (with base class and the members listed here), every kept defName and every
new defName exists exactly once, and that the legacy saved keys are still read/written with the old names.
Optionally greps a save file (--save) for every Class="AIRobot.*" and every AIRobot_* / RPP_* defName and confirms each
resolves in the mod (grep only; the file is streamed, never loaded as XML).

Usage: tools/check_contract.py [--save PATH]     Exit 1 on any failure.
"""
import argparse
import glob
import mmap
import os
import re
import sys
import xml.etree.ElementTree as etree  # standard library only: this check runs in CI
from collections import defaultdict

REPO = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), ".."))
SRC = os.path.join(REPO, "Source")


def read(p):
    with open(p, encoding="utf-8") as f:
        return f.read()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--save")
    args = ap.parse_args()
    fails = []
    ok = 0

    def need(cond, msg):
        nonlocal ok
        if cond:
            ok += 1
        else:
            fails.append(msg)

    # ---- source index -------------------------------------------------------------------------------
    src = {p: read(p) for p in glob.glob(os.path.join(SRC, "**", "*.cs"), recursive=True)}
    alltext = "\n".join(src.values())
    ns_ok = all(re.search(r"namespace\s+AIRobot\b", t) for t in src.values())
    need(ns_ok, "a source file is not in namespace AIRobot")

    def cls_decl(name):
        return re.findall(r"((?:public|internal)\s+(?:(?:abstract|sealed|static|partial)\s+)*class\s+" + name + r"\b[^{]*)\{", alltext)

    def derives(name, base, depth=0):
        for decl in cls_decl(name):
            m = re.search(r":\s*([A-Za-z_0-9]+)", decl)
            if m:
                if m.group(1) == base or (depth < 6 and derives(m.group(1), base, depth + 1)):
                    return True
        return False

    types = {
        "X2_AIRobot": "Pawn",
        "X2_Building_AIRobotRechargeStation": "Building",
        "X2_AIRobot_Pawn_WorkSettings": "Pawn_WorkSettings",
        "X2_ThingDef_AIRobot": "ThingDef",
        "X2_ThingDef_AIRobot_Building_RechargeStation": "ThingDef",
        "X2_JobDriver_GoToCellAndWait": "JobDriver",
        "X2_JobDriver_GoDespawning": "JobDriver",
        "X2_JobDriver_GoRecharging": "JobDriver",
        "X2_JobDriver_RepairStationRobot": "JobDriver",
        "X2_JobDriver_RepairDamagedRobot": "JobDriver",
        "X2_JobDriver_GoToCellAndDeconstructDisabledRobot": "JobDriver",
        "X2_AIRobot_disabled": None,
        "X2_Building_AIRobotCreator": None,
        "MinifiedThing_AIRobot": "MinifiedThing",
        "X2_WorkGiver_AIRobot_RepairRobot": "WorkGiver_Scanner",
        "X2_MainTabWindow_Robots": "MainTabWindow_PawnTable",
        "Need_RobotBattery": "Need",
        "RobotWorkGiverAllowlist": "DefModExtension",
    }
    for name, base in types.items():
        decls = cls_decl(name)
        need(bool(decls), "type %s missing" % name)
        if decls and base:
            joined = " ".join(decls)
            need(derives(name, base), "type %s does not derive from %s (%s)" % (name, base, decls[0].strip()[:90]))
    # contract specifics
    d = " ".join(cls_decl("X2_Building_AIRobotRechargeStation"))
    need("ISuspendableThingHolder" in d, "station does not implement ISuspendableThingHolder")
    d = " ".join(cls_decl("X2_AIRobot_Pawn_WorkSettings"))
    need("sealed" in d, "X2_AIRobot_Pawn_WorkSettings is not sealed")
    ws = [t for t in src.values() if "class X2_AIRobot_Pawn_WorkSettings" in t][0]
    need(re.search(r"public X2_AIRobot_Pawn_WorkSettings\(\)", ws) is not None, "WorkSettings: parameterless ctor missing")
    need(re.search(r"public X2_AIRobot_Pawn_WorkSettings\(Pawn pawn\)\s*:\s*base\(pawn\)", ws) is not None, "WorkSettings: (Pawn) : base(pawn) ctor missing")
    need(len(re.findall(r"ExposeData|Initialize|EnableAndInitialize", ws)) == 0, "WorkSettings class must not initialise or override ExposeData")
    td = [t for t in src.values() if "class X2_ThingDef_AIRobot " in t or "class X2_ThingDef_AIRobot\n" in t][0]
    for frag in ("class RobotSkills", "class RobotWorkTypes", "SkillDef skillDef", "int level", "Passion passion", "WorkTypeDef workTypeDef",
                 "int priority = 1", "ThingDef destroyedDef", "bool allowLearning", "List<RobotSkills> robotSkills",
                 "List<RobotWorkTypes> robotWorkTypes", "WorkTags robotWorkTags"):
        need(frag in td, "X2_ThingDef_AIRobot: '%s' missing" % frag)
    sd = [t for t in src.values() if "class X2_ThingDef_AIRobot_Building_RechargeStation" in t][0]
    for frag in ('string secondaryGraphicPath = ""', "string spawnThingDef", "float rechargeEfficiency = 1f", "List<ThingDefCountClass> robotRepairCosts"):
        need(frag in sd, "station def class: '%s' missing" % frag)
    al = [t for t in src.values() if "class RobotWorkGiverAllowlist" in t][0]
    need("List<WorkGiverDef> allow" in al, "RobotWorkGiverAllowlist.allow missing")

    # driver classes are referenced by the kept JobDefs
    jobs = {}
    for p in glob.glob(os.path.join(REPO, "Defs", "**", "*.xml"), recursive=True):
        for el in etree.parse(p).getroot():
            if isinstance(el.tag, str) and el.tag == "JobDef":
                jobs[el.findtext("defName")] = el.findtext("driverClass")
    kept_driver_job = {
        "AIRobot_GoRecharge": "GoRecharging",
        "AIRobot_GoDespawn": "GoDespawning",
        "AIRobot_GoAndWait": "GoToCellAndWait",
        "AIRobot_RepairStationRobot": "RepairStationRobot",
        "AIRobot_DeconstructDamagedRobot": "GoToCellAndDeconstructDisabledRobot",
        "AIRobot_RepairDamagedRobot": "RepairDamagedRobot",
    }
    for j, short in kept_driver_job.items():
        drv = "AIRobot.X2_JobDriver_" + short
        need(jobs.get(j) == drv, "JobDef %s driverClass is %s, expected %s" % (j, jobs.get(j), drv))

    # ---- saved keys ---------------------------------------------------------------------------------
    for key in ("robotSpawned", "robotDestroyed", "autospawn", "isRechargeActive", "isRepairRequestActive",
                "isRepairRequestCosts", '"robot"', '"container"', "activePawns", '"rechargestation"'):
        k = key if key.startswith('"') else '"' + key + '"'
        need(k in alltext, "saved key %s not found in Source" % k)

    # ---- defs ---------------------------------------------------------------------------------------
    defs = defaultdict(list)       # (type, defName) -> files
    byname = defaultdict(list)
    makers = []                    # abstract or not
    for p in glob.glob(os.path.join(REPO, "Defs", "**", "*.xml"), recursive=True):
        for el in etree.parse(p).getroot():
            if isinstance(el.tag, str):
                if el.find("recipeMaker") is not None:
                    makers.append(el)
                dn = el.findtext("defName")
                if dn:
                    defs[(el.tag, dn.strip())].append(os.path.relpath(p, REPO))
                    byname[dn.strip()].append(el.tag)

    tiers = ["I", "II", "III", "IV", "V"]
    expect = []   # (type, name)
    expect += [("ThingDef", "AIRobot_Hauler")] + [("ThingDef", "AIRobot_Hauler_" + t) for t in tiers[1:]]
    expect += [("ThingDef", "AIRobot_Cleaner")] + [("ThingDef", "AIRobot_Cleaner_" + t) for t in tiers[1:]]
    expect += [("PawnKindDef", n) for k, n in list(expect)]
    kinds = ["Builder", "Crafter", "ER", "Kitchen", "Omni"]
    for k in kinds:
        for t in tiers:
            expect += [("ThingDef", "RPP_Bot_%s_%s" % (k, t)), ("PawnKindDef", "RPP_Bot_%s_%s" % (k, t))]
            expect += [("ThingDef", "RPP_RechargeStation_%s_%s" % (k, t))]
    expect += [("ThingDef", "AIRobot_RechargeStation_Hauler")] + [("ThingDef", "AIRobot_RechargeStation_Hauler_" + t) for t in tiers[1:]]
    expect += [("ThingDef", "AIRobot_RechargeStation_Cleaner")] + [("ThingDef", "AIRobot_RechargeStation_Cleaner_" + t) for t in tiers[1:]]
    expect += [("ThingDef", "AIRobot_MinifiedRechargeStation"), ("BodyDef", "AIRobot")]
    expect += [("JobDef", j) for j in kept_driver_job]
    expect += [("WorkGiverDef", "DoBillAIRobotRepairAtStation"), ("WorkGiverDef", "DoBills_RPP_Robotics")]
    expect += [("ThinkTreeDef", n) for n in ("X2_AIRobot", "X2_AIRobotConstant", "AIRobot_BurningResponse", "AIRobot_LordDutyConstant", "AIRobot_LordDuty")]
    expect += [("TraitDef", "AIRobot_BaseTrait"), ("ThoughtDef", "AIRobotBaseThought")]
    expect += [("ThingCategoryDef", n) for n in ("Robots", "RPP_Matrices", "RPP_Base_Stations")]
    expect += [("ThingDef", "RPP_Component")] + [("ThingDef", "RPP_Matrix_" + t) for t in tiers] + [("ThingDef", "Table_RPP_RoboticsBench")]
    expect += [("TraderKindDef", "AIRobotsTrader"), ("MainButtonDef", "AIRobots"), ("PawnTableDef", "AIRobots")]
    expect += [("ResearchTabDef", "RPP_Reasearch_Tab")]
    # new defs
    expect += [("NeedDef", "AIRobot_Battery"), ("HediffDef", "AIRobot_PowerCore"), ("HediffDef", "AIRobot_Shutdown")]
    expect += [("JobDef", n) for n in ("AIRobot_SelfShutdown", "AIRobot_RecoverRobot", "AIRobot_DeliverRepairIngredients", "AIRobot_WorkRepair")]
    expect += [("WorkGiverDef", "AIRobot_RecoverShutDownRobot"), ("WorkGiverDef", "AIRobot_DeliverRepair")]
    for typ, name in expect:
        n = len(defs.get((typ, name), []))
        need(n == 1, "%s %s: %s" % (typ, name, "missing" if n == 0 else "defined %d times" % n))
    recipes = [n for (t, n) in defs if t == "RecipeDef"]
    need(len([r for r in recipes if r.startswith("RPP_Production_")]) >= 41, "RPP_Production_* recipes: %d" % len([r for r in recipes if r.startswith("RPP_Production_")]))
    need("RPP_Recycle_Matrix" in recipes, "RecipeDef RPP_Recycle_Matrix missing")
    # Orders for stations at the fabrication bench in old saves: the game generates Make_<station> from the recipeMaker.
    need(any(el.get("Name") == "Base_X2_Building_RechargeStation" for el in makers), "stations have no recipeMaker")
    need(all(el.find("recipeMaker/recipeUsers") is None for el in makers), "a bench offers the old station recipes")
    research = [n for (t, n) in defs if t == "ResearchProjectDef" and n.startswith("RPP_Research_")]
    need(len(research) == 13, "RPP_Research_* count %d, expected 13" % len(research))

    # ---- body tree ----------------------------------------------------------------------------------
    # A save stores an injury as body defName plus part index (depth first), so part defs, order and nesting are fixed.
    def flatten(part, depth):
        yield "%d %s" % (depth, part.findtext("def"))
        for child in part.findall("parts/li"):
            yield from flatten(child, depth + 1)

    arm = ["1 MechanicalShoulder", "2 MechanicalArm", "3 MechanicalHand"] + ["4 MechanicalFinger"] * 3
    body = (["0 AIRobot_Thorax", "1 MechanicalNeck", "2 MechanicalHead", "3 AIRobot_ArtificialBrain", "3 AIRobot_UnneededData"]
            + ["3 SightSensor"] * 2 + ["3 HearingSensor"] * 2 + ["3 SmellSensor", "3 AIRobot_CommUnit"] + arm * 2
            + ["1 AIRobot_Spine", "1 AIRobot_BatteryLeft", "1 AIRobot_BatteryRight", "1 AIRobot_MaterialAnalyzer"]
            + ["1 MechanicalLeg", "2 MechanicalFoot"] * 4)
    found = []
    for p in glob.glob(os.path.join(REPO, "Defs", "BodyDefs", "*.xml")):
        for el in etree.parse(p).getroot():
            if el.findtext("defName") == "AIRobot":
                found = list(flatten(el.find("corePart"), 0))
    need(found == body, "BodyDef AIRobot: part tree changed (saved injuries point to parts by position): %s" % found)

    # ---- NeedDef / HediffDef details ----------------------------------------------------------------
    need_el = None
    hed = {}
    for p in glob.glob(os.path.join(REPO, "Defs", "**", "*.xml"), recursive=True):
        for el in etree.parse(p).getroot():
            if isinstance(el.tag, str):
                if el.tag == "NeedDef" and el.findtext("defName") == "AIRobot_Battery":
                    need_el = el
                if el.tag == "HediffDef":
                    hed[el.findtext("defName")] = el
    need(need_el is not None and need_el.findtext("needClass") == "AIRobot.Need_RobotBattery", "NeedDef AIRobot_Battery needClass")
    need(need_el is not None and need_el.findtext("onlyIfCausedByHediff") == "true", "NeedDef AIRobot_Battery onlyIfCausedByHediff")
    pc = hed.get("AIRobot_PowerCore")
    need(pc is not None and pc.findtext("keepOnBodyPartRestoration") == "true", "PowerCore keepOnBodyPartRestoration")
    need(pc is not None and pc.findtext("isBad") == "false", "PowerCore isBad false")
    need(pc is not None and any((x.text or "").strip() == "AIRobot_Battery" for x in pc.findall("stages/li/enablesNeeds/li")), "PowerCore stage enablesNeeds AIRobot_Battery")

    # ---- DefOf wiring -------------------------------------------------------------------------------
    for typ, name in re.findall(r"public static (\w+) (\w+);", read(os.path.join(SRC, "Defs", "AIRobotDefOf.cs"))):
        need(len(defs.get((typ, name), [])) == 1, "AIRobotDefOf.%s (%s) has no unique def" % (name, typ))

    print("Robots Rework contract check: %d assertions passed, %d failed" % (ok, len(fails)))

    # ---- save scan ----------------------------------------------------------------------------------
    if args.save:
        all_names = set(byname)
        # generated corpse defs (Corpse_<race>) resolve through the race ThingDef
        with open(args.save, "rb") as f, mmap.mmap(f.fileno(), 0, access=mmap.ACCESS_READ) as m:
            classes = defaultdict(int)
            for mm in re.finditer(rb'Class="(AIRobot\.[A-Za-z0-9_]+)"', m):
                classes[mm.group(1).decode()] += 1
            print("\nSave scan (%s):" % os.path.basename(args.save))
            for c in sorted(classes):
                short = c.split(".", 1)[1]
                good = bool(cls_decl(short))
                print("  Class=%s x%d -> %s" % (c, classes[c], "ok" if good else "MISSING"))
                if not good:
                    fails.append("save uses Class=%s which does not exist" % c)
            names = defaultdict(set)
            for mm in re.finditer(rb"<([A-Za-z]+)>((?:AIRobot|RPP)_[A-Za-z0-9_]*)<", m):
                names[mm.group(2).decode()].add(mm.group(1).decode())
            for mm in re.finditer(rb"<([A-Za-z]+)>(AIRobotsTrader|AIRobotBaseThought|AIRobot|Table_RPP_RoboticsBench)<", m):
                names[mm.group(2).decode()].add(mm.group(1).decode())
            unresolved = []
            for n, tags in sorted(names.items()):
                if n in all_names:
                    continue
                mt = re.match(r"(.*?)(\d{3,})$", n)       # thing ids: the def name and a number, such as RPP_Bot_Kitchen_IV123
                if mt and mt.group(1) in all_names and tags <= {"id", "thingIDNumber", "li", "target"}:
                    continue
                if mt and mt.group(1) in all_names:
                    continue
                unresolved.append((n, sorted(tags)))
            print("  distinct AIRobot_/RPP_ names in the save: %d, unresolved: %d" % (len(names), len(unresolved)))
            for n, t in unresolved:
                print("    UNRESOLVED %s in %s" % (n, t))
                fails.append("save name %s (%s) resolves to no def" % (n, t))
            tr = defaultdict(int)
            for n, tags in names.items():
                base = re.match(r"(.*?)(\d{3,})?$", n).group(1)
                for (typ, name) in defs:
                    if name == base:
                        tr[typ] += 1
                        break
            print("  resolved by def type: " + ", ".join("%s=%d" % kv for kv in sorted(tr.items())))
            kinds = set()
            for mm in re.finditer(rb"<defType>([A-Za-z.]+)</defType>", m):
                kinds.add(mm.group(1).decode())
            for k in sorted(kinds):
                if k.startswith("AIRobot."):
                    good = bool(cls_decl(k.split(".", 1)[1]))
                    print("  defType %s -> %s" % (k, "ok" if good else "MISSING"))
                    if not good:
                        fails.append("save defType %s missing" % k)

    if fails:
        print("\nFAILURES (%d):" % len(fails))
        for x in fails:
            print("  -", x)
        return 1
    print("\nOK: no failures.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
