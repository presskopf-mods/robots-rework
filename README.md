# Robots Rework

Robots Rework adds seven types of worker robots in five tiers to RimWorld 1.7. Each robot lives in its own recharge
station, needs no mechanitor and does the everyday work of your colony. It reworks and replaces Misc. Robots by
Haplo and Misc. Robots++ by Alaestor, Hultis, VeteranXT and cabmoomoo, and loads saves made with them.

- Version: 1.0.0
- Package id: `senorpresskopf.robots`
- Game: RimWorld 1.7 only
- Requires: the Biotech DLC and [Harmony](https://steamcommunity.com/sharedfiles/filedetails/?id=2009463077), loaded
  before this mod. The other DLCs are optional.

## Status

This is a free hobby project, provided as is. We offer no voluntary warranty and make no promise of support, updates or
compatibility with future versions. Use it at your own risk and back up your saves first. Nothing here limits liability
that cannot be excluded or limited by law, for example for intentional misconduct or gross negligence.

**Known problems:**

- When you add or remove a mod with work types of its own, the work priorities of robots can shift, as those of
  colonists do.
- The worker list of a "burn" order at a campfire can show Kitchen robots. They never carry out that order.

## Robots

| Robot | Work |
|---|---|
| Hauler | hauling, basic work |
| Cleaner | cleaning, basic work |
| Builder | construction, mining |
| Crafter | smithing, crafting, tailoring |
| ER (emergency response) | doctoring, firefighting |
| Kitchen | cooking, growing, plant cutting |
| Omni | everything above |

With Odyssey, Kitchen and Omni robots also fish.

| Tier | Skill | Cells per second | Work speed | Carrying capacity |
|---|---|---|---|---|
| I Simple | 4 | 4 | 100 % | 60 |
| II Basic | 8 | 5 | 200 % | 120 |
| III Intermediate | 13 | 7 | 250 % | 180 |
| IV Advanced | 16 | 10 | 300 % | 240 |
| V Anti-Logic | 20 | 15 | 400 % | 300 |

These are the values of an undamaged robot. A healthy adult colonist has a carrying capacity of 75.

- Robots do not learn or forget. They work around the clock and need no food or rest.
- With Ideology, the precept "Mechanoid labor: enhanced" of your ideoligion adds 20 percentage points to their work speed too.
- They use no mechanitor bandwidth and cannot be drafted.
- They never do research, art, hunting, warden work, animal handling or childcare.

### Getting robots

- **Build them.** Thirteen research projects unlock the robotics workbench, the five tiers and the seven types. The
  workbench makes robotic components, one matrix per tier, and the stations. A station needs the research for its
  tier and for its type.
- **Buy them.** Traders sell stations with their robot, see "Effects outside the robots".
- **Start them.** Place the station, give it power and click "Activate". This creates the robot.

### Stations, battery and repair

- A station uses 250 W and holds one robot of its own type and tier. A full battery lasts about a day.
- With power, a robot recharges and slowly heals inside its station or on the cells next to it. Missing parts and
  permanent injuries need a repair.
- A robot with an empty battery shuts down where it is. It keeps its inventory; goods in its arms drop to the
  ground. A colonist with hauling work carries the robot back to its station.
- A colonist with Crafting 5 or more repairs a robot at its station. The robot keeps its name, area, work priorities
  and inventory. From tier II on, every repair uses one whole matrix of the next lower tier, even for small damage.
  A missing part, such as an arm, costs at least a quarter of a full repair.
- A robot can still be destroyed. Its station can then build a new one for the full repair cost.
- An empty station can take over a robot of its type and tier that has no station ("Adopt robot").

### Threats

- While an active enemy is anywhere on the map, robots stop working and dock in their stations. After the last
  threat they come out within about 15 seconds at normal speed, as soon as their battery is half full (without
  power: 20 %).
- With an active enemy within 12 cells of its station, a robot does not go there. It waits where it is until the enemy is
  gone. Place stations well inside your base.
- Robots with doctor work keep rescuing and treating people. They do nothing else during a threat, not even
  firefighting.
- Robots run from enemies that come close, except while they carry or treat someone or follow your order.
- You can switch this off with a button on each robot, or for the whole map in the Robots tab. Activating a robot,
  or giving it an order, during a threat lets it work until the threat is over. Such robots do not run from enemies. They
  fight back when something attacks them in melee, except while they follow your order.

### Controls

- **Robots tab:** names, battery, state, work priorities from 1 to 4, allowed areas, and buttons to activate or
  deactivate robots. The game's own Mechs tab lists them too.
- **Orders:** with one robot selected, right-click a target to give it work it can do.
- **Bills:** robots work on bills for "Any worker", and you can assign a bill to a single robot. They do not take bills for
  "Any mech", which the game reserves for mechs with a mechanitor, nor bills for "Any human".
- **Allowed areas:** robots work inside their allowed area. If their station is outside it, they leave the area to charge and
  to take shelter.
- **Travel:** robots do not join caravans, shuttles or transport pods. Deactivate the robot, uninstall the
  station with the robot inside and take it along as an item. On a gravship, docked robots fly with their station. Active
  robots board when "board colony mechs" is on; robots that are shut down do not. Check that all are aboard before you
  launch.

## Replacing Misc. Robots and Misc. Robots++

1. Back up your save.
2. Remove both mods from the mod list and put Robots Rework in the place of Misc. Robots.
3. Load the save. The game warns once that the mod list has changed.

Robots, stations, names, allowed areas and battery levels stay. The original mods have no work priorities you could set, so
every robot starts with the default priorities of its type. Robots with the same name get a new number. Tested with saves of Misc. Robots 1.7.0 with Misc. Robots++ 3.9.3, and of older versions.

There is no way back: after saving with Robots Rework, the original mods can no longer read the robots inside their
stations.

## Adding and removing

- **Adding** to a running game is possible, tested on saves that never had the mod.
- **Removing** it from a running game is not supported. Robots, stations, workbenches, components, matrices and the
  progress of the mod's research are lost. In our test the rest of the game stayed; the first load logs errors about the
  missing content, after saving once they are gone.
- Back up your saves before you add or remove any mod.

## Effects outside the robots

The mod also changes these things in your game:

- **Traders.** Six vanilla traders get extra stock entries for robots: the exotic, bulk and combat traders, both orbital
  and as outlander caravans. A new orbital "robot trader" can visit. They pay little for a station: its sell price multiplier
  is 30 %.
- **Settlements.** Settlements that sell exotic goods (outlanders, the Empire and similar factions of other mods) sometimes
  offer one station, of any type and tier, and buy stations from you.
- **Patients** go to bed for treatment when a robot doctor is available, even without a human doctor.
- **Warnings.** The game's "nobody can do this" warnings for building, sowing and bills stay away when a robot can
  do the job.
- **Maps** that you left stay open while one of your robots is still on them.
- **Electric smelter.** It gets a bill to recycle matrices.
- **Alien | Rimworld.** No mech does that mod's four extractions (jelly, resin, acid, pheromone), not only robots.
  Other doctor mechs such as the Paramedic could succeed at them after that mod's acid research. Colonists still can
  do them.

## Compatibility

Incompatible: Misc. Robots (`Haplo.Miscellaneous.Robots`) and Misc. Robots++ (`Alaestor.MiscRobots.PlusPlus`).

These mods are recognised by their content, not by their name, except for Save Our Ship 2. "Checked: yes" means that
automated tests on RimWorld 1.7.5041 found the change in place.

| Mod | What robots do | Checked |
|---|---|---|
| Allow Tool | Haulers and Omni robots do urgent hauling | yes |
| Pick Up And Haul (tested: Pick Up And Haul - Continued) | robots haul several stacks at once | yes |
| Dubs Rimatomics | Haulers and Omni V do nuclear work | yes |
| Vanilla Fishing Expanded | Kitchen and Omni robots fish, without Odyssey | yes |
| Alien \| Rimworld | no mech does the extractions, see above | yes |
| Vanilla Gravship Expanded | Builder and Omni robots maintain grav components | loads |
| Vanilla Races Expanded - Android | robots with crafting work count as repairers for androids | loads |
| Dryads & Gauranlen Trees Reworked | robots do not disturb the tree | loads |
| Alpha Genes | its mech abilities cannot target your robots | loads |
| Vanilla Ideology Expanded - Memes and Structures | the self-destruct ability has no effect on your robots, but its cooldown starts | loads |
| Defensive Positions (tested: 1.7 Unofficial) | no button on robots | loads |
| Vanilla Expanded Framework (plants) | Kitchen and Omni robots remove weeds and extract flowers | loads |
| Achtung! | robots keep rescuing when rescue is its own work type | loads |
| Quarry | Builders and Omni V work in the quarry | no |
| Save Our Ship 2 | robots withstand vacuum | no |

"Loads" means that the mod was active in the tests and the integration started without an error, but its effect was
not tested.

Not tested: multiplayer.

## Languages

English is complete. German, French, Russian, Brazilian Portuguese and Simplified and Traditional Chinese come from
the original mods. They cover the texts of those mods only in part, and everything new is shown in English.

## Performance

Measured on a test map with all expansions, on a desktop PC: 11 working robots take about 0.04 milliseconds of each game tick, 44
robots about 0.13, an eighth of the whole tick there. At normal speed a tick may take 16.

## AI use

Claude Opus 5.5 and 5.6 (Anthropic) and gpt-6.3-astra (OpenAI) wrote the code, Claude also the texts. The graphics come from the original mods, except the preview image and the white cross on the ER robots, which Claude made with code. The maintainer decides on features and releases, approves the texts and plays the mod in their own colony.

## Credits and licence

- Misc. Robots by Haplo, graphics by mrofa and Vas. Misc. Robots++ by Alaestor, Hultis, VeteranXT and
  cabmoomoo. The translators are named in [CREDITS.md](CREDITS.md).
- The whole mod is licensed under
  [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/), like the originals. See [LICENSE](LICENSE).
- The original authors have not reviewed this mod and do not endorse it.
- RimWorld, its code and its assets belong to Ludeon Studios and are not covered by this licence. Using this mod or passing
  it on is also subject to the [RimWorld EULA](https://rimworldgame.com/eula/). Among other things, Ludeon allows mods only
  free of charge. That is a rule of the game, not a condition of our licence.
- Harmony is a dependency and is not included.

> Portions of the materials used to create this content/mod are trademarks and/or copyrighted works of Ludeon Studios Inc. All rights reserved by Ludeon. This content/mod is not official and is not endorsed by Ludeon.

## Building from source

See [BUILDING.md](https://github.com/presskopf-mods/robots-rework/blob/main/BUILDING.md).

## Reporting problems

Bugs, questions and ideas go to the [GitHub issues](https://github.com/presskopf-mods/robots-rework/issues). We do not read
comments on the Steam Workshop. Name the game version, your other mods, the steps, and what you expected. A log helps. Before
you share one, remove private data such as user names and paths. Security problems go through the
[security policy](https://github.com/presskopf-mods/robots-rework/blob/main/SECURITY.md); how to contribute is in
[CONTRIBUTING.md](https://github.com/presskopf-mods/robots-rework/blob/main/CONTRIBUTING.md).
