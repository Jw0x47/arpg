using System.Collections;
using System.Linq;
using System.Reflection;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.Persistence;
using Ashenfall.Player;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class HarvestExpeditionTests
    {
        [UnityTest]
        public IEnumerator LiveHarvestSupportsTraversalCombatLootAndObjectives()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.IsNotNull(asset);
            Assert.True(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            var root = new GameObject("Harvest integration test");
            var game = root.AddComponent<AshenfallGameDirector>();
            try
            {
                typeof(AshenfallGameDirector).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(game, new object[] { new SaveManager(), true, design });
                Assert.True(game.NewGame(0, seed: design.Seed));
                Assert.AreEqual("Harvest", game.Data.AreaName);
                Assert.GreaterOrEqual(game.Layout.Rooms.Count, 8);
                Assert.Greater(game.Monsters.Monsters.Count, 0);
                Assert.False(game.OpenVault());

                var motor = game.Rig.Motor;
                Assert.AreEqual(game.Layout.PlayerSpawn, motor.transform.position);
                foreach (var link in game.Layout.Connections)
                {
                    Vector3 axis = new Vector3(link.End.x - link.Start.x, 0, link.End.z - link.Start.z).normalized;
                    var from = link.Start - axis * .65f;
                    var destination = link.End + axis * .65f;
                    motor.Teleport(from + Vector3.up * .07f);
                    Physics.SyncTransforms();
                    Walk(game, destination, $"Connector {link.From} → {link.To}");
                    Assert.Greater(motor.transform.position.y, Mathf.Min(link.Start.y, link.End.y) - .35f,
                        $"Floor at {link.From} → {link.To}");
                    Assert.Less(Vector3.Distance(new Vector3(motor.transform.position.x, 0, motor.transform.position.z),
                        new Vector3(destination.x, 0, destination.z)), .55f,
                        $"Connector {link.From} → {link.To} is blocked.");
                }

                var actor = game.Monsters.Monsters.First();
                var hit = actor.TakeDamage(new CombatHitInfo { Faction = Faction.Player, Damage = 10000,
                    Flags = HitFlags.DamageOverTime, Point = actor.transform.position });
                Assert.True(hit.Killed);

                var cache = game.World.Objects.Single(o => o.name == "provisions" && o.Kind == WorldObjectKind.Chest);
                Use(game, cache);
                var loot = game.World.Loot.First();
                int before = game.Hero.Inventory.Count;
                loot.Land();
                loot.Interaction.Interact(game.Rig.gameObject);
                Assert.AreEqual(before + 1, game.Hero.Inventory.Count);
                Assert.False(cache.Available);

                var objectives = game.World.Objects.Where(o => o.Kind == WorldObjectKind.Waypoint).ToArray();
                Assert.Greater(objectives.Length, 0);
                foreach (var beacon in objectives)
                {
                    Use(game, beacon);
                    beacon.Interact(game.Rig.gameObject);
                    Assert.False(beacon.Available);
                }
                Assert.AreEqual(design.ObjectiveCount, game.World.HarvestObjectivesCompleted);
                Assert.AreEqual(Rarity.Rare, game.World.Loot.Last().Item.Rarity);
                Assert.True(game.ReturnToTitle());
                Assert.True(game.Continue(0));
                Assert.Zero(game.World.HarvestObjectivesCompleted);
                yield return null;
            }
            finally
            {
                Object.Destroy(root);
            }
            yield return null;
        }
        [UnityTest]
        public IEnumerator BakedBuildingsHaveWalkableDoorwaysAndUsableInteriorCaches()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.IsNotNull(asset);
            Assert.True(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            var root = new GameObject("Harvest buildings integration test");
            var game = root.AddComponent<AshenfallGameDirector>();
            try
            {
                var saves = new SaveManager(System.IO.Path.Combine(new SaveManager().DirectoryPath, "BuildingTest"));
                typeof(AshenfallGameDirector).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(game, new object[] { saves, true, design });

                foreach (int seed in new[] { 1, 42, 719 })
                {
                    Assert.True(game.NewGame(0, seed: seed));
                    var motor = game.Rig.Motor;
                    // Check roofs of all 30 baked buildings in this seed (hip roof_bld_*__cap + flat/cupola bld_*__cap).
                    var roofs = game.World.GetComponentsInChildren<Collider>()
                        .Where(c => c.name.EndsWith("__cap", System.StringComparison.Ordinal) &&
                            (c.name.StartsWith("roof_bld_", System.StringComparison.Ordinal) ||
                             c.name.StartsWith("bld_", System.StringComparison.Ordinal)))
                        .ToArray();
                    Assert.AreEqual(30, roofs.Length, $"seed {seed}");
                    var entryTargets = new System.Collections.Generic.List<(string id, Vector3 center, Vector3 doorway, Vector3 outside)>();
                    // Test all Market + northern lots + sample southern halls/shops dynamically via their actual entry_beam.
                    var caches = game.World.Objects.Where(o => o.name.StartsWith("bld_", System.StringComparison.Ordinal) &&
                        o.name.EndsWith("__cache", System.StringComparison.Ordinal)).ToArray();
                    Assert.AreEqual(30, caches.Length, $"seed {seed}");
                    int checkedCount = 0;
                    foreach (var roof in roofs)
                    {
                        string rawName = roof.name.StartsWith("roof_", System.StringComparison.Ordinal)
                            ? roof.name.Substring("roof_".Length)
                            : roof.name;
                        string prefix = rawName.Substring(0, rawName.Length - "cap".Length);
                        var beam = roof.transform.parent.GetComponentsInChildren<Transform>()
                            .FirstOrDefault(t => t.name == prefix + "entry_beam");
                        if (!beam) continue;
                        var floor = roof.transform.parent.GetComponentsInChildren<Transform>()
                            .FirstOrDefault(t => t.name == prefix + "floor");
                        if (!floor) continue;
                        Vector3 center = new Vector3(floor.position.x, floor.parent.position.y, floor.position.z);
                        Vector3 frontDir = -floor.forward;
                        Vector3 doorway = new Vector3(beam.position.x, center.y, beam.position.z);
                        Vector3 outside = doorway + frontDir * 1.45f;
                        entryTargets.Add((prefix, center, doorway, outside));
                        if (seed == 1 || checkedCount < 4)
                        {
                            motor.Teleport(outside + Vector3.up * .06f);
                            Physics.SyncTransforms();
                            Walk(game, doorway - frontDir * 1.2f, $"seed {seed} {prefix} entry");
                            Assert.True(Physics.Raycast(doorway - frontDir * 1.2f + Vector3.up * 1.7f, Vector3.up, out var ceiling, 12f,
                                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"{prefix} has no solid ceiling.");
                            StringAssert.Contains(prefix, ceiling.collider.name);
                            Walk(game, outside, $"seed {seed} {prefix} exit");
                            checkedCount++;
                        }
                    }

                    // Walk up Abandoned Checkpoint's exterior staircase onto the elevated +2.34m rim catwalk and across the skybridge.
                    var cpRoot = game.World.transform.Find("Abandoned Checkpoint");
                    Assert.IsNotNull(cpRoot, $"seed {seed} Abandoned Checkpoint");
                    Vector3 stairStart = cpRoot.position + new Vector3(2.5f, .06f, 16.2f);
                    Vector3 deckGoal = cpRoot.position + new Vector3(10.5f, 2.34f, 16.2f);
                    motor.Teleport(stairStart);
                    Physics.SyncTransforms();
                    Walk(game, deckGoal, $"seed {seed} stair_out climb onto +2.34m rim");
                    Assert.GreaterOrEqual(motor.transform.position.y, cpRoot.position.y + 2.15f, $"seed {seed} failed to climb onto elevated rim");

                    Vector3 bridgeStart = cpRoot.position + new Vector3(9.0f, 2.40f, 13.9f);
                    Vector3 bridgeWest = cpRoot.position + new Vector3(-5.55f, 2.34f, 13.9f);
                    Vector3 westAvenue = cpRoot.position + new Vector3(-5.55f, 0f, 7.2f);
                    var bridgeFoes = game.Monsters.Monsters
                        .Where(m => m && m.gameObject.activeSelf &&
                            m.transform.position.y > cpRoot.position.y + 1.5f &&
                            Mathf.Abs(m.transform.position.z - (cpRoot.position.z + 13.9f)) < 2f)
                        .ToArray();
                    foreach (var bf in bridgeFoes) bf.gameObject.SetActive(false);
                    try
                    {
                        motor.Teleport(bridgeStart);
                        Physics.SyncTransforms();
                        Walk(game, bridgeWest, $"seed {seed} skybridge west crossing");
                        Assert.GreaterOrEqual(motor.transform.position.y, cpRoot.position.y + 2.15f, $"seed {seed} skybridge height");
                        Walk(game, westAvenue, $"seed {seed} sky_stair descent");
                        Assert.LessOrEqual(motor.transform.position.y, cpRoot.position.y + .25f, $"seed {seed} sky_stair landing");
                    }
                    finally
                    {
                        foreach (var bf in bridgeFoes) if (bf) bf.gameObject.SetActive(true);
                    }

                    if (seed == 1)
                    {
                        // Descend Market Square's sunken cistern pit stair (-2.34m) and climb back out.
                        var marketRoot = game.World.transform.Find("Market Square");
                        Assert.IsNotNull(marketRoot, "Market Square");
                        motor.Teleport(marketRoot.position + new Vector3(-8.2f, .06f, -13.2f));
                        Physics.SyncTransforms();
                        Walk(game, marketRoot.position + new Vector3(-14.6f, -2.34f, -13.2f), "Market pit descent");
                        Assert.Less(motor.transform.position.y, marketRoot.position.y - 2.1f, "Failed to descend pit.");
                        Walk(game, marketRoot.position + new Vector3(-8.2f, 0f, -13.2f), "Market pit climb out");
                        Assert.Greater(motor.transform.position.y, marketRoot.position.y - .15f, "Failed to climb out of pit.");

                        // Climb a THREE_STORY building's exterior 1F->2F stair (+2.86m balcony) and 2F->3F stair (+5.46m roof).
                        var roofCache = game.World.Objects.First(o => o.name.StartsWith("roof_bld_", System.StringComparison.Ordinal) &&
                            o.name.EndsWith("__cache", System.StringComparison.Ordinal));
                        string rRaw = roofCache.name.Substring("roof_".Length);
                        string rPrefix = rRaw.Substring(0, rRaw.Length - "cache".Length);
                        var bRoom = roofCache.transform.parent;
                        var bFloor = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == rPrefix + "floor");
                        var bBalc = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == rPrefix + "balcony");
                        var stair0 = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == rPrefix + "ext_stair_0");
                        var landE = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == rPrefix + "ext_land_e");
                        var landW = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == rPrefix + "ext_land_w");
                        Vector3 bRight = bFloor.right;
                        Vector3 bFwd = bFloor.forward;
                        float roomY = bRoom.position.y;
                        var s0Bounds = stair0.GetComponent<Collider>().bounds;
                        Vector3 s0Start = new Vector3(s0Bounds.center.x, roomY + .06f, s0Bounds.center.z) + bFwd * (s0Bounds.extents.magnitude * .55f);
                        s0Start = new Vector3(landE.position.x, roomY + .06f, landE.position.z) + bFwd * 6.9f;
                        motor.Teleport(s0Start);
                        Physics.SyncTransforms();
                        Walk(game, new Vector3(landE.position.x, roomY + 2.86f, landE.position.z), rPrefix + " 1F->2F climb");
                        Assert.GreaterOrEqual(motor.transform.position.y, roomY + 2.65f, rPrefix + " balcony height");
                        var balcW = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == rPrefix + "balc_land_w");
                        Walk(game, new Vector3(balcW.position.x, roomY + 2.86f, balcW.position.z), rPrefix + " balcony traverse");
                        Walk(game, new Vector3(landW.position.x, roomY + 5.46f, landW.position.z), rPrefix + " 2F->3F climb");
                        Assert.GreaterOrEqual(motor.transform.position.y, roomY + 5.25f, rPrefix + " rooftop height");
                        _ = bBalc; _ = bRight;

                        // Drive real AI against authored doorway colliders for Market + Checkpoint lots.
                        game.Monsters.AutoTick = false;
                        foreach (var (id, center, doorway, outside) in entryTargets.Take(5))
                        {
                            game.Monsters.Initialize(game.Layout, game.Combat, game.Events);
                            game.Rig.Motor.Teleport(doorway - (outside - doorway).normalized * 1.6f);
                            var pursuer = game.Monsters.Spawn(new MonsterSpawnData
                            {
                                Archetype = MonsterArchetype.Swarmer,
                                Position = outside
                            });
                            Physics.SyncTransforms();
                            game.Monsters.Step(1.5f);
                            Vector3 inward = (center - doorway).normalized;
                            float crossed = Vector3.Dot(pursuer.transform.position - doorway, inward);
                            Assert.Greater(crossed, .2f, $"{id} blocks a pursuing enemy at its entrance.");
                        }
                    }
                    Assert.True(game.ReturnToTitle());
                    Assert.True(game.Delete(0));
                }
                yield return null;
            }
            finally
            {
                Object.Destroy(root);
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator DistrictTreasuriesAndToolsRespectProgression()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            var root = new GameObject("District test");
            var game = root.AddComponent<AshenfallGameDirector>();
            try
            {
                typeof(AshenfallGameDirector).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(game, new object[] { new SaveManager(System.IO.Path.Combine(Application.temporaryCachePath,
                        System.Guid.NewGuid().ToString("N"))), true, design });
                Assert.True(game.NewGame(0, seed: design.Seed));
                var actor = game.Rig.gameObject;
                var prizes = game.World.Objects.Where(o => o.name == "treasury" || o.name == "supply_chest" || o.name == "e_cache").ToArray();
                Assert.GreaterOrEqual(prizes.Length, 12);
                foreach (var prize in prizes)
                {
                    prize.Interact(actor);
                    Assert.True(prize.Available, prize.transform.parent.name);
                }
                var doors = game.World.Objects.Where(o => o.name.StartsWith("bld_", System.StringComparison.Ordinal) &&
                    (o.name.EndsWith("_hall__cache") || o.name.EndsWith("_shop__cache"))).ToArray();
                Assert.AreEqual(20, doors.Length);
                foreach (var cache in doors)
                {
                    string prefix = cache.name.Substring(0, cache.name.Length - "cache".Length);
                    var beam = cache.transform.parent.GetComponentsInChildren<Transform>()
                        .First(t => t.name == prefix + "entry_beam");
                    var floor = cache.transform.parent.GetComponentsInChildren<Transform>()
                        .First(t => t.name == prefix + "floor");
                    Vector3 frontDir = -floor.forward;
                    Vector3 doorway = new Vector3(beam.position.x, floor.parent.position.y, beam.position.z);
                    Vector3 inside = doorway - frontDir * 1.4f;
                    Vector3 outside = doorway + frontDir * 1.5f;
                    game.Rig.Motor.Teleport(outside + Vector3.up * .06f);
                    Physics.SyncTransforms();
                    Walk(game, inside, cache.name);
                    Walk(game, outside, cache.name);
                }
                var smash = game.World.Objects.Where(o => o.name == "shipment").ToArray();
                Assert.GreaterOrEqual(smash.Length, 2);
                smash[0].Interact(actor);
                Assert.True(smash[0].Available);
                smash[0].Interact(actor);
                Assert.False(smash[0].Available);
                game.Hero.SalvageTier = 1;
                var hit = new CombatHitInfo { Faction = Faction.Player, Damage = 10000 };
                smash[1].GetComponent<WorldTarget>().TakeDamage(hit);
                Assert.False(smash[1].Available);
                Assert.True(game.TryCollectJunk(0, 20));
                var junk = game.World.Objects.First(o => o.name is "Bent nails" or "Broken glass" or "Torn cloth");
                junk.Interact(actor);
                Assert.True(junk.Available);
                Assert.True(Items.FieldSalvage.Recycle(game.Hero));
                junk.Interact(actor);
                junk.Interact(actor);
                Assert.AreEqual(1, game.Hero.JunkCount);
                foreach (var monster in game.Monsters.Monsters.ToArray()) monster.TakeDamage(hit);
                foreach (var prize in prizes)
                {
                    int before = game.World.Objects.Count;
                    prize.Interact(actor);
                    prize.Interact(actor);
                    Assert.False(prize.Available, prize.transform.parent.name);
                    Assert.That(game.World.Objects.Count-before, Is.InRange(7,9));
                }
                yield return null;
            }
            finally { Object.Destroy(root); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator FogOfWarHighGroundScoutingAndWildWaystoneArchWork()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            var root = new GameObject("Wilderness fog and arch test");
            var game = root.AddComponent<AshenfallGameDirector>();
            try
            {
                var saves = new SaveManager(System.IO.Path.Combine(Application.temporaryCachePath, System.Guid.NewGuid().ToString("N")));
                typeof(AshenfallGameDirector).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(game, new object[] { saves, true, design });
                Assert.True(game.NewGame(0, seed: 42));
                var motor = game.Rig.Motor;

                // Prime cartography at Safe Haven spawn (ground height).
                game.UI.CurrentTelemetry();
                Assert.AreEqual(24f, game.UI.CurrentScoutRadius, .1f);
                float baseExplored = game.UI.ExploredFraction;
                Assert.Greater(baseExplored, 0f);

                // Unvisited deep rooms start hidden under fog of war.
                var wildArches = game.World.Objects.Where(o => o.name == "Wild waystone arch" && o.Kind == WorldObjectKind.Exit).ToArray();
                Assert.That(wildArches.Length, Is.InRange(1, 2));
                Vector3 deepPos = wildArches[0].transform.position;
                Assert.False(game.UI.IsMapRevealed(deepPos), "Deep extraction arch must stay hidden under fog until scouted.");

                // Elevate onto a THREE_STORY building's 2F balcony (+2.86m -> 40m) and 3F roof (+5.46m -> 64m).
                var roofCache = game.World.Objects.First(o => o.name.StartsWith("roof_bld_", System.StringComparison.Ordinal) &&
                    o.name.EndsWith("__cache", System.StringComparison.Ordinal));
                string raw = roofCache.name.Substring("roof_".Length);
                string prefix = raw.Substring(0, raw.Length - "cache".Length);
                var bRoom = roofCache.transform.parent;
                var bBalc = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == prefix + "balcony");
                var bCap = bRoom.GetComponentsInChildren<Transform>().First(t => t.name == prefix + "cap");

                motor.Teleport(new Vector3(bBalc.position.x, bRoom.position.y + 2.92f, bBalc.position.z));
                Physics.SyncTransforms();
                game.UI.CurrentTelemetry();
                Assert.AreEqual(40f, game.UI.CurrentScoutRadius, .1f);
                float midExplored = game.UI.ExploredFraction;
                Assert.Greater(midExplored, baseExplored);

                motor.Teleport(new Vector3(bCap.position.x, bRoom.position.y + 5.52f, bCap.position.z));
                Physics.SyncTransforms();
                game.UI.CurrentTelemetry();
                Assert.AreEqual(64f, game.UI.CurrentScoutRadius, .1f);
                Assert.Greater(game.UI.ExploredFraction, midExplored);

                // Leave Safe Haven, collect a find via real interaction, then bank at a deep wild waystone arch.
                var gateRoom = game.Layout.Rooms[System.Array.IndexOf(game.Data.DistrictNames, "City Gate")];
                motor.Teleport(gateRoom.Center + new Vector3(-6.5f, .06f, -5.8f));
                Physics.SyncTransforms();
                game.TickDistrict(.2f);
                Assert.True(game.Data.Away);
                var find0 = game.World.Objects.First(o => o.name == "find_0" && o.Available &&
                    o.transform.parent && o.transform.parent.name == "City Gate");
                Use(game, find0);
                var drop = game.World.Loot.FirstOrDefault();
                if (drop) { drop.Land(); drop.Interaction.Interact(game.Rig.gameObject); }
                else typeof(AshenfallGameDirector).GetMethod("RecordFind", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(game, new object[] { "supplies" });
                motor.Teleport(deepPos + Vector3.forward * 1.9f);
                Physics.SyncTransforms();
                game.TickDistrict(.2f);
                game.UI.CurrentTelemetry();
                Assert.True(game.UI.IsMapRevealed(deepPos), "Approaching the wild waystone arch reveals it on the map.");
                Assert.True(game.BankDistrict(), "Wild waystone arch should allow banking and extracting haul.");
                Assert.True(game.Data.Journal.Banked);
                yield return null;
            }
            finally { Object.Destroy(root); }
            yield return null;
        }

        static void Walk(AshenfallGameDirector game, Vector3 destination, string route)
        {
            FirstPersonMotor motor = game.Rig.Motor;
            const float dt = .02f;
            Vector3 displacement = destination - motor.transform.position;
            displacement.y = 0;
            float yaw = Quaternion.LookRotation(displacement).eulerAngles.y;
            game.Rig.SetLook(yaw, 0);
            float distance = displacement.magnitude;
            int maxSteps = Mathf.CeilToInt(distance / (.06f)) + 15;
            for (int i = 0; i < maxSteps; i++)
            {
                Vector3 offset = destination - motor.transform.position;
                offset.y = 0;
                if (offset.sqrMagnitude <= .2f * .2f) break;
                Vector3 local = motor.transform.InverseTransformDirection(offset.normalized);
                motor.Step(new Vector2(local.x, local.z), false, false, false, dt);
                Assert.That(motor.transform.position.y, Is.InRange(-6.5f, 22f), route);
            }
            Assert.That(Vector3.Distance(new Vector3(destination.x, 0, destination.z),
                new Vector3(motor.transform.position.x, 0, motor.transform.position.z)), Is.LessThan(.55f), route);
            Assert.True(motor.Grounded, route);
            Assert.False(motor.Mantling, route);
            Physics.SyncTransforms();
        }

        static void LookAt(AshenfallGameDirector game, Vector3 target)
        {
            var eye = game.Rig.Camera.transform;
            var angles = Quaternion.LookRotation(target - eye.position).eulerAngles;
            game.Rig.SetLook(angles.y, Mathf.DeltaAngle(0, angles.x));
            Physics.SyncTransforms();
        }

        static void Use(AshenfallGameDirector game, WorldObject obj)
        {
            var target = Vector3.Lerp(obj.transform.position, obj.LabelPosition, .65f);
            for (int i = 0; i < 8; i++)
            {
                var direction = Quaternion.Euler(0, i * 45, 0) * Vector3.forward;
                var feet = obj.transform.position + direction * 2.1f;
                if (Physics.CheckCapsule(feet + Vector3.up * .4f, feet + Vector3.up * 1.35f, .33f,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)) continue;
                game.Rig.Motor.Teleport(feet);
                LookAt(game, target);
                if (game.World.Focus(game.Rig.Camera.transform) != obj) continue;
                Assert.True(game.Interact());
                return;
            }
            Assert.Fail($"Could not aim at {obj.name} from a clear position.");
        }
    }
}
