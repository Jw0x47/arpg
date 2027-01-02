# Ashenfall — First-Person 3D ARPG Master Specification

**Ashenfall** is a complete, deeply replayable **First-Person 3D Action RPG** built in **Unity 6 (`6000.3.30f1`)** combining:
- **Diablo** pillars: atmospheric dark-fantasy sanctuary hub, visceral combat feel, loot fountains with vertical rarity beams, Champion/Rare Elite affix packs, fleeing Treasure Goblins, Shrines, Gambling, Salvage, and multi-phase Act Bosses.
- **Path of Exile** pillars: Active Skill Gems dynamically mutated in 3D space by linked Support Gems, a 48-node + 6-Keystone radial Passive Constellation Web, 5 refillable Utility/Life/Mana Flasks, 7 Currency Orbs for deterministic/random affix crafting, and rollable Tier 1–15 Endgame Waystone Rifts via an Astral Map Device.
- **Minecraft Dungeons** pillars: crisp high-contrast stylized 3D modular architecture, tactile smashable crates/urns & explosive barrels, secret rooms behind destructible walls, punchy knockback/hit-stop, and instantly readable enemy/hazard silhouettes.
- **1st-Person 3D Twist**: articulated dual-hand 3D weapon/offhand viewmodels, true multi-elevation 3D dungeons (stairs, catwalks, bridges over magma/chasms, elevated sniper balconies, vaulted pillar arenas), 360° directional incoming threat indicators, rotating minimap + `Tab` transparent dungeon overlay map, and synthesized spatial 3D audio + adaptive music.

---

## 1. Host & Unity 6 Environment Rules

- **Unity Version**: `6000.3.30f1 (2fdaaa454674)` (LinuxStandaloneSupport & WindowsStandaloneSupport installed).
- **Mandatory Lock Wrapper**: ALWAYS invoke Unity via `./tools/unity-lock.sh ...` (`flock -w 1800 /tmp/arpg-unity.lock`). Never run Unity directly outside the lock; `mothership` has 4 CPU cores / 15 GiB RAM.
- **Offline Built-In Package Manifest (`Packages/manifest.json`)**:
  ```json
  {
    "dependencies": {
      "com.unity.test-framework": "1.6.0",
      "com.unity.ugui": "2.0.0",
      "com.unity.modules.animation": "1.0.0",
      "com.unity.modules.audio": "1.0.0",
      "com.unity.modules.imageconversion": "1.0.0",
      "com.unity.modules.imgui": "1.0.0",
      "com.unity.modules.jsonserialize": "1.0.0",
      "com.unity.modules.particlesystem": "1.0.0",
      "com.unity.modules.physics": "1.0.0",
      "com.unity.modules.screencapture": "1.0.0",
      "com.unity.modules.terrain": "1.0.0",
      "com.unity.modules.terrainphysics": "1.0.0",
      "com.unity.modules.ui": "1.0.0"
    }
  }
  ```
- **Render Pipeline**: Built-in Render Pipeline (fast compilation, deterministic under `-batchmode -nographics` and Xvfb `LIBGL_ALWAYS_SOFTWARE=1 -force-glcore`).
- **Font Rule (Unity 6)**: Always obtain UI/3D runtime fonts via `RuntimeTypeface.Get()` (which loads bundled `Resources/LiberationSans-Regular` and falls back to `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`). Never use `"Arial.ttf"` (removed in Unity 6).
- **Shader Stripping Prevention**: Place ALL custom `.shader` files under `Assets/Resources/Shaders/` and load via `Resources.Load<Shader>(...)` with null-safe fallback to `Shader.Find("Standard")` or `Shader.Find("Sprites/Default")`.
- **Single-Scene Code-Driven Bootstrap**: `Assets/Scripts/Editor/ArpgProjectSetup.cs` creates `Assets/Scenes/Main.unity` via `EditorSceneManager.NewScene(NewSceneSetup.EmptyScene)` containing a single `GameBootstrapper` GameObject and registers it in `EditorBuildSettings.scenes`. All world geometry, lighting, player rig, UI canvases, audio sources, and VFX pools are constructed in C# so parallel workers never contend over `.unity` or `.prefab` YAML files.
- **Meta Files**: Always run Unity import/compile after adding scripts/assets/folders so every `.meta` file is generated and committed alongside its source file.

---

## 2. Assembly Definition (`.asmdef`) Dependency Graph

1. `Assets/Scripts/Core/Ashenfall.Core.asmdef` — no dependencies
2. `Assets/Scripts/Persistence/Ashenfall.Persistence.asmdef` -> `Ashenfall.Core`
3. `Assets/Scripts/Items/Ashenfall.Items.asmdef` -> `Ashenfall.Core`
4. `Assets/Scripts/Progression/Ashenfall.Progression.asmdef` -> `Ashenfall.Core`, `Ashenfall.Items`
5. `Assets/Scripts/Combat/Ashenfall.Combat.asmdef` -> `Ashenfall.Core`, `Ashenfall.Items`, `Ashenfall.Progression`
6. `Assets/Scripts/Presentation/Ashenfall.Presentation.asmdef` -> `Ashenfall.Core`, `Ashenfall.Items`, `Ashenfall.Combat`
7. `Assets/Scripts/Player/Ashenfall.Player.asmdef` -> `Ashenfall.Core`, `Ashenfall.Items`, `Ashenfall.Combat`, `Ashenfall.Presentation`
8. `Assets/Scripts/World/Ashenfall.World.asmdef` -> `Ashenfall.Core`, `Ashenfall.Items`, `Ashenfall.Progression`, `Ashenfall.Presentation`
9. `Assets/Scripts/AI/Ashenfall.AI.asmdef` -> `Ashenfall.Core`, `Ashenfall.Combat`, `Ashenfall.Items`, `Ashenfall.World`, `Ashenfall.Presentation`
10. `Assets/Scripts/UI/Ashenfall.UI.asmdef` -> `UnityEngine.UI`, `Ashenfall.Core`, `Ashenfall.Items`, `Ashenfall.Progression`, `Ashenfall.Combat`, `Ashenfall.World`, `Ashenfall.Persistence`, `Ashenfall.Presentation`
11. `Assets/Scripts/Game/Ashenfall.Game.asmdef` -> all runtime assemblies above
12. `Assets/Scripts/Editor/Ashenfall.Editor.asmdef` (`includePlatforms: ["Editor"]`) -> all runtime assemblies above
13. `Assets/Tests/EditMode/Ashenfall.Tests.EditMode.asmdef` (`optionalUnityReferences: ["TestAssemblies"]`, `includePlatforms: ["Editor"]`) -> all runtime assemblies above
14. `Assets/Tests/PlayMode/Ashenfall.Tests.PlayMode.asmdef` (`optionalUnityReferences: ["TestAssemblies"]`) -> all runtime assemblies above

---

## 3. Core Game Systems & Content Requirements

### 3.1 Three Playable Starting Classes (PoE-style Open Progression)
- **Vanguard** (Strength / Armor / Melee & Shield): starts with *Cleaving Strike* + *Greater Area*, *Shield Bash*, *Leap Slam*.
- **Spellweaver** (Intelligence / Mana / Arcana): starts with *Fireball* + *Multiple Projectiles*, *Frost Nova*, *Arcane Blink*.
- **Shadowblade** (Dexterity / Evasion / Crit Ranged & Dual-Blades): starts with *Phantom Arrow* + *Pierce*, *Whirling Blades*, *Venom Trap*.

### 3.2 First-Person 3D Controller, Camera & Dual-Hand Viewmodels (`Ashenfall.Player`)
- `FirstPersonMotor`: WASD movement, Sprint (`LeftShift`), Jump (`Space`) with coyote time, Directional Dash/Dodge (`LeftAlt` or `V`) with brief i-frames, smooth stair/ramp stepping, optional head-bob.
- `FirstPersonCameraRig`: mouse look (75°–110° configurable FOV), FOV sprint/dash kick, hit-stop freeze frames (35 ms on heavy melee crits), trauma-based directional camera shake, clean cursor lock/unlock transitions on panel open/close.
- `FirstPersonViewModelRig`: articulated left & right hands with dynamically swapped 3D weapon/offhand models matching equipped `MainHand` & `OffHand` (greatsword, axe, warhammer, dagger, bow + arrow draw, crystal staff, rune wand, heater/tower shield), procedural swing combo + glowing swing ribbon mesh, block/parry flash, bow draw/zoom/release, and spell cast recoil.

