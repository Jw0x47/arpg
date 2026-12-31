# Ashenfall

A single-player, first-person action RPG built in Unity 6. Hunt a Guardian in a vaulted arena, ride an updraft to a treasure room or take the loot you have and race back to the portal. From Emberhold you can also follow a three-act campaign and spend Waystones on increasingly dangerous Astral Rifts.

[![The Guardian attacks between the upper galleries and the updraft pad](docs/screenshots/07-vault-boss-sanctum-tiers.png)](docs/screenshots/07-vault-boss-sanctum-tiers.png)

[Start playing](#start-playing) · [Controls](#controls) · [Vaults](#vaults) · [Campaign](#campaign) · [Character builds](#character-builds) · [Rifts](#astral-rifts) · [Saves](#saves-and-limits) · [Build and verify](#build-and-verify)

## Start playing

- **Standalone** — Build the players [below](#build-and-verify), or use an existing build. Run `./Builds/Linux64/Ashenfall.x86_64` on Linux or `Builds\Win64\Ashenfall.exe` on Windows. Keep the executable with its data folder and companion libraries. The repository excludes build outputs.
- **Editor** — Use Unity **6000.3.30f1** via `./tools/unity-lock.sh -projectPath "$PWD"`, open [Main.unity](Assets/Scenes/Main.unity), then press Play. Close the editor before running other Unity commands.

1. Pick an empty save slot. Leave the seed blank for a fresh world or enter a signed 32-bit integer. For a first run, choose **Vanguard**, leave Hardcore off and select **Begin Journey**.
2. In Emberhold, press **J → Enter Vault**. You can also aim at the **Bounty Table** near Brom, press **G**, review your three bounties and choose **Enter Vault** there. Entry is free from level one. Enemies scale to your level at entry.
3. Check the objective on the left. Press **H** to locate treasure, then **Tab** to trace a route back to the teal Entry room. Use **G** at the portal to leave. For an untimed first look, turn on **Relaxed Vault Timer** in **F1**.

| Starting class | Left mouse and starting support | Right mouse | Q |
| --- | --- | --- | --- |
| Vanguard | Cleaving Strike + Greater Area | Shield Bash | Leap Slam |
| Spellweaver | Fireball + Multiple Projectiles | Frost Nova | Arcane Blink |
| Shadowblade | Phantom Arrow + Pierce | Whirling Blades | Venom Trap |

| Choose a class | Find the Bounty Table |
| --- | --- |
| [![Save slots, classes, Hardcore and seed controls](docs/screenshots/01-title-class-select.png)](docs/screenshots/01-title-class-select.png) | [![Bounty Table with three contracts beside Brom in Emberhold](docs/screenshots/02-emberhold-sanctuary-bounty.png)](docs/screenshots/02-emberhold-sanctuary-bounty.png) |

## Controls

| Input | Action |
| --- | --- |
| Mouse / WASD | Look / move |
| Left Shift / Space | Sprint / jump. Press Space again in midair for an air jump. Tempest Step gives a second air jump. |
| Left Alt or V | Dash where you aim, including up or down |
| C | Hold to guard, time the start of a block for a perfect parry |
| Left mouse / Right mouse / Q / E / R / F | Cast the six skill slots. With a bow, release Phantom Arrow early or hold through full draw to fire. |
| 1 / 2 / 3 / 4 / 5 | Crimson, Azure, Quicksilver, Granite and Quartz flasks |
| G | Interact with the object under the reticle, including drops, shrines and exits |
| Z | Cycle loot visibility through All, Magic+, Rare+ and Legendary+ |
| H / Shift+H | Pulse Hunter Sense for 10 seconds / cycle All, Objectives, Ornate, Gilded, Living and Spawners |
| Tab / B | Toggle the transparent compass map / open or close Vault Bingo |
| I / K / P / J | Gear and stats / gems / passives / journal, waypoints and vault entry |
| Esc / F1 | Close a panel or pause / options |

Opening a menu suspends combat and releases the cursor. Options include field of view (75–110°), head bob, sensitivity, inverted look, volume and the vault timer.

## Vaults

Follow the compass letters over the tunnels. Rooms branch and loop, so check both the rotating minimap and the north-up **Tab** map. Hunter Sense reveals targets through walls and floors. **▲** means above you, **▼** below and **●** on your level. Use **Shift+H** to narrow the search, then **H** to pulse.

| Read the room | Scan through floors |
| --- | --- |
| [![A Runic Cage, Ornate chest and cyan updraft under two galleries](docs/screenshots/03-vault-common-vertical-poi.png)](docs/screenshots/03-vault-common-vertical-poi.png) | [![Hunter Sense showing target names, distances and relative elevation](docs/screenshots/04-vault-hunter-sense-beacons.png)](docs/screenshots/04-vault-hunter-sense-beacons.png) |

**Change floors.** Look down into the cellar and up to the mezzanine and rafters. Step onto a cyan **Arcane Updraft** to rise about 13 metres, then aim a dash at the ledge. Keep moving into a reachable lip as you descend to mantle automatically. There’s no fall damage. **Arcane Blink** follows your aim in 3D. **Leap Slam** gains up to 75% damage and 45% radius on a 13-metre plunge.

**Choose your fights.** A Runic Cage activates within 12 metres, including vertically. Attack the cage to shatter it for one Essence, or fight through its waves until it fizzles. Crimson and violet arches lead to Challenge rooms packed with Champions. Gold and green arches lead to Omega rooms with treasure and no ambient spawners. Look for golden skull gates to Champion side chambers.

### Objectives and extraction

Each run rolls one objective. Check **J** for hints. The clock starts at **15:00**. A Clockwork Hourglass adds **01:30**. Menus pause the clock and **Relaxed Vault Timer** freezes the countdown.

| Objective | How to finish |
| --- | --- |
| Monoliths | Ignite three to five monoliths across the tiers. |
| Braziers | Light three braziers and defeat both waves at each one. |
| Elixir Rush | Collect elixir from kills, chests, coins and ore. A random jackpot source pays four times as much. At 100%, touch the Purple Lodestone to finish and extract immediately. |
| Scavenger Hunt | Find Goblets in Wooden or Ornate chests, Idols in Gilded chests and Spores in Living chests. Champions and rares drop Crests. Turn in the checklist at the Scavenger Altar in Entry. |
| Guardian Hunt | Head north to the Boss Sanctum and defeat its Guardian. This fight is separate from Waystone progression. |

**Extract early** at the Entry Portal to keep what you collected. **Complete the objective and extract** before time runs out to earn a crate. Except for the Lodestone, completion leaves you in the vault, so reserve time to get back. Early extraction, timeout and death award no crate.

[![Transparent compass map with room tiers, elevation markers and one Bingo line](docs/screenshots/08-vault-tab-compass-map-1600x900.png)](docs/screenshots/08-vault-tab-compass-map-1600x900.png)

### Treasure and contracts

| Source | Reward |
| --- | --- |
| Wooden | Gold and a normal loot roll |
| Ornate | Rare or Legendary gear and a Chaos Orb, Exalted Orb or Socket Chisel |
| Gilded | Gold, Arcane Dust, Veiled Crystals and three currency rolls |
| Living | XP, Essence, unlearned active and support gems if available, and a chance at a passive point |
| Altar | Guaranteed Legendary, Set or Mythic gear |
| Coin piles / Vault Ore | Gold / Scrap, Veiled Crystals and a Socket Chisel |

Clear a Patron Altar trial to reveal an Altar chest and earn a blessing for the rest of the run. **Ember** grants 25% damage, **Rime** 100 armor, **Storm** 20% movement speed and **Void** 5% life leech.

Press **B** to inspect the run’s seeded 3×3 Bingo card. Complete rows, columns or diagonals to upgrade the completion crate. On the run summary, select **Claim crate**, then **Continue**.

| Lines | Crate | Gear | Gold | Exalted Orbs |
| --- | --- | --- | --- | --- |
| 0 | Standard | Rare | 100 | 1 |
| 1 | Gilded | Legendary | 200 | 2 |
| 2+ | Omega | Mythic | 300 | 3 |

The three **Bounty Table** contracts track progress across vaults. Back in Emberhold, claim completed contracts for gold and XP. Reroll unfinished or claimed contracts for new goals. Claim a ready reward before rerolling that slot.

| Sky Forge treasure | Vault Bingo |
| --- | --- |
| [![Suspended forge hammer, anvil and treasure chests in an Omega room](docs/screenshots/06-vault-omega-or-challenge-room.png)](docs/screenshots/06-vault-omega-or-challenge-room.png) | [![Nine challenges with completion marks and crate thresholds](docs/screenshots/10-inventory-or-bingo-card-1600x900.png)](docs/screenshots/10-inventory-or-bingo-card-1600x900.png) |

## Campaign

In **Emberhold Sanctuary**, visit Brom to salvage and craft, Lyra for gems, Vesper to gamble and the Quartermaster to buy or sell gear. The shared chest lets you transfer equipment between characters. Use the waypoint gate or journal to depart.

Cross the upper bridge and interact with the first floor's exit. On floor two, kill the rare warden to open the boss gate. Watch the balconies for archers and check side paths for breakable walls, shrines and cursed chests. Champions and rare monsters can roll nine different affixes, including Mortar, Teleporter and Frozen Pulse.

| Act | Destination | Boss |
| --- | --- | --- |
| I | Sunken Catacombs | Malakor, the Bone Sovereign |
| II | Frostspire Bastion | Vaelith, Archon of Rime |
| III | Cinderforge Caldera | Ignaroth, the Shattered Titan |

Choose **Continue** on the victory screen to return to the arena and collect your drops **before** taking the exit. The first victory in each act grants a passive point and unlocks the next destination.

## Character builds

**Skills.** Any class can learn from 18 active gems, including three mobility skills, and 12 support gems. In Emberhold, open **K** to buy gems for 20 gold each. Select a slot, socket an active gem and add up to three compatible supports. Links stay with the slot when you change its skill. Select a linked support to remove it.

**Passives.** Spend points along connected paths on the 48-node constellation. Drag to pan and scroll to zoom. Six keystones change how you play. Elemental Equilibrium rewards alternating elements, so follow Fireball with Frost Nova or Chain Lightning. Iron Bulwark doubles armor at the cost of evasion. After level 50, Paragon levels add life and damage.

**Equipment.** Compare your 60-slot bag against ten equipped items. Look for 24 legendary powers, dual-power Mythics and two- and four-piece bonuses from Emberguard, Starweave and Night Hunt. Salvage unwanted gear for materials and currency.

**Two-handed weapons.** Bows, greatswords, warhammers and staves occupy both hands. Equipping one moves a shield or dagger back to the bag and prevents another off-hand item from being equipped. A shield stays at rest during a main-hand strike. Hold **C** to raise it. With a one-handed weapon and an off-hand dagger, chained melee attacks alternate hands.

| Halfway through a melee swing | Build a path to a keystone |
| --- | --- |
| [![Axe swinging at t = 0.50 with the shield low on the left](docs/screenshots/05-vault-mid-swing-viewmodel.png)](docs/screenshots/05-vault-mid-swing-viewmodel.png) | [![Passive constellation with Elemental Equilibrium selected](docs/screenshots/09-passive-constellation-1600x900.png)](docs/screenshots/09-passive-constellation-1600x900.png) |

| Currency | Effect at Brom's bench |
| --- | --- |
| Transmutation / Alteration | Upgrade Common to Magic / reroll Magic |
| Regal | Upgrade Magic to Rare, retaining existing affixes |
| Chaos / Exalted | Reroll Rare / add one affix to a Rare below six |
| Socket Chisel | Add a permanent gear socket, up to three. Each grants 5 Ward and 2% damage independently of skill links. |
| Essence | Reroll Common through Rare as Rare with a guaranteed fire, cold or lightning affix |

## Astral Rifts

Ignaroth awards your first Waystone. At Emberhold's Astral Map Device, review the modifiers and rewards before committing. A Chaos Orb rerolls a stone at its current tier. Crafting tier *T* costs **3T Scrap, T Arcane Dust and T − 1 Veiled Crystals**.

Entering consumes the stone. Kill monsters to reach 100% progress, open the gate and face the Astral Rift Guardian. A win yields Legendary or Mythic gear and a new stone one tier higher, capped at **15**.

## Saves and limits

- Use **Esc → Save game** for a manual checkpoint. Travel, death, victory, post-victory pickups, stash transfers, returning to title and normal quit also save.
- Continue rebuilds a campaign floor at its entrance. Ground loot and live combat state are temporary. Leaving or reloading a rift ends the run and spends the stone. Reloading an active vault returns you to Emberhold. Bounty progress persists, while the next vault gets a fresh roll.
- If you quit at a summary with an earned, unclaimed crate, Continue restores the claim. A full bag reserves crate gear and displaced off-hand items until space opens, including incompatible equipment from older saves.
- A normal death returns you to Emberhold on respawn or reload. A Hardcore death leaves a read-only memorial. Deleting the character permanently frees its slot.
- The default location is `Application.persistentDataPath/Saves`. Set `ASHENFALL_SAVE_DIR` before launch to choose another directory. Each of `slot-0.json`, `slot-1.json`, `slot-2.json` and `stash.json` is written atomically. Back up the whole directory with the game closed to keep the three shared stash tabs with their characters.

## Build and verify

Run these Bash commands from the project root on Linux. Use a licensed **Unity 6000.3.30f1** installation with Linux and Windows standalone build support. The [Unity wrapper](tools/unity-lock.sh) expects the editor under `/home/jerbs/.local/share/adventure-unity/6000.3.30f1/Editor/`. On another host, adjust `UNITY_BIN` inside the wrapper. Keep the `flock` lock on `/tmp/arpg-unity.lock` so concurrent worktrees serialize editor access. Package dependencies are pinned in [manifest.json](Packages/manifest.json).

### Automated tests

Each invocation uses a fresh save directory. Check the XML test-run totals against §5.4 of the [master specification](docs/MASTER_SPEC.md). Require at least **180 EditMode** and **45 PlayMode** tests with zero failures. Review any skips.

```bash
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults /tmp/vh-polish-edit.xml -logFile /tmp/vh-polish-edit.log
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform PlayMode -testResults /tmp/vh-polish-play.xml -logFile /tmp/vh-polish-play.log
```

EditMode covers generation, loot, combat, progression and challenge rules. PlayMode exercises movement, hits, vault runs, rifts, save transitions and off-hand stability at five swing phases. It checks map and passive alignment at 1280×720, 1600×900 and 1920×1080. See [EditMode](Assets/Tests/EditMode) and [PlayMode](Assets/Tests/PlayMode).

### Standalone players and smoke check

```bash
./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -executeMethod Ashenfall.Editor.ArpgProjectSetup.BuildAllStandalone -quit -logFile /tmp/vh-polish-build.log
file Builds/Linux64/Ashenfall.x86_64 Builds/Win64/Ashenfall.exe
ASHENFALL_SAVE_DIR="$(mktemp -d)" timeout 90 ./Builds/Linux64/Ashenfall.x86_64 -batchmode -nographics -batch-smoke -logFile /tmp/vh-polish-smoke.log
grep ASHENFALL_BATCH_SMOKE_PASS /tmp/vh-polish-smoke.log
```

Use `BuildLinux64` or `BuildWin64` in place of `BuildAllStandalone` for a single target. The smoke check exercises the Linux player through campaign victories, rifts, all five vault objectives, all three crate tiers, timeout, death, bounty claims and old-save equipment recovery. It accelerates movement and kills. Real-time difficulty, audio quality and Windows runtime behavior need separate playtesting.

### Reproduce the screenshots

Install Xvfb with GLX, Mesa software OpenGL, `xauth`, `mcookie` and `xdpyinfo`. The [capture script](tools/xvfb-capture.sh) also checks the shared host's `graphics-check` directory for binaries and libraries. Optional `xdotool`, `xwd` and Python 3 enable a second X11 framebuffer check.

```bash
out="$(mktemp -d)"
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/xvfb-capture.sh Builds/Linux64/Ashenfall.x86_64 "$out"
grep ASHENFALL_VISUAL_SHOWCASE_PASS "$out/player.log"
grep -E 'Melee t=|Captured .* at 1600x900' "$out/player.log"
file "$out"/[0-9][0-9]-*.png
```

The wrapper runs the Linux player with `-force-glcore` and `-visual-showcase` under a virtual display. The showcase stages seeded encounters and reads **ten 1600×900 PNGs** from rendered frames at 1.25× UI scale. Check that both pass markers appear in their respective logs. Confirm the resting and sampled shield positions match at `t=0.50`.

Inspect every frame at full size. Check the Bounty Table, luminous tier edges, Hunter elevations, melee pose, Omega treasure and Guardian fight. On the Tab map, look for connected tunnels and a visible scene beneath the overlay. Check that passive links terminate at nodes and stay inside the panel, and that all nine Bingo tiles are readable. Keep only the numbered frames in [docs/screenshots](docs/screenshots/). Leave logs and the hidden X11 verification image in the temporary directory.

## Architecture

[GameBootstrapper](Assets/Scripts/Game/GameBootstrapper.cs) starts the session from a single scene. [AshenfallGameDirector](Assets/Scripts/Game/AshenfallGameDirector.cs) connects the simulation, input, world and HUD. [ArpgProjectSetup](Assets/Scripts/Editor/ArpgProjectSetup.cs) owns scene generation and standalone builds.

| Assemblies under `Assets/Scripts` | Responsibilities |
| --- | --- |
| Core, Persistence | Shared data, event contracts, validated JSON storage |
| Items, Progression, Combat | Equipment rolls, crafting, passive paths, stats, skills and hits |
| World, AI | Seeded multi-level layouts, interactables, enemy packs and bosses |
| Presentation, Player | Runtime meshes, textures, pooled effects, spatial sound, adaptive music, camera and weapon animation |
| UI, Game, Editor | HUD and panels, session orchestration, verification modes and build tools |

The two test assemblies bring the total to 14. See the [master specification](docs/MASTER_SPEC.md) for the dependency graph and the [integration guide](docs/INTEGRATION.md) for director APIs and session lifetimes.
