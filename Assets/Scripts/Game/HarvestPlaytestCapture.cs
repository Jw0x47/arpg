using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.UI;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        internal void RunHarvestPlaytest(string outputDir)
        {
            if (!automated) throw new InvalidOperationException("Requires isolated storage.");
            StartCoroutine(HarvestPlaytestRoutine(outputDir));
        }

        IEnumerator HarvestPlaytestRoutine(string outputDir)
        {
            bool failed = false;
            void Inspect(string message, string stack, LogType type)
            {
                if (type is LogType.Exception or LogType.Error or LogType.Assert)
                {
                    Debug.LogWarning($"[HarvestPlaytest caught {type}] {message}");
                    failed = true;
                }
            }
            Directory.CreateDirectory(outputDir);
            Application.logMessageReceived += Inspect;
            var routine = HarvestPlaytestSteps(outputDir);
            while (!failed)
            {
                try
                {
                    if (!routine.MoveNext()) break;
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    failed = true;
                    break;
                }
                yield return routine.Current;
            }
            Application.logMessageReceived -= Inspect;
            if (Directory.Exists(storage.DirectoryPath)) Directory.Delete(storage.DirectoryPath, true);
            if (!failed) Debug.Log("ASHENFALL_HARVEST_PLAYTEST_PASS");
            Application.Quit(failed ? 1 : 0);
        }

        IEnumerator CaptureHarvest(string outputDir, string fileName)
        {
            yield return new WaitForEndOfFrame();
            yield return new WaitForEndOfFrame();
            string path = Path.Combine(outputDir, fileName);
            ScreenCapture.CaptureScreenshot(path);
            for (int i = 0; i < 6 && !File.Exists(path); i++) yield return null;
            yield return null;
            Require(File.Exists(path) && new FileInfo(path).Length > 1000, "capture " + fileName);
        }

        IEnumerator HarvestPlaytestSteps(string dir)
        {
            yield return null;
            // 1. Harvest Title screen (confirm legacy Emberhold was skipped).
            Require(State == GameState.Title && World == null && catalogue != null, "harvest title skips emberhold");
            yield return CaptureHarvest(dir, "01-harvest-title.png");

            // 2. Options & Controls screens (Relaxed Expedition Timer, Display/Text Scale, Key Rebinding).
            ShowPanel(PanelId.Options);
            yield return CaptureHarvest(dir, "02-harvest-options.png");
            ShowPanel(PanelId.Controls);
            yield return CaptureHarvest(dir, "03-harvest-controls.png");
            ShowPanel(PanelId.None);

            // 3. Create character with positive seed 42, spend attributes, start expedition.
            Require(NewGame(0, "Vaelen", false, 42), "create harvest hero");
            Require(Layout.Seed == 42 && Current.Seed == 42, "positive seed parity");
            Actions.ImproveAttribute(3);
            Actions.ImproveAttribute(0);
            Actions.ImproveAttribute(2);
            yield return null;

            // 4. Double-sided bridge street sign from BOTH sides!
            var marketRoom = Layout.Rooms[0];
            var northLink = Layout.Connections.First(c => c.From == 0 && c.PassageAlongZ && c.Start.z > marketRoom.Center.z);
            var sign = World.GetComponentsInChildren<Transform>()
                .First(t => t.name.EndsWith(" sign", StringComparison.Ordinal) &&
                    t.GetComponentsInChildren<TextMesh>().Length == 4 &&
                    Mathf.Abs(t.position.x - northLink.Start.x) < 2f &&
                    Mathf.Abs(t.position.z - northLink.Start.z) < 2f);
            Vector3 signPos = sign.position;
            Aim(new Vector3(signPos.x, 0, signPos.z - 5.2f), signPos);
            yield return CaptureHarvest(dir, "04-bridge-sign-front.png");
            Aim(new Vector3(signPos.x, 0, signPos.z + 5.2f), signPos);
            yield return CaptureHarvest(dir, "05-bridge-sign-back.png");

            // 5. Distinct faction architecture + elevated staircase landmark.
            var southLink = Layout.Connections.First(c => c.From == 0 && c.PassageAlongZ && c.Start.z < marketRoom.Center.z);
            var southRoom = Layout.Rooms[southLink.To];
            Aim(new Vector3(southRoom.Center.x - 4f, 0, southRoom.Center.z + 10f),
                new Vector3(southRoom.Center.x + 6f, 2.5f, southRoom.Center.z - 6f));
            TickDistrict(.2f);
            Require(Data.Away, "expedition started outside market");
            yield return CaptureHarvest(dir, "06-faction-architecture-elevation.png");

            // 6. Real combat & loot encounter.
            var enemy = Monsters.Monsters.Where(m => m && m.IsAlive)
                .OrderBy(m => (m.transform.position - Rig.transform.position).sqrMagnitude)
                .First();
            Vector3 enemyPos = enemy.transform.position;
            Vector3 combatSpot = enemyPos - (enemyPos - southRoom.Center).normalized * 2.2f;
            combatSpot.y = enemyPos.y + 0.06f;
            for (int i = 0; i < 8; i++)
            {
                Vector3 compass = Quaternion.Euler(0, i * 45f, 0) * Vector3.forward;
                Vector3 pt = enemyPos + compass * 2.2f;
                pt.y = enemyPos.y + 0.06f;
                if (Physics.CheckCapsule(pt + Vector3.up * .45f, pt + Vector3.up * 1.45f, .34f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                Vector3 rayFrom = pt + Vector3.up * 1.5f;
                Vector3 rayTo = enemyPos + Vector3.up * 1.0f;
                Vector3 ray = rayTo - rayFrom;
                bool blocked = Physics.RaycastAll(rayFrom, ray.normalized, ray.magnitude,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    .Any(h => h.collider && h.collider.GetComponentInParent<IDamageable>() == null);
                if (!blocked) { combatSpot = pt; break; }
            }
            float startEnemyLife = enemy.Life;
            Aim(combatSpot, enemyPos + Vector3.up * 1.1f);
            Combat.TryCast(SkillSlot.E, Data.Camera.transform.position, Data.Camera.transform.forward);
            yield return null;
            yield return CaptureHarvest(dir, "07-real-combat-and-loot.png");
            int hits = 0;
            while (enemy && enemy.IsAlive && hits++ < 25)
            {
                Combat.Tick(.1f);
                Combat.TryCast(SkillSlot.LMB, Data.Camera.transform.position, Data.Camera.transform.forward);
            }
            Require(!enemy || !enemy.IsAlive || enemy.Life < startEnemyLife, "real standalone combat dealt damage");
            yield return null;

            // 7. Return to Market Square, exercise reversible bulk salvage, Tier-II specs & Workshop IV Faction tab.
            Hero.Scrap = 95;
            Hero.ArcaneDust = 20;
            Hero.VeiledCrystals = 10;
            Hero.Gold = 150;
            Hero.FactionSeals = new[] { 3, 2, 1, 3, 1, 2 };
            Hero.Manuals = 2;
            Hero.Practice[3] = 10;
            Hero.BentNails = 6;
            Hero.TornCloth = 4;
            Hero.BrokenGlass = 5;
            var gen = new ItemGenerator(Layout.Seed);
            InventoryService.TryAdd(Hero, gen.Generate(1, Rarity.Common, Slot.Gloves));
            InventoryService.TryAdd(Hero, gen.Generate(1, Rarity.Magic, Slot.Boots));
            InventoryService.TryAdd(Hero, gen.Generate(1, Rarity.Common, Slot.Helm));
            var keep = gen.Generate(1, Rarity.Rare, Slot.Ring);
            keep.Locked = true;
            InventoryService.TryAdd(Hero, keep);
            ShowPanel(PanelId.Inventory);
            Actions.UpgradeSalvageTool();
            Actions.UpgradeSalvageTool();
            Actions.SetSalvageSpec(3);
            Actions.HarvestBulkSalvage(BulkSalvageRule.CommonOnly);
            yield return CaptureHarvest(dir, "08-inventory-salvage-column.png");

            ShowPanel(PanelId.Crafting);
            typeof(AshenfallUI).GetField("recipeTier", BindingFlags.Instance | BindingFlags.NonPublic)?.SetValue(UI, 4);
            yield return CaptureHarvest(dir, "09-workshop-faction-seals.png");

            // 8. Bank haul at Market Arch, capture summary, reload & verify rotated positive seed matches Title.
            ShowPanel(PanelId.None);
            Aim(Data.ReturnPoint + Vector3.forward * 1.9f, Data.ReturnPoint + Vector3.up * 1.1f);
            Require(BankDistrict(), "bank harvest haul");
            yield return CaptureHarvest(dir, "10-arch-summary-and-reload.png");
            Data.Journal.Continue();
            int expectedSeed = SaveData.ActiveDistrictSeed(42, 1);
            Require(Layout.Seed == expectedSeed && expectedSeed > 0, "rotated positive route seed");
            Require(ReturnToTitle(), "return to title");
            Require(World == null && SaveData.ActiveDistrictSeed(Data.Saves[0].Seed, Data.Saves[0].Character.DistrictRoll) == expectedSeed,
                "title seed matches reloaded route seed");
        }
    }
}