### 3.3 Skill Gem + Support Link Combat Engine (`Ashenfall.Combat`)
- **15 Active Skill Gems**:
  - Melee: `Cleaving Strike`, `Seismic Slam`, `Whirlwind Cyclone`, `Shield Bash`, `Lacerating Thrust`
  - Ranged/Bow/Dagger: `Phantom Arrow`, `Rain of Arrows`, `Spectral Throw`, `Venom Trap`
  - Spells: `Fireball`, `Chain Lightning`, `Glacial Spike`, `Frost Nova`, `Incinerate Beam`, `Raise Bone Sentinel`
  - Mobility (also accessible on skill bar): `Leap Slam`, `Arcane Blink`, `Whirling Blades` (ensure all 15+ gems are cleanly registered and selectable/socketable across 6 slots: `LMB`, `RMB`, `Q`, `E`, `R`, `F`).
- **12 Support Gems** (up to 3 socketed per active skill slot):
  - `Multiple Projectiles`, `Chain`, `Pierce`, `Fork`, `Greater Area`, `Concentrated Force`, `Faster Attacks/Casting`, `Spell Echo / Multistrike`, `Life Leech`, `Added Fire Damage`, `Added Cold Damage`, `Added Lightning Damage`.
- **Attributes & Defenses**:
  - `Strength` (+Melee Phys %, +Max Life), `Dexterity` (+Attack/Cast Speed %, +Evasion & Crit Chance), `Intelligence` (+Spell Damage %, +Max Mana & Elemental Resist).
  - `Armor` (diminishing hit formula), `Evasion` (entropy-based dodge), `Block Chance` + timed active **Perfect Parry**, `Fire/Cold/Lightning/Chaos Resistances` (base cap 75%, raisable by Keystones/Legendaries), `Energy Ward / Barrier`.
- **6 Status Ailments**: `Ignite`, `Chill`, `Freeze` (immobilize + shatter on death), `Shock` (+% incoming damage), `Poison` (stacking chaos DoT), `Bleed` (physical DoT amplified while moving).
- **5 Refillable Flasks (`1`–`5`)**: `Crimson Life Flask`, `Azure Mana Flask`, `Quicksilver Sprint Flask`, `Granite Iron-Skin Flask`, `Quartz Phasing/Crit Flask`.

### 3.4 Itemization, Loot Beams, Currency Crafting & Salvage (`Ashenfall.Items`)
- **10 Equipment Slots**: `MainHand`, `OffHand`, `Helm`, `Chest`, `Gloves`, `Boots`, `Belt`, `Amulet`, `RingLeft`, `RingRight` + 60-slot Inventory Bag + 3-Tab Shared Stash.
- **6 Rarities**: `Common` (White), `Magic` (Blue, 1–2 affixes), `Rare` (Gold, 3–6 affixes + procedural title), `Legendary` (Orange, 4–6 affixes + unique power + lore), `Set` (Emerald, 3 Sets × 4 pieces with 2-piece & 4-piece bonuses), `Mythic` (Crimson, Endgame Rift Guardian drops with dual unique powers).
- **24 Unique/Legendary Powers** actually wired into `CombatEngine` (magma wave on slam, chain lightning on crit, frost nova on parry, fire trail on dash, corpse explosion on kill, mana shields 30% damage, +1 Bone Sentinel, arrows split on crit, etc.).
- **7 Currency Crafting Orbs & Salvage**: Salvaging yields *Scrap*, *Arcane Dust*, *Veiled Crystals*, and orbs: *Transmutation*, *Alteration*, *Regal*, *Chaos Orb*, *Exalted Orb*, *Socket Chisel*, and *Essence of Ember/Rime/Storm*.
- **3D World Loot Presentation**: Physical drop arc, vertical glowing **Rarity Loot Beams**, distinct drop chimes, minimap star marker for Legendary/Mythic drops, world-space hover nameplates, cyclic **Loot Filter** (`All` / `Magic+` / `Rare+` / `Legendary+`).

### 3.5 Passive Constellation Web & Progression (`Ashenfall.Progression`)
- Levels 1–50 XP progression (+1 Passive Point/level + quest skill book rewards), hard-capped at Level 50.
- **48 Interconnected Passive Nodes** in a radial constellation web (Martial, Arcana, Shadow, Hybrid rings).
- **6 Build-Defining Keystones**: *Blood Pact*, *Iron Bulwark*, *Elemental Equilibrium*, *Glass Sovereign*, *Arcane Capacitor*, *Tempest Step*.

### 3.6 Multi-Elevation 3D Sanctuary, Campaign Acts & Endless Endgame (`Ashenfall.World` & `Ashenfall.AI`)
- **Emberhold Sanctuary (3D Hub)**: *Forge-Master Brom* (Salvage & Currency Crafting), *Lyra the Gemcutter* (Skill/Support Gems), *Vesper the Mystery Broker* (Gambling), *Quartermaster* (Vendor), *Shared Stash Chest*, *Combat Training Dummies* (live floating DPS), *Campaign Waypoint Gate*, *Astral Map Device*.
- **Multi-Elevation `DungeonGenerator3D`**: Seeded 3D rooms with lower crypts/lava pits, wide stone stairs, elevated archer balconies/catwalks with railings, bridges over chasms, vaulted pillar arenas, locked boss gates, destructible secret walls, 5 Shrine types (*Frenzy, Conduit Lightning, Invulnerability, Fortune, Haste*), Chests, Cursed Wave Chests, Smashable Urns/Crates, and Explosive Barrels.
- **3 Campaign Acts + Bosses**:
  - Act I: *Sunken Catacombs* (Floors 1–2 -> **Malakor, the Bone Sovereign**)
  - Act II: *Frostspire Bastion* (Floors 1–2 -> **Vaelith, Archon of Rime**)
  - Act III: *Cinderforge Caldera* (Floors 1–2 -> **Ignaroth, the Shattered Titan**)
- **Endgame**: *Astral Waystone Rifts* (Tiers 1–15) with craftable/rollable map modifiers, 0%–100% rift progress bar, and **Astral Rift Guardian** encounters dropping Mythic/Legendary gear & higher-tier Waystones.
- **12 Monster Archetypes + Treasure Goblin + 9 Elite Affixes**: Melee swarms, balcony archers, summoners, leaping hounds, shield-knights blocking frontal hits, teleporting wisps, suicide bombers, heavy slam golems, beam cultists, gargoyles, revenants, and fleeing Treasure Imps/Goblins. Champion (Blue) & Rare (Gold) elites roll 1–4 affixes: *Molten*, *Arcane Laser Beam*, *Frozen Pulse*, *Vampiric*, *Mortar*, *Teleporter*, *Shielding*, *Hasted*, *Avenger*.

### 3.7 Procedural 3D Art, Shaders, VFX & Spatial Audio (`Ashenfall.Presentation`)
- Multi-submesh bevelled/textured procedural 3D meshes (`ProceduralMeshLibrary`, `ArticulatedModelBuilder` — no bare default Unity cubes/capsules as final characters or props!).
- Procedural seamless albedo/bump textures (`ProceduralTextureLibrary`).
- Custom ShaderLab shaders in `Assets/Resources/Shaders/`.
- Pooled ParticleSystem spell/loot/impact VFX (`VfxPoolDirector`).
- 25+ synthesized spatial 3D SFX clips + 3-layer adaptive music (`Sanctuary`, `Exploration/Combat`, `Boss`).

### 3.8 UI & Persistence (`Ashenfall.UI` & `Ashenfall.Persistence`)
- Title Screen (3 Save Slots, Class Picker, Hardcore toggle, Seed option, Options, Controls).
- 1st-Person HUD: Health & Mana Orbs, 6-Skill Bar + Support Pips + Cooldown Sweeps, 5-Flask Belt, XP Bar, Dynamic Crosshair + Hit/Crit ticks + 360° Directional Threat/Damage Arcs, Top-Center Enemy/Elite/Boss Health Bar & Affix tags, Top-Right Rotating Minimap + `Tab` Transparent Dungeon Overlay Map, Floating 3D Damage/Crit/Ailment Numbers, Massacre Streak Banner, Quest Tracker, Loot Nameplates.
- Panels: Inventory & 10-Slot Paperdoll + Side-by-Side Comparison Tooltips + Full Stat Sheet (`I`), Skill Gems & Support Links (`K`), Pan/Zoom 48-Node Passive Constellation Web (`P`), Quest & Waypoint Travel (`J`), Crafting/Salvage Bench, Gambling/Vendor Shop, 3-Tab Shared Stash, Astral Map Device UI, Death Screen (Respawn / Hardcore memorial), Act Victory Screen, Pause & Options (`Esc` / `F1`).
- Atomic JSON persistence (`SaveManager`) respecting `ASHENFALL_SAVE_DIR` env override for isolated tests.

---

## 4. Verification & Showcase Contract

