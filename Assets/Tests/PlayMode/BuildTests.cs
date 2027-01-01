using System.Linq;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Progression;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class BuildTests : MainSceneFixture
    {
        [TestCase(EssenceType.Ember, StatId.FireDamage)]
        [TestCase(EssenceType.Rime, StatId.ColdDamage)]
        [TestCase(EssenceType.Storm, StatId.LightningDamage)]
        public void ForgeSpendsEachOrbOnceThenSalvages(EssenceType essence, StatId guaranteed)
        {
            StartHero(Class.Vanguard);
            Game.ShowPanel(PanelId.Inventory);
            Game.Actions.Unequip(Slot.Chest);
            var item = Hero.Inventory.Single();
            Game.ShowPanel(PanelId.None);
            Use(Game.World.Objects.Single(o => o.name == "Brom"));
            Assert.AreEqual(PanelId.Crafting, Game.UI.Panel);

            void Spend(CurrencyOrbId orb)
            {
                Assert.AreEqual(1, Hero.Currency[(int)orb]);
                Game.Actions.Craft(0, orb, essence);
                Assert.Zero(Hero.Currency[(int)orb], orb.ToString());
            }

            Game.Actions.Craft(0, CurrencyOrbId.Chaos, essence);
            Assert.AreEqual(Rarity.Common, item.Rarity);
            Spend(CurrencyOrbId.Transmutation);
            Assert.AreEqual(Rarity.Magic, item.Rarity);
            Assert.That(item.Affixes.Count, Is.InRange(1, 2));
            var before = item.Affixes.ToArray();
            Spend(CurrencyOrbId.Alteration);
            CollectionAssert.DoesNotContain(item.Affixes, before[0]);
            Spend(CurrencyOrbId.Regal);
            Assert.AreEqual(Rarity.Rare, item.Rarity);
            Assert.AreEqual(3, item.Affixes.Count);
            Spend(CurrencyOrbId.Exalted);
            Assert.AreEqual(4, item.Affixes.Count);
            var exalted = item.Affixes[0];
            Spend(CurrencyOrbId.Chaos);
            CollectionAssert.DoesNotContain(item.Affixes, exalted);
            Assert.That(item.Affixes.Count, Is.InRange(3, 6));
            Spend(CurrencyOrbId.SocketChisel);
            Assert.AreEqual(1, item.Sockets);
            Assert.AreEqual(5, item.BaseStats.MaxWard);
            Spend(CurrencyOrbId.Essence);
            Assert.IsTrue(item.Affixes.Any(a => a.Stat == guaranteed && a.Value > 0));
            Assert.AreEqual(1, item.Sockets);
            Assert.IsTrue(Game.ReturnToTitle());
            Assert.IsTrue(Game.Continue(0));
            Assert.AreEqual(item.Id, Hero.Inventory.Single().Id);
            Assert.Zero(Hero.Currency.Sum());
            Game.ShowPanel(PanelId.Crafting);
            Game.Actions.Salvage(0);
            Assert.IsEmpty(Hero.Inventory);
            Assert.Greater(Hero.Scrap, 0);
            Assert.Greater(Hero.ArcaneDust, 0);
            Assert.Greater(Hero.VeiledCrystals, 0);
            Assert.Greater(Hero.Currency.Sum(), 0);
        }

        [Test]
        public void EquippingAndBreakingEmberguardUpdatesCleaveAndDefenses()
        {
            StartHero(Class.Vanguard);
            var items = new ItemGenerator(47);
            var pieces = ItemCatalog.Pieces.Select(slot => items.SetPiece(1, 0, slot)).ToArray();
            // Isolate the set's contribution from randomized affixes.
            foreach (var piece in pieces) piece.Affixes.Clear();
            Equip(pieces[0]);
            var baseline = Game.Combat.Stats;
            Equip(pieces[1]);
            Assert.AreEqual(baseline.MaxLife + 45, Game.Combat.MaxLife);
            Assert.AreEqual(baseline.Armor + 100, Game.Combat.Stats.Armor);
            Equip(pieces[2]);
            float partial = Game.Combat.Preview(SkillSlot.LMB).Damage;
            Equip(pieces[3]);
            Assert.Greater(Game.Combat.Preview(SkillSlot.LMB).Damage, partial);
            Assert.AreEqual(baseline.BlockChance + 15, Game.Combat.Stats.BlockChance);
            Game.ShowPanel(PanelId.Inventory);
            Game.Actions.Unequip(Slot.Boots);
            Assert.AreEqual(partial, Game.Combat.Preview(SkillSlot.LMB).Damage);
            Assert.AreEqual(baseline.MaxLife + 45, Game.Combat.MaxLife);
        }

        [TestCase(36, KeystoneId.BloodPact)]
        [TestCase(38, KeystoneId.IronBulwark)]
        [TestCase(40, KeystoneId.ElementalEquilibrium)]
        [TestCase(42, KeystoneId.GlassSovereign)]
        [TestCase(44, KeystoneId.ArcaneCapacitor)]
        [TestCase(46, KeystoneId.TempestStep)]
        public void LinkedPathUnlocksAndPersistsKeystone(int id, KeystoneId key)
        {
            StartHero(Class.Spellweaver);
            ProgressionService.GainXP(Hero, 640);
            Game.ShowPanel(PanelId.Passives);
            Game.Actions.Allocate(id);
            Assert.IsEmpty(Hero.PassiveNodes);
            Assert.AreEqual(4, Hero.PassivePoints);
            for (int i = id - 36; i < id; i += 12)
            {
                Game.Actions.Allocate(i);
                Assert.IsTrue(Game.Data.Nodes[i].Allocated);
                Assert.IsTrue(Game.Data.Nodes[i + 12].Available);
            }
            var before = Game.Combat.Stats;
            Game.Actions.Allocate(id);
            Assert.Zero(Hero.PassivePoints);
            Assert.AreEqual(key, Hero.Keystones.Single());
            Assert.IsTrue(Game.ReturnToTitle());
            Assert.IsTrue(Game.Continue(0));
            Assert.AreEqual(key, Hero.Keystones.Single());
            Assert.IsTrue(Game.Data.Nodes[id].Allocated);
            var after = Game.Combat.Stats;
            var target = Game.World.Targets[1].transform.position + Vector3.up;
            switch (key)
            {
                case KeystoneId.BloodPact:
                    float life = Hero.Life, mana = Hero.Mana;
                    Cast(target, SkillSlot.Q);
                    Assert.AreEqual(life - Game.Combat.Preview(SkillSlot.Q).Cost, Hero.Life);
                    Assert.AreEqual(mana, Hero.Mana);
                    break;
                case KeystoneId.IronBulwark:
                    Assert.AreEqual(0, after.Evasion);
                    Assert.AreEqual(before.Armor * 2, after.Armor);
                    Assert.AreEqual(80, after.ResistanceCap);
                    break;
                case KeystoneId.GlassSovereign:
                    Assert.AreEqual(before.MaxLife / 2, after.MaxLife);
                    Assert.AreEqual(before.DamagePercent + 80, after.DamagePercent);
                    break;
                case KeystoneId.ArcaneCapacitor:
                    Assert.AreEqual(before.MaxMana / 2, after.MaxMana);
                    Assert.AreEqual(before.MaxWard + before.MaxMana, after.MaxWard);
                    break;
                case KeystoneId.TempestStep:
                    Assert.IsTrue(Game.Rig.Motor.TryDash(Vector3.forward));
                    Assert.AreEqual(.55f, Game.Combat.DashCooldown, .001f);
                    Assert.AreEqual(before.MoveSpeedPercent + 20, after.MoveSpeedPercent);
                    break;
                case KeystoneId.ElementalEquilibrium:
                    Equip(new ItemData
                    {
                        Id = "ee-staff", Name = "Test Staff", Slot = Slot.MainHand,
                        Weapon = WeaponType.Staff, Rarity = Rarity.Common
                    });
                    Assert.True(VaultAbilityCatalog.TryEquip(Hero, SkillSlot.Q, SkillId.Fireball, SupportGemId.GreaterArea));
                    Hero.SkillBar[(int)SkillSlot.LMB] = new GemLinkState { HasSkill = true, Skill = SkillId.GlacialSpike };
                    after = Game.Combat.Stats;
                    float ratio = 0;
                    Game.Events.Subscribe<HitEvent>(e =>
                    {
                        if ((e.Hit.Flags & HitFlags.LegendaryProc) != 0) return;
                        var slot = e.Hit.Skill == SkillId.Fireball ? SkillSlot.Q : SkillSlot.LMB;
                        ratio = e.Hit.Damage / Game.Combat.Preview(slot).Damage;
                        if ((e.Hit.Flags & HitFlags.Critical) != 0) ratio /= after.CritMultiplier;
                    });
                    Cast(target);
                    Game.Combat.Tick(.6f);
                    Assert.AreEqual(1, ratio, .001);
                    Cast(target);
                    Game.Combat.Tick(.6f);
                    Assert.AreEqual(.8f, ratio, .001);
                    Cast(target, SkillSlot.Q);
                    Game.Combat.Tick(.6f);
                    Assert.AreEqual(1.4f, ratio, .001);
                    break;
            }
        }
    }
}
