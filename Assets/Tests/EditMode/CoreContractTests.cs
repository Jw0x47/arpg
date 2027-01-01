using System;
using System.IO;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.Persistence;
using Ashenfall.Progression;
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

        [TestCase(typeof(VaultTheme), 5)]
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

        [Test]
        public void StarterLoadoutSurvivesJson()
        {
            var save = new SaveData { Character = CharacterState.Create("Test", true) };
            var hero = JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(save)).Character;
            Assert.IsTrue(hero.Hardcore);
            Assert.AreEqual("Test", hero.Name);
            Assert.AreEqual(.35f, hero.BaseStats.LifeRegen);
            Assert.AreEqual(6, hero.SkillBar.Length);
            Assert.AreEqual(6, hero.Skills.Count);
            foreach (var ability in VaultAbilityCatalog.All)
            {
                CollectionAssert.Contains(hero.Skills, ability.Skill);
                CollectionAssert.Contains(hero.Supports, ability.AugmentA);
                CollectionAssert.Contains(hero.Supports, ability.AugmentB);
            }
            Assert.IsTrue(hero.SkillBar[0].HasSkill);
            Assert.AreEqual(SkillId.CleavingStrike, hero.SkillBar[0].Skill);
            Assert.IsEmpty(hero.SkillBar[0].Supports);
            Assert.IsFalse(hero.SkillBar[1].HasSkill);
            Assert.IsFalse(hero.SkillBar[4].HasSkill);
            foreach (var (index, skill) in new[] { (2, SkillId.LeapSlam), (3, SkillId.SpectralThrow), (5, SkillId.FrostNova) })
            {
                Assert.IsTrue(hero.SkillBar[index].HasSkill);
                Assert.AreEqual(skill, hero.SkillBar[index].Skill);
                CollectionAssert.AreEqual(new[] { VaultAbilityCatalog.Get(skill).AugmentA }, hero.SkillBar[index].Supports);
            }
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(99)]
        public void LegacyClassOrdinalsLoadAndResolveIdenticalStats(int legacyClassOrdinal)
        {
            var dir = Path.Combine(Environment.GetEnvironmentVariable("ASHENFALL_SAVE_DIR") ?? Path.GetTempPath(),
                "ashenfall-legacy-" + Guid.NewGuid().ToString("N"));
            var storage = new SaveManager(dir);
            try
            {
                var baselineHero = ProgressionService.Create("Legacy");
                var baselineStats = ProgressionService.ResolveStats(baselineHero);
                var save = new SaveData { Character = baselineHero, Seed = 42, SavedUtcTicks = DateTime.UtcNow.Ticks };
                string json = JsonUtility.ToJson(save, true).Replace("\"Class\": 0,", $"\"Class\": {legacyClassOrdinal},");
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "slot-0.json"), json);
                var loaded = storage.Load(0);
                Assert.NotNull(loaded, storage.LastError);
                Assert.AreEqual("Legacy", loaded.Character.Name);
                Assert.AreEqual(baselineStats, ProgressionService.ResolveStats(loaded.Character));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [TestCase(SkillId.LeapSlam, SupportGemId.GreaterArea, SupportGemId.AddedFireDamage)]
        [TestCase(SkillId.FrostNova, SupportGemId.GreaterArea, SupportGemId.FasterAttacksCasting)]
        [TestCase(SkillId.SpectralThrow, SupportGemId.MultipleProjectiles, SupportGemId.ConcentratedForce)]
        [TestCase(SkillId.Fireball, SupportGemId.MultipleProjectiles, SupportGemId.GreaterArea)]
        [TestCase(SkillId.ChainLightning, SupportGemId.Chain, SupportGemId.FasterAttacksCasting)]
        [TestCase(SkillId.ArcaneBlink, SupportGemId.FasterAttacksCasting, SupportGemId.AddedLightningDamage)]
        public void BothAugmentsAreUnlockedAndMutuallyExclusive(SkillId skill, SupportGemId a, SupportGemId b)
        {
            var hero = CharacterState.Create("Test");
            Assert.AreEqual(6, VaultAbilityCatalog.All.Count);
            var ability = VaultAbilityCatalog.Get(skill);
            Assert.AreEqual(a, ability.AugmentA);
            Assert.AreEqual(b, ability.AugmentB);
            CollectionAssert.Contains(hero.Skills, skill);
            foreach (var augment in new[] { a, b })
            {
                CollectionAssert.Contains(hero.Supports, augment);
                Assert.True(VaultAbilityCatalog.TryEquip(hero, SkillSlot.F, skill, augment));
                Assert.AreEqual(skill, hero.SkillBar[5].Skill);
                CollectionAssert.AreEqual(new[] { augment }, hero.SkillBar[5].Supports);
            }
        }

        [Test]
        public void InvalidKitChangesLeaveBarIntact()
        {
            var hero = CharacterState.Create("Test");
            var before = JsonUtility.ToJson(hero);
            foreach (var slot in new[] { SkillSlot.LMB, SkillSlot.RMB, SkillSlot.R })
                Assert.False(VaultAbilityCatalog.TryEquip(hero, slot, SkillId.LeapSlam, SupportGemId.GreaterArea));
            Assert.False(VaultAbilityCatalog.TryEquip(hero, SkillSlot.Q, SkillId.ShieldBash, SupportGemId.GreaterArea));
            Assert.False(VaultAbilityCatalog.TryEquip(hero, SkillSlot.Q, SkillId.FrostNova, SupportGemId.Chain));
            Assert.AreEqual(before, JsonUtility.ToJson(hero));
        }

        [Test]
        public void ResetUsesEquippedWeaponAndPreservesLegacyUnlocks()
        {
            var hero = new CharacterState { Skills = { SkillId.WhirlwindCyclone }, Supports = { SupportGemId.Pierce } };
            hero.Equipment[0] = new ItemData { Id = "wand", Weapon = WeaponType.Wand };
            VaultAbilityCatalog.ApplyDefaults(hero);
            VaultAbilityCatalog.ApplyDefaults(hero);
            Assert.AreEqual(SkillId.GlacialSpike, hero.SkillBar[0].Skill);
            Assert.AreEqual(7, hero.Skills.Count);
            CollectionAssert.Contains(hero.Skills, SkillId.WhirlwindCyclone);
            CollectionAssert.Contains(hero.Supports, SupportGemId.Pierce);
            CollectionAssert.AllItemsAreUnique(hero.Supports);
        }

        [Test]
        public void OldSaveDefaultsToRandomAltarSelections()
        {
            var save = new SaveData();
            JsonUtility.FromJsonOverwrite("{\"Character\":{\"Name\":\"Legacy\"}}", save);
            Assert.AreEqual("Legacy", save.Character.Name);
            Assert.AreEqual(-1, save.Character.SelectedVaultTheme);
            Assert.AreEqual(-1, save.Character.SelectedVaultObjective);
            Assert.AreEqual(15, (int)VaultInteractionKind.BountyTable);
            Assert.AreEqual(16, (int)VaultInteractionKind.VaultPortal);
            Assert.AreEqual(3, (int)ScavengerItemId.ChampionCrest);
        }

        [Test]
        public void AltarSelectionAndBonusSurviveSave()
        {
            var hero = new CharacterState
            {
                SelectedVaultTheme = (int)VaultTheme.VerdantOvergrowth,
                SelectedVaultObjective = (int)VaultObjectiveKind.GuardianHunt,
                PendingVaultSummary = new VaultRunSummaryData { ExtractionBonusXp = 125 }
            };
            hero = JsonUtility.FromJson<CharacterState>(JsonUtility.ToJson(hero));
            Assert.AreEqual((int)VaultTheme.VerdantOvergrowth, hero.SelectedVaultTheme);
            Assert.AreEqual((int)VaultObjectiveKind.GuardianHunt, hero.SelectedVaultObjective);
            Assert.AreEqual(125, hero.PendingVaultSummary.ExtractionBonusXp);
        }

        [Test]
        public void CrystalModifiersRemainIndependentOfWaystone()
        {
            var layout = new DungeonLayoutData
            {
                Theme = VaultTheme.AstralCitadel, Modifiers = { WaystoneModifier.MonsterLife },
                Waystone = new WaystoneData { Tier = 5, Modifiers = { WaystoneModifier.ExtraElites } },
                Chests = { new VaultChestData { GuardianLocked = true } }
            };
            layout = JsonUtility.FromJson<DungeonLayoutData>(JsonUtility.ToJson(layout));
            Assert.AreEqual(1, layout.CrystalTier);
            Assert.AreEqual(VaultTheme.AstralCitadel, layout.Theme);
            Assert.True(layout.Chests[0].GuardianLocked);
            CollectionAssert.AreEqual(new[] { WaystoneModifier.MonsterLife }, layout.Modifiers);
            CollectionAssert.AreEqual(new[] { WaystoneModifier.ExtraElites }, layout.Waystone.Modifiers);
        }

        [Test]
        public void VaultActionsUpdateTheCurrentHero()
        {
            var hero = CharacterState.Create("Test");
            var actions = new VaultUiActions
            {
                EquipAbility = (slot, skill, augment) => VaultAbilityCatalog.TryEquip(hero, slot, skill, augment),
                SelectCrystal = (theme, objective) =>
                {
                    hero.SelectedVaultTheme = theme;
                    hero.SelectedVaultObjective = objective;
                }
            };
            actions.EquipAbility(SkillSlot.E, SkillId.LeapSlam, SupportGemId.AddedFireDamage);
            actions.SelectCrystal((int)VaultTheme.AstralCitadel, -1);
            Assert.AreEqual(SkillId.LeapSlam, hero.SkillBar[3].Skill);
            CollectionAssert.AreEqual(new[] { SupportGemId.AddedFireDamage }, hero.SkillBar[3].Supports);
            Assert.AreEqual((int)VaultTheme.AstralCitadel, hero.SelectedVaultTheme);
            Assert.AreEqual(-1, hero.SelectedVaultObjective);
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