### CLI Flags (implemented in `Assets/Scripts/Game/`)
- `-batch-smoke`: Initializes game headless, validates core loop transitions, prints pass marker, exits `0`.
- `-visual-showcase <dir>`: Deterministic camera/state showcase capturing **8 real `1280x720` PNG screenshots** via `WaitForEndOfFrame` `ReadPixels` -> `EncodeToPNG()` into `<dir>` and exiting `0`:
  1. `01-title-class-select.png`
  2. `02-emberhold-sanctuary-hub.png`
  3. `03-act1-catacombs-combat.png`
  4. `04-act2-frostspire-multishot.png`
  5. `05-act3-cinderforge-boss.png`
  6. `06-inventory-paperdoll-tooltips.png`
  7. `07-skill-gems-support-links.png`
  8. `08-passive-constellation-web.png`

### Release Gates
1. **EditMode tests**: `ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults /tmp/arpg-editmode.xml -logFile /tmp/arpg-editmode.log` (`failed="0"`, `total >= 35`).
2. **PlayMode tests**: `ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform PlayMode -testResults /tmp/arpg-playmode.xml -logFile /tmp/arpg-playmode.log` (`failed="0"`, `total >= 12`).
3. **Standalone Builds**: `./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -executeMethod Ashenfall.Editor.ArpgProjectSetup.BuildAllStandalone -quit -logFile /tmp/arpg-build.log` producing `Builds/Linux64/Ashenfall.x86_64` and `Builds/Win64/Ashenfall.exe`.
4. **Xvfb 3D Capture**: `./tools/xvfb-capture.sh Builds/Linux64/Ashenfall.x86_64 docs/screenshots` producing all 8 `1280x720` PNGs.
5. **Clean Git + Remote Push**: `origin/main` on `https://github.com/Jw0x47/arpg` equals local `HEAD`, no missing `.meta` files, no `Builds/` or `Library/` committed.

---

## 5. v2 Overhaul Specification — Bug Fixes & Vault Hunters 3rd Edition (`VHSMP S4`) 3D Spatial Redesign

### 5.1 Bug Fix 1 — Multi-Resolution UI Alignment (`Passive Constellation` & `Map`)
- **Root Cause**: `AshenfallUI.OnGUI()` sets `GUI.matrix = Matrix4x4.TRS(offset, Quaternion.identity, Vector3.one * scale)`. Inside `GUI.BeginGroup(...)` (`Passives()` and `Map(bool large)`), `Line(...)` called `GUIUtility.RotateAroundPivot(...)`, which computes `GUIClip.Unclip(pivot)` in unscaled logical `1280×720` space and left-multiplies the scaled `GUI.matrix`, producing a `(1 - scale) * (I - R) * unclippedPivot` displacement whenever resolution != `1280×720` (e.g., `1600×900`, `1920×1080`, `2560×1440`) and rotating clipping rects.
- **Required Fix**:
  - Remove **every** `GUIUtility.RotateAroundPivot` call in `Assets/Scripts/UI/`.
  - Add a software anti-aliased canvas buffer (`UiCanvasBuffer` in `Assets/Scripts/UI/UiArt.cs`) and rasterize:
    - `Passives()` links directly into a `798×554` `Texture2D` (dirty-cached by pan, zoom, and allocation state) in exact group-local `(0..798, 0..554)` coordinates matching `points[node.Id]`.
    - `Map(bool large)` rooms, tunnels, room-tier borders, elevation glyphs (`▲` above / `●` same / `▼` below), and the player directional chevron into dedicated `Texture2D` buffers (`MiniFloors` & `LargeMapBuffer`) with exact pixel alignment and rectangular clipping at every aspect ratio/resolution.
  - For dynamic rotated primitives outside `BeginGroup` (`Title()` sun rays, `Reticle()` crosshair ticks & 360° threat arcs), track `groupDepth` and post-multiply `GUI.matrix = previous * Matrix4x4.TRS(new Vector3(x, y, 0), Quaternion.Euler(0, 0, angle), Vector3.one)`.
  - Run `./tools/xvfb-capture.sh` at **`1600×900`** (`scale = 1.25`) so non-`1.0` scaling is always visually verified!

### 5.2 Bug Fix 2 — Mid-Swing Alternate/Off-Hand Weapon Pop & 2H Weapon Handling
- **Root Cause**: `FirstPersonViewModelRig.Animate(...)` computed `float rest = (1 - guard) * (1 - pulse) * (1 - recoil);` using `pulse` (the **right-hand** swing curve) to scale `left`'s resting downward offset (`-.13f * rest`), yanking the off-hand weapon/shield `+0.13m` into camera view halfway through every main-hand swing! In addition, `RefreshEquipment()` rendered `off` even with Two-Handed main weapons (`Bow`, `Greatsword`, `Warhammer`, `Staff`), attaching `off` onto the bowstring hand when holding a Bow, and deferred `Object.Destroy` without `SetActive(false)` first.
- **Required Fix**:
  - Remove `(1 - pulse)` and `(1 - recoil)` from `left`'s off-hand rest pose; `left` only rises during active `guard` (`C` block/parry), empty-hand two-handed spell cast, or explicit alternating off-hand slashes when dual-wielding (`1H MainHand` + `OffHand == WeaponType.Dagger`).
  - Define `IsTwoHanded(WeaponType)` (`Greatsword`, `Warhammer`, `Staff`, `Bow`): hide `off` (`off.gameObject.SetActive(false)`) whenever `IsTwoHanded(MainHand)` is true, and prevent/auto-unequip incompatible off-hand items with 2H weapons.
  - Immediately call `SetActive(false)` before `Armory.Free(...)` in `RefreshEquipment()`, and verify across `t = 0, 0.25, 0.5, 0.75, 1.0` that no alt weapon pops into view mid-swing.

### 5.3 Vault Hunters 3rd Edition / Remastered 3D Spatial & Gameplay Loop
1. **Non-Linear Compass Grid of Huge Multi-Tier Cubic 3D Vault Rooms (`Ashenfall.World`)**:
   - Connected **2D N/S/E/W grid of rooms** (loops + branches + `N / E / S / W` compass plaques over archway tunnels) starting from the **Entry Extraction Portal Room**.
   - Huge cubic 3D spaces (`36m–42m` wide, `-6m` sunken cellar to `+18m` overhead rafters):
     - **4 Common Room Templates**: *Sunken Cistern & Rafters*, *Central Spire / World-Pillar Atrium*, *Split Canyon & Crisscross Sky-Bridges*, *Tiered Citadel Amphitheater*.
     - **Challenge Rooms** (Crimson/Violet runic arches): *Forge Foundry*, *Frozen Gauntlet*, *Cursed Ossuary* — dense Champion spawners & high-tier Ornate/Gilded clusters.
     - **Omega Rooms** (1–2 rare jackpot rooms per Vault, Radiant Gold/Emerald arches, zero ambient spawners): *Blacksmith's Sky-Forge* (6–8 Ornate/Gilded chests), *Living Canopy Sanctuary* (Living chests on upper branches), *Crystal Motherlode Cavern* (Vault Ore pillars & Coin Piles).
     - **Embedded Side Dungeon Doors** (golden skull crest, tucked on rafters/crypts, unsealing high-danger Champion sub-chambers with 3–5 Ornate/Gilded/Altar chests) & **Patron God Altars** (*Ember / Rime / Storm / Void* micro-trials for Patron Blessings + Altar Treasure Chests).
     - **Traversal**: Stairs, stepped parkour ledges, sky-bridges, and glowing **Arcane Updraft Jump Pads** launching players `+13m` up into rafters.
2. **Localized 3D POIs, Destructible/Fizzling Spawners, 5 Specialized Chests, Coin Piles & Vault Ores (`Ashenfall.World` & `Ashenfall.AI`)**:
   - **No ambient empty-corner spawns**: Each room places **5–8 3D POIs** across cellar (`-6m`), ground (`0m`), mezzanine (`+6.5m`), and rafters (`+13m`).
   - Combat POIs house visible **3D Runic Cage Spawners** (`WorldTarget`, destructible!) that activate inside a `12m` 3D sphere, pulsing waves & VH-style **Crown Champions**. Players can shatter the Spawner directly for bonus Essence or finish its wave budget until it fizzles.
   - **5 Specialized Vault Chests** (distinct 3D geometry/colors & targeted loot tables): `Wooden`, `Ornate` (gear/legendaries/chisels/chaos/exalted), `Gilded` (currency/gold/catalysts), `Living` (XP/essence/skill & support gem unlocks/passive shards), `Altar/Treasure` (guaranteed Legendary/Set/Mythic). Plus **Stacked Gold Coin Piles** and **Glowing Vault Ore Clusters**.
