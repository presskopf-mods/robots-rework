# Changelog

All notable changes to Robots Rework are listed here. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/), and versions follow
[Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## 1.0.0

First public release. The changes below compare it with Misc. Robots 1.7.0 and Misc. Robots++ 3.9.3.

### Added

- Both mods in one, for RimWorld 1.7. Saves made with the original mods can be loaded.
- Robots shelter in their stations while enemies are on the map and run from enemies that come close. Robots with doctor
  work keep rescuing and treating people. This can be switched off per robot.
- Work priorities per robot in the Robots tab. Robots also appear in the game's own Mechs tab.
- Orders by right click, and bills for a single robot.
- An empty station can take over a robot without a station.
- Alerts for robots that are shut down, need repair, have no station or cannot reach it.
- Slow self-repair on the cells next to the station, not only inside it.
- Gravships: active robots board when "board colony mechs" is on, docked robots fly with their station. Kitchen and Omni robots fish with Odyssey.
- With Ideology, the precept "Mechanoid labor: enhanced" also applies to robots.
- Work with other mods, see the README.

### Changed

- A robot with an empty battery shuts down and keeps its inventory. Before, it was deleted together with everything it had.
- A repair keeps the robot. Before, it was destroyed and replaced by a new one.
- Repairs of robots from tier II on use one matrix of the next lower tier.
- Robots use the game's own work search. Before, they looked at only 200 cells for work such as
  roofing, floor removal, snow clearing and harvesting.
- Stations are built only at the robotics workbench, no longer also at the fabrication bench. Orders from an old save are
  still carried out there.
- Each station needs the research for its tier and for its type.
- ER robots and their stations show a white cross on a green field from tier II on, instead of a red cross, which is a protected
  emblem.
- Traders pay less for a station than with Misc. Robots++: the sell price multiplier is 30 % again, as in Misc. Robots.
- Stations no longer count as exotic goods, where they took the place of other goods. Settlements that sell exotic goods
  can offer one station in addition instead.

### Removed

- The changes that let traders sell AI persona cores and added them to special quest rewards.
- "Basic mechtech" as research without a mechanitor. Finished research stays finished.
- The settings window of Misc. Robots++. It never saved its values.

### Fixed

- Patients no longer wait for a robot doctor that does not exist.
- Values and integrations that had no effect because of typing errors, among them the mining yield of Builder V and the
  work for Allow Tool.
