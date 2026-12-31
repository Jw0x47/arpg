# Ashenfall

A single-player, first-person action RPG built in Unity 6. Fight through three two-floor dungeons, bring gear back to Emberhold, then spend Waystones to open increasingly dangerous Astral Rifts.

[![Three Fireballs in flight above the stairs of Frostspire Bastion](docs/screenshots/04-act2-frostspire-multishot.png)](docs/screenshots/04-act2-frostspire-multishot.png)

[Start playing](#start-playing) · [Controls](#controls) · [Campaign](#campaign) · [Character builds](#character-builds) · [Rifts](#astral-rifts) · [Saves](#saves-and-limits) · [Build and verify](#build-and-verify)

## Start playing

- **Standalone** — Build the players [below](#build-and-verify), or use an existing build. Run `./Builds/Linux64/Ashenfall.x86_64` on Linux or `Builds\Win64\Ashenfall.exe` on Windows. Keep the executable with its data folder and companion libraries. The repository excludes build outputs.
- **Editor** — Open the repository root with Unity **6000.3.30f1**, open [Main.unity](Assets/Scenes/Main.unity), then press Play. On the shared Linux host use `./tools/unity-lock.sh -projectPath "$PWD"` and close the editor before running other Unity commands.

Pick an empty save slot. Leave the seed blank for a fresh world or enter a signed 32-bit integer. For a first run, choose **Spellweaver**, try seed **404**, leave Hardcore off and select **Begin Journey**. Try Fireball on a training dummy, use **Q** to blink away, then press **J** to travel to the Sunken Catacombs.

| Starting class | Left mouse and starting support | Right mouse | Q |
| --- | --- | --- | --- |
| Vanguard | Cleaving Strike + Greater Area | Shield Bash | Leap Slam |
| Spellweaver | Fireball + Multiple Projectiles | Frost Nova | Arcane Blink |
| Shadowblade | Phantom Arrow + Pierce | Whirling Blades | Venom Trap |

[![Title screen with save slots, starting classes, Hardcore and seed controls](docs/screenshots/01-title-class-select.png)](docs/screenshots/01-title-class-select.png)

## Controls

| Input | Action |
| --- | --- |
| Mouse / WASD | Look / move |
| Left Shift / Space | Sprint / jump |
| Left Alt or V | Dash in your movement direction |
| C | Hold to guard, time the start of a block for a perfect parry |
| Left mouse / Right mouse / Q / E / R / F | Cast the six skill slots. With a bow, release Phantom Arrow early or hold through full draw to fire. |
| 1 / 2 / 3 / 4 / 5 | Crimson, Azure, Quicksilver, Granite and Quartz flasks |
| G | Interact with the object under the reticle, including drops, shrines and exits |
| Z | Cycle loot visibility through All, Magic+, Rare+ and Legendary+ |
| Tab | Toggle the transparent dungeon map |
| I / K / P / J | Gear and stats / gems / passives / journal and waypoints |
| Esc / F1 | Close a panel or pause / options |

Opening a menu suspends combat and releases the cursor. Options include field of view (75–110°), head bob, sensitivity, inverted look and volume.

## Campaign

In **Emberhold Sanctuary**, visit Brom to salvage and craft, Lyra for gems, Vesper to gamble and the Quartermaster to buy or sell gear. The shared chest lets you transfer equipment between characters. Use the waypoint gate or journal to depart.

[![Emberhold market and central waypoint from the Vanguard's perspective](docs/screenshots/02-emberhold-sanctuary-hub.png)](docs/screenshots/02-emberhold-sanctuary-hub.png)

Cross the upper bridge and interact with the first floor's exit. On floor two, kill the rare warden to open the boss gate. Watch the balconies for archers and check side paths for breakable walls, shrines and cursed chests. Champions and rare monsters can roll nine different affixes, including Mortar, Teleporter and Frozen Pulse.

| Act | Destination | Boss |
| --- | --- | --- |
| I | Sunken Catacombs | Malakor, the Bone Sovereign |
| II | Frostspire Bastion | Vaelith, Archon of Rime |
| III | Cinderforge Caldera | Ignaroth, the Shattered Titan |

Choose **Continue** on the victory screen to return to the arena and collect your drops **before** taking the exit. The first victory in each act grants a passive point and unlocks the next destination.

| Phantom Arrow in the Catacombs | Ignaroth in the Caldera |
| --- | --- |
| [![Shadowblade fighting a champion](docs/screenshots/03-act1-catacombs-combat.png)](docs/screenshots/03-act1-catacombs-combat.png) | [![First phase of the Ignaroth encounter](docs/screenshots/05-act3-cinderforge-boss.png)](docs/screenshots/05-act3-cinderforge-boss.png) |

## Character builds

**Skills.** Any class can learn from 18 active gems, including three mobility skills, and 12 support gems. In Emberhold, open **K** to buy gems for 20 gold each. Select a slot, socket an active gem and add up to three compatible supports. Links stay with the slot when you change its skill. Select a linked support to remove it.

[![Fireball with Multiple Projectiles, Chain and Added Fire Damage](docs/screenshots/07-skill-gems-support-links.png)](docs/screenshots/07-skill-gems-support-links.png)

**Passives.** Spend points along connected paths on the 48-node constellation. Drag to pan and scroll to zoom. Six keystones change how you play. Elemental Equilibrium rewards alternating elements, so follow Fireball with Frost Nova or Chain Lightning. Iron Bulwark doubles armor at the cost of evasion. After level 50, Paragon levels add life and damage.

[![Passive tree with Elemental Equilibrium selected](docs/screenshots/08-passive-constellation-web.png)](docs/screenshots/08-passive-constellation-web.png)

**Equipment.** Compare your 60-slot bag against ten equipped items. Look for 24 legendary powers, dual-power Mythics and two- and four-piece bonuses from Emberguard, Starweave and Night Hunt. Salvage unwanted gear for materials and currency.

[![Inventory, equipped gear and side-by-side item comparison](docs/screenshots/06-inventory-paperdoll-tooltips.png)](docs/screenshots/06-inventory-paperdoll-tooltips.png)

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
- Continue rebuilds a campaign floor at its entrance. Ground loot and live combat state are temporary. Leaving or reloading a rift ends the run and spends the stone.
- A normal death returns you to Emberhold on respawn or reload. A Hardcore death leaves a read-only memorial. Deleting the character permanently frees its slot.
- The default location is `Application.persistentDataPath/Saves`. Set `ASHENFALL_SAVE_DIR` before launch to choose another directory. Each of `slot-0.json`, `slot-1.json`, `slot-2.json` and `stash.json` is written atomically. Back up the whole directory with the game closed to keep the three shared stash tabs with their characters.

## Build and verify

Run these Bash commands from the project root on Linux. Use a licensed **Unity 6000.3.30f1** installation with Linux and Windows standalone build support. The [Unity wrapper](tools/unity-lock.sh) expects the editor under `/home/jerbs/.local/share/adventure-unity/6000.3.30f1/Editor/`. On another host, adjust `UNITY_BIN` inside the wrapper. Keep the `flock` lock on `/tmp/arpg-unity.lock` so concurrent worktrees serialize editor access. Package dependencies are pinned in [manifest.json](Packages/manifest.json).

### Automated tests

Each invocation uses a fresh save directory. Inspect the XML test-run totals and check for failures or skipped tests.

```bash
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults /tmp/arpg-polish-edit.xml -logFile /tmp/arpg-polish-edit.log
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform PlayMode -testResults /tmp/arpg-polish-play.xml -logFile /tmp/arpg-polish-play.log
```

The suites cover item generation, combat and progression rules in EditMode, then load the Main scene in PlayMode for movement, real hits, boss gates, rift rewards and save transitions. See [EditMode](Assets/Tests/EditMode) and [PlayMode](Assets/Tests/PlayMode).

### Standalone players and smoke check

```bash
./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -executeMethod Ashenfall.Editor.ArpgProjectSetup.BuildAllStandalone -quit -logFile /tmp/arpg-build.log
file Builds/Linux64/Ashenfall.x86_64 Builds/Win64/Ashenfall.exe
ASHENFALL_SAVE_DIR="$(mktemp -d)" timeout 90 ./Builds/Linux64/Ashenfall.x86_64 -batchmode -nographics -batch-smoke -logFile /tmp/arpg-polish-smoke.log
grep ASHENFALL_BATCH_SMOKE_PASS /tmp/arpg-polish-smoke.log
```

Use `BuildLinux64` or `BuildWin64` in place of `BuildAllStandalone` for a single target. The smoke check exercises the Linux player through campaign victories, rifts, inventory and persistence. It accelerates movement and kills. Real-time difficulty, audio quality and Windows runtime behavior need separate playtesting.

### Reproduce the screenshots

Install Xvfb with GLX, Mesa software OpenGL, `xauth`, `mcookie` and `xdpyinfo`. The [capture script](tools/xvfb-capture.sh) also checks the shared host's `graphics-check` directory for binaries and libraries. Optional `xdotool`, `xwd` and Python 3 enable a second X11 framebuffer check.

```bash
out="$(mktemp -d)"
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/xvfb-capture.sh Builds/Linux64/Ashenfall.x86_64 "$out"
grep ASHENFALL_VISUAL_SHOWCASE_PASS "$out/player.log"
file "$out"/0[1-8]-*.png
```

The wrapper runs the player with `-force-glcore` and `-visual-showcase` under a virtual display. The showcase stages seeded characters, gear and encounters, then reads eight **1280×720** frames directly from the game at the end of rendered frames. Review the numbered PNGs and copy only those files to [docs/screenshots](docs/screenshots/). Leave the logs and optional hidden verification image in the temporary directory.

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