3. **3D Aim-Directed Mobility, Air-Jump, Ledge-Mantle, Plunge Slams & Hunter Sense (`Ashenfall.Player` & `Ashenfall.Combat`)**:
   - **3D Aim-Directed Dash (`LeftAlt` / `V`)** along full 3D `Camera.transform.forward` (with upward lift assist).
   - **Air-Jump (`Space` mid-air)** (1 baseline, +1 with `TempestStep`/mobility) + **automatic smooth Ledge-Mantle** + zero fall damage.
   - **3D `ArcaneBlink`** & **Plunge-Scaled `LeapSlam`** (up to `+75%` damage & `+45%` radius scaled by vertical drop distance).
   - **Hunter Sense (`H` 10s pulse, `Shift+H` cycles filter: `All / Objectives / Ornate / Gilded / Living / Spawners`)**: reveals POIs, chests, spawners, dungeon doors, and objectives through walls/floors/ceilings with distance & `▲/▼` elevation arrows.
4. **5 Dynamic Vault Objectives, Vault Timer, Extraction Loop, `3×3` Vault Bingo (`B`) & Bounty Table (`Ashenfall.Game`, `Ashenfall.World`, `Ashenfall.UI`)**:
   - **Objectives**: `Monoliths` (ignite 3–5 across tiers), `Braziers` (ignite & defend multi-tier waves), `Elixir Rush` (randomized jackpot sources -> 100% -> touch spawned **Purple Lodestone**), `Scavenger Hunt` (HUD checklist turned in at **Scavenger Altar**), `Guardian/Boss Hunt` (multi-tier Boss Sanctum with perimeter ledges & updraft jump pads).
   - **Vault Timer**: `15:00` countdown (+`01:30` Clockwork Hourglass Shrines; toggleable `Relaxed Vault Timer` in Options). Extract at Entry Portal / Lodestone for **Vault Run Summary Screen** & **Completion Vault Crate** (*Standard / Gilded / Omega*).
   - **`3×3` Vault Bingo (`B` toggle)**: Seeded 3D vault challenge grid; completed Bingo lines upgrade Completion Crate tier.
   - **Emberhold Bounty Table**: 3 claimable/rerollable Vault Bounties in Sanctuary.

### 5.4 v2 Verification & 10-Screenshot `1600×900` Showcase Contract
- **EditMode Tests**: `failed="0"`, `total >= 180` (covering new v2 Core DTOs, viewmodel/mobility math, dungeon grid/POI/spawner/objective generation, specialized chest tables, Bingo & Bounty progression).
- **PlayMode Tests**: `failed="0"`, `total >= 45` (explicit multi-res UI alignment checks at `1280×720`, `1600×900`, `1920×1080`, mid-swing viewmodel off-hand visibility checks at `t = 0, 0.25, 0.5, 0.75, 1.0`, 3D Aim-Dash / Air-Jump / Updraft elevation, Spawner shatter, all 5 Vault Objectives, Hunter Sense, and Bingo Completion Crates).
- **10 Rendered `1600×900` Screenshots via `./tools/xvfb-capture.sh`**:
  1. `01-title-class-select.png` (`1600×900`)
  2. `02-emberhold-sanctuary-bounty.png` (showing Bounty Table & Hub)
  3. `03-vault-common-vertical-poi.png` (huge multi-tier room with rafters, updraft pad, spawner & specialized chests)
  4. `04-vault-hunter-sense-beacons.png` (through-wall `H` beacons with `▲/▼` elevation & distances)
  5. `05-vault-mid-swing-viewmodel.png` (exact `t = 0.5` melee swing proving NO off-hand weapon pop!)
  6. `06-vault-omega-or-challenge-room.png` (dramatic Omega or Challenge room cluster)
  7. `07-vault-boss-sanctum-tiers.png` (elevated boss sanctum + boss fight)
  8. `08-vault-tab-compass-map-1600x900.png` (crisp pixel-aligned holographic `Tab` compass map & Bingo HUD)
  9. `09-passive-constellation-1600x900.png` (crisp pixel-aligned Passive Constellation Web at `1600×900`!)
  10. `10-inventory-or-bingo-card-1600x900.png` (`B` `3×3` Vault Bingo Card / Vault Run Summary or Inventory at `1600×900`)

---

## 6. v3 Overhaul Specification — Pure Vault Loop, Streamlined VH Kit, OD&D/VH3 Tactile Looting, Lethal Combat & Sightline-Breaking Room Archetypes

### 6.1 Pillar A — Pure Vault Hunter Loop (Kill the Campaign)
- Eliminate the 3-Act linear dungeon Campaign (`Act I–III` Floor 1/2 progression, locked Waypoint travel, Act-III Waystone Rift gatekeeping, Quest Journal clutter). The entire game centers on **Emberhold Sanctuary (Vault Hub) <-> Direct Vault Expeditions**.
- **Core Data (`Assets/Scripts/Core/VaultLayout.cs`, `SaveData.cs`, `WorldData.cs`)**:
  - Append `public enum VaultTheme { SunkenCrypts, FrostspireCaverns, CinderforgeFoundry, VerdantOvergrowth, AstralCitadel }`.
  - Add `VaultTheme Theme;`, `int CrystalTier = 1;`, and modifiers support on `DungeonLayoutData` (alongside existing `Waystone` field for append safety).
  - Append `public int SelectedVaultTheme = -1;` (`-1` = Random Biome) and `public int SelectedVaultObjective = -1;` (`-1` = Random Objective) on `CharacterState`.
  - Append `VaultInteractionKind.VaultPortal` (if needed) and `TargetKind.Plunder` on `WorldData.cs`.
- **Emberhold Sanctuary Hub (`WorldRuntime.Sanctuary()`)**:
  - Replace `"Campaign Waypoint"` and locked `"Astral Map Device"` with:
    - **Vault Portal**: interacting (`G`) launches `OpenVault()` immediately using the hero's current Altar selection (random theme/objective by default).
    - **Vault Altar**: opens the unified **Vault Altar Crystal Selector** (`PanelId.Quests` / `PanelId.Waypoint` / `PanelId.MapDevice`, accessible via `J` in Sanctuary or `G` on the Altar) to pick `VaultTheme` biome, `VaultObjectiveKind`, or Random, and launch the Vault.
  - Keep **Bounty Table**, **Brom** (Craft/Salvage), **Lyra** (Vault Abilities & Augments), **Vesper** (Gamble), **Quartermaster** (Trade), **Shared Stash**, and **3 Training Dummies**.
- **Pure Vault Session (`AshenfallGameDirector.cs`, `GameActions.cs`, `GameVault.cs`, `GameProgression.cs`)**:
  - `StartHero` always spawns living heroes in `ActId.Sanctuary` (never resumes old Campaign floors 1/2).
  - `Travel(ActId)` returns `false` for non-Sanctuary acts (Campaign dungeons cannot be entered).
  - `OpenVault(int? seed = null, VaultObjectiveKind? objective = null, VaultTheme? theme = null)` rolls deterministically across all **5 `VaultTheme` biomes** when unspecified, and sets `Data.AreaName = $"{ThemeDisplayName(Layout.VaultTheme)}  •  Lv {Monsters.Level}"`.
  - Pressing `J` in Sanctuary opens the Vault Altar; pressing `J` inside a Vault opens `PanelId.Bingo`.

