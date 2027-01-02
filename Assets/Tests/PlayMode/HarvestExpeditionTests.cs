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
                    Vector3 axis = (link.End - link.Start).normalized;
                    var from = link.Start - axis * .65f;
                    var destination = link.End + axis * .65f;
                    motor.Teleport(from + Vector3.up * .07f);
                    Physics.SyncTransforms();
                    int steps = Mathf.CeilToInt(Vector3.Distance(from, destination)/.15f);
                    for (int i = 0; i < steps; i++)
                    {
                        motor.Body.Move(axis * .15f + Vector3.down * .06f);
                        Assert.Greater(motor.transform.position.y, -.15f, $"Floor at {link.From} → {link.To}, step {i}");
                    }
                    Assert.Less(Vector3.Distance(motor.transform.position, destination), .3f,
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
                Assert.True(game.NewGame(0, seed: design.Seed));

                var lots = new (string id, float x, float z, float yaw, float depth)[]
                {
                    ("west_house", -13.9f, 5.5f, 270, 5.5f),
                    ("east_house", 13.9f, 5.5f, 90, 5.5f),
                    ("west_inn", -13.9f, -5.75f, 270, 5.5f),
                    ("east_inn", 13.9f, -5.75f, 90, 5.5f),
                    ("barracks", -12.65f, 9.95f, 270, 7f)
                };
                var routes = new System.Collections.Generic.List<(string id, Vector3 center, Vector3 doorway, Vector3 outside)>();
                foreach (var lot in lots)
                {
                    string prefix = $"bld_{lot.id}__";
                    var roof = game.World.GetComponentsInChildren<MeshCollider>()
                        .Single(c => c.name == $"roof_{prefix}cap");
                    Vector3 center = roof.transform.parent.TransformPoint(new Vector3(lot.x, 0, lot.z));
                    Vector3 forward = Quaternion.Euler(0, lot.yaw, 0) * Vector3.forward;
                    Vector3 doorway = center - forward * (lot.depth / 2);
                    Vector3 outside = doorway - forward * 1.5f;
                    routes.Add((lot.id, center, doorway, outside));
                    var motor = game.Rig.Motor;
                    motor.Teleport(outside + Vector3.up * .06f);
                    Physics.SyncTransforms();
                    Walk(game, center, $"{lot.id} entry");
                    Assert.True(Physics.Raycast(center + Vector3.up * 1.7f, Vector3.up, out var ceiling, 8,
                        Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore), $"{lot.id} has no solid ceiling.");
                    StringAssert.Contains(prefix, ceiling.collider.name);

                    var cache = game.World.Objects.Single(o => o.name == prefix + "cache");
                    LookAt(game, Vector3.Lerp(cache.transform.position, cache.LabelPosition, .65f));
                    Assert.AreSame(cache, game.World.Focus(game.Rig.Camera.transform), $"{lot.id} cache from interior");
                    Assert.True(game.Interact());
                    Assert.False(cache.Available);
                    var pile = game.World.Objects.Where(o => o.Kind == WorldObjectKind.Loot && o.Available).ToArray();
                    Assert.That(pile.Length, Is.InRange(4, 6), lot.id);
                    int beforeJunk = game.Hero.JunkCount;
                    foreach (var drop in game.World.Loot.ToArray())
                    {
                        drop.Land();
                        Assert.That(drop.Landing.y, Is.LessThan(1.6f), $"{lot.id} loot landed out of reach.");
                        int count = game.Hero.Inventory.Count;
                        LookAt(game, drop.Interaction.LabelPosition);
                        Assert.AreSame(drop.Interaction, game.World.Focus(game.Rig.Camera.transform), $"{lot.id} dropped loot");
                        Assert.True(game.Interact());
                        Assert.AreEqual(count + 1, game.Hero.Inventory.Count);
                    }
                    foreach (var resource in pile)
                        if (resource.Available) resource.Interact(game.Rig.gameObject);
                    Assert.GreaterOrEqual(game.Hero.JunkCount, beforeJunk+2);
                    Walk(game, outside, $"{lot.id} exit");
                }

                // Drive the real AI against the authored colliders with one pursuer at a time.
                game.Monsters.AutoTick = false;
                foreach (var (id, center, doorway, outside) in routes)
                {
                    game.Monsters.Initialize(game.Layout, game.Combat, game.Events);
                    game.Rig.Motor.Teleport(center);
                    var pursuer = game.Monsters.Spawn(new MonsterSpawnData
                    {
                        Archetype = MonsterArchetype.Swarmer,
                        Position = outside
                    });
                    Physics.SyncTransforms();
                    game.Monsters.Step(1.4f);
                    Vector3 inward = (center - doorway).normalized;
                    float crossed = Vector3.Dot(pursuer.transform.position - doorway, inward);
                    Assert.Greater(crossed, .25f, $"{id} blocks a pursuing enemy at its entrance.");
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
                var prizes = game.World.Objects.Where(o => o.name == "treasury").ToArray();
                Assert.AreEqual(10, prizes.Length);
                foreach (var prize in prizes)
                {
                    prize.Interact(actor);
                    Assert.True(prize.Available, prize.transform.parent.name);
                }
                var doors = game.World.Objects.Where(o => o.name.EndsWith("_hall__cache") || o.name.EndsWith("_shop__cache")).ToArray();
                Assert.AreEqual(20, doors.Length);
                foreach (var cache in doors)
                {
                    var center = cache.transform.TransformPoint(new Vector3(-1.15f, -.08f, -.56f));
                    var outside = center-cache.transform.forward*5.4f;
                    game.Rig.Motor.Teleport(outside+Vector3.up*.06f);
                    Physics.SyncTransforms();
                    Walk(game,center,cache.name);
                    LookAt(game,Vector3.Lerp(cache.transform.position,cache.LabelPosition,.65f));
                    Assert.AreSame(cache,game.World.Focus(game.Rig.Camera.transform),cache.name);
                    Walk(game,outside,cache.name);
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
                Assert.That(motor.transform.position.y, Is.InRange(-.12f, .6f), route);
            }
            Assert.That(Vector3.Distance(destination, motor.transform.position), Is.LessThan(.4f), route);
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
