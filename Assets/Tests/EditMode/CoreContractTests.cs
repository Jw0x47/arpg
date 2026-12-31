using System;
using Ashenfall.Core;
using Ashenfall.Game;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Ashenfall.Tests.EditMode
{
    public class CoreContractTests
    {
        [Test]
        public void MainIsOnlyBuildSceneAndContainsOnlyBootstrapper()
        {
            const string path = "Assets/Scenes/Main.unity";
            var scenes = EditorBuildSettings.scenes;
            Assert.AreEqual(1, scenes.Length);
            Assert.IsTrue(scenes[0].enabled);
            Assert.AreEqual(path, scenes[0].path);
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var roots = scene.GetRootGameObjects();
                Assert.AreEqual(1, roots.Length);
                Assert.AreEqual(nameof(GameBootstrapper), roots[0].name);
                Assert.IsNotNull(roots[0].GetComponent<GameBootstrapper>());
                Assert.AreEqual(0, roots[0].transform.childCount);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }

        [TestCase(typeof(SkillId), 18)]
        [TestCase(typeof(SupportGemId), 12)]
        [TestCase(typeof(LegendaryPower), 24)]
        [TestCase(typeof(MonsterArchetype), 13)]
        [TestCase(typeof(EliteAffix), 9)]
        [TestCase(typeof(Slot), GameLimits.EquipmentSlots)]
        [TestCase(typeof(SkillSlot), GameLimits.SkillSlots)]
        [TestCase(typeof(FlaskId), GameLimits.Flasks)]
        [TestCase(typeof(CurrencyOrbId), GameLimits.CurrencyTypes)]
        public void CatalogIdsAreContiguous(Type type, int count)
        {
            var values = Enum.GetValues(type);
            Assert.AreEqual(count, values.Length);
            for (int i = 0; i < count; ++i) Assert.AreEqual(i, Convert.ToInt32(values.GetValue(i)));
        }

        [TestCase(Class.Vanguard, SkillId.CleavingStrike, SupportGemId.GreaterArea, SkillId.ShieldBash, SkillId.LeapSlam)]
        [TestCase(Class.Spellweaver, SkillId.Fireball, SupportGemId.MultipleProjectiles, SkillId.FrostNova, SkillId.ArcaneBlink)]
        [TestCase(Class.Shadowblade, SkillId.PhantomArrow, SupportGemId.Pierce, SkillId.WhirlingBlades, SkillId.VenomTrap)]
        public void StarterLoadoutSurvivesJson(Class heroClass, SkillId primary, SupportGemId support, SkillId second, SkillId third)
        {
            var save = new SaveData { Character = CharacterState.Create(heroClass, "Test", true) };
            var hero = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)).Character;
            Assert.IsTrue(hero.Hardcore);
            Assert.AreEqual(heroClass, hero.Class);
            CollectionAssert.AreEqual(new[] { primary, second, third }, hero.Skills);
            CollectionAssert.AreEqual(new[] { support }, hero.SkillBar[0].Supports);
            for (int i = 0; i < GameLimits.SkillSlots; ++i)
            {
                Assert.AreEqual(i < 3, hero.SkillBar[i].HasSkill);
                if (i < 3) Assert.AreEqual(hero.Skills[i], hero.SkillBar[i].Skill);
            }
        }

        [Test]
        public void LinksRequireActiveSkillAndThreeDistinctSupportsAtMost()
        {
            var slot = new GemLinkState();
            Assert.IsFalse(slot.TryLink(SupportGemId.Pierce));
            slot.HasSkill = true;
            Assert.IsTrue(slot.TryLink(SupportGemId.Pierce));
            Assert.IsFalse(slot.TryLink(SupportGemId.Pierce));
            Assert.IsTrue(slot.TryLink(SupportGemId.Chain));
            Assert.IsTrue(slot.TryLink(SupportGemId.Fork));
            Assert.IsFalse(slot.TryLink(SupportGemId.LifeLeech));
        }

        [Test]
        public void EquipmentKeepsAffixesAndDualPowersAcrossJson()
        {
            var hero = new CharacterState();
            hero.Equipment[(int)Slot.Helm] = new ItemData
            {
                Id = "helm-1", Rarity = Rarity.Mythic, Slot = Slot.Helm,
                BaseStats = new StatBlock { Armor = 20 },
                Affixes = { new AffixData { Stat = StatId.Armor, Value = 15 } },
                Powers = { LegendaryPower.ManaShield, LegendaryPower.Thorns }
            };
            hero = JsonUtility.FromJson<CharacterState>(JsonUtility.ToJson(hero));
            Assert.AreEqual(35, hero.Equipment[(int)Slot.Helm].TotalStats().Armor);
            Assert.IsTrue(ItemData.IsEmpty(hero.Equipment[(int)Slot.MainHand]));
            Assert.IsTrue(hero.HasPower(LegendaryPower.ManaShield));
            Assert.IsTrue(hero.HasPower(LegendaryPower.Thorns));
            Assert.IsFalse(hero.HasPower(LegendaryPower.ExtraChain));
        }

        [Test]
        public void StashTabsRemainIndependent()
        {
            var stash = new SharedStashData();
            stash.Tabs[2].Items.Add(new ItemData { Id = "ring" });
            stash = JsonUtility.FromJson<SharedStashData>(JsonUtility.ToJson(stash));
            Assert.IsEmpty(stash.Tabs[0].Items);
            Assert.IsEmpty(stash.Tabs[1].Items);
            Assert.AreEqual("ring", stash.Tabs[2].Items[0].Id);
        }

        [Test]
        public void EventDispatchUsesSnapshotAndExactType()
        {
            IGameEventBus events = new GameEventBus();
            int sum = 0;
            void Once(DamageNumberEvent e)
            {
                sum += (int)e.Amount;
                events.Unsubscribe<DamageNumberEvent>(Once);
            }
            events.Subscribe<DamageNumberEvent>(Once);
            events.Subscribe<DamageNumberEvent>(_ => sum++);
            events.Publish(new ThreatIndicatorEvent());
            events.Publish(new DamageNumberEvent { Amount = 10 });
            events.Publish(new DamageNumberEvent { Amount = 20 });
            Assert.AreEqual(12, sum);
        }

        [TestCase(HitFlags.Critical | HitFlags.Melee, true)]
        [TestCase(HitFlags.LegendaryProc | HitFlags.Critical, false)]
        [TestCase(HitFlags.Reflected, false)]
        public void SecondaryHitsCannotChainLegendaryProcs(HitFlags flags, bool expected)
        {
            var context = new LegendaryContext { Hit = new CombatHitInfo { Flags = flags } };
            Assert.AreEqual(expected, context.CanTrigger);
        }
    }
}