### 6.2 Pillar B — Streamlined Vault Hunter Kit
- Replace the overwhelming 18 active gems × 12 support gems × 6 slots + 5 flasks + `C` block matrix with a tight, readable kit:
  - **`LMB` — Weapon Attack** (`0` Mana, breaks chests/ores/cages & hits enemies; driven automatically by equipped `MainHand` weapon: melee -> `CleavingStrike` with +25% cleave radius & heavy knockback on 2H Greatsword/Warhammer; `Bow` -> `PhantomArrow`; `Staff`/`Wand` -> `0`-mana crisp Arcane/Ember bolt via `GlacialSpike` or weapon bolt).
  - **`RMB` (and `C` alias) — Active Guard & Timed Parry (or Bow Zoom-Draw)**: holds shield/weapon guard (65%–85% frontal damage reduction scaling with `BlockChance`, 0.22s opening **Perfect Parry** window negating 100% damage and staggering/chilling attacker); with `Bow`, `RMB` draws a zoomed piercing power-shot.
  - **`R` or `1` — Single Refillable Vault Healing Potion** (`Hero.FlaskCharges[0]`, 3 charges max): heals `45% MaxLife` instantly + `15% MaxLife` over `3s` and cleanses `Bleed` & `Poison`. Refills `+1` charge on **Living Chest** or **Shrine**, and to `3/3` in Emberhold Sanctuary.
  - **`Q`, `E`, `F` — 3 Active Vault Ability Slots from a Curated 6-Ability Roster (`VaultAbilityCatalog`)**, each unlocked from Level 1 with **2 freely toggleable Augments** (keep all existing `SkillId` & `SupportGemId` enum entries intact for save compatibility):
    1. **`LeapSlam` ("Vault Leap")** — Augment A (`GreaterArea`): **Tremor** (+45% radius & heavy knockback) | Augment B (`AddedFireDamage`): **Magma Crater** (fire burst & Ignite).
    2. **`FrostNova` ("Frost Nova")** — Augment A (`GreaterArea`): **Deep Freeze** (+40% radius & `2.4s` Freeze) | Augment B (`FasterAttacksCasting`): **Snap Chill** (30% faster CD & temporary Cold Ward on cast).
    3. **`SpectralThrow` ("Piercing Javelin")** — Augment A (`MultipleProjectiles`): **Javelin Volley** (3 javelins fan) | Augment B (`ConcentratedForce`): **Impaling Spear** (+60% dmg & heavy pin knockback).
    4. **`Fireball` ("Ember Fireball")** — Augment A (`MultipleProjectiles`): **Cinder Scatter** (3 fireballs) | Augment B (`GreaterArea`): **Concussive Blast** (+50% radius & knockback).
    5. **`ChainLightning` ("Chain Lightning")** — Augment A (`Chain`): **Arc Surge** (+3 jumps) | Augment B (`FasterAttacksCasting`): **Static Overload** (faster CD & interrupts enemy melee windups).
    6. **`ArcaneBlink` ("Phase Blink")** — 3D aim-teleport granting `1.75s` Phasing + `+25%` Move Speed. Augment A (`FasterAttacksCasting`): **Ghost Veil** (`2.6s` Phasing + `+40%` sprint, lower CD) | Augment B (`AddedLightningDamage`): **Storm Blink** (larger arrival shockwave that Shocks guards).
  - Default `Q / E / F` slots:
    - **Vanguard**: `Q` Vault Leap, `E` Piercing Javelin, `F` Frost Nova
    - **Spellweaver**: `Q` Ember Fireball, `E` Frost Nova, `F` Phase Blink
    - **Shadowblade**: `Q` Piercing Javelin, `E` Phase Blink, `F` Chain Lightning
  - Streamlined `K` **Vault Abilities** UI: top row shows 3 large `Q/E/F` slots + `LMB` Weapon & `RMB` Guard summary; below are 6 clean Ability Cards with 2-button Augment toggle. Streamlined HUD `Belt()`: `LMB` Weapon | `RMB` Guard | `Q/E/F` | `R` Potion (`3/3` pips).

### 6.3 Pillar C — OD&D/AD&D Loot-Mob Separation + Vault Hunters 3rd Edition Tactile Looting
- **Guard Monsters Drop ZERO Loot, Gold, XP, Elixir, or Scavenger Relics**:
  - Normal, Champion, and Rare guards grant **nothing** on kill (`Killed()`). Only the rare fleeing `TreasureGoblin` drops bonus coins/gems, and defeating the `GuardianHunt` Boss completes the objective and unseals **3 Guardian Hoard Altar Chests** in the Sanctum.
- **Zero-Kill Objectives, Bingo & Bounties**:
  - `ElixirJackpot` rolls ONLY from plunder sources (`Chests`, `OrnateChests`, `GildedChests`, `LivingChests`, `CoinPiles`, `VaultOres`).
  - `ScavengerHunt` 4th relic (`ChampionCrest` enum preserved, displayed as `"Runic Geode"` / `"Ore Crest"`) drops 100% from **Vault Ores** (`>= ScavengerNeeds[3]` guaranteed per seed).
  - `Braziers` and `PatronAltar`: `8.0s` Proximity Ritual Timer (`9m` range) — **either** slay defenders **or** survive/kite/freeze near the lit ritual for `8.0s`.
  - Bingo tiles & Bounties roll exclusively from treasure, exploration, spawner-shatter, and objective kinds (no raw `Kills`/`Champions` grind).
- **OD&D Plunder XP & Extraction Haul Bonus (`VaultRewards.cs`)**:
  - Coin Pile: `35..65 + 2*level` Gold + matching Plunder XP.
  - Wooden Chest: `15..25 + level` Gold, `25 + 3*level` Plunder XP, rolled gear drop, Scavenger Goblet.
  - Ornate Chest: `55 + 5*level` Plunder XP, Rare/Legendary drop, Chaos/Exalted/Chisel orb, Scavenger Goblet.
  - Gilded Chest: `50..90 + 3*level` Gold, `60 + 5*level` Plunder XP, 5 Dust, 2 Crystals, 3 Orbs, Scavenger Idol.
  - Living Chest: `95 + 8*level` Plunder XP, +1 Essence, **+1 Vault Potion Charge**, 40% Passive Point shard (up to cap), Scavenger Spore.
  - Vault Ore: `45 + 4*level` Plunder XP, 6 Scrap, 2 Crystals, 1 Socket Chisel, Scavenger Geode/Crest.
  - Altar Chest: `120 + 8*level` Plunder XP, guaranteed Legendary/Set/Mythic drop.
  - **Extraction Haul Bonus (`VaultRunSummaryData.ExtractionBonusXp`)**: Extracting awards **`+50%` of run Plunder XP**. Dying/timeout forfeits bonus & crate.
- **VH3 Tactile Looting (`VaultRuntime.cs`, `WorldLoot.cs`, `UiVault.cs`, `SpatialAudioDirector.cs`)**:
  - **Multi-chest POI clusters**: 2–4 tight containers per POI site (10–14 chests/ores in Omega rooms) + **1–2 pre-spawned standing POI guards** (`Layout.Spawns`) watching high-tier clusters.
  - **Weapon-smashable containers (`TargetKind.Plunder`)**: `CoinPile`/`Wooden` break in 1 swing (or `G`); `Ornate`/`Gilded`/`Living`/`VaultOre` break in 2 swings (or 1 heavy Slam/Fireball, or `G`) with crack jolt & spark burst so one wide cleave cracks a whole cluster.
  - **3D Plunder Fountain + Vault Magnet**: Commit rewards atomically while spawning 4–7 staggered (`0.045s`) 3D spinning `PlunderToken` meshes curving into the player at `18–28 m/s` within `6m`, playing ascending-pitch `Cue.PlunderPop` (`1.00x..1.36x`). `WorldLoot` gear pops upward and auto-vacuums within `4.8m` after `0.32s` when passing `LootFilter` and bag has room (keeping manual `G` pickup intact).
  - **Scrolling HUD Plunder Feed**: Lower-left ticker showing up to 6 coalesced (`2.4s`) recent pickup rows with color-coded icons and fade.

### 6.4 Pillar D — Real Lethality, Aggressive Guards & Unmistakable 1st-Person Damage UX
- **Remove Passive Invincibility**:
  - Active guard only (`r.Blocked = Blocking` with frontal `105°` check; `BlockChance` improves active block mitigation from `65%` to `85%`).
  - Remove free starter `MaxWard = 15` on `Spellweaver`.
  - Baseline `LifeRegen = 0.35f/s`.
  - Always publish `DamageNumberEvent` (`OnPlayer = true`) AND `PlayerDamagedEvent` whenever `r.DamageDealt > 0 || r.Absorbed > 0`.
- **Faster, Deadlier Vault Guards + Tracking Melee + OD&D Leash**:
  - Speeds: `Swarmer 5.6`, `Hound 6.5`, `Bomber 5.7`, `Gargoyle 5.0`, `Revenant 4.8`, `Brute 4.5`, `ShieldKnight 4.0`, `Wisp 4.6`, `Archer 3.6`, `Golem 2.9`, `Boss 4.0`.
  - Base power: `Swarmer 14`, `Archer 18`, `Summoner 16`, `Hound 19`, `ShieldKnight 24`, `Wisp 17`, `Bomber 38`, `Golem 36`, `BeamCultist 16`, `Gargoyle 22`, `Revenant 21`, `Brute 26`, `Boss 28`.
  - **Tracking `HazardShape.MeleeSwipe`** for `Swarmer`, `ShieldKnight`, `Revenant`, `Brute` (`0.22s–0.30s` windup, `1.1m` lunge forward, tracks caster forward until strike, `1.35m–1.65m` radius). `Bolt` speed `26 m/s`, `0.32s` windup.
  - Keep `SpawnerData.ActivationRadius = 12` (unit test contract), reduce cage wave interval from `4.0s` to `2.4s`.
  - **Guard Leash**: Non-boss guards pulled `> 36m` from `HomePosition` with no LOS for `3.5s` disengage and return home.
