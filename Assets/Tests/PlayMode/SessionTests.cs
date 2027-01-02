using System.Collections;
using System.Linq;
using System.IO;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Player;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class SessionTests : MainSceneFixture
    {
        [Test]
        public void LegacySlotRequiresDeletionBeforeCharacterCreation()
        {
            StartHero();
            var storage = new SaveManager();
            File.WriteAllText(Path.Combine(storage.DirectoryPath, "slot-1.json"),
                JsonUtility.ToJson(new SaveData { Version = 1 }));
            Assert.True(Game.ReturnToTitle());
            Assert.AreEqual("Incompatible legacy save. Delete slot to reuse.", Game.Data.SaveErrors[1]);
            Assert.False(Game.Continue(1));
            Assert.False(Game.NewGame(1));
            Assert.True(Game.Delete(1));
            Assert.Null(Game.Data.SaveErrors[1]);
            Assert.True(Game.NewGame(1));
        }

        [UnityTest]
        public IEnumerator PauseFreezesLiveProjectileAndReloadClearsOldSession()
        {
            StartHero(seed: -395);
            var oldRig = Game.Rig;
            var oldWorld = Game.World;
            var oldBus = Game.Events;
            var dummy = Game.World.Targets[1];
            Cast(dummy.transform.position + Vector3.up, SkillSlot.E);
            Game.ShowPanel(PanelId.Gems);
            Assert.IsTrue(Game.Combat.Paused && Game.World.Paused && Game.Monsters.Paused);
            Assert.IsFalse(Game.Rig.InputEnabled);
            yield return null;
            Assert.Zero(Time.timeScale);
            Assert.Zero(dummy.Dps);
            Assert.AreEqual(3, Game.Combat.ProjectileCount);
            Game.Actions.Vault.EquipAbility(SkillSlot.F, SkillId.ChainLightning, SupportGemId.FasterAttacksCasting);
            Game.ShowPanel(PanelId.None);
            yield return new WaitForSeconds(.5f);
            Assert.Greater(dummy.Dps, 0);
            Game.CycleFilter();
            Game.Actions.ApplyOptions(new OptionsData { FieldOfView = 103, InvertY = true });
            Assert.IsTrue(Game.ReturnToTitle());
            Assert.IsTrue(Game.Continue(0));
            yield return null;
            Assert.IsFalse(oldRig);
            Assert.IsFalse(oldWorld);
            Assert.AreNotSame(oldBus, Game.Events);
            Assert.AreEqual(SaveData.NormalizeSeed(-395), Game.Current.Seed);
            Assert.AreEqual(103, Eye.GetComponent<Camera>().fieldOfView, .1);
            Assert.IsTrue(Game.Data.Options.InvertY);
            Assert.AreEqual(LootFilterLevel.MagicPlus, Game.World.Filter);
            Assert.AreEqual(SkillId.ChainLightning, Hero.SkillBar[5].Skill);
            Assert.AreEqual(SupportGemId.FasterAttacksCasting, Hero.SkillBar[5].Supports.Single());
            Assert.AreEqual(100, Hero.Gold);
            Assert.Zero(Game.Combat.ProjectileCount);
            Assert.AreEqual(1, Object.FindObjectsByType<WorldRuntime>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(1, Object.FindObjectsByType<FirstPersonCameraRig>(FindObjectsSortMode.None).Length);
            Assert.AreEqual(1, Object.FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length);
        }

        [Test]
        public void HardcoreMemorialSurvivesReloadAndRequiresDeletion()
        {
            StartHero(true, 2);
            Assert.IsTrue(Damage(10000).Killed);
            Assert.AreEqual(GameState.Dead, Game.State);
            Assert.IsFalse(Game.Respawn());
            Assert.IsTrue(Game.ReturnToTitle());
            Assert.IsTrue(Game.Data.Saves[2].Character.IsDead);
            Assert.IsFalse(Game.Continue(2));
            Assert.IsFalse(Game.NewGame(2));
            Assert.IsTrue(Game.Delete(2));
            StartHero(slot: 2);
            Assert.IsTrue(Game.Combat.IsAlive);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void NormalDeathRestoresAtHub(bool resumeFromTitle)
        {
            StartHero();
            Damage(40);
            Assert.True(Game.Combat.UseFlask(FlaskId.Crimson));
            Assert.IsTrue(Damage(10000).Killed);
            Assert.AreEqual(GameState.Dead, Game.State);
            Assert.IsFalse(Game.Travel(ActId.Sanctuary));
            if (resumeFromTitle)
            {
                Assert.IsTrue(Game.ReturnToTitle());
                Assert.IsTrue(Game.Continue(0));
            }
            else Assert.IsTrue(Game.Respawn());
            Assert.AreEqual(GameState.Sanctuary, Game.State);
            Assert.IsTrue(Game.Combat.IsAlive);
            Assert.AreEqual(Game.Combat.MaxLife, Hero.Life);
            Assert.IsTrue(Hero.FlaskCharges.All(c => c == 3));
            Assert.Zero(Game.Combat.FlaskTime(FlaskId.Crimson));
        }

        [Test]
        public void TradingAndStashTransfersPersistOnceAcrossCharacters()
        {
            StartHero();
            Use(Game.World.Objects.Single(o => o.name == "Quartermaster"));
            Game.Actions.Buy(Game.Data.Stock.FindIndex(i => i.Rarity == Rarity.Magic));
            var bought = Hero.Inventory.Single();
            Assert.AreEqual(100 - InventoryService.Price(bought), Hero.Gold);
            Game.ShowPanel(PanelId.None);
            Use(Game.World.Objects.Single(o => o.name == "Vesper"));
            Game.Actions.Gamble(Slot.Helm);
            Assert.AreEqual(Slot.Helm, Hero.Inventory[1].Slot);
            Game.ShowPanel(PanelId.Inventory);
            Game.Actions.Unequip(Slot.Chest);
            var ids = Hero.Inventory.Select(i => i.Id).ToArray();
            Game.ShowPanel(PanelId.None);
            Use(WorldObjectKind.Stash);
            for (int tab = 0; tab < 3; tab++) Game.Actions.Deposit(tab, 0);
            Assert.IsEmpty(Hero.Inventory);
            Assert.IsTrue(Game.ReturnToTitle());
            StartHero(slot: 1);
            Use(WorldObjectKind.Stash);
            for (int tab = 0; tab < 3; tab++) Game.Actions.Withdraw(tab, 0);
            CollectionAssert.AreEqual(ids, Hero.Inventory.Select(i => i.Id));
            Assert.IsTrue(Game.ReturnToTitle());
            Assert.IsTrue(Game.Continue(0));
            Assert.IsEmpty(Hero.Inventory);
            Assert.IsTrue(Game.Data.Stash.Tabs.All(t => t.Items.Count == 0));
            Assert.IsTrue(Game.ReturnToTitle());
            Assert.IsTrue(Game.Continue(1));
            CollectionAssert.AreEqual(ids, Hero.Inventory.Select(i => i.Id));
        }

        [UnityTest]
        public IEnumerator ChestDropLandsCanBeFilteredAndCollectedOnlyOnce()
        {
            StartHero();
            Assert.True(Game.OpenVault(0));
            Game.Monsters.AutoTick = false;
            Use(Game.World.Objects.First(o => o.VaultKind == VaultInteractionKind.Chest && o.Available));
            Game.Rig.Motor.Teleport(Game.Layout.PlayerSpawn);
            var loot = Game.World.Loot.Single();
            Assert.IsFalse(loot.Landed);
            yield return new WaitForSeconds(.8f);
            Assert.IsTrue(loot.Landed);
            Assert.AreEqual(loot.Landing, loot.transform.position);
            for (int i = 1; i <= 4; i++)
            {
                Game.CycleFilter();
                Assert.AreEqual((int)loot.Item.Rarity >= i % 4, loot.Visible);
            }
            Use(loot.Interaction);
            Assert.IsTrue(loot.Collected);
            Assert.IsEmpty(Game.World.Loot);
            Assert.AreEqual(loot.Item.Id, Hero.Inventory.Single().Id);
            Assert.IsFalse(loot.Interaction.Available);
        }
    }
}
