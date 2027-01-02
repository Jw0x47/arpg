using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ashenfall.Core;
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
            // 1. Title screen ("THE RECLAIMED WILDS", dynamic v0.3.0 build stamp, Emberhold skipped).
            Require(State == GameState.Title && World == null && catalogue != null, "harvest title skips emberhold");
            Require(BuildStamp.DisplayId.StartsWith("v0.3.0   /   AF-", StringComparison.Ordinal), "dynamic v0.3.0 build stamp");
            yield return CaptureHarvest(dir, "01-harvest-title.png");

            // 2. Create character with positive seed 42, spend attributes, start in Safe Haven.
            Require(NewGame(0, "Vaelen", false, 42), "create harvest hero");
            Require(Layout.Seed == 42 && Current.Seed == 42, "positive seed parity");
            Actions.ImproveAttribute(3);
            Actions.ImproveAttribute(0);
            Actions.ImproveAttribute(2);
            yield return null;

            // 3. Safe Haven looking north past the fountain toward the border gate & weathered trail sign.
            var marketRoom = Layout.Rooms[0];
            Aim(new Vector3(1.2f, marketRoom.Center.y + .06f, marketRoom.Center.z + 11.2f),
                new Vector3(4.2f, marketRoom.Center.y + 2.65f, marketRoom.Center.z + 19.8f));
            UI.CurrentTelemetry();
            yield return CaptureHarvest(dir, "02-safe-haven-north-gate.png");

            // 4. Wild Outskirts (City Gate) woodland clearing looking north toward the ruined city skyline.
            int gateIdx = Array.IndexOf(Data.DistrictNames, "City Gate");
            var gateRoom = Layout.Rooms[gateIdx];
            Aim(gateRoom.Center + new Vector3(-2.5f, .06f, -12.0f),
                gateRoom.Center + new Vector3(0f, 3.6f, 22f));
            TickDistrict(.2f);
            UI.CurrentTelemetry();
            yield return CaptureHarvest(dir, "03-wild-outskirts-gatehouse.png");

            // 5. Nature-reclaimed ruined faction quarter street with trees, moss slabs, rubble & enlarged faction crests.
            int ruinIdx = Enumerable.Range(0, Layout.Rooms.Count)
                .First(i => Data.DistrictFactions[i] != "harvest");
            var ruinRoom = Layout.Rooms[ruinIdx];
            Aim(ruinRoom.Center + new Vector3(-1.8f, .06f, -14.5f),
                ruinRoom.Center + new Vector3(2.0f, 5.2f, 12.0f));
            TickDistrict(.2f);
            UI.CurrentTelemetry();
            yield return CaptureHarvest(dir, "04-reclaimed-ruined-street-crests.png");

            // 6. On a southern/ruined quarter THREE_STORY building's +2.86m overhanging 2F balcony.
            var roofCache = World.Objects.First(o => o.name.StartsWith("roof_bld_", StringComparison.Ordinal) &&
                o.name.EndsWith("__cache", StringComparison.Ordinal) &&
                (o.name.Contains("_hall__") || o.name.Contains("_shop__")));
            string rRaw = roofCache.name.Substring("roof_".Length);
            string rPrefix = rRaw.Substring(0, rRaw.Length - "cache".Length);
            var bRoom = roofCache.transform.parent;
            var bFloor = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == rPrefix + "floor");
            var bBalc = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == rPrefix + "balcony");
            var bCap = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == rPrefix + "cap");
            Vector3 frontDir = -bFloor.forward;
            int bRoomIdx = Array.IndexOf(Data.DistrictNames, bRoom.name);
            // Scout the street corridor from City Gate into bRoom so the map shows a continuous trail.
            var scoutPath = new[] { gateRoom.Center + Vector3.forward * 14f, bRoom.position };
            if (bRoomIdx >= 0)
            {
                var gateNorth = Layout.Connections.FirstOrDefault(c =>
                    (c.From == gateIdx && Layout.Rooms[c.To].Center.z > gateRoom.Center.z) ||
                    (c.To == gateIdx && Layout.Rooms[c.From].Center.z > gateRoom.Center.z));
                int midIdx = gateNorth.From == gateIdx ? gateNorth.To : gateNorth.From;
                if (midIdx >= 0 && midIdx < Layout.Rooms.Count)
                {
                    Vector3 midPos = Layout.Rooms[midIdx].Center;
                    Aim(midPos + Vector3.up * .06f, midPos + Vector3.forward * 5f + Vector3.up * 1.4f);
                    UI.CurrentTelemetry();
                    Vector3 stepPos = Vector3.Lerp(midPos, bRoom.position, .5f);
                    Aim(stepPos + Vector3.up * .06f, bRoom.position + Vector3.up * 1.4f);
                    UI.CurrentTelemetry();
                }
            }
            _ = scoutPath;
            Aim(bRoom.position + Vector3.up * .06f, bRoom.position + frontDir * 5f + Vector3.up * 1.4f);
            UI.CurrentTelemetry();
            Aim(new Vector3(bBalc.position.x, bRoom.position.y + 2.92f, bBalc.position.z) + frontDir * .35f,
                new Vector3(bBalc.position.x, bRoom.position.y + 2.6f, bBalc.position.z) + frontDir * 14f);
            TickDistrict(.2f);
            UI.CurrentTelemetry();
            yield return CaptureHarvest(dir, "05-multistory-poi-2f-balcony.png");

            // 7. From the +5.46m 3F rooftop terrace overlooking canopy, ruins, and enlarged faction crests.
            Vector3 roofSpot = new Vector3(bCap.position.x, bRoom.position.y + 5.52f, bCap.position.z);
            Aim(roofSpot, roofSpot + frontDir * 24f + Vector3.down * 2.5f);
            TickDistrict(.2f);
            UI.CurrentTelemetry();
            Require(UI.CurrentScoutRadius >= 63.9f, "rooftop vantage expands scouting radius to 64m");
            yield return CaptureHarvest(dir, "06-rooftop-vantage-3f-skyline.png");

            // 8. Fogged Geographic Tab Map after scouting on foot + from the 3F rooftop.
            UI.OverlayMap = true;
            yield return CaptureHarvest(dir, "07-fogged-geographic-map.png");
            UI.OverlayMap = false;

            // 9. Rare Wild Waystone Arch deep in the ruins.
            var wildArch = World.Objects.First(o => o.name == "Wild waystone arch" && o.Kind == WorldObjectKind.Exit);
            Aim(wildArch.transform.position + Vector3.back * 3.8f + Vector3.up * .06f,
                wildArch.transform.position + Vector3.up * 1.4f);
            TickDistrict(.2f);
            yield return CaptureHarvest(dir, "08-rare-wild-waystone-arch.png");

            // 10. Real 3D combat in City Gate + Pause telemetry & Copy playtest details.
            var enemy = Monsters.Monsters.Where(m => m && m.IsAlive)
                .OrderBy(m => (m.transform.position - gateRoom.Center).sqrMagnitude)
                .First();
            Vector3 enemyPos = enemy.transform.position;
            Vector3 combatSpot = enemyPos + Vector3.forward * 2.2f;
            combatSpot.y = enemyPos.y + .06f;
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
            TickDistrict(.2f);
            Require(Data.Away, "expedition started outside safe haven");
            Combat.TryCast(SkillSlot.E, Data.Camera.transform.position, Data.Camera.transform.forward);
            int hits = 0;
            while (enemy && enemy.IsAlive && hits++ < 25)
            {
                Combat.Tick(.1f);
                Combat.TryCast(SkillSlot.LMB, Data.Camera.transform.position, Data.Camera.transform.forward);
            }
            Require(!enemy || !enemy.IsAlive || enemy.Life < startEnemyLife, "real standalone combat dealt damage");
            ShowPanel(PanelId.Pause);
            yield return CaptureHarvest(dir, "09-real-3d-combat-and-pause-telemetry.png");

            // Bank haul at the Rare Wild Waystone Arch, capture summary, reload & verify rotated seed.
            ShowPanel(PanelId.None);
            Aim(wildArch.transform.position + Vector3.back * 1.9f + Vector3.up * .06f,
                wildArch.transform.position + Vector3.up * 1.2f);
            if (Data.RunFinds == 0 && Data.RunKills == 0) RecordFind("supplies");
            Require(BankDistrict(), "bank harvest haul at wild waystone arch");
            yield return CaptureHarvest(dir, "10-wild-arch-summary-and-reload.png");
            Data.Journal.Continue();
            int expectedSeed = SaveData.ActiveDistrictSeed(42, 1);
            Require(Layout.Seed == expectedSeed && expectedSeed > 0, "rotated positive route seed");
            Require(ReturnToTitle(), "return to title");
            Require(World == null && SaveData.ActiveDistrictSeed(Data.Saves[0].Seed, Data.Saves[0].Character.DistrictRoll) == expectedSeed,
                "title seed matches reloaded route seed");
        }
    }
}
