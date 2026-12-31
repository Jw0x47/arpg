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
- **Font Rule (Unity 6)**: ALWAYS use `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`. NEVER use `"Arial.ttf"` (removed in Unity 6).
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
- Levels 1–50 XP progression (+1 Passive Point/level + quest skill book rewards) + infinite Paragon Mastery post-50.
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
