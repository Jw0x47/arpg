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
            // 1. Harvest Title screen (confirm legacy Emberhold was skipped and dynamic build stamp is live).
            Require(State == GameState.Title && World == null && catalogue != null, "harvest title skips emberhold");
            Require(BuildStamp.DisplayId.StartsWith("v0.2.0   /   AF-", StringComparison.Ordinal), "dynamic v0.2.0 build stamp");
            yield return CaptureHarvest(dir, "01-harvest-title.png");

            // 2. Create character with positive seed 42, spend attributes, start expedition.
            Require(NewGame(0, "Vaelen", false, 42), "create harvest hero");
            Require(Layout.Seed == 42 && Current.Seed == 42, "positive seed parity");
            Actions.ImproveAttribute(3);
            Actions.ImproveAttribute(0);
            Actions.ImproveAttribute(2);
            yield return null;

            // 3. Wide 14m open boulevard vista out of Market Square with live HUD telemetry overlay.
            var marketRoom = Layout.Rooms[0];
            var northLink = Layout.Connections.First(c => c.From == 0 && c.PassageAlongZ && c.Start.z > marketRoom.Center.z);
            Aim(new Vector3(0, marketRoom.Center.y + .06f, marketRoom.Center.z - 10.5f),
                new Vector3(0, marketRoom.Center.y + 3.0f, northLink.End.z + 6f));
            yield return CaptureHarvest(dir, "02-open-boulevard-telemetry-hud.png");

            // 4. Monumental 14m-wide 12-step grand avenue staircase & open balustrades up to City Gate (+3.12m).
            Aim(new Vector3(northLink.Start.x - 1.5f, marketRoom.Center.y + .06f, northLink.Start.z - 8.2f),
                new Vector3(northLink.End.x, northLink.End.y + 2.4f, northLink.End.z + 4f));
            yield return CaptureHarvest(dir, "03-stepped-district-elevation.png");

            // 5. Inside Market Square's -2.34m sunken cistern undercroft (telemetry overlay displays negative Y).
            Aim(marketRoom.Center + new Vector3(-15.5f, -2.28f, -11.4f),
                marketRoom.Center + new Vector3(-10.0f, -.1f, -13.2f));
            yield return CaptureHarvest(dir, "04-sunken-undercroft-canal.png");

            // 6. On a southern faction boulevard THREE_STORY building's +2.86m overhanging 2nd-floor balcony overlooking the street.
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
            Aim(new Vector3(bBalc.position.x, bRoom.position.y + 2.92f, bBalc.position.z) + frontDir * .35f,
                new Vector3(bBalc.position.x, bRoom.position.y + 2.4f, bBalc.position.z) + frontDir * 12f);
            yield return CaptureHarvest(dir, "05-multistory-poi-2f-balcony.png");

            // 7. From the +5.46m 3rd-floor walkable rooftop terrace overlooking the open city & skybridges.
            Vector3 roofSpot = new Vector3(bCap.position.x, bRoom.position.y + 5.52f, bCap.position.z);
            Aim(roofSpot, roofSpot + frontDir * 16f + Vector3.down * 3.0f);
            yield return CaptureHarvest(dir, "06-rooftop-terrace-and-skybridge-3f.png");

            // 8. Double-sided curbside street sign on Market Square's level East boulevard from front & back.
            var eastLink = Layout.Connections.First(c => c.From == 0 && !c.PassageAlongZ && c.Start.x > marketRoom.Center.x);
            var sign = World.GetComponentsInChildren<Transform>()
                .First(t => t.name.EndsWith(" sign", StringComparison.Ordinal) &&
                    t.GetComponentsInChildren<TextMesh>().Length == 4 &&
                    Vector2.Distance(new Vector2(t.position.x, t.position.z), new Vector2(eastLink.Start.x, eastLink.Start.z)) < 8f);
            float GroundAt(Vector3 p)
            {
                var hits = Physics.RaycastAll(new Vector3(p.x, sign.position.y + 2f, p.z), Vector3.down, 16f,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                float bestY = marketRoom.Center.y;
                bool found = false;
                foreach (var h in hits)
                {
                    if (h.normal.y <= .7f || !h.collider || h.collider is CharacterController ||
                        h.collider.GetComponentInParent<IDamageable>() != null || h.point.y > sign.position.y) continue;
                    if (!found || h.point.y > bestY) { bestY = h.point.y; found = true; }
                }
                return bestY;
            }
            Vector3 signPos = sign.position;
            Vector3 frontCam = signPos - sign.forward * 4.2f;
            frontCam.y = GroundAt(frontCam) + .06f;
            Aim(frontCam, signPos);
            yield return CaptureHarvest(dir, "07-double-sided-curb-sign-front.png");
            Vector3 backCam = signPos + sign.forward * 4.2f;
            backCam.y = GroundAt(backCam) + .06f;
            Aim(backCam, signPos);
            yield return CaptureHarvest(dir, "08-double-sided-curb-sign-back.png");

            // 9. Real 3D combat damage verification + Pause screen telemetry & Copy playtest details.
            var southLink = Layout.Connections.First(c => c.From == 0 && c.PassageAlongZ && c.Start.z < marketRoom.Center.z);
            var southRoom = Layout.Rooms[southLink.To];
            TickDistrict(.2f);
            var enemy = Monsters.Monsters.Where(m => m && m.IsAlive)
                .OrderBy(m => (m.transform.position - southRoom.Center).sqrMagnitude)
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
            Require(Data.Away, "expedition started outside market");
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

            // 10. Bank haul at Market Arch, capture summary, reload & verify rotated positive seed matches Title.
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
