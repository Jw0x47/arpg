using System;
using System.Linq;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Persistence;
using Ashenfall.Progression;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.EditMode
{
    public class ItemsProgressionTests
    {
        ItemGenerator loot;
        CharacterState hero;

        [SetUp]
        public void Setup()
        {
            loot = new ItemGenerator(114);
            hero = ProgressionService.Create("Una");
        }

        [Test]
        public void Starter()
        {
            var h = ProgressionService.Create("Ada", true);
            Assert.AreEqual("Ada", h.Name);
            Assert.AreEqual(WeaponType.Axe, h.Equipment[(int)Slot.MainHand].Weapon);
            Assert.AreEqual(WeaponType.HeaterShield, h.Equipment[(int)Slot.OffHand].Weapon);
            Assert.IsFalse(ItemData.IsEmpty(h.Equipment[(int)Slot.Chest]));
            Assert.IsEmpty(h.Inventory);
            Assert.AreEqual(SkillId.CleavingStrike, h.SkillBar[(int)SkillSlot.LMB].Skill);
            Assert.IsEmpty(h.SkillBar[(int)SkillSlot.LMB].Supports);
            var q = h.SkillBar[(int)SkillSlot.Q];
            Assert.AreEqual(SkillId.LeapSlam, q.Skill);
            CollectionAssert.AreEqual(new[] { VaultAbilityCatalog.Get(SkillId.LeapSlam).AugmentA }, q.Supports);
            CollectionAssert.AreEquivalent(VaultAbilityCatalog.All.Select(a => a.Skill), h.Skills);
            foreach (var ability in VaultAbilityCatalog.All)
            {
                CollectionAssert.Contains(h.Supports, ability.AugmentA);
                CollectionAssert.Contains(h.Supports, ability.AugmentB);
            }
            var baseline = ProgressionService.ResolveStats(h);
            Assert.AreEqual(baseline.MaxLife, h.Life);
            Assert.AreEqual(3, h.FlaskCharges[0]);
            Assert.True(h.Hardcore);
            foreach (Class legacy in Enum.GetValues(typeof(Class)))
            {
                var other = ProgressionService.Create(legacy, "Other", true);
                Assert.AreEqual(baseline, ProgressionService.ResolveStats(other));
            }
        }

        [Test]
        public void GeneratedItemsNeverRollBowAcrossAllRarities()
        {
            var generator = new ItemGenerator(4242);
            var rarities = (Rarity[])Enum.GetValues(typeof(Rarity));
            for (int i = 0; i < 500; i++)
            {
                var item = generator.Generate(1 + (i % 50), rarities[i % rarities.Length]);
                Assert.AreNotEqual(WeaponType.Bow, item.Weapon);
            }
        }

        [TestCase(Rarity.Common, 0, 0)]
        [TestCase(Rarity.Magic, 1, 2)]
        [TestCase(Rarity.Rare, 3, 6)]
        [TestCase(Rarity.Legendary, 4, 6)]
        [TestCase(Rarity.Set, 4, 4)]
        [TestCase(Rarity.Mythic, 6, 6)]
        public void SeededDrops(Rarity rarity, int min, int max)
        {
            var replay = new ItemGenerator(114);
            for (int i = 1; i <= 65; ++i)
            {
                var a = loot.Generate(i, rarity);
                var b = replay.Generate(i, rarity);
                Assert.AreNotEqual(a.Id, b.Id);
                Assert.AreEqual(rarity, a.Rarity);
                Assert.That(a.Affixes.Count, Is.InRange(min, max));
                Assert.AreEqual(a.Affixes.Count, a.Affixes.Select(x => x.Stat).Distinct().Count());
                if (rarity == Rarity.Mythic) Assert.AreEqual(2, a.Powers.Distinct().Count());
                b.Id = a.Id;
                Assert.AreEqual(JsonUtility.ToJson(a), JsonUtility.ToJson(b));
            }
        }

        [Test]
        public void EveryPowerHasDistinctRelicAndLore()
        {
            Assert.AreEqual(24, ItemCatalog.Relics.Select(r => r.Name).Distinct().Count());
            foreach (LegendaryPower power in Enum.GetValues(typeof(LegendaryPower)))
            {
                var item = loot.Legendary(50, power);
                Assert.IsNotEmpty(item.Lore);
                Assert.AreEqual(power, item.Powers.Single());
                hero.Equipment[(int)item.Slot] = item;
                Assert.True(hero.HasPower(power));
            }
            Assert.AreEqual(80, ProgressionService.ResolveStats(hero).ResistanceCap);
        }

        [Test]
        public void GuardianExclusiveMythics()
        {
            bool mythic = false;
            for (int i = 0; i < 100; i++)
            {
                Assert.AreNotEqual(Rarity.Mythic, loot.RollDrop(50, MonsterRank.Boss, 500).Rarity);
                var rarity = loot.RollDrop(50, MonsterRank.Boss, guardian: true).Rarity;
                Assert.True(rarity == Rarity.Mythic || rarity == Rarity.Legendary);
                mythic |= rarity == Rarity.Mythic;
            }
            Assert.True(mythic);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void SetThresholds(int index)
        {
            string name = ItemCatalog.Sets[index];
            int count = 0;
            hero = new CharacterState();
            StatBlock raw = default;
            foreach (var slot in ItemCatalog.Pieces)
            {
                var piece = loot.SetPiece(30, index, slot);
                hero.Equipment[(int)slot] = piece;
                raw += piece.TotalStats();
                Assert.AreEqual(++count, ItemCatalog.CountSet(hero, name));
                Assert.AreEqual(raw + ItemCatalog.SetBonus(name, count), ItemCatalog.EquipmentStats(hero));
            }
            Assert.AreEqual(default(StatBlock), ItemCatalog.SetBonus(name, 1));
            Assert.AreNotEqual(default(StatBlock), ItemCatalog.SetBonus(name, 2));
            Assert.AreNotEqual(ItemCatalog.SetBonus(name, 2), ItemCatalog.SetBonus(name, 4));
        }

        [Test]
        public void FullBagAllowsSwapButNoDuplicationOrUnequip()
        {
            int changes = 0;
            var bus = new GameEventBus();
            bus.Subscribe<EquipmentChangedEvent>(_ => changes++);
            var starter = hero.Equipment[0];
            for (int i = 0; i < 60; i++) Assert.True(InventoryService.TryAdd(hero, loot.Generate(1, Rarity.Common, Slot.MainHand)));
            Assert.False(InventoryService.TryAdd(hero, loot.Generate(1, Rarity.Common)));
            Assert.False(InventoryService.TryEquip(hero, 0, bus, Slot.Chest));
            Assert.True(InventoryService.TryEquip(hero, 0, bus));
            Assert.AreSame(starter, hero.Inventory[0]);
            Assert.False(InventoryService.TryUnequip(hero, Slot.MainHand, bus));
            Assert.AreEqual(1, changes);
            hero.Inventory.Clear();
            Assert.True(InventoryService.TryUnequip(hero, Slot.MainHand, bus));
            Assert.False(InventoryService.TryAdd(hero, hero.Inventory[0]));
            Assert.AreEqual(2, changes);
        }

        [Test]
        public void TenSlotsAndFlexibleRings()
        {
            hero = new CharacterState();
            foreach (Slot slot in Enum.GetValues(typeof(Slot)))
            {
                hero.Inventory.Add(loot.Generate(1, Rarity.Legendary, slot == Slot.RingRight ? Slot.RingLeft : slot));
                Assert.True(InventoryService.TryEquip(hero, 0));
            }
            Assert.AreEqual(10, hero.Equipment.Count(i => !ItemData.IsEmpty(i)));
            Assert.IsEmpty(hero.Inventory);
        }

        [Test]
        public void CraftingTransitionsAndLimits()
        {
            var item = loot.Generate(5, Rarity.Common, Slot.Chest);
            hero.Inventory.Add(item);
            Assert.False(loot.Craft(hero, 0, CurrencyOrbId.Chaos));
            Assert.AreEqual(1, hero.Currency[(int)CurrencyOrbId.Chaos]);
            Assert.True(loot.Craft(hero, 0, CurrencyOrbId.Transmutation));
            Assert.True(loot.Craft(hero, 0, CurrencyOrbId.Alteration));
            var original = item.Affixes.ToArray();
            Assert.True(loot.Craft(hero, 0, CurrencyOrbId.Regal));
            CollectionAssert.IsSubsetOf(original, item.Affixes);
            Assert.AreEqual(3, item.Affixes.Count);
            hero.Currency[(int)CurrencyOrbId.Exalted] = 4;
            for (int i = 0; i < 3; i++) Assert.True(loot.Craft(hero, 0, CurrencyOrbId.Exalted));
            Assert.False(loot.Craft(hero, 0, CurrencyOrbId.Exalted));
            Assert.AreEqual(6, item.Affixes.Count);
            Assert.True(loot.Craft(hero, 0, CurrencyOrbId.Chaos));
            Assert.False(loot.Craft(hero, 0, CurrencyOrbId.Chaos));
            hero.Currency[(int)CurrencyOrbId.SocketChisel] = 4;
            for (int i = 0; i < 3; ++i) Assert.True(loot.Craft(hero, 0, CurrencyOrbId.SocketChisel));
            Assert.False(loot.Craft(hero, 0, CurrencyOrbId.SocketChisel));
            Assert.AreEqual(3, item.Sockets);
            Assert.AreEqual(15, item.BaseStats.MaxWard);
        }

        [TestCase(EssenceType.Ember, StatId.FireDamage)]
        [TestCase(EssenceType.Rime, StatId.ColdDamage)]
        [TestCase(EssenceType.Storm, StatId.LightningDamage)]
        public void EssenceGuaranteesElement(EssenceType type, StatId stat)
        {
            var item = loot.Generate(8, Rarity.Common);
            hero.Inventory.Add(item);
            Assert.True(loot.Craft(hero, 0, CurrencyOrbId.Essence, type));
            Assert.AreEqual(Rarity.Rare, item.Rarity);
            Assert.True(item.Affixes.Any(a => a.Stat == stat && a.Value > 0));
        }

        [Test]
        public void VendorsGamblingAndSalvage()
        {
            hero.Gold = 0;
            var stock = loot.VendorStock(1);
            Assert.False(InventoryService.Buy(hero, stock, 0));
            Assert.False(loot.Gamble(hero, Slot.MainHand));
            hero.Gold = 500;
            Assert.True(InventoryService.Buy(hero, stock, 0));
            Assert.True(InventoryService.Sell(hero, 0));
            Assert.False(InventoryService.BuyGem(hero, SkillId.Fireball));
            Assert.True(InventoryService.BuyGem(hero, SkillId.SeismicSlam));
            Assert.False(InventoryService.BuyGem(hero, SkillId.SeismicSlam));
            Assert.True(loot.Gamble(hero, Slot.OffHand));
            Assert.AreEqual(Slot.OffHand, hero.Inventory[0].Slot);
            hero.Inventory.Add(loot.Generate(6, Rarity.Legendary));
            int orbs = hero.Currency.Sum();
            Assert.True(loot.Salvage(hero, 1));
            Assert.False(loot.Salvage(hero, 1));
            Assert.Greater(hero.Currency.Sum(), orbs);
            Assert.True(hero.Scrap > 0 && hero.ArcaneDust > 0 && hero.VeiledCrystals > 0);
        }

        [Test]
        public void TierBoundsAndUniqueModifiers()
        {
            hero.Scrap = hero.ArcaneDust = hero.VeiledCrystals = 500;
            Assert.False(loot.CraftWaystone(hero, 0));
            Assert.False(loot.CraftWaystone(hero, 16));
            for (int tier = 1; tier <= 15; tier++)
            {
                Assert.True(loot.CraftWaystone(hero, tier));
                var stone = hero.Waystones.Last();
                Assert.AreEqual(tier, stone.Tier);
                Assert.AreEqual(stone.Modifiers.Count, stone.Modifiers.Distinct().Count());
                Assert.Greater(stone.ItemQuantityPercent, 0);
            }
            var old = hero.Waystones.Last();
            Assert.True(loot.RerollWaystone(hero, 14));
            Assert.False(loot.RerollWaystone(hero, 14));
            Assert.AreNotEqual(old.Seed, hero.Waystones.Last().Seed);
            Assert.AreEqual(15, hero.Waystones.Last().Tier);
        }

        [Test]
        public void WebIsConnectedAndReciprocal()
        {
            hero.PassivePoints = 48;
            Assert.False(PassiveTree.TryAllocate(hero, 36));
            foreach (var node in PassiveTree.Nodes)
            {
                foreach (int link in node.Neighbors) CollectionAssert.Contains(PassiveTree.Nodes[link].Neighbors, node.Id);
                Assert.True(PassiveTree.TryAllocate(hero, node.Id));
                Assert.False(PassiveTree.TryAllocate(hero, node.Id));
            }
            Assert.AreEqual(0, hero.PassivePoints);
            Assert.AreEqual(48, hero.PassiveNodes.Count);
            Assert.AreEqual(6, hero.Keystones.Distinct().Count());
        }

        [Test]
        public void ConversionOrderIncludesAttributeBonuses()
        {
            var temp = new StatBlock { Dexterity = 30, Strength = 25, Intelligence = 40 };
            var before = ProgressionService.ResolveStats(hero, temp);
            hero.Keystones.AddRange((KeystoneId[])Enum.GetValues(typeof(KeystoneId)));
            var after = ProgressionService.ResolveStats(hero, temp);
            Assert.AreEqual(before.MaxLife / 2, after.MaxLife);
            Assert.AreEqual(before.MaxMana / 2, after.MaxMana);
            Assert.AreEqual(before.MaxWard + before.MaxMana, after.MaxWard);
            Assert.AreEqual(before.Armor * 2, after.Armor);
            Assert.AreEqual(0, after.Evasion);
            Assert.AreEqual(80, after.ResistanceCap);
            Assert.AreEqual(80, after.DamagePercent);
            Assert.AreEqual(20, after.MoveSpeedPercent);
            Assert.AreEqual(5, after.LifeLeech);
        }

        [Test]
        public void XpCarryAndRepeatQuest()
        {
            long xp = Enumerable.Range(1, 49).Sum(i => 60 + 40 * i) + 2060 * 3 + 7;
            Assert.AreEqual(49, ProgressionService.GainXP(hero, xp));
            Assert.AreEqual(50, hero.Level);
            Assert.AreEqual(49, hero.PassivePoints);
            Assert.AreEqual(3, hero.ParagonLevel);
            Assert.AreEqual(7, hero.Experience);
            Assert.True(ProgressionService.DefeatBoss(hero, BossId.Ignaroth));
            Assert.False(ProgressionService.DefeatBoss(hero, BossId.Ignaroth));
            Assert.AreEqual(50, hero.PassivePoints);
            Assert.AreEqual(1, hero.Waystones.Single().Tier);
            CollectionAssert.Contains(hero.Waypoints, ActId.AstralRift);
        }
    }
}