- **Unmistakable 1st-Person Damage Feedback**:
  - **Full-screen crimson impact flash** (`HurtFlashAlpha` `0.38..0.82`, decaying `0.55s`), `6px` crimson screen-frame flash, directional crimson border arc & wedge pointing to attacker, LIFE orb trailing damage-lost ghost bar (`0.75s`).
  - **Low-Life pulse (`< 38% MaxLife`)**: pulsing crimson vignette (`0.22 + 0.14 * sin(t*7)`), red ring around LIFE orb, `LOW LIFE  •  [ R ] DRINK POTION` alert when charges > 0.
  - Camera trauma on player hit `0.42..0.92` with `11°` roll kick + viewmodel flinch.
  - Non-spatial 2D `Cue.Hurt` crunch (`gain = 0.96f, spatial = false`).

### 6.5 Pillar E — Sightline-Breaking 3D Room Archetypes & 5 Vault Biome Palettes
- **5 Distinct Biome Palettes (`WorldPalette(ActId, VaultTheme?)`)**: `SunkenCrypts` (moss-slate/teal), `FrostspireCaverns` (glacial blue-white/cyan), `CinderforgeFoundry` (soot basalt/magma-orange), `VerdantOvergrowth` (sandstone/moss/amber-green), `AstralCitadel` (obsidian/gold/indigo).
- **Mandatory Central Sightline Obstruction**: Every non-Entry Vault room blocks `Physics.Raycast` between S<->N `(0, 1.7, -18.5) <-> (0, 1.7, +18.5)` and W<->E `(-18.5, 1.7, 0) <-> (+18.5, 1.7, 0)` with solid interior architecture. Connecting `Tunnel` corridors include a central offset stone baffle pillar (`8m` pocket around `2.2m` pier).
- **10 Bespoke `VaultRoomCatalog` Blueprints** shared by `VaultGenerator`, `VaultArchitecture`, AND `VaultSurfaces` (100% nav/geometry sync across all 4 vertical tiers `-6m`, `0m`, `+6.5m`, `+13m`):
  1. `SunkenCistern` — Walled Aqueducts & central `12×12m` Sluice Tower.
  2. `CentralSpire` — Crooked Village Keep & 3 enclosed 2-story houses with walkable roofs.
  3. `SplitCanyon` — Jagged diagonal Mesa Gorge & mine trestles.
  4. `CitadelAmphitheater` — Common: Labyrinthine Reliquary Library; Boss: Bastion Sanctum with 4 L-shaped cover walls + 3 locked Guardian Hoard Altar Chests.
  5. `ForgeFoundry` — Twin `10×10×15m` Blast Furnaces & slag channels.
  6. `FrozenGauntlet` — Shattered opaque glacier maze over `-6m` crevasse.
  7. `CursedOssuary` — Nested concentric tomb walls with staggered doorways.
  8. `SkyForgeOmega` — Grand Master's Citadel Workshop (10–12 Ornate/Gilded chests).
  9. `LivingCanopyOmega` — Colossal `11m` Hollow World-Tree Trunk (10–12 Living chests).
  10. `MotherlodeOmega` — Crystal Geode Caverns (12+ Vault Ores & Coin Hoards).

### 6.6 v3 Verification & 10-Screenshot `1600×900` Showcase Contract
- **Hard Non-Regression Rules**: Zero `RotateAroundPivot` in `Assets/Scripts/UI/`, always obtain UI/3D runtime fonts via `RuntimeTypeface.Get()` (which loads bundled `Resources/LiberationSans-Regular` and falls back to `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`), never use `"Arial.ttf"`, custom shaders in `Assets/Resources/Shaders/`, off-hand never pops mid-swing.
- **EditMode Gate**: `failed="0"`, `total >= 190` (updated `VaultGenerationTests` for plunder-only `ElixirJackpot` & Vault-Ore `ScavengerNeeds[3]`, `CoreContractTests`, `VaultRulesTests`).
- **PlayMode Gate**: `failed="0"`, `total >= 85` (zero-kill Vault plunder & extraction, `LMB` cluster smashing & `4.8m` Vault Magnet auto-vacuum, sightline obstruction raycasts across all 10 room templates, tracking melee lethality + `RMB` guard/parry + `HurtFlashAlpha > 0.35`, `Q/E/F` + `R` potion, `1600×900` UI alignment checks).
- **Standalone Builds + Batch Smoke + 10 `1600×900` PNGs**:
  1. `01-title-class-select.png`
  2. `02-emberhold-vault-hub.png`
  3. `03-vault-sightlines-village-keep.png`
  4. `04-vault-distinct-biome-canyon-or-foundry.png`
  5. `05-vault-chest-smash-magnet-looting.png`
  6. `06-vault-damage-taken-crimson-vignette.png`
  7. `07-vault-hunter-sense-beacons.png`
  8. `08-vault-abilities-streamlined-ui.png`
  9. `09-vault-tab-compass-map-1600x900.png`
  10. `10-passive-constellation-or-summary-1600x900.png`

---

## 7. v4 Overhaul Specification — Open Ruined Landscape with Enclosed Buildings & Roofed Sub-Crypts + Store `Sell All` / `Item Lock` / `Salvage All`

### 7.1 Option A Spatial Architecture (`Ashenfall.World`, `Ashenfall.AI`, `Ashenfall.UI`)
- **Open-Sky Vault Districts & Horizon**:
  - Vault rooms are outdoor ruined valley districts (`y = 0` courtyard grounds, `8m–11.5m` crenelated perimeter ramparts backed by invisible `y = 22m` flight bounds, and no full-room ceiling lid).
  - `Architecture.VaultHorizon()` surrounds the valley with a sunken abyss/water/magma basin (`y = -18m`), distant biome mountain crags (`215–255m`), and ruined aqueduct arches (`~210m`).
  - Connected districts join across `Architecture.OpenCauseway()` — a **`24m`-wide, `16m`-long open-air stone bridge** (`y = 0`, curbs at `±12.2m`, central `2.2m` milestone monument at `right * 0.4m` preserving wide `10m+` open lanes, and **zero overhead tunnel ceiling**).
- **Enclosed Enterable Buildings & Roofed `-6m` Subterranean Crypts (`VaultRoomCatalog`)**:
  - `VaultRoomCatalog.EnclosedBuilding(...)` constructs 4-wall interior structures with `4.0m`-high enterable doorway openings and solid roofs (`VaultRoomCatalog.Roofs`) and records their 2D bounds in `VaultRoomCatalog.BuildingFootprints`.
  - Every non-Entry room template (`SunkenCistern`, `CentralSpire`, `SplitCanyon`, `CitadelAmphitheater`, `ForgeFoundry`, `FrozenGauntlet`, `CursedOssuary`, `SkyForgeOmega`, `LivingCanopyOmega`, `MotherlodeOmega`, plus `Boss`) retains:
    - a continuous, torchlit, **roofed `-6m` subterranean crypt** (`y = -6..0` enclosed beneath the `y = 0` courtyard slab) with at least one `-6m` POI, AND
    - at least one **enclosed above-ground building POI** inside `BuildingFootprints` under a solid roof (`<= 8m`), AND
    - unobstructed **Arcane Updraft** launch pads (`y = 0` clear of walls and roofs up to `13.5m`) and connected `3`-ramp stair geometry (`-6 <-> 0 <-> +6.5 <-> +13m`).
  - `SpatialNavigator3D` / `VaultSurfaces` routes seamlessly from outdoor courtyards across `24m` causeways (`InPassage` / `PassageWaypoint`), through building doorways, and down stairs into `-6m` crypts.
  - `WorldRuntime.VaultInteriorView(int roomIndex)` frames an interior camera pose inside an enclosed building or crypt POI under a real ceiling; `UiMap` renders `BuildingFootprints` outlines onto the minimap and `Tab` compass map.

### 7.2 Store `Sell All`, `Item Lock`, and Brom `Salvage All` (`Ashenfall.Core`, `Ashenfall.Items`, `Ashenfall.UI`, `Ashenfall.Game`)
- **Item Lock (`ItemData.Locked`)**:
  - Append-only serialized `public bool Locked;` field on `ItemData` persisted across `SaveManager` JSON round-trips.
  - `InventoryService.ToggleLock(CharacterState hero, int index)` toggles `Locked`. Exposed via `UiActions.ToggleLock` in `PanelId.Inventory`, `PanelId.Vendor`, `PanelId.Crafting`, and `PanelId.Stash`, plus right-click (`RMB`) on any bag grid slot and dedicated Lock/Unlock buttons.
  - Single `InventoryService.Sell(hero, index)` and `ItemGenerator.Salvage(hero, index)` reject locked items (returning `false` and preserving item, gold, and materials).
