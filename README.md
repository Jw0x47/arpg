# Ashenfall

A single-player, first-person action RPG built in Unity 6. Begin in Market Square and explore [six connected faction districts](#faction-districts-and-salvage).

[Playtest guide](docs/PLAYTEST.txt) · [Build and verify](#build-and-verify)

## Start playing

Run `Builds/Linux64/Ashenfall.x86_64` or `Builds/Win64/Ashenfall.exe`. Open the game normally. The packaged player loads Harvest from Resources. It requires no connection to Studio.

Pick a character slot and leave Hardcore off for the first trip. Use **P** to invest in attributes, **B** to choose a contract and **Tab** to find your route home. Leave Market Square to start the 20-minute expedition. Return to the gold arch and press **G** to bank your progress. The next expedition uses a fresh seed. Press Esc and choose **Copy playtest details** to reproduce a route in Studio via `/?seed=NUMBER`.

The following vault sections document legacy development and regression fixtures. The current controls, save locations and progression are in the [playtest guide](docs/PLAYTEST.txt).

Ashenfall has **no fixed classes**. Every Vault Hunter starts with the same balanced baseline (`Axe` + `Heater Shield` + `Chest`, `20` bag slots, `1.35m` pickup radius, all 6 Vault Abilities & Augments unlocked in **K**, and `RMB` = *Phase Blink*, `Q` = *Vault Leap*, `E` = *Piercing Javelin*, `F` = *Frost Nova*) — shape your build freely through spells, augments, the 48-node Passive Constellation (**P**), and plundered gear (**I**).

| Create character (classless) | Emberhold Vault Hub |
| --- | --- |
| [![Save slots, classless character creation with name input, Hardcore and seed controls](docs/screenshots/01-title-class-select.png)](docs/screenshots/01-title-class-select.png) | [![Vault Portal, Bounty Table, Brom and Lyra in Emberhold](docs/screenshots/02-emberhold-vault-hub.png)](docs/screenshots/02-emberhold-vault-hub.png) |

## Controls

| Input | Action |
| --- | --- |
| Mouse / WASD | Look / move |
| Left Shift / Space | Sprint / jump. Press Space again in midair for an air jump. Tempest Step gives a second air jump. |
| Left Alt or V | Dash where you aim in 3D, including up or down |
| Left mouse (`LMB`) | Melee weapon attack (0 mana). Smashes chests, coin piles, ores, and Runic Cages. (`Wand` trades physical damage for big caster bonuses.) |
| RMB / Q / E / F | Cast your four slotted Vault Abilities |
| R or 1 | Drink your refillable **Vault Healing Potion** (3 charges; cleanses Bleed & Poison) |
| G | Interact with portals, NPCs, chests, altars, and ground items |
| Z | Cycle loot filter through All, Magic+, Rare+, and Legendary+ |
| H / Shift+H | Pulse Hunter Sense for 10 seconds / cycle All, Objectives, Ornate, Gilded, Living, and Spawners |
| Tab / B | Toggle the transparent compass map / open or close Vault Bingo |
| I / K / P / J | Gear and stats / Vault Abilities & Augments / Passives / Vault Altar (in hub) or Bingo (in vault) |
| Right-click (`RMB` in UI grid) | Toggle **Item Lock** on any bag slot (protects gear from single and bulk sell/salvage) |
| Esc / F1 | Close a panel or pause / options |

Opening a menu pauses combat and releases the cursor. Options include field of view (75–110°), head bob, sensitivity, inverted look, volume, and **Relaxed Vault Timer**.

## Vaults

Vaults use a branching, looping N/S/E/W grid of **10 distinct open-sky ruined valley room architectures** across **5 biome palettes**: *Sunken Crypts*, *Frostspire Caverns*, *Cinderforge Foundry*, *Verdant Overgrowth*, and *Astral Citadel*. Open-air `24m`-wide stone causeways span a sunken horizon basin framed by distant mountain crags and aqueduct ruins, while every non-entry district pairs open-sky courtyards (`y = 0`) and upper terraces (`+6.5m`, `+13m`) with **enterable roofed buildings** (village houses, sluicehouses, smeltery halls, chapels, bastions, and hollow world-trees) and a continuous, torchlit **roofed `-6m` subterranean crypt** beneath.

| Verdant Overgrowth — Open Valley Village | Cinderforge Foundry — Enclosed Interior Hall |
| --- | --- |
| [![Open-sky valley courtyard, 24m causeways, 2-story village houses and bell-tower vista](docs/screenshots/03-open-valley-village-vista.png)](docs/screenshots/03-open-valley-village-vista.png) | [![Inside an enclosed roofed chamber looking at a guarded multi-chest cluster under a solid ceiling](docs/screenshots/04-enclosed-crypt-or-interior-room.png)](docs/screenshots/04-enclosed-crypt-or-interior-room.png) |

**Traversal and Hunter Sense.** Step onto a glowing low-profile cyan **Arcane Updraft** floor pad (under clear open sky and glowing `+13m` landing gateposts overhead) to launch 13 metres straight up onto the adjacent upper Sky-Terrace balcony. Ground-supported staircases sit over continuous solid floor slabs and stepped stone plinths with no void holes beneath. Move into a reachable lip while descending to mantle automatically — there is no fall damage. Press **H** to reveal chests, ores, coin piles, spawners, updrafts, and objectives through walls (**▲** above, **▼** below, **●** level).

**Combat lethality and defenses.** Guarded non-wooden chest clusters are watched by mixed packs of 2–3 standing guards (3 in Challenge rooms) that share `9.5m` unobstructed pack aggro, close aggressively with tracking melee swings, resist chain-freezing (`1.6s` post-thaw Chill conversion), and scale quadratically across Levels 1–50 so packs stay dangerous and survive ability openers. Shields block **passively** (entropy-based `Block Chance %`, mitigating direct hits by `60%` and preventing knockback/ailments without holding a key); Ward waits `5s` before recharging at `12%/s`. Taking damage triggers a vivid crimson edge vignette, directional hit wedge, camera roll kick, non-spatial impact crunch, and trailing LIFE orb drain bar. Below 38% life, a pulsing crimson warning prompts **[ R ] DRINK POTION**.

[![Pixel-aligned 1600x900 Tab compass map showing open districts, building footprints and vertical targets](docs/screenshots/09-vault-tab-compass-map-1600x900.png)](docs/screenshots/09-vault-tab-compass-map-1600x900.png)

## Plunder and loot

Ashenfall separates **killing monsters from earning loot**, inspired by classic OD&D/AD&D treasure-as-XP play and Vault Hunters 3rd Edition tactile looting:

- **Guards drop zero loot, gold, or XP.** Monsters exist to guard treasure clusters and pressure you. Slipping past, freezing, blinking, or knocking guards away to steal treasure and extract is a completely viable way to play. *(Only rare fleeing Treasure Goblins carry extra coins/crystals, and defeating the Guardian Hunt boss unseals its 3 Guardian Hoard Altar Chests.)*
- **Smashable multi-chest POI clusters & Magnet gear.** Attack chests, coin piles, and vault ores directly with **LMB** (or **G** to quick-open). Coin piles and Wooden chests shatter in 1 hit; Ornate, Gilded, Living, and Vault Ores crack in 2 hits (or 1 heavy Slam/Fireball). Rewards burst out as spinning 3D tokens with an ascending pitch cascade and home in within your **Magnet** pickup range (base `1.35m`, expandable via equipped `Magnet` items that also exclusively carry `Item Rarity %` and `Plunder Bonus %` for gold, materials, and Plunder XP). A scrolling **Plunder Feed** tracks recent pickups on the lower left.

[![Mid-swing hammer smashing a chest cluster with airborne plunder tokens, loot beams, and stable off-hand shield](docs/screenshots/05-vault-chest-smash-magnet-looting.png)](docs/screenshots/05-vault-chest-smash-magnet-looting.png)

| Source | Reward |
| --- | --- |
| Coin Pile | Gold (`35–65 + 2×Lv`) and matching Plunder XP |
| Wooden Chest | Gold, Plunder XP (`25 + 3×Lv`), rolled gear drop, Scavenger Goblet |
| Ornate Chest | Plunder XP (`55 + 5×Lv`), Rare/Legendary gear, Chaos/Exalted/Chisel orb, Scavenger Goblet |
| Gilded Chest | Gold, Plunder XP (`60 + 5×Lv`), 5 Arcane Dust, 2 Veiled Crystals, 3 currency orbs, Scavenger Idol |
| Living Chest | Plunder XP (`95 + 8×Lv`), +1 Essence, **+1 Vault Potion charge**, chance at a Passive Point shard, Scavenger Spore |
| Vault Ore | Plunder XP (`45 + 4×Lv`), 6 Scrap, 2 Veiled Crystals, +1 Socket Chisel, Scavenger Geode/Crest |
| Altar Chest | Plunder XP (`120 + 8×Lv`), guaranteed Legendary, Set, or Mythic gear |

### Objectives, extraction & Bingo

Every run starts with a **15:00** timer (Clockwork Hourglasses add **+01:30** and refill potion charges) and rolls one of five Vault Objectives — all completable without grinding mobs:

- **Monoliths**: Ignite 3–5 monoliths across the vertical tiers.
- **Braziers**: Light 3 braziers; either defeat both waves or survive/kite within `9m` until the `8s` ritual completes.
- **Elixir Rush**: Gather elixir from plunder sources (chests, coin piles, ores — with a random `4×` jackpot source). At 100%, touch the Purple Lodestone to extract immediately.
- **Scavenger Hunt**: Gather Goblets (Wooden/Ornate), Idols (Gilded), Spores (Living), and Geodes/Crests (Vault Ores), then turn them in at the Scavenger Altar in Entry.
- **Guardian Hunt**: Reach the northern Bastion Sanctum and defeat the Guardian to unseal three Guardian Hoard Altar Chests.

Extracting alive awards an **OD&D Extraction Haul Bonus (`+50%` of run Plunder XP)**; completing the objective and extracting also awards a **Completion Crate** upgraded by completed **3×3 Vault Bingo (`B`)** lines (*0 lines: Standard/Rare*, *1 line: Gilded/Legendary*, *2+ lines: Omega/Mythic*). Runic Cages activate within `12m` and pulse waves every `2.4s`; shattering a cage directly yields `+1 Essence`.

The **Bounty Table** in Emberhold holds three persistent plunder/exploration/objective contracts you can claim for gold and XP or reroll.

## Abilities and builds

Open **K** (**Vault Abilities**) to customize your kit. Your **LMB** attack is always melee (`Wand` keeps fast close-range hits at ~30% damage in exchange for huge `Spell Damage %`, `Cooldown Recovery %`, and `Mana Regen` caster bonuses; player bows and ranged staves are retired). Shields are purely passive **Block Chance %** off-hands, freeing **RMB** as a **4th Vault Ability slot**. All **6 curated Vault Abilities** are unlocked from level one for your four active slots (**RMB**, **Q**, **E**, **F**), each with two freely toggleable Augments:

- **Vault Leap** (*Tremor* / *Magma Crater*) — 3D plunge slam that scales harder from higher ledges.
- **Frost Nova** (*Deep Freeze* / *Snap Chill*) — Freeze guards solid around treasure or gain temporary Cold Ward.
- **Piercing Javelin** (*Javelin Volley* / *Impaling Spear*) — Piercing ranged javelin that cracks distant clusters.
- **Ember Fireball** (*Cinder Scatter* / *Concussive Blast*) — Explosive blasts for packs and chest clusters.
- **Chain Lightning** (*Arc Surge* / *Static Overload*) — Arcing shock bolts; *Static Overload* interrupts melee windups.
- **Phase Blink** (*Ghost Veil* / *Storm Blink*) — 3D aim-teleport with phasing and sprint burst to slip past guards.

| Streamlined Vault Abilities (`K`) | Passive Constellation (`P`) |
| --- | --- |
| [![Vault Abilities panel with LMB summary, RMB/Q/E/F slots and 6 two-augment cards](docs/screenshots/08-vault-abilities-streamlined-ui.png)](docs/screenshots/08-vault-abilities-streamlined-ui.png) | [![Pixel-aligned 1600x900 Passive Constellation web with Elemental Equilibrium selected](docs/screenshots/10-passive-constellation-1600x900.png)](docs/screenshots/10-passive-constellation-1600x900.png) |

**Equipment (`Ring / Bag / Magnet`), Onboarding Tiers, Item Lock & Bulk Store/Salvage.** Equip **10 clean gear slots** (`MainHand`, `OffHand`, `Helm`, `Chest`, `Gloves`, `Boots`, `Amulet`, `Ring`, `Bag`, `Magnet`) featuring 24 legendary powers, dual-power Mythics, and three 4-piece Sets. Base inventory starts at **20 slots** and expands up to **60** via equipped **Bag** items (unequipping/shrinking below carried count is blocked); **Magnet** items expand pickup radius above **`1.35m`** and exclusively roll `Item Rarity %` and `Plunder Bonus %`. Affix pools are **slot-scoped and level-gated** so early gear focuses on readable core stats before unlocking Mana/Ward/Crit/Resistances (`Lv 10+`) and Chaos/Leech/Crit Multiplier/Attributes (`Lv 22+`). Right-click any bag slot (or use the **Lock / Unlock** button) to mark keepers with a gold **Item Lock** blocking single or bulk sell/salvage at the **Quartermaster** (**`Sell ≤ Magic`**, **`Sell ≤ Rare`**, **`Sell All`**) and **Forge-Master Brom** (**`Salvage ≤ Magic`**, **`Salvage ≤ Rare`**, **`Salvage All`**).

[![Quartermaster Trade panel with 20-slot active bag, gold-locked items, Ring/Bag/Magnet icons and live Sell buttons](docs/screenshots/07-quartermaster-sell-all-locked-gear.png)](docs/screenshots/07-quartermaster-sell-all-locked-gear.png)

**Passives & OSRS-style XP curve.** Allocate points on the 48-node radial constellation (**P**), drag to pan and scroll to zoom, and unlock 6 build-defining Keystones. Leveling caps cleanly at **Level 50** (no Paragon levels) and **doubles required XP every 5 levels** (`100 XP` at Lv 1 → `200` at Lv 6 → `400` at Lv 11 → `6,400` at Lv 31 → `51,200` at Lv 46 → `77,605` for Lv 49→50).

## Saves and limits

- Saves live under `Application.persistentDataPath/Saves` (override via `ASHENFALL_SAVE_DIR`). `slot-0.json`, `slot-1.json`, `slot-2.json`, and `stash.json` (Save format **v2**) are written atomically.
- Pre-v7 legacy slot saves are marked **Incompatible legacy save** on the Title Screen with a 1-click **Delete Legacy Save** button (no legacy migration code); older v1 `stash.json` files reset cleanly to empty v2 stashes.
- Returning to title or reloading brings living characters back to **Emberhold Sanctuary** with full life, mana, and potion charges. Hardcore deaths remain read-only memorials until deleted.
- Unclaimed completion crates survive cold restarts, and full-bag crate rewards or displaced off-hand items from older saves wait safely in `PendingItems` until bag space opens.

## Build and verify

Run from the project root on Linux with **Unity 6000.3.30f1** (Linux and Windows build support). [unity-lock.sh](tools/unity-lock.sh) serializes all editor runs via `/tmp/arpg-unity.lock`.

```bash
# Tests (isolated saves)
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults /tmp/arpg-v3-editmode.xml -logFile /tmp/arpg-v3-editmode.log
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform PlayMode -testResults /tmp/arpg-v3-playmode.xml -logFile /tmp/arpg-v3-playmode.log

# Standalone builds + headless smoke
./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -executeMethod Ashenfall.Editor.ArpgProjectSetup.BuildAllStandalone -quit -logFile /tmp/arpg-v3-build.log
ASHENFALL_SAVE_DIR="$(mktemp -d)" timeout 120 ./Builds/Linux64/Ashenfall.x86_64 -batchmode -nographics -batch-smoke -logFile /tmp/arpg-v3-smoke.log

# 10 rendered 1600x900 showcase screenshots via Xvfb
CAP_DIR="$(mktemp -d)"
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/xvfb-capture.sh Builds/Linux64/Ashenfall.x86_64 "$CAP_DIR"
```

Current verified test gates: **EditMode 268/268** (`failed="0"`, including `ZFightingAuditTests` **3/3** with **0 coplanar overlaps**), **PlayMode 114/114** (`failed="0"`, covering Save v2 legacy rejection, `Ring / Bag / Magnet` 10-slot gear, `20`-slot base bag & shrink protection, `1.35m` base pickup + Magnet pull/`PlunderBonusPercent`, onboarding stat tiers, melee-only `LMB` + stat-stick `Wand` + purely passive shields, `RMB / Q / E / F` four Vault Abilities, OSRS 5-level doubling XP curve, solid under-stair floors, low-profile updraft `+13m` sky-terraces, `24m` causeways, enclosed buildings, roofed `-6m` crypts, `SpatialNavigator3D`, `Item Lock`, `Sell All`, and `Salvage All`). The release pipeline above builds `Linux64` & `Win64` standalone players, runs `ASHENFALL_BATCH_SMOKE_PASS`, and captures the `10` `1600×900` showcase PNGs (`ASHENFALL_VISUAL_SHOWCASE_PASS`).

## Architecture

14 `.asmdef` assemblies under `Assets/Scripts` and `Assets/Tests` keep dependencies clean: `Core`, `Persistence`, `Items`, `Progression`, `Combat`, `Presentation`, `Player`, `World`, `AI`, `UI`, `Game`, `Editor`, `Tests.EditMode`, and `Tests.PlayMode`. See [MASTER_SPEC.md](docs/MASTER_SPEC.md) (§6 for v3, §7 for v4, §8 for v5, §9 for v6, §10 for v7) and [INTEGRATION.md](docs/INTEGRATION.md).

### Harvest expedition

Launch Ashenfall normally and create or continue a character. Studio supplies the default world in both the standalone game and Unity Play Mode.

You start in the market with the standard first-person controls. Follow the aqueduct crossings, fight the wildlife, and press **G** while looking at provision caches or alchemy beacons. Attune every beacon and pick up the final gear reward. **Tab** opens the map. Death or re-entering the expedition resets the encounters and objectives. Harvest characters and stash use a separate `Harvest` subfolder under the normal save directory or `ASHENFALL_SAVE_DIR`.

The expedition reads the designer-owned `Assets/Resources/WorldDesign/harvest.json` resource at launch. A missing or invalid file stops startup and displays a loading error. The default expedition keeps the existing Harvest save directory.

The version 1 importer accepts up to 512 objects per room, requires one floor-level spawn per room, and expects reciprocal opposite-side exits of equal width. Room placement uses a compass grid with an 8 m minimum spacing. Each row and column fits its largest room, and connectors bridge the authored offsets. Keep spawn points, exit approaches, and routes to objectives clear of solid props. Water is scenic and walkable. A `box` with an ID starting with `roof_` renders as a hipped roof.

### Faction districts and salvage

Go south from Market Square to Merchant’s Silk Exchange. West leads through Vanguard to Forge. East leads through Arcana to Divine. The second row of streets loops back through Customs Quay. The northern Harvest route still leads to the four alchemy beacons. Each southern block has a treasury behind a colored arch. Defeat all defenders originally posted to that block to open it. Check behind interior partitions and along rear alleys for additional finds.

Use **G** to gather, open or strike. Melee and slam attacks also break smashable containers. Ambient sources scatter 3–5 drops, specialist sources 4–6, discoveries 6–8 and guarded prizes 7–9. Every profiled source rolls junk twice and guarantees its family. Guarded rewards also drop equipment. Gold, Arcane Dust, Veiled Crystals, Essence, study XP and crafting orbs feed existing character progression. Supplies also refill a potion charge when possible. Approach loose drops or target one with **G**. A Magnet extends automatic pickup range.

Open **I → Salvage** to recycle bent nails, torn cloth and broken glass for one Scrap each. The separate pocket matches equipped bag capacity (20–60). Overflow stays on the ground until the expedition resets. Spend 20 Scrap to break containers in one hit and a further 60 for automatic recycling. Locked equipment cannot be salvaged. Gear filters apply independently of resources. The pocket and upgrades persist with the character.

Studio bakes building choices and active sources for the saved design seed. Unity rolls contents during play. Rebuild standalone players to include a changed resource. The optional encounter wave and patrol simulations remain Studio previews. Enemy markers drive the live defenders.
