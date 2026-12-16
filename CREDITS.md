# Silent World — 3D Asset Credits & Licenses

All imported external 3D models in `Assets/ImportedAssets/` are licensed under **Creative Commons Zero (CC0 1.0 Universal)** / public domain or permissive open-source licenses with no runtime DRM or login gates. Because *Silent World* uses a dark acoustic-sonar silhouette aesthetic (`Mat_DarkSilhouette`), models are rendered with lightweight matte dark shaders and outline highlights via `SonarFx`.

## Architecture, Furniture & General Props (CC0 1.0)
- **KayKit: Dungeon Remastered 1.0** — Kay Lousberg (`kaylousberg.com`)  
  Repository: `https://github.com/KayKit-Game-Assets/KayKit-Dungeon-Remastered-1.0`  
  License: CC0 1.0 Universal  
  Used for: Modular walls, arched/doorway walls, pillars, hinged doors, gates, wood/tile floors, stone/wood staircases, barrels, stacked crates, chests, keys, candles.
- **KayKit: Furniture Bits 1.0** — Kay Lousberg (`kaylousberg.com`)  
  Repository: `https://github.com/KayKit-Game-Assets/KayKit-Furniture-Bits-1.0`  
  License: CC0 1.0 Universal  
  Used for: Double bed, cabinets, couch, armchair, coffee table, dining table, wooden chairs, bookshelves, books, standing/table lamps, picture frames.
- **KayKit: Restaurant Bits 1.0** — Kay Lousberg (`kaylousberg.com`)  
  Repository: `https://github.com/KayKit-Game-Assets/KayKit-Restaurant-Bits-1.0`  
  License: CC0 1.0 Universal  
  Used for: Refrigerator, kitchen counters/sink, stove, pots, and pans (used for kitchen stealth cover & sound-trap props).

## Detailed Riddle & Horror Props (CC0 1.0)
- **Poly Haven (`polyhaven.com`)**  
  License: CC0 1.0 Universal  
  Used for:
  - `GrandfatherClock.fbx` (1k FBX — Central Foyer chime riddle)
  - `ElectricalBreakerBox.fbx` (1k FBX — Breaker A/B/C panels)
  - `IndustrialPipes.fbx` (1k FBX — Basement Boiler Room industrial pipes)

## Rigged & Animated Horror Enemies (CC0 / Open Source)
- **511action / descent-3d-assets** (Quaternius / open CC0 monster rigs)  
  Repository: `https://github.com/511action/descent-3d-assets`  
  Used for:
  - `CreepCreature.glb` — Rigged humanoid horror creature with embedded skeletal animations (`Idle1_Action`, `Walk1_Action`, `Walk2_Action`, `Roar_Action`, `Punch_Action`, etc.) powering **The Stalker**.
  - `Demon.gltf` — Rigged monster with embedded animations (`Idle`, `Walk`, `Run`, `Punch`, `Death`, etc.) powering **The Shadow** corner hazards.

## Multi-Part Procedural Mesh Fallbacks
- **Grand Piano**, **Combination Safe (Dial Chassis)**, and **Steam Shutoff Valve Wheels** were authored cleanly in C# as multi-part Unity mesh/transform hierarchies inside `MansionSceneBuilder.cs` (Blender CLI was unavailable on the workstation).

## Horror Sound Effects & Dark Ambience (`Assets/Resources/Audio/Horror/`)
- **Horror Sound Effects Library** — Little Robot Sound Factory (`www.littlerobotsoundfactory.com` via OpenGameArt.org)  
  License: Creative Commons Attribution 3.0 (CC-BY 3.0)  
  Used for: Dark mansion & menu ambience loops, basement industrial boiler & drip loops, 3D spatial creaks/whispers/crows/gate noises, monster growls & attacks, terrified player breathing, damage impact, item pickup, and Victory/Game Over cues.
- **Horror Hit Soundpack 1** — `psychhead_` (via OpenGameArt.org)  
  License: CC0 1.0 Universal (Public Domain)  
  Used for: Movie-style sub-bass alert booms (`Stinger_Alert_Boom`), high-pitched jumpscare screeches (`Stinger_Scare_High`), and tension impact hits.
