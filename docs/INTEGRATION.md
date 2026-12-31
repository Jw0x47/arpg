# Ashenfall runtime and QA guide

Open Main.unity or create a single GameObject with GameBootstrapper in an empty PlayMode scene. Awake constructs GameBootstrapper.Director (AshenfallGameDirector) and enters Title. The root owns the session. Destroy the bootstrap root and wait a frame before creating another one. Use an isolated ASHENFALL_SAVE_DIR for every test process.

## Playing

- Pick one of three slots and a class. An optional signed 32-bit seed controls layout and rolls. A hardcore death locks that slot as a memorial until explicit deletion.
- Use WASD, mouse look, Shift to sprint, Space to jump, V or Left Alt to dash, C to guard or time a parry. LMB, RMB, Q, E, R and F cast the six sockets. Hold and release the bow. Keys 1–5 use flasks.
- G interacts with the focused object. Z cycles loot filters. Tab toggles the overlay map. I, K, P and J open gear, skills, passives and the journal. Escape pauses or closes the panel. F1 opens options. Panels suspend combat and release the pointer.
- In Emberhold, find Brom to craft or salvage, Lyra to learn gems, Vesper to gamble and the Quartermaster to trade. Gems cost 20 gold and can also be purchased from K anywhere in Emberhold. Click a learned gem to socket it. Supports stay with their slot. Select a linked support to unlink it.
- Take a waypoint from J or the hub. Cross the upper bridge and use the floor 1 exit. Kill the rare warden on floor 2 to unlock the boss gate. After Victory choose Continue to collect loot before leaving through the exit. The first win grants a passive point and unlocks the next waypoint. Ignaroth awards the first waystone.
- In Emberhold use the Astral Map Device to craft, reroll or spend a waystone. Fill the progress bar to open the gate and summon the Guardian. Every win grants a higher tier stone up to tier 15 and drops Legendary or Mythic gear.
- Character saves include gear, skills, options, seed and progression. Travel, death, victory, post-victory pickups, stash transfers, return to title and normal quit save automatically. Campaign Continue regenerates the saved floor at its entrance. Rifts consume their stone on entry and end on departure or reload. A normal death returns the hero to Emberhold on respawn or reload. Ground loot and live encounter state are transient. The account stash and each character are separate atomic JSON files.

## Game APIs

Use the director on Unity's main thread. Indices are zero based. Read State, Current (SaveData), Hero, Layout, World, Rig, Combat, Monsters, Sound, Events, Data (UiData), UI and Actions. Reacquire session references after returning to title and world references after travel.

| Operation | Entry point |
| --- | --- |
| Create / load / remove | NewGame(int slot, Class heroClass, bool hardcore = false, int? seed = null), Continue(int slot), Delete(int slot) from Title |
| Save / leave | Save(), ReturnToTitle() |
| Panels | ShowPanel(PanelId), ShowPanel(PanelId.None) to resume. Call Actions callbacks with the corresponding panel open. |
| Progression | Actions.Equip, Unequip, Allocate, LearnSkill, LearnSupport, Socket, Link and Unlink |
| Services | Actions.Buy, Sell, Gamble, Craft, Salvage, Deposit, Withdraw, CraftWaystone and RerollWaystone |
| Travel | Travel(ActId) for unlocked waypoints, Interact() at an exit, OpenRift(int index) from MapDevice after Ignaroth |
| Player | Interact(), CycleFilter(), Rig.Motor, Rig.SetLook, Combat.TryCast, Combat.UseFlask, Combat.SetBlocking |
| Recovery | Respawn() from Dead, ContinueVictory() from Victory |

Use the director for panel changes so cursor and pause stay synchronized. The world handles gate updates and rift counts synchronously on monster death. Inspect World.GateOpen, World.RiftProgress, World.Loot, Monsters.Monsters, UI.Panel and Data.Markers. The HUD refreshes in LateUpdate.

## Verification

The standalone verification flags use fresh temporary saves even when launched without the environment override. Both modes exit nonzero on assertion failure. The smoke run uses player skills, standard interaction and inventory APIs. It positions the rig and applies lethal combat hits to accelerate campaign and rift traversal. It does not measure real-time balance. The visual run stages seeded builds with live actors and skills at a fixed simulation step and captures eight 1280×720 frames after rendering.

```bash
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -runTests -testPlatform EditMode -testResults /tmp/arpg-integrator-edit.xml -logFile /tmp/arpg-integrator-edit.log
ASHENFALL_SAVE_DIR="$(mktemp -d)" ./tools/unity-lock.sh -batchmode -nographics -projectPath "$PWD" -executeMethod Ashenfall.Editor.ArpgProjectSetup.BuildLinux64 -quit -logFile /tmp/arpg-integrator-build.log
ASHENFALL_SAVE_DIR="$(mktemp -d)" timeout 90 ./Builds/Linux64/Ashenfall.x86_64 -batchmode -nographics -batch-smoke -logFile /tmp/arpg-integrator-smoke.log
ASHENFALL_SAVE_DIR="$(mktemp -d)" timeout 150 ./tools/xvfb-capture.sh Builds/Linux64/Ashenfall.x86_64 /tmp/arpg-integrator-visual
```

Success markers are ASHENFALL_BATCH_SMOKE_PASS and ASHENFALL_VISUAL_SHOWCASE_PASS in the player logs. The Xvfb wrapper may also produce a hidden X11 verification image. The numbered PNGs are the showcase.

### Integration run on Unity 6000.3.30f1

All four commands above exited 0 on the integrated revision. EditMode passed 152 of 152 with zero skipped. Linux produced Ashenfall.x86_64 with no C# compiler diagnostics. The editor reported that the PlayMode assembly was empty pending QA.

The smoke run checked training DPS, all four merchants, gem links, crafting, a champion kill using Fireball, all six floors, three gates, five boss pickups, two rifts, passive allocation, cross-character stash, respawn, memorial protection and teardown. The showcase emitted all eight numbered files at the required size. A separate Xvfb mouse and keyboard pass created a Shadowblade with seed 2026, cycled the filter, opened inventory and journal, traveled to Act I, saved, returned to title and continued. The resulting JSON retained seed 2026, Shadowblade, Sunken Catacombs and MagicPlus.
