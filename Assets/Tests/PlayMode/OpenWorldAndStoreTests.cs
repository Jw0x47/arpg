using System;
using System.Collections.Generic;
using System.Linq;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class OpenWorldAndStoreTests : VaultFixture
    {
        static bool TryFindOutdoorSpot(RoomData room, DungeonDoorData door, out Vector3 worldPos)
        {
            var plan = new VaultRoomCatalog(room, door);
            foreach (var deck in plan.Decks)
            {
                if (deck.Ramp || !Mathf.Approximately(deck.Floor, 0f)) continue;
                for (float x = Mathf.Ceil(deck.Left + 1.5f); x <= deck.Right - 1.5f; x += 2f)
                for (float z = Mathf.Ceil(deck.South + 1.5f); z <= deck.North - 1.5f; z += 2f)
                {
                    if (plan.BuildingFootprints.Any(fp =>
                        x >= fp.xMin - .5f && x <= fp.xMax + .5f && z >= fp.yMin - .5f && z <= fp.yMax + .5f)) continue;
                    if (plan.Roofs.Any(r =>
                        x >= r.min.x - .5f && x <= r.max.x + .5f && z >= r.min.z - .5f && z <= r.max.z + .5f)) continue;
                    if (plan.Walls.Any(w => w.min.y < 24f && w.max.y > 0f &&
                        x >= w.min.x - 1f && x <= w.max.x + 1f && z >= w.min.z - 1f && z <= w.max.z + 1f)) continue;
                    if (plan.Decks.Any(d => d.Floor > .1f &&
                        x >= d.Left - .5f && x <= d.Right + .5f && z >= d.South - .5f && z <= d.North + .5f)) continue;
                    worldPos = room.Center + new Vector3(x, 0f, z);
                    return true;
                }
            }
            worldPos = default;
            return false;
        }

        [Test]
        public void OutdoorCourtyardsAndTwentyFourMetreCausewaysHaveOpenSky()
        {
            StartHero(seed: 0);
            Assert.True(Game.OpenVault(0, VaultObjectiveKind.Monoliths, VaultTheme.VerdantOvergrowth));

            // Entry spawn courtyard has open sky overhead.
            var entryPos = Map.Rooms[0].Center + Map.PlayerSpawn;
            Assert.True(Physics.Raycast(entryPos + Vector3.up * 1.5f, Vector3.down, 3f, ~0, QueryTriggerInteraction.Ignore),
                "Entry courtyard missing ground");
            Assert.False(Physics.Raycast(entryPos + Vector3.up * 1.5f, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore),
                "Entry courtyard unexpectedly covered by ceiling");

            // Confirm CentralSpire, SplitCanyon, and all rooms have open-sky courtyard spots clear of roofs & footprints.
            Assert.True(Map.Rooms.Any(r => r.Template == VaultRoomTemplate.CentralSpire));
            Assert.True(Map.Rooms.Any(r => r.Template == VaultRoomTemplate.SplitCanyon));

            for (int i = 0; i < Map.Rooms.Count; i++)
            {
                var room = Map.Rooms[i];
                var door = Map.DungeonDoors.Find(d => d.RoomIndex == i);
                Assert.True(TryFindOutdoorSpot(room, door, out var outdoor),
                    $"No open courtyard spot found for {room.Template} ({room.Tier})");
                Assert.True(Physics.Raycast(outdoor + Vector3.up * 1.5f, Vector3.down, out var groundHit, 3f, ~0, QueryTriggerInteraction.Ignore),
                    $"Courtyard spot {outdoor} missing ground in {room.Template}");
                Assert.AreEqual(0f, groundHit.point.y, .15f);
                Assert.False(Physics.Raycast(outdoor + Vector3.up * 1.5f, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore),
                    $"Courtyard spot {outdoor} in {room.Template} has unexpected ceiling overhead");
            }

            // All connected districts have 24m-wide open-air causeways with NO tunnel ceiling overhead.
            var passages = Map.Connections.Where(c => c.Type == ConnectionType.Passage).ToArray();
            Assert.IsNotEmpty(passages);
            foreach (var link in passages)
            {
                var mid = (link.Start + link.End) * .5f;
                var dir = (link.End - link.Start).normalized;
                var side = Vector3.Cross(Vector3.up, dir);

                // Verify open sky directly above the central milestone monument too.
                Assert.False(Physics.Raycast(mid + Vector3.up * 6.0f, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore),
                    $"Causeway midpoint {mid} has overhead ceiling");

                // Check wide 24m span ([-11m .. +11m] across both lanes, skipping the 2.2m center monument at +0.4m).
                foreach (float along in new[] { -5f, 0f, 5f })
                foreach (float lateral in new[] { -11f, -6f, -2.5f, 3.5f, 6f, 11f })
                {
                    var p = mid + dir * along + side * lateral;
                    Assert.True(Physics.Raycast(p + Vector3.up * 1.5f, Vector3.down, out var bridgeHit, 3f, ~0, QueryTriggerInteraction.Ignore),
                        $"Causeway deck missing at {p}");
                    Assert.AreEqual(0f, bridgeHit.point.y, .15f);
                    Assert.False(Physics.Raycast(p + Vector3.up * 1.5f, Vector3.up, 30f, ~0, QueryTriggerInteraction.Ignore),
                        $"Causeway ceiling detected at {p}");
                }
            }
        }

        [Test]
        public void EveryNonEntryTemplateHasRoofedSubCryptAndEnclosedBuildingWithNavigatorPath()
        {
            StartHero(seed: 0);
            var verifiedTemplates = new HashSet<VaultRoomTemplate>();
            bool verifiedBoss = false;

            for (int seed = 0; seed < 12 && (verifiedTemplates.Count < 10 || !verifiedBoss); seed++)
            {
                if (seed > 0)
                {
                    Use(Prop(VaultInteractionKind.ExtractionPortal));
                    Assert.True(Game.ContinueSummary());
                }
                Assert.True(Game.OpenVault(seed, VaultObjectiveKind.Monoliths, VaultTheme.VerdantOvergrowth));

                var nav = Game.Monsters.Navigator;
                Assert.IsNotNull(nav);

                for (int i = 0; i < Map.Rooms.Count; i++)
                {
                    var room = Map.Rooms[i];
                    if (room.Tier == VaultRoomTier.Entry) continue;
                    bool isBoss = room.Tier == VaultRoomTier.Boss;
                    if (!isBoss && verifiedTemplates.Contains(room.Template) && (!isBoss || verifiedBoss)) continue;

                    var door = Map.DungeonDoors.Find(d => d.RoomIndex == i);
                    var plan = new VaultRoomCatalog(room, door);

                    // 1. At least one roofed -6m subterranean crypt POI with solid ceiling overhead.
                    var cryptPoi = Map.Pois.FirstOrDefault(p => p.RoomIndex == i && p.Position.y < -3f);
                    Assert.IsNotNull(cryptPoi, $"{room.Template} ({room.Tier}) missing -6m subterranean crypt POI");
                    Assert.True(Physics.Raycast(cryptPoi.Position + Vector3.up * 1.2f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore),
                        $"{room.Template} crypt POI missing floor");
                    Assert.True(Physics.Raycast(cryptPoi.Position + Vector3.up * 1.2f, Vector3.up, out var cryptCeiling, 8f, ~0, QueryTriggerInteraction.Ignore),
                        $"{room.Template} ({room.Tier}) crypt POI at {cryptPoi.Position} missing solid ceiling within 8m");
                    Assert.LessOrEqual(cryptCeiling.distance, 8f);

                    // 2. At least one enclosed above-ground building POI inside BuildingFootprints with solid roof/ceiling <= 8m.
                    var indoorPoi = Map.Pois.FirstOrDefault(p =>
                    {
                        if (p.RoomIndex != i || p.Position.y < -.1f) return false;
                        var local = p.Position - room.Center;
                        return plan.BuildingFootprints.Any(fp => fp.Contains(new Vector2(local.x, local.z)));
                    });
                    Assert.IsNotNull(indoorPoi, $"{room.Template} ({room.Tier}) missing enclosed building POI inside BuildingFootprints");
                    Assert.True(Physics.Raycast(indoorPoi.Position + Vector3.up * 1.2f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore),
                        $"{room.Template} indoor POI missing floor");
                    Assert.True(Physics.Raycast(indoorPoi.Position + Vector3.up * 1.2f, Vector3.up, out var buildingRoof, 8f, ~0, QueryTriggerInteraction.Ignore),
                        $"{room.Template} ({room.Tier}) indoor POI at {indoorPoi.Position} missing solid building roof within 8m");
                    Assert.LessOrEqual(buildingRoof.distance, 8f);

                    // 3. SpatialNavigator3D / VaultSurfaces routes from outdoor courtyard to both indoor & crypt POIs.
                    Assert.True(TryFindOutdoorSpot(room, door, out var outdoorPos),
                        $"{room.Template} ({room.Tier}) missing outdoor courtyard spot");

                    Vector3 firstIndoorStep = nav.Waypoint(outdoorPos, indoorPoi.Position);
                    Assert.Greater(Vector3.Distance(firstIndoorStep, outdoorPos), .1f,
                        $"Navigator failed to step from courtyard toward indoor POI in {room.Template}");
                    Assert.True(CanWalkWithNavigator(nav, outdoorPos, indoorPoi.Position),
                        $"Navigator could not reach indoor POI in {room.Template}");

                    Vector3 firstCryptStep = nav.Waypoint(outdoorPos, cryptPoi.Position);
                    Assert.Greater(Vector3.Distance(firstCryptStep, outdoorPos), .1f,
                        $"Navigator failed to step from courtyard toward crypt POI in {room.Template}");
                    Assert.True(CanWalkWithNavigator(nav, outdoorPos, cryptPoi.Position),
                        $"Navigator could not reach -6m crypt POI in {room.Template}");

                    if (isBoss) verifiedBoss = true;
                    else verifiedTemplates.Add(room.Template);
                }
            }

            Assert.AreEqual(10, verifiedTemplates.Count, "Did not cover all 10 non-Entry VaultRoomTemplates");
            Assert.True(verifiedBoss, "Did not verify Boss room");
        }

        [Test]
        public void ZeroFloorHolesUnderStairsAndEveryUpdraftReachesThirteenMetreSkyTerrace()
        {
            StartHero(seed: 0);
            var verifiedTemplates = new HashSet<VaultRoomTemplate>();
            bool verifiedEntry = false;
            bool verifiedBoss = false;

            for (int seed = 0; seed < 12 && (!verifiedEntry || !verifiedBoss || verifiedTemplates.Count < 10); seed++)
            {
                if (seed > 0)
                {
                    Use(Prop(VaultInteractionKind.ExtractionPortal));
                    Assert.True(Game.ContinueSummary());
                }
                Assert.True(Game.OpenVault(seed, VaultObjectiveKind.Monoliths, VaultTheme.VerdantOvergrowth));

                for (int i = 0; i < Map.Rooms.Count; i++)
                {
                    var room = Map.Rooms[i];
                    bool isEntry = room.Tier == VaultRoomTier.Entry;
                    bool isBoss = room.Tier == VaultRoomTier.Boss;
                    if (isEntry && verifiedEntry) continue;
                    if (isBoss && verifiedBoss) continue;
                    if (!isEntry && !isBoss && verifiedTemplates.Contains(room.Template)) continue;

                    // 1a. Continuous -6m crypt floor across [-19..19] x [-19..19] (2m grid) and under -6->0 stairs.
                    for (float x = -19f; x <= 19f; x += 2f)
                    for (float z = -19f; z <= 19f; z += 2f)
                    {
                        var origin = room.Center + new Vector3(x, -4.5f, z);
                        if (Physics.CheckSphere(origin, .05f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        Assert.True(Physics.Raycast(origin, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore),
                            $"{room.Template} ({room.Tier}) -6m floor hole at ({x}, {z})");
                        Assert.GreaterOrEqual(hit.point.y, -6.35f,
                            $"{room.Template} ({room.Tier}) -6m floor too low ({hit.point.y}) at ({x}, {z})");
                    }

                    foreach (float x in new[] { -10.5f, -9f, -7.5f })
                    for (float z = -15.5f; z <= -4.5f; z += 1.5f)
                    {
                        var origin = room.Center + new Vector3(x, -4.5f, z);
                        Assert.True(Physics.Raycast(origin, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore),
                            $"{room.Template} ({room.Tier}) under-stair -6m hole at ({x}, {z})");
                        Assert.GreaterOrEqual(hit.point.y, -6.35f,
                            $"{room.Template} ({room.Tier}) under-stair -6m hit too low at ({x}, {z})");
                    }

                    // 1b. Continuous y=0 floor/plinth under upper half of 0->6.5 stairs.
                    foreach (float x in new[] { 7.5f, 9f, 10.5f })
                    for (float z = 8.5f; z <= 13.5f; z += 1f)
                    {
                        var origin = room.Center + new Vector3(x, .8f, z);
                        Assert.True(Physics.Raycast(origin, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore),
                            $"{room.Template} ({room.Tier}) under 0->6.5 stair hole at ({x}, {z})");
                        Assert.GreaterOrEqual(hit.point.y, -.05f,
                            $"{room.Template} ({room.Tier}) under 0->6.5 stair dropped below y=0 ({hit.point.y}) at ({x}, {z})");
                    }

                    // 2. Every Updraft pad has clear overhead cylinder and launches onto the +13m Sky-Terrace.
                    var plan = new VaultRoomCatalog(room, Map.DungeonDoors.Find(d => d.RoomIndex == i));
                    var roomPads = Map.Updrafts.Where(u => u.RoomIndex == i).ToList();
                    Assert.IsNotEmpty(roomPads);
                    foreach (var pad in roomPads)
                    {
                        Assert.False(Physics.SphereCast(pad.Position + Vector3.up * 1.0f, .75f, Vector3.up, out _,
                            15.5f, ~0, QueryTriggerInteraction.Ignore),
                            $"{room.Template} ({room.Tier}) updraft {pad.Position} obstructed overhead");

                        var local = pad.Position - room.Center;
                        var landing = isBoss && Vector3.Distance(local, plan.SecondPad) < .01f
                            ? plan.SecondPadLanding : plan.PadLanding;
                        var dir = landing - local;
                        dir.y = 0f;
                        float yaw = Quaternion.LookRotation(dir, Vector3.up).eulerAngles.y;

                        var motor = Game.Rig.Motor;
                        Game.Rig.SetLook(yaw, 0f);
                        motor.Teleport(pad.Position);
                        Physics.SyncTransforms();
                        Game.World.TickVault(1f / 60f);

                        for (int frame = 0; frame < 132; frame++)
                        {
                            var move = motor.transform.position.y >= 12.4f ? Vector2.up : Vector2.zero;
                            motor.Step(move, false, false, false, 1f / 60f);
                        }

                        Assert.True(motor.Grounded,
                            $"{room.Template} ({room.Tier}) updraft {local} failed to land grounded (y={motor.transform.position.y:F2})");
                        Assert.GreaterOrEqual(motor.transform.position.y, 12.9f,
                            $"{room.Template} ({room.Tier}) updraft {local} failed to reach +13m Sky-Terrace (y={motor.transform.position.y:F2})");
                    }

                    if (isEntry) verifiedEntry = true;
                    else if (isBoss) verifiedBoss = true;
                    else verifiedTemplates.Add(room.Template);
                }
            }

            Assert.True(verifiedEntry, "Did not verify Entry room");
            Assert.True(verifiedBoss, "Did not verify Boss room");
            Assert.AreEqual(10, verifiedTemplates.Count, "Did not verify all 10 non-Entry VaultRoomTemplates");
        }

        static bool CanWalkWithNavigator(Ashenfall.AI.SpatialNavigator3D nav, Vector3 start, Vector3 goal)
        {
            var pos = start;
            for (int step = 0; step < 140; step++)
            {
                if (Vector3.Distance(pos, goal) <= 1.5f) return true;
                var wp = nav.Waypoint(pos, goal);
                if (Vector3.Distance(wp, pos) < .01f) break;
                pos = Vector3.MoveTowards(pos, wp, 1f);
            }
            return Vector3.Distance(pos, goal) <= 1.5f;
        }

        [Test]
        public void QuartermasterSellBulkAndItemLockRespectPendingAndPersist()
        {
            StartHero(seed: 701);
            var gen = new ItemGenerator(404);
            var c0 = gen.Generate(1, Rarity.Common);
            var m0 = gen.Generate(1, Rarity.Magic);
            var mLocked = gen.Generate(2, Rarity.Magic);
            var r0 = gen.Generate(3, Rarity.Rare);
            var lLocked = gen.Generate(4, Rarity.Legendary);
            var l0 = gen.Generate(4, Rarity.Legendary);

            Assert.True(InventoryService.TryAdd(Hero, c0));
            Assert.True(InventoryService.TryAdd(Hero, m0));
            Assert.True(InventoryService.TryAdd(Hero, mLocked));
            Assert.True(InventoryService.TryAdd(Hero, r0));
            Assert.True(InventoryService.TryAdd(Hero, lLocked));
            Assert.True(InventoryService.TryAdd(Hero, l0));
            while (Hero.Inventory.Count < InventoryService.Capacity(Hero))
                Assert.True(InventoryService.TryAdd(Hero, gen.Generate(1, Rarity.Common)));
            var pending = gen.Generate(3, Rarity.Rare);
            Hero.PendingItems.Add(pending);
            Assert.AreEqual(InventoryService.Capacity(Hero), Hero.Inventory.Count);

            Use(Game.World.Objects.Single(o => o.name == "Quartermaster"));
            Assert.AreEqual(PanelId.Vendor, Game.UI.Panel);

            Game.Actions.ToggleLock(2);
            Game.Actions.ToggleLock(4);
            Assert.True(mLocked.Locked);
            Assert.True(lLocked.Locked);

            // Single Sell must reject locked item.
            int goldBefore = Hero.Gold;
            Game.Actions.Sell(2);
            Assert.AreEqual(goldBefore, Hero.Gold);
            Assert.AreEqual(InventoryService.Capacity(Hero), Hero.Inventory.Count);
            Assert.AreSame(mLocked, Hero.Inventory[2]);

            // SellBulk(Magic) matches preview, skips locked Magic, and delivers PendingItems.
            var (magicCount, magicGold) = InventoryService.PreviewSellBulk(Hero, Rarity.Magic);
            Assert.AreEqual(InventoryService.Capacity(Hero) - 4, magicCount);
            goldBefore = Hero.Gold;
            Game.Actions.SellBulk(Rarity.Magic);
            Assert.AreEqual(goldBefore + magicGold, Hero.Gold);
            Assert.IsEmpty(Hero.PendingItems);
            Assert.True(Hero.Inventory.Contains(pending));
            Assert.True(Hero.Inventory.Contains(mLocked));
            Assert.True(Hero.Inventory.Contains(r0));
            Assert.True(Hero.Inventory.Contains(lLocked));
            Assert.True(Hero.Inventory.Contains(l0));
            Assert.AreEqual(5, Hero.Inventory.Count);

            // SellBulk(Rare) matches preview and keeps locked Magic + Legendaries.
            var (rareCount, rareGold) = InventoryService.PreviewSellBulk(Hero, Rarity.Rare);
            Assert.AreEqual(2, rareCount);
            goldBefore = Hero.Gold;
            Game.Actions.SellBulk(Rarity.Rare);
            Assert.AreEqual(goldBefore + rareGold, Hero.Gold);
            Assert.AreEqual(3, Hero.Inventory.Count);

            // SellBulk(Mythic) matches preview and leaves ONLY locked items intact.
            var (allCount, allGold) = InventoryService.PreviewSellBulk(Hero, Rarity.Mythic);
            Assert.AreEqual(1, allCount);
            goldBefore = Hero.Gold;
            Game.Actions.SellBulk(Rarity.Mythic);
            Assert.AreEqual(goldBefore + allGold, Hero.Gold);
            CollectionAssert.AreEquivalent(new[] { mLocked.Id, lLocked.Id }, Hero.Inventory.Select(i => i.Id));

            // Locked state persists across Save -> ReturnToTitle -> Continue.
            Game.ShowPanel(PanelId.None);
            Assert.True(Game.Save());
            Assert.True(Game.ReturnToTitle());
            Assert.True(Game.Continue(0));
            Assert.AreEqual(2, Hero.Inventory.Count);
            Assert.True(Hero.Inventory.All(i => i.Locked));
            CollectionAssert.AreEquivalent(new[] { mLocked.Id, lLocked.Id }, Hero.Inventory.Select(i => i.Id));
        }

        [Test]
        public void BromSalvageBulkAndItemLockRespectMaterialsOrbsAndPending()
        {
            StartHero(seed: 702);
            var gen = new ItemGenerator(505);
            var c0 = gen.Generate(1, Rarity.Common);
            var m0 = gen.Generate(2, Rarity.Magic);
            var mLocked = gen.Generate(2, Rarity.Magic);
            var r0 = gen.Generate(3, Rarity.Rare);
            var l0 = gen.Generate(5, Rarity.Legendary);
            var lLocked = gen.Generate(5, Rarity.Legendary);

            Assert.True(InventoryService.TryAdd(Hero, c0));
            Assert.True(InventoryService.TryAdd(Hero, m0));
            Assert.True(InventoryService.TryAdd(Hero, mLocked));
            Assert.True(InventoryService.TryAdd(Hero, r0));
            Assert.True(InventoryService.TryAdd(Hero, l0));
            Assert.True(InventoryService.TryAdd(Hero, lLocked));
            while (Hero.Inventory.Count < InventoryService.Capacity(Hero))
                Assert.True(InventoryService.TryAdd(Hero, gen.Generate(1, Rarity.Common)));
            var pending = gen.Generate(3, Rarity.Rare);
            Hero.PendingItems.Add(pending);

            // Lock items from PanelId.Inventory before visiting Brom.
            Game.ShowPanel(PanelId.Inventory);
            Game.Actions.ToggleLock(2);
            Game.Actions.ToggleLock(5);
            Assert.True(mLocked.Locked);
            Assert.True(lLocked.Locked);
            Game.ShowPanel(PanelId.None);

            Use(Game.World.Objects.Single(o => o.name == "Brom"));
            Assert.AreEqual(PanelId.Crafting, Game.UI.Panel);

            int startScrap = Hero.Scrap;
            int startDust = Hero.ArcaneDust;
            int startCrystals = Hero.VeiledCrystals;
            int startOrbs = Hero.Currency.Sum();

            // Single Salvage rejects locked item.
            Game.Actions.Salvage(2);
            Assert.AreEqual(InventoryService.Capacity(Hero), Hero.Inventory.Count);
            Assert.AreEqual(startScrap, Hero.Scrap);
            Assert.AreEqual(startOrbs, Hero.Currency.Sum());

            // SalvageBulk(Magic) salvages unlocked Common/Magic, delivers PendingItems, keeps locked items.
            Game.Actions.SalvageBulk(Rarity.Magic);
            Assert.Greater(Hero.Scrap, startScrap);
            Assert.Greater(Hero.ArcaneDust, startDust);
            Assert.Greater(Hero.Currency.Sum(), startOrbs);
            Assert.IsEmpty(Hero.PendingItems);
            Assert.True(Hero.Inventory.Contains(pending));
            Assert.AreEqual(5, Hero.Inventory.Count);

            // SalvageBulk(Rare) salvages unlocked Rares (including delivered pending) and awards Veiled Crystals.
            int preRareScrap = Hero.Scrap, preRareDust = Hero.ArcaneDust, preRareCrystals = Hero.VeiledCrystals, preRareOrbs = Hero.Currency.Sum();
            Game.Actions.SalvageBulk(Rarity.Rare);
            Assert.Greater(Hero.Scrap, preRareScrap);
            Assert.Greater(Hero.ArcaneDust, preRareDust);
            Assert.Greater(Hero.VeiledCrystals, preRareCrystals);
            Assert.Greater(Hero.Currency.Sum(), preRareOrbs);
            Assert.AreEqual(3, Hero.Inventory.Count);

            // SalvageBulk(Mythic) salvages unlocked Legendary and leaves ONLY locked items untouched.
            int preAllCrystals = Hero.VeiledCrystals, preAllOrbs = Hero.Currency.Sum();
            Game.Actions.SalvageBulk(Rarity.Mythic);
            Assert.Greater(Hero.VeiledCrystals, preAllCrystals);
            Assert.Greater(Hero.Currency.Sum(), preAllOrbs);
            CollectionAssert.AreEquivalent(new[] { mLocked.Id, lLocked.Id }, Hero.Inventory.Select(i => i.Id));
        }
    }
}
