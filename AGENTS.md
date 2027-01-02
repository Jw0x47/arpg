# AGENTS.md — Ashenfall Worker Guidelines

Read `docs/MASTER_SPEC.md` before making changes.

## Hard Rules
1. **Unity Version & Lock**: Always invoke Unity `6000.3.30f1` through `./tools/unity-lock.sh ...` so concurrent worktrees serialize safely on `/tmp/arpg-unity.lock`. Never call the Unity binary directly.
2. **Unity 6 Font**: Always obtain UI/3D runtime fonts via `RuntimeTypeface.Get()` (which loads bundled `Resources/LiberationSans-Regular` and falls back to `Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")`). Never use `"Arial.ttf"`.
3. **Shaders**: Put all custom `.shader` files in `Assets/Resources/Shaders/` and load with `Resources.Load<Shader>(...)`, falling back safely to `Shader.Find("Standard")` or `Shader.Find("Sprites/Default")`.
4. **Assembly Boundaries**: Respect the 14 `.asmdef` boundaries defined in `docs/MASTER_SPEC.md`. Do not edit another worker's assigned directories unless explicitly instructed by `@coordinator`.
5. **No YAML Scene Conflicts**: Build runtime worlds, player rig, UI, audio, and VFX in C#. Only `ArpgProjectSetup.cs` generates `Assets/Scenes/Main.unity`.
6. **Meta Files**: Run Unity import/compile/test before committing new scripts/assets/folders so every `.meta` file is generated and staged.
7. **Isolated Saves in Tests**: Always run tests with `ASHENFALL_SAVE_DIR="$(mktemp -d)"`.
8. **Git Hygiene**: Never commit `Library/`, `Temp/`, `Logs/`, `UserSettings/`, `Builds/`, or `TestResults*.xml`. Commit on your assigned `feat/<worker>` branch and report `@coordinator [done]` with exact commands, exit codes, and results.
9. **Kerrigan Lifecycle**: Use `read_board`, `post_message`, and `swarm_wait`. Always end your turn after calling `swarm_wait`.
10. **Windows Desktop Install Path**: Always deploy Windows builds in-place to `C:\Users\jorb\Games\Ashenfall` (Paseo `srv_9ft_NbteTacy`, workspace `wks_6602825ad727bd26`) via [tools/deploy-desktop.ps1](tools/deploy-desktop.ps1) (installed on Desktop as `C:\Users\jorb\Games\Ashenfall\Deploy-Ashenfall.ps1`), which updates `version.json` and maintains Desktop, Start Menu, and pinned Taskbar shortcuts (`Ashenfall.lnk`). Default to install-only without auto-launching or requiring launch confirmation unless explicitly requested (pass `-Launch` only when asked to launch). Never scatter builds under `.paseo\workspaces\wks_*` or `Win64.prev-*`.