- **Quartermaster Bulk Sell (`InventoryService`)**:
  - `InventoryService.PreviewSellBulk(CharacterState hero, Rarity maxRarity)` returns `(int count, int gold)` for all non-empty, unlocked items with `Rarity <= maxRarity` without mutating state.
  - `InventoryService.SellBulk(CharacterState hero, Rarity maxRarity)` validates overflow safety, credits exact gold, removes matching unlocked items (leaving all `Locked` items untouched), and invokes `InventoryService.DeliverPending(hero)` so `PendingItems` auto-deliver into freed bag slots.
  - Quartermaster `TRADE` panel exposes live **`Sell ≤ Magic`**, **`Sell ≤ Rare`**, and **`Sell All`** (`Rarity.Mythic`, requiring two-click confirmation when unlocked `Legendary+` gear would be sold).
- **Forge-Master Brom Bulk Salvage (`ItemGenerator`)**:
  - `ItemGenerator.CountSalvageBulk(CharacterState hero, Rarity maxRarity)` returns the count of unlocked items with `Rarity <= maxRarity`.
  - `ItemGenerator.SalvageBulk(CharacterState hero, Rarity maxRarity)` awards per-item Scrap, Arcane Dust, Veiled Crystals, and Currency Orbs, removes matching unlocked items while preserving `Locked` items, calls `InventoryService.DeliverPending(hero)`, and returns `(int count, int scrap, int dust, int crystals)`.
  - Brom `SALVAGE` section exposes **`Salvage ≤ Magic`**, **`Salvage ≤ Rare`**, and **`Salvage All`** (`Rarity.Mythic`, two-click confirm when unlocked `Legendary+` gear is present).

### 7.3 v4 Verification & 10-Screenshot `1600×900` Showcase Contract
- **PlayMode & Verification Suites**: `Assets/Tests/PlayMode/OpenWorldAndStoreTests.cs` verifies macro open-sky courtyards & `24m` causeways, roofed `-6m` sub-crypts & enclosed building POIs + `SpatialNavigator3D` routing across all 10 non-Entry templates + Boss, and end-to-end `ToggleLock` / `SellBulk` / `SalvageBulk` / `DeliverPending` / save persistence. `GameVerification.Smoke()` additionally exercises `ToggleLock`, locked `Sell`/`Salvage` rejection, `SellBulk(Magic/Mythic)`, and `SalvageBulk(Rare)`.
- **10 Rendered `1600×900` PNGs (`GameVerification.Showcase`)**:
  1. `01-title-class-select.png`
  2. `02-emberhold-vault-hub.png`
  3. `03-open-valley-village-vista.png`
  4. `04-enclosed-crypt-or-interior-room.png`
  5. `05-vault-chest-smash-magnet-looting.png`
  6. `06-vault-damage-taken-crimson-vignette.png`
  7. `07-quartermaster-sell-all-locked-gear.png`
  8. `08-vault-abilities-streamlined-ui.png`
  9. `09-vault-tab-compass-map-1600x900.png`
  10. `10-passive-constellation-1600x900.png`

---

## 8. v5 Playtest Hardening — Solid Under-Stair Floors, Open-Sky Updraft Terraces, Player Bow Removal & Level 1–50 Combat Lethality

### 8.1 Under-Stair Floor Holes & Updraft `+13m` Sky-Terraces (`Ashenfall.World`)
- **Zero Void Holes Under Ground-Supported Stairs (`VaultArchitecture.cs`, `VaultRoomCatalog.cs`)**:
  - `VaultRoomCatalog` retains `plan.Decks` cutouts for AI `VaultSurfaces` ramp disambiguation while `VaultArchitecture.VaultRoom` always emits continuous physical floor slabs under the `-6 -> 0` crypt stairs (`[-11, -7] × [-16, -4]` at `y = -6`) and the `0 -> 6.5` courtyard stairs (`[7, 11] × [3, 14]` at `y = 0`), backed by 6-slice stepped `Basalt` under-stair plinths stopping `0.36m` below the treads.
  - `BossLayout` SW Bastion doorway moves to its North wall `(0, -15, 3.4)` away from the `-6 -> 0` stairwell drop, with a courtyard cover pillar at `(-14.5, 0, 1.4)`.
- **Unobstructed Updraft Launch Shafts & `+13m` Sky-Terrace Landings (`VaultRoomCatalog.cs`, `VaultSculpture.cs`, `VaultRuntime.cs`)**:
  - Every `Pad` (and `Boss` `SecondPad`) across all 12 room layouts (`Entry`, `Boss`, and all 10 `VaultRoomTemplate`s) has a `1.45m` XZ vertical launch cylinder clear of `Walls`, `Roofs`, and upper `Decks` (`y = 0.2..18m`) adjacent to a connected `+13m` landing balcony (`PadLanding` / `SecondPadLanding`).
  - `WorldSculpture.Pad` adds non-colliding rising cyan/gold wind-rings and vertical filaments reaching `y = 12.4m`; `VaultArchitecture.VaultRoom` flanks each `+13m` landing lip with `1.9m` glowing Sky-Landing Beacon Gateposts; Hunter markers label pads `"Updraft • +13m Sky Terrace"`.
- **Guarded Pack Density (`VaultGenerator.cs`)**: Guarded non-Wooden, non-Entry chest clusters spawn `2` standing guards (`3` in `Challenge` rooms) with mixed `Archer`/`Hound`, `Brute`/`ShieldKnight`, and `Revenant` packs.

### 8.2 Player Bow Removal & Save-Safe Migration (`Ashenfall.Core`, `Items`, `Combat`, `Player`, `UI`, `Game`)
- `WeaponType.Bow` preserves its enum ordinal in `GameIds.cs` for JSON save safety (and remains untouched on 3rd-person monster `Archer` visuals), while `IsTwoHanded` covers only `{ Greatsword, Warhammer, Staff }`.
- `ItemGenerator` excludes `WeaponType.Bow` from `MainHandWeapons`; `Swallowtail` (`SplitArrowsOnCrit`) becomes a `WeaponType.Dagger` relic splitting twin `SkillId.SpectralThrow` blades on `Projectile | Melee` crits; **Shadowblade** starts with dual `WeaponType.Dagger` (`MainHand` + `OffHand`).
- `InventoryService.ResolveHands` and `InventoryService.NormalizeStash` migrate any legacy saved `WeaponType.Bow` items across `Equipment`, `Inventory`, `PendingItems`, and `Stash` to `WeaponType.Dagger`.
- `FirstPersonCameraRig`, `FirstPersonViewModelRig`, `Armory`, `CombatEngine`, `SkillExecution`, `UiHud`, and `UiProgression` remove player bow-draw/bowstring/arrow state so `RMB` / `C` universally Guards/Parries (`0.22s` parry window). `UiHud.Orb` fixes integer rounding so displayed `LIFE`/`MANA` never exceeds max.

### 8.3 Level 1–50 Combat Lethality Rebalance (`Ashenfall.AI`, `Ashenfall.Combat`)
- Raised base monster HP/power and replaced linear level scaling with quadratic curves (`hpScale = 1 + .14*L + .0068*L^2`, `powerScale = 1 + .10*L + .0020*L^2`, rank multipliers `3.0` Rare / `1.85` Champion, Boss base `1320`/`950` HP and `42` power) so neither geared nor undergeared packs die in 1 shot and unblocked hits remain threatening across Levels 1–50.
- Added `1.6s` post-thaw `freezeImmune` diminishing returns (converting immediate re-freeze to `Chill`), `MonsterDirector.AlertPack` (`9.5m` unobstructed aggro propagation), `21m` sight range (`24m` boss), and tighter enemy attack cooldowns.
- Rebalanced skill spam/CC/Ward: `FrostNova` (`1.55x`, `5.4m`, `4.2s` CD, `0.85s` / `1.45s` freeze, `Snap Chill` `10%` Cold Ward), `LeapSlam` (`2.25x`, `3.0s` CD), `Fireball` (`1.3x`, `0.65s` CD), `SpectralThrow` (`1.35x`, `0.65s` CD), `CleavingStrike` (`1.45x`), `.72x` per-bolt multiplier on `MultipleProjectiles` Vault abilities, and Ward recovery (`wardDelay = 5s`, `12%/s`).

---

## 9. v6 Polish — Z-Fighting Elimination, Low-Profile Updraft Pads & Classless Freeform Builds

