using System.Collections;
using System.IO;
using System.Linq;
using System.Reflection;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Player;
using Ashenfall.Progression;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ashenfall.Tests.PlayMode
{
    // End-to-end non-cheating Harvest gameplay loop: real motor steering, real weapon/ability
    // combat over simulated frames (no Damage=10000 shortcuts), real smash/loot/salvage/undo,
    // specialization, Workshop crafting, arch banking, reload persistence, and rotated seed.
    public sealed class HarvestRealGameplayTests
    {
        GameObject root;
        SaveManager saves;
        AshenfallGameDirector game;

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (root) Object.Destroy(root);
            yield return null;
            if (saves != null && Directory.Exists(saves.DirectoryPath)) Directory.Delete(saves.DirectoryPath, true);
        }

        [UnityTest]
        public IEnumerator FullNonCheatingHarvestLoopPersistsAndRotatesSeed()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.NotNull(asset);
            Assert.True(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            saves = new SaveManager(Path.Combine(new SaveManager().DirectoryPath, System.Guid.NewGuid().ToString("N")));
            root = new GameObject("Real Harvest Gameplay Test");
            game = root.AddComponent<AshenfallGameDirector>();
            typeof(AshenfallGameDirector).GetMethod("Initialize", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(game, new object[] { saves, true, design });

            // 1. Create character with a positive seed & confirm hidden Emberhold wasn't built on Title.
            Assert.AreEqual(GameState.Title, game.State);
            Assert.IsNull(game.World, "Harvest title screen must skip building legacy Emberhold.");
            Assert.True(game.NewGame(0, "Vaelen", false, 42));
            Assert.AreEqual(42, game.Layout.Seed);
            Assert.AreEqual(42, game.Current.Seed);
            Assert.False(game.Data.Away);
            StringAssert.StartsWith("v0.3.0   /   AF-", BuildStamp.DisplayId);
            StringAssert.Contains("Seed 42", game.UI.CurrentTelemetry());

            // 2. Spend 3 attribute points via real UI actions.
            game.ShowPanel(PanelId.Passives);
            game.Actions.ImproveAttribute(3); // Constitution
            game.Actions.ImproveAttribute(0); // Strength
            game.Actions.ImproveAttribute(2); // Intelligence
            Assert.AreEqual(0, DistrictProgress.Available(game.Hero));
            game.ShowPanel(PanelId.None);

            // 3. Select contract ("Trade routes") & confirm dynamic target configuration ran.
            game.ShowPanel(PanelId.Bingo);
            Assert.IsNotNull(game.Data.Journal.KeeperRoom);
            game.Data.Journal.Select(1);
            Assert.AreEqual("Trade routes", game.Data.Contract);
            game.ShowPanel(PanelId.None);

            // 4. Physically steer out of Market Square across the north bridge into City Gate.
            var startRoom = game.Layout.Rooms[0];
            var northLink = game.Layout.Connections.First(c => c.From == 0 && c.PassageAlongZ && c.Start.z > startRoom.Center.z);
            var northRoom = game.Layout.Rooms[northLink.To];
            Vector3 exitGoal = northLink.End + Vector3.forward * 2.5f;
            SteerTo(new Vector3(northLink.Start.x, 0, game.Rig.transform.position.z));
            SteerTo(new Vector3(northLink.Start.x, 0, northLink.Start.z - .5f));
            SteerTo(exitGoal);
            game.TickDistrict(.2f);
            Assert.True(game.Data.Away, "Walking across the bridge should start the expedition.");
            Assert.False(game.Combat.Invulnerable);

            // 5. Gather City Gate's find_0, smash find_1 with real LMB swings, and collect spilled loot.
            int findsBefore = game.Data.RunFinds;
            SteerTo(northRoom.Center + new Vector3(0f, 0f, -5.8f));
            SteerTo(northRoom.Center + new Vector3(-6.2f, 0f, -5.8f));
            var find0 = game.World.Objects.First(o => o.name == "find_0" && o.Available &&
                o.transform.parent && o.transform.parent.name == "City Gate");
            AimAt(Vector3.Lerp(find0.transform.position, find0.LabelPosition, .65f));
            Assert.AreEqual(find0, game.World.Focus(game.Rig.Camera.transform));
            Assert.True(game.Interact());
            CollectNearbyLoot();

            SteerTo(northRoom.Center + new Vector3(0f, 0f, -5.5f));
            SteerTo(northRoom.Center + new Vector3(0f, 0f, 14.2f));
            SteerTo(northRoom.Center + new Vector3(6.2f, 0f, 14.2f));
            var find1 = game.World.Objects.First(o => o.name == "find_1" && o.Available &&
                o.transform.parent && o.transform.parent.name == "City Gate");
            AimAt(find1.transform.position + Vector3.up * .4f);
            for (int s = 0; s < 12 && find1.Available; s++)
            {
                var eye = game.Rig.Camera.transform;
                game.Combat.TryCast(SkillSlot.LMB, eye.position, eye.forward);
                game.Combat.Tick(.25f);
            }
            Assert.False(find1.Available, "Real weapon swings should smash open smashable containers.");
            CollectNearbyLoot();
            game.TickDistrict(.1f);
            Assert.Greater(game.Data.RunFinds, findsBefore, "Player should collect real finds from courtyard containers.");

            // 6. Engage City Gate's solo guard_0 defender 1v1 and defeat them cleanly.
            SteerTo(northRoom.Center + new Vector3(0f, 0f, 14.2f));
            SteerTo(northRoom.Center + new Vector3(-3.5f, 0f, 12.5f));
            game.Monsters.AutoTick = false;
            var target = game.Monsters.Monsters
                .Where(m => m && m.IsAlive)
                .OrderBy(m => (m.transform.position - game.Rig.transform.position).sqrMagnitude)
                .First();
            float startLife = target.Life;
            int frames = 0;
            while (target && target.IsAlive && game.Combat.IsAlive && frames++ < 420)
            {
                Vector3 toTarget = target.transform.position - game.Rig.transform.position;
                toTarget.y = 0;
                float relX = game.Rig.transform.position.x - northRoom.Center.x;
                if (toTarget.magnitude < 2.2f && relX < 2.5f)
                    SteerStep(Vector3.right, .05f);
                else if (toTarget.magnitude > 4.2f && relX > -4.5f)
                    SteerStep(Vector3.left, .05f);
                AimAt(target.transform.position + Vector3.up * (target.Height * .55f));
                if (game.Combat.Life < game.Combat.MaxLife * .7f)
                    game.Combat.UseFlask(FlaskId.Crimson);
                var eye = game.Rig.Camera.transform;
                if (game.Combat.Cooldown(SkillSlot.E) <= 0)
                    game.Combat.TryCast(SkillSlot.E, eye.position, eye.forward);
                else if (game.Combat.Cooldown(SkillSlot.F) <= 0 && toTarget.magnitude < 5f)
                    game.Combat.TryCast(SkillSlot.F, eye.position, eye.forward);
                else
                    game.Combat.TryCast(SkillSlot.LMB, eye.position, eye.forward);
                game.Combat.Tick(.05f);
                game.Monsters.Step(.05f);
                game.TickDistrict(.05f);
            }
            Assert.True(game.Combat.IsAlive && !game.Hero.IsDead && game.Data.Away,
                $"Hero must survive combat (Life={game.Combat.Life}, State={game.State})");
            Assert.Less(target ? target.Life : 0f, startLife, "Real combat should deal damage to defenders.");
            Assert.True(target == null || !target.IsAlive, "Real weapon/ability attacks should defeat the nearby defender.");
            Assert.GreaterOrEqual(game.Data.RunKills, 1);
            CollectNearbyLoot();
            game.TickDistrict(.1f);

            // 7. Physically walk back down the center avenue and across the bridge to Market Square return arch.
            SteerTo(northRoom.Center + new Vector3(0f, 0f, 6f));
            SteerTo(new Vector3(northLink.End.x, 0, northLink.End.z + .5f));
            SteerTo(new Vector3(northLink.Start.x, 0, game.Data.ReturnPoint.z));
            SteerTo(game.Data.ReturnPoint + Vector3.forward * 1.9f);
            AimAt(game.Data.ReturnPoint + Vector3.up * 1.1f);
            var arch = game.World.Focus(game.Rig.Camera.transform);
            Assert.NotNull(arch);
            Assert.AreEqual(WorldObjectKind.Exit, arch.Kind);
            Assert.True(game.Interact());
            Assert.True(game.Data.Journal.Banked, saves.LastError);
            Assert.AreEqual(PanelId.VaultSummary, game.UI.Panel);
            int bankedSeed = game.Layout.Seed;
            game.Data.Journal.Continue();
            Assert.AreNotEqual(bankedSeed, game.Layout.Seed);
            Assert.AreEqual(SaveData.ActiveDistrictSeed(42, 1), game.Layout.Seed);

            // 8. Exercise reversible bulk salvage + undo, Tier-II tool specialization, and Workshop craft.
            var gen = new ItemGenerator(game.Layout.Seed);
            var commonItem = gen.Generate(1, Rarity.Common, Slot.Gloves);
            var lockedItem = gen.Generate(1, Rarity.Common, Slot.Boots);
            lockedItem.Locked = true;
            Assert.True(InventoryService.TryAdd(game.Hero, commonItem));
            Assert.True(InventoryService.TryAdd(game.Hero, lockedItem));
            game.ShowPanel(PanelId.Inventory);
            var preview = game.Actions.PreviewHarvestBulk(BulkSalvageRule.CommonOnly);
            Assert.AreEqual(1, preview.Count);
            int countBefore = game.Hero.Inventory.Count;
            game.Actions.HarvestBulkSalvage(BulkSalvageRule.CommonOnly);
            Assert.AreEqual(countBefore - 1, game.Hero.Inventory.Count);
            Assert.IsNotNull(game.Actions.HarvestUndoLabel());
            game.Actions.UndoHarvestSalvage();
            Assert.AreEqual(countBefore, game.Hero.Inventory.Count);
            game.Actions.HarvestBulkSalvage(BulkSalvageRule.CommonOnly);

            game.Hero.Scrap += 100;
            game.Hero.Gold += 30;
            game.Actions.UpgradeSalvageTool(); // Tier 1
            game.Actions.UpgradeSalvageTool(); // Tier 2 (defaults spec 1)
            Assert.AreEqual(2, game.Hero.SalvageTier);
            game.Actions.SetSalvageSpec(3); // Assayer's Lens
            Assert.AreEqual(3, game.Hero.SalvageSpec);

            game.ShowPanel(PanelId.Crafting);
            int craftedBefore = game.Hero.Practice[(int)PracticeKind.Artifice];
            game.Actions.MakeRecipe(0); // Gatherer's bag (Tier I, no seal required)
            Assert.AreEqual(craftedBefore + 1, game.Hero.Practice[(int)PracticeKind.Artifice]);

            // 9. Return to Title & Reload: verify persisted progress & exact active route seed match.
            game.ShowPanel(PanelId.None);
            Assert.True(game.ReturnToTitle());
            Assert.IsNull(game.World);
            int expectedSeed = SaveData.ActiveDistrictSeed(game.Data.Saves[0].Seed, game.Data.Saves[0].Character.DistrictRoll);
            Assert.AreEqual(42 + 7919, expectedSeed);
            Assert.True(game.Continue(0));
            Assert.AreEqual(expectedSeed, game.Layout.Seed);
            Assert.AreEqual(3, game.Hero.SalvageSpec);
            Assert.AreEqual(1, game.Hero.DistrictRoll);
            yield return null;
        }

        void SteerStep(Vector3 worldDir, float dt)
        {
            Vector3 local = game.Rig.transform.InverseTransformDirection(worldDir);
            game.Rig.Motor.Step(new Vector2(local.x, local.z), false, false, false, dt);
            Physics.SyncTransforms();
        }

        void SteerTo(Vector3 destination)
        {
            const float dt = .025f;
            float dist = Vector2.Distance(new Vector2(game.Rig.transform.position.x, game.Rig.transform.position.z),
                new Vector2(destination.x, destination.z));
            int steps = Mathf.CeilToInt(dist / .05f) + 60;
            for (int i = 0; i < steps; i++)
            {
                Vector3 delta = destination - game.Rig.transform.position;
                delta.y = 0;
                if (delta.magnitude <= .25f) return;
                SteerStep(delta.normalized, dt);
            }
            Assert.Less(Vector2.Distance(new Vector2(game.Rig.transform.position.x, game.Rig.transform.position.z),
                new Vector2(destination.x, destination.z)), .75f, $"Could not steer to {destination} from {game.Rig.transform.position}");
        }

        void AimAt(Vector3 target)
        {
            var eye = game.Rig.Camera.transform;
            var angles = Quaternion.LookRotation(target - eye.position).eulerAngles;
            game.Rig.SetLook(angles.y, Mathf.DeltaAngle(0, angles.x));
            Physics.SyncTransforms();
        }

        void CollectNearbyLoot()
        {
            foreach (var l in game.World.Objects.Where(o => o.Kind == WorldObjectKind.Loot && o.Available &&
                Vector3.Distance(o.transform.position, game.Rig.transform.position) < 5f).ToArray())
            {
                Vector3 lp = l.transform.position;
                Vector3 dir = game.Rig.transform.position - lp;
                dir.y = 0;
                if (dir.magnitude > 1.8f) SteerTo(lp + dir.normalized * 1.2f);
                l.Interact(game.Rig.gameObject);
            }
            foreach (var drop in game.World.Loot.Where(d => d &&
                Vector3.Distance(d.transform.position, game.Rig.transform.position) < 5f).ToArray())
            {
                drop.Land();
                Vector3 dp = drop.transform.position;
                Vector3 dir = game.Rig.transform.position - dp;
                dir.y = 0;
                if (dir.magnitude > 1.8f) SteerTo(dp + dir.normalized * 1.2f);
                drop.Interaction.Interact(game.Rig.gameObject);
            }
        }
    }
}
