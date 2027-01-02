using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Presentation;
using Ashenfall.Progression;
using Ashenfall.UI;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class HarvestSalvageFlowTests
    {
        [UnityTest]
        public IEnumerator InventoryRecyclesJunkAndUnlockedGearOnly()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            var dir = Path.Combine(new SaveManager().DirectoryPath, System.Guid.NewGuid().ToString("N"));
            var root = new GameObject("Salvage test");
            try
            {
                var game = root.AddComponent<AshenfallGameDirector>();
                typeof(AshenfallGameDirector).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(game, new object[] { new SaveManager(dir), true, design });
                Assert.True(game.NewGame(0, seed: 521));
                Assert.True(game.TryCollectJunk(2, 20));
                Assert.False(game.TryCollectJunk(1, 1));
                game.Actions.SalvageJunk();
                Assert.AreEqual(20, game.Hero.JunkCount);
                game.ShowPanel(PanelId.Inventory);
                game.Actions.SalvageJunk();
                Assert.AreEqual(20, game.Hero.Scrap);
                game.Actions.UpgradeSalvageTool();
                Assert.AreEqual(1, game.Hero.SalvageTier);
                var helm = new ItemGenerator(521).Generate(1, Rarity.Magic, Slot.Helm);
                helm.Locked = true;
                Assert.True(InventoryService.TryAdd(game.Hero, helm));
                game.Actions.Salvage(0);
                Assert.AreEqual(1, game.Hero.Inventory.Count);
                game.Actions.ToggleLock(0);
                game.Actions.Salvage(0);
                Assert.Zero(game.Hero.Inventory.Count);
                Assert.Greater(game.Hero.Scrap, 0);
                game.ShowPanel(PanelId.None);
                Assert.True(game.TryCollectJunk(1, 4));
                Assert.True(game.ReturnToTitle());
                Assert.True(game.Continue(0));
                Assert.AreEqual(4, game.Hero.TornCloth);
                Assert.AreEqual(1, game.Hero.SalvageTier);
            }
            finally
            {
                Object.Destroy(root);
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
            yield return null;
        }

        static AshenfallGameDirector Boot(GameObject root, string dir, int? seed = null, bool newGame = true)
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.True(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            var game = root.AddComponent<AshenfallGameDirector>();
            typeof(AshenfallGameDirector).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(game, new object[] { new SaveManager(dir), true, design });
            if (newGame) Assert.True(game.NewGame(0, seed: seed ?? design.Seed));
            return game;
        }

        static bool Collect(AshenfallGameDirector game, string kind, int count) =>
            (bool)typeof(AshenfallGameDirector).GetMethod("CollectDistrictResource", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(game, new object[] { kind, count });

        [UnityTest]
        public IEnumerator DirectorBindsSalvageActionsOnStart()
        {
            var dir = Path.Combine(new SaveManager().DirectoryPath, System.Guid.NewGuid().ToString("N"));
            var root = new GameObject("Salvage binding test");
            try
            {
                var game = Boot(root, dir, newGame: false);
                yield return null;
                var a = game.Actions;
                Assert.NotNull(a.PreviewHarvestBulk);
                Assert.NotNull(a.HarvestBulkSalvage);
                Assert.NotNull(a.UndoHarvestSalvage);
                Assert.NotNull(a.SetSalvageSpec);
                Assert.NotNull(a.HarvestUndoLabel);
                Assert.NotNull(a.HarvestSalvageGear);
                var recycle = a.SalvageJunk;
                game.BindHarvestSalvageActions(a);
                Assert.AreSame(recycle, a.SalvageJunk); // Binding twice never stacks wrappers.
            }
            finally { Object.Destroy(root); if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator BulkSalvageSpecializationsAndUndoFlowThroughTheDirector()
        {
            var dir = Path.Combine(new SaveManager().DirectoryPath, System.Guid.NewGuid().ToString("N"));
            var root = new GameObject("Bulk salvage test");
            try
            {
                var game = Boot(root, dir, 521);
                var cues = new List<int>();
                game.Events.Subscribe<HarvestAudioEvent>(e => cues.Add(e.CueId));
                game.BindHarvestSalvageActions(game.Actions);
                var hero = game.Hero;
                var gen = new ItemGenerator(521);
                var junk = new List<ItemData>();
                for (int i = 0; i < 4; i++) { var it = gen.Generate(1, Rarity.Common, Slot.Helm); junk.Add(it); Assert.True(InventoryService.TryAdd(hero, it)); }
                var locked = gen.Generate(1, Rarity.Common, Slot.Helm);
                locked.Locked = true;
                Assert.True(InventoryService.TryAdd(hero, locked));
                int before = hero.Inventory.Count;
                Assert.False(game.BulkSalvage(BulkSalvageRule.CommonOnly)); // Needs the inventory panel.
                game.ShowPanel(PanelId.Inventory);
                var preview = game.Actions.PreviewHarvestBulk(BulkSalvageRule.CommonOnly);
                Assert.GreaterOrEqual(preview.Count, 4);
                Assert.IsTrue(preview.Matches.Contains(junk[0]) && !preview.Matches.Contains(locked));
                Assert.Null(game.Actions.HarvestUndoLabel());
                Assert.False(game.CanUndoSalvage());
                Assert.False(game.UndoLastSalvage());
                game.Actions.HarvestBulkSalvage(BulkSalvageRule.CommonOnly);
                Assert.AreEqual(before - preview.Count, hero.Inventory.Count);
                Assert.True(hero.Inventory.Contains(locked));
                Assert.AreEqual(preview.Scrap, hero.Scrap);
                Assert.Contains((int)Cue.SalvageCrunch, cues);
                Assert.True(game.CanUndoSalvage());
                StringAssert.Contains($"{preview.Count} items", game.Actions.HarvestUndoLabel());

                // A full bag refuses the undo without touching anything.
                var fillers = new List<ItemData>();
                while (hero.Inventory.Count < hero.BagCapacity())
                { var f = gen.Generate(1, Rarity.Rare, Slot.Boots); fillers.Add(f); Assert.True(InventoryService.TryAdd(hero, f)); }
                game.Actions.UndoHarvestSalvage();
                Assert.AreEqual(hero.BagCapacity(), hero.Inventory.Count);
                Assert.AreEqual(preview.Scrap, hero.Scrap);
                Assert.True(game.CanUndoSalvage() == false);
                hero.Inventory.RemoveAll(fillers.Contains);
                Assert.True(game.CanUndoSalvage());
                game.Actions.UndoHarvestSalvage();
                Assert.True(hero.Inventory.Contains(junk[0]));
                Assert.AreEqual(before, hero.Inventory.Count);
                Assert.AreEqual(0, hero.Scrap);
                Assert.Null(game.Actions.HarvestUndoLabel());

                // Specializations need tier II, and the Lens sweetens single-item salvage too.
                Assert.False(game.SetSalvageSpec(3));
                hero.SalvageTier = 2;
                Assert.True(game.Actions.SetSalvageSpec != null);
                game.Actions.SetSalvageSpec(3);
                Assert.AreEqual(3, hero.SalvageSpec);
                var magic = gen.Generate(5, Rarity.Magic, Slot.Ring);
                Assert.True(InventoryService.TryAdd(hero, magic));
                int dust = hero.ArcaneDust;
                game.Actions.Salvage(hero.Inventory.IndexOf(magic));
                Assert.AreEqual(dust + 2, hero.ArcaneDust);
                Assert.False(hero.Inventory.Contains(magic));

                cues.Clear();
                game.ShowPanel(PanelId.None);
                game.Actions.SetSalvageSpec(1);
                Assert.AreEqual(3, hero.SalvageSpec); // Panel closed: no change.
                game.ShowPanel(PanelId.Inventory);
                game.Actions.SetSalvageSpec(1);
                game.ShowPanel(PanelId.None);
                int scrap = hero.Scrap;
                for (int i = 0; i < 4; i++) Assert.True(game.TryCollectJunk(0, 1));
                Assert.AreEqual(scrap + 5, hero.Scrap);
                Assert.Contains((int)Cue.SalvageCrunch, cues);
                game.ShowPanel(PanelId.Inventory);
                game.Actions.SetSalvageSpec(2);
                game.ShowPanel(PanelId.None);
                dust = hero.ArcaneDust;
                Assert.True(game.TryCollectJunk(2, 3));
                Assert.AreEqual(dust + 1, hero.ArcaneDust);

                cues.Clear();
                game.ShowPanel(PanelId.Crafting);
                game.Actions.MakeRecipe((int)Product.Tonic);
                Assert.Contains((int)Cue.WorkshopCraft, cues);
            }
            finally { Object.Destroy(root); if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator SealsDropFromTreasuriesAndRollBackUnlessExtracted()
        {
            var dir = Path.Combine(new SaveManager().DirectoryPath, System.Guid.NewGuid().ToString("N"));
            var root = new GameObject("Seal test");
            try
            {
                var game = Boot(root, dir);
                Assert.True(Collect(game, "seal_3", 2));
                Assert.AreEqual(2, game.Hero.FactionSeals[3]);
                Assert.False(Collect(game, "seal_9", 1));
                Assert.False(Collect(game, "seal_-1", 1));

                // Saved at market: seals are part of the hero.
                Assert.True(game.ReturnToTitle());
                Assert.True(game.Continue(0));
                Assert.AreEqual(2, game.Hero.FactionSeals[3]);
                var actor = game.Rig.gameObject;

                game.Rig.Motor.Teleport(game.Layout.Rooms[1].Center + Vector3.up * .05f);
                game.TickDistrict(.1f);
                Assert.True(game.Data.Away);
                var hit = new CombatHitInfo { Faction = Faction.Player, Damage = 10000 };
                foreach (var monster in game.Monsters.Monsters.ToArray()) monster.TakeDamage(hit);
                var prizes = game.World.Objects.Where(o => o.name == "treasury").ToArray();
                Assert.Greater(prizes.Length, 0);
                long before = DistrictProgress.TotalSeals(game.Hero);
                var tokens = new List<WorldObject>();
                foreach (var prize in prizes)
                {
                    prize.Interact(actor);
                    prize.Interact(actor);
                    Assert.False(prize.Available);
                    var found = game.World.Objects.Where(o => o.Kind == WorldObjectKind.Loot &&
                        System.Array.IndexOf(FactionSealCatalog.Names, o.name) >= 0 && !tokens.Contains(o)).ToArray();
                    Assert.GreaterOrEqual(found.Length, 1, "Every guarded treasury holds its city's seal.");
                    tokens.AddRange(found);
                }
                foreach (var token in tokens) token.Interact(actor);
                Assert.AreEqual(before + tokens.Count, DistrictProgress.TotalSeals(game.Hero));

                // Running out the clock restores the departure checkpoint, so seals must be extracted.
                game.TickDistrict(1201);
                Assert.AreEqual(GameState.Dead, game.State);
                Assert.True(game.Respawn());
                Assert.AreEqual(before, DistrictProgress.TotalSeals(game.Hero));
                Assert.AreEqual(2, game.Hero.FactionSeals[3]);
            }
            finally { Object.Destroy(root); if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator AssayersLensAddsScrapToEverySmashedContainer()
        {
            var dir = Path.Combine(new SaveManager().DirectoryPath, System.Guid.NewGuid().ToString("N"));
            var root = new GameObject("Smash bonus test");
            try
            {
                var game = Boot(root, dir);
                var smash = game.World.Objects.Where(o => o.name == "shipment").ToArray();
                Assert.GreaterOrEqual(smash.Length, 2);
                var hit = new CombatHitInfo { Faction = Faction.Player, Damage = 10000 };
                game.Hero.SalvageTier = 2;
                game.Hero.SalvageSpec = FieldSalvage.Compactor;
                smash[0].GetComponent<WorldTarget>().TakeDamage(hit);
                Assert.False(smash[0].Available);
                Assert.AreEqual(0, game.Hero.Scrap);
                game.Hero.SalvageSpec = FieldSalvage.Lens;
                smash[1].GetComponent<WorldTarget>().TakeDamage(hit);
                Assert.False(smash[1].Available);
                Assert.AreEqual(1, game.Hero.Scrap);
            }
            finally { Object.Destroy(root); if (Directory.Exists(dir)) Directory.Delete(dir, true); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator SpatialAudioDirectorPlaysHarvestEventsAndKeepsMusicLayers()
        {
            var root = new GameObject("Harvest audio test");
            try
            {
                var bus = new GameEventBus();
                var director = root.AddComponent<SpatialAudioDirector>();
                director.Bind(bus);
                Assert.AreEqual(0, director.HarvestCuesHandled);
                foreach (var cue in new[] { Cue.BeaconAttune, Cue.ArchBank, Cue.SalvageCrunch, Cue.WorkshopCraft, Cue.ClockWarning })
                {
                    bus.Publish(new HarvestAudioEvent { CueId = (int)cue, Position = new Vector3(3, 0, 4), Spatial = cue == Cue.BeaconAttune });
                    Assert.AreEqual(cue, director.LastHarvestCue);
                }
                Assert.AreEqual(5, director.HarvestCuesHandled);
                bus.Publish(new HarvestAudioEvent { CueId = (int)Cue.Cut }); // Not a Harvest cue.
                bus.Publish(new HarvestAudioEvent { CueId = 9999 });
                Assert.AreEqual(5, director.HarvestCuesHandled);
                Assert.AreEqual(MusicLayer.Sanctuary, director.Layer);
                director.SetMusicLayer(MusicLayer.ExplorationCombat);
                Assert.AreEqual(MusicLayer.ExplorationCombat, director.Layer);
                director.SetBoss(true);
                Assert.AreEqual(MusicLayer.Boss, director.Layer);
                director.SetMusicLayer(MusicLayer.Sanctuary);
                Assert.AreEqual(MusicLayer.Sanctuary, director.Layer);
                director.Bind(null);
                bus.Publish(new HarvestAudioEvent { CueId = (int)Cue.ArchBank });
                Assert.AreEqual(5, director.HarvestCuesHandled);
            }
            finally { Object.Destroy(root); }
            yield return null;
        }
    }
}