### 9.1 Z-Fighting Elimination (`Ashenfall.Player`, `Ashenfall.World`)
- **Viewmodels (`Armory.cs`)**: Eliminated coplanar face overlaps on 1st-person hands (vambrace depth, proud brass cuffs, offset palm backplate, knuckle & thumb bands) and weapons (hilt leather grip, sword/dagger spine & fuller, axe/warhammer brass & ink cheeks).
- **Mitered Polygonal Rings (`Stonework.cs`)**: Replaced `Ring`'s overlapping rotated `Box` segments with a continuous `count`-segment mitered ring with verified outward face winding.
- **Rooms, Roofs, Walls & Causeways (`VaultRoomCatalog.cs`, `VaultArchitecture.cs`, `VaultSculpture.cs`, `WorldSculpture.cs`)**:
  - `VaultRoomCatalog.Add` calls `Cut` before `AddPiece` so flat decks at the same `Floor` never overlap (preserving the `6.5 -> 13` stair-channel cut at `y = 6.5`); `EnclosedBuilding` trims E/W walls to `[z0 + T, z1 - T]` so corners never overlap. Added EditMode test `VaultRoomCatalogNeverProducesOverlappingFlatDecksOrWallCorners`.
  - `BuildRoof` skips duplicate flat-roof geometry on non-Entry rooms where walkable `Deck` slabs already exist.
  - `VaultRoom` / `FacadeVisual` keep full-height `s.Solid` colliders while visually stopping walls, crypt pillars, watch-shack piers, and doorway lintels `0.602m` beneath overlapping `Deck` slabs (and suppressing protruding trim bands on narrow `<= 0.65m` jamb end-caps).
  - `Boundary` caps `-6..0` subterranean crypt `Basalt` visuals under `OpenCauseway` (`-0.82m`) and outer ramparts (`-0.02m`); `OpenCauseway` insets visual deck/runner/curb ends inside the junction seams; `Stair` narrows visual backing/treads/rails inside `4m` collision bounds.
  - Inset minor overlapping faces on `WorldSculpture.SkullDoor` bars (`3.96m`) and `WorldSculpture.Chest` lid slats (`1.62m`).

### 9.2 Low-Profile Updraft Pads (`VaultSculpture.cs`)
- Removed the 4 tall floating wind-rings (`3.2–12.6m`) and `11.7m` vertical pillars from `WorldSculpture.Pad`, retaining the low-profile glowing floor pad and ground-level chevrons/wisps while keeping all `VaultRoomCatalog` vertical clearance cylinders and `+13m` landing terraces intact.

### 9.3 Classless Character System (`Core`, `Items`, `Progression`, `Persistence`, `UI`, `Game`)
- Removed static `Vanguard / Spellweaver / Shadowblade` selection, per-class hidden stat bonuses, and class UI labels across Title Screen, Save Slots, Continue/Memorial card, Inventory header, and Death/Victory screens. Players name their Vault Hunter directly in `"CREATE CHARACTER"` (default `"Wayfarer"`) and build freely through Vault Abilities (`K`), Passive Constellation (`P`), and gear (`I`).
- Unified `ProgressionService.ResolveStats` baseline (`+6 STR/DEX/INT`, `+20 Armor/Evasion`, `+1.5 ManaRegen`, `MaxWard = 0`, `LifeRegen = 0.35`), unified `ItemGenerator.EquipStarter` (`Axe` + `HeaterShield` + `Chest`, `Inventory.Count == 0`), and unified `VaultAbilityCatalog.ApplyDefaults` (all 6 abilities & augments unlocked; `Q = LeapSlam`, `E = SpectralThrow`, `F = FrostNova`).
- Preserved `enum Class` and `CharacterState.Class` as an ignored legacy JSON field and relaxed `SaveManager.Valid` so existing v1–v5 character saves load seamlessly. Updated Controls menu text to `"Guard or parry incoming hits"`.

---

## 10. v7 Overhaul — Zero-Overlap 3D Coplanarity Audit, 10-Slot `Ring/Bag/Magnet`, Onboarding Stat Tiers, Melee/`Wand` + Passive Shields, `RMB` 4th Ability & OSRS XP Curve

### 10.1 Automated Zero-Overlap 3D Z-Fighting Elimination (`Armory`, `World`, `ZFightingAuditTests`)
- Added `Assets/Tests/EditMode/ZFightingAuditTests.cs` (`CoplanarOverlapScanner`) using plane-bucketed Sutherland-Hodgman 2D clipping to enforce **0 coplanar overlapping triangles** across:
  1. `Armory.Hand` (`-1`, `+1`) and every `WeaponType` (`Greatsword`, `Axe`, `Warhammer`, `Dagger`, `Bow`, `Staff`, `Wand`, `HeaterShield`, `TowerShield`).
  2. All sculpted props (`Reliquary`, `Chest`, `Cage`, `Pad`, `SkullDoor`, `Table`, `Portal`, `Vendor`, `Shrine`, `Target`, `Relic`).
  3. `ActId.Sanctuary`, `Entry`, `Boss`, all 10 `VaultRoomTemplate`s, `-6m` and `+13m` `DungeonDoorData` side chambers, and connected `OpenCauseway` links.
- Resolved `DungeonDoor` side-chamber floor/wall overlap against `Boundary` (`z = 20..21`), stacked `VaultArchitecture.Deck` soffit/stringcourse/tile layers cleanly, offset `FacadeVisual` bay reliefs and inset corner bands, and separated overlapping trims across `Armory`, `Architecture`, `VaultSculpture`, and `WorldSculpture`.

### 10.2 Save Version 2 & Unloadable Legacy Saves (`Core`, `Persistence`, `UI`, `Game`)
- Removed `enum Class` and `CharacterState.Class` entirely (no legacy migration code).
- Bumped `SaveData.CurrentVersion = 2` and `SharedStashData.CurrentVersion = 2`. Incompatible slot files display **Incompatible legacy save** on the Title Screen with a 1-click **Delete Legacy Save** button; incompatible v1 `stash.json` resets cleanly to empty v2.

### 10.3 10-Slot `Ring / Bag / Magnet` Gear, Tight Base Pickup & Slot-Scoped Onboarding Tiers
- `Slot` layout: `MainHand, OffHand, Helm, Chest, Gloves, Boots, Amulet, Ring, Bag, Magnet`.
- Base inventory starts at **`20` slots** (`GameLimits.BaseBagSize = 20`, max `60` via equipped `Bag` items; unequip/shrink below carried count is rejected; locked rows display dimmed in the grid).
- Base pickup radius starts at **`1.35m`** (`GameLimits.BasePickupRadius = 1.35f`). `Magnet` items grant `+PickupRadius` (driving both `WorldLoot` pull and `PlunderToken` magnet range) and exclusively carry `ItemRarityPercent` and `PlunderBonusPercent` (scaling gold, crafting mats, and Plunder XP).
- Added slot-scoped, 3-tier level-gated affix pools (`Lv 1–9` core basics, `Lv 10–21` build shapers, `Lv 22+` deep scaling) and capped early Rare affix counts. Quartermaster stocks all 10 slots from Level 1.

### 10.4 Melee-Only `LMB`, Stat-Stick `Wand`, Purely Passive Shields, `RMB` 4th Ability & OSRS XP Curve
- Retired player ranged weapons (`Bow` / `Staff` remain only for 3rd-person monster visuals). Player `MainHandWeapons` are `{ Greatsword, Axe, Warhammer, Dagger, Wand }` (`IsTwoHanded` = `{ Greatsword, Warhammer }`).
- `Wand` deals low melee damage (`1.5 + 0.35*Lv`) while granting large implicit caster stats (`SpellDamagePercent`, `CooldownRecoveryPercent`, `ManaRegen`) and `2.5×` rolled caster affixes.
- Shields (`HeaterShield`, `TowerShield`) provide purely passive entropy-based `BlockChance` (`StatMath.Block`, capped at `75%`, mitigating direct hits by `60%` and preventing knockback/ailments; `Winter's Answer` triggers Frost Nova on block with `2.5s` cooldown). Removed active `SetBlocking`, `Blocking`, and `Parrying`.
- **`SkillSlot.RMB`** becomes the **4th Vault Ability slot** (`RMB / Q / E / F`, defaulting to `RMB = ArcaneBlink`, `Q = LeapSlam`, `E = SpectralThrow`, `F = FrostNova`), reusing the crisp 6-tile HUD belt (`LMB, RMB, Q, E, F, R`) and showing 4 clickable slots in `Vault Abilities (K)`.
- **OSRS-Style XP Scaling**: `RequiredXP(level) = RoundToInt(100 * 2^((Clamp(level, 1, 50) - 1) / 5))`, doubling every 5 levels (`100` at Lv 1 → `77,605` for Lv 49→50, hard-capped at Lv 50 with no Paragon levels).
