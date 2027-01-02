using System;
using System.Linq;
using System.Reflection;
using Ashenfall.Core;
using Ashenfall.Presentation;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Ashenfall.Tests
{
    public sealed class HarvestPhase1Tests
    {
        [Test]
        public void RuntimeTypefaceReturnsLiberationSansWithLatinGlyphs()
        {
            Font font = RuntimeTypeface.Get();
            Assert.NotNull(font);
            Assert.IsTrue(font.name.Contains("LiberationSans"), $"Expected LiberationSans, got '{font.name}'");
            Assert.IsTrue(font.HasCharacter('A'));
        }

        [Test]
        public void SeedNormalizationAndActiveDistrictSeedAreAlwaysPositive()
        {
            Assert.AreEqual(1, SaveData.NormalizeSeed(0));
            Assert.AreEqual(1, SaveData.NormalizeSeed(int.MinValue));
            Assert.AreEqual((-395) & int.MaxValue, SaveData.NormalizeSeed(-395));
            Assert.AreEqual(719, SaveData.NormalizeSeed(719));
            Assert.AreEqual(int.MaxValue, SaveData.NormalizeSeed(int.MaxValue));

            Assert.AreEqual(719, SaveData.ActiveDistrictSeed(719, 0));
            Assert.AreEqual(719 + 7919, SaveData.ActiveDistrictSeed(719, 1));
            Assert.Greater(SaveData.ActiveDistrictSeed(0, 0), 0);
            Assert.Greater(SaveData.ActiveDistrictSeed(int.MinValue, 3), 0);
            Assert.Greater(SaveData.ActiveDistrictSeed(int.MaxValue, 1), 0);
        }

        [Test]
        public void OptionsDataEffectiveDisplayTextScaleAndKeyBindingsWork()
        {
            var opts = new OptionsData();
            Assert.AreEqual(1600, opts.EffectiveWidth);
            Assert.AreEqual(900, opts.EffectiveHeight);
            Assert.AreEqual(1f, opts.EffectiveTextScale, 1e-4f);

            opts.ScreenWidth = 0;
            opts.ScreenHeight = -10;
            opts.TextScale = 0f;
            Assert.AreEqual(1600, opts.EffectiveWidth);
            Assert.AreEqual(900, opts.EffectiveHeight);
            Assert.AreEqual(1f, opts.EffectiveTextScale, 1e-4f);

            opts.TextScale = 0.5f;
            Assert.AreEqual(0.9f, opts.EffectiveTextScale, 1e-4f);
            opts.TextScale = 2.0f;
            Assert.AreEqual(1.25f, opts.EffectiveTextScale, 1e-4f);
            opts.TextScale = 1.15f;
            Assert.AreEqual(1.15f, opts.EffectiveTextScale, 1e-4f);

            Assert.AreEqual(KeyCode.G, opts.GetKey(BindAction.Interact));
            Assert.AreEqual(KeyCode.I, opts.GetKey(BindAction.Inventory));
            Assert.AreEqual("RMB", opts.KeyLabel(BindAction.Ability1));

            // Rebinding Interact to Inventory's key swaps them cleanly.
            opts.SetKey(BindAction.Interact, KeyCode.I);
            Assert.AreEqual(KeyCode.I, opts.GetKey(BindAction.Interact));
            Assert.AreEqual(KeyCode.G, opts.GetKey(BindAction.Inventory));
            Assert.IsTrue(opts.IsBound(KeyCode.I, BindAction.Inventory));
            Assert.IsFalse(opts.IsBound(KeyCode.I, BindAction.Interact));

            // Zero entry falls back to default.
            opts.KeyBindings[(int)BindAction.Map] = 0;
            Assert.AreEqual(KeyCode.Tab, opts.GetKey(BindAction.Map));

            opts.ResetBindings();
            Assert.AreEqual(KeyCode.G, opts.GetKey(BindAction.Interact));
            Assert.AreEqual(KeyCode.I, opts.GetKey(BindAction.Inventory));
            Assert.AreEqual(KeyCode.Tab, opts.GetKey(BindAction.Map));
        }

        [Test]
        public void DoubleAndSingleSidedStreetSignsHaveExpectedLetteringAndZeroCoplanarOverlaps()
        {
            var asset = Resources.Load<TextAsset>(HarvestDesign.Resource);
            Assert.NotNull(asset);
            Assert.IsTrue(HarvestDesign.TryParse(asset.text, out var design, out var error), error);
            var layout = design.CreateLayout(design.Seed);
            var world = WorldRuntime.BuildHarvest(design, layout, new GameEventBus(), new WorldHooks(), _ => null);
            var tempRoot = new GameObject("SignAudit");
            try
            {
                var method = typeof(WorldRuntime).GetMethod("StreetSign", BindingFlags.Instance | BindingFlags.NonPublic);
                Assert.NotNull(method);

                // Single-sided lintel sign
                method.Invoke(world, new object[]
                {
                    tempRoot.transform, Vector3.zero, 0f, 3.6f, "Armorer", null, null, null
                });
                var single = tempRoot.transform.GetChild(0);
                var singleTexts = single.GetComponentsInChildren<TextMesh>();
                Assert.AreEqual(1, singleTexts.Length);
                Assert.Less(singleTexts[0].transform.localPosition.z, 0f);

                // Double-sided bridge sign
                method.Invoke(world, new object[]
                {
                    tempRoot.transform, Vector3.right * 10f, 0f, 4.4f, "Foundry Yard", "FORGE",
                    "Market Square", "SAFE HAVEN  •  BANK ARCH"
                });
                var doubled = tempRoot.transform.GetChild(1);
                var doubleTexts = doubled.GetComponentsInChildren<TextMesh>();
                Assert.AreEqual(4, doubleTexts.Length);
                var front = doubleTexts.Where(t => t.transform.localPosition.z < 0f).ToArray();
                var back = doubleTexts.Where(t => t.transform.localPosition.z > 0f).ToArray();
                Assert.AreEqual(2, front.Length);
                Assert.AreEqual(2, back.Length);
                Assert.IsTrue(front.All(t => Mathf.Abs(Mathf.DeltaAngle(0f, t.transform.localEulerAngles.y)) < 1f));
                Assert.IsTrue(back.All(t => Mathf.Abs(Mathf.DeltaAngle(180f, t.transform.localEulerAngles.y)) < 1f));
                CollectionAssert.AreEquivalent(new[] { "Foundry Yard", "FORGE" }, front.Select(t => t.text));
                CollectionAssert.AreEquivalent(new[] { "Market Square", "SAFE HAVEN  •  BANK ARCH" }, back.Select(t => t.text));

                var scanner = new CoplanarOverlapScanner();
                scanner.Scan(tempRoot);
                scanner.AssertClean();
            }
            finally
            {
                Object.DestroyImmediate(tempRoot);
                world.Clear();
            }
        }

        [Test]
        public void CharacterStateEnsureArraysAndSharedPhaseSeedsWork()
        {
            var hero = new CharacterState
            {
                Attributes = null,
                Practice = new int[1],
                FactionSeals = null,
                Currency = new int[2],
                Equipment = null,
                SkillBar = new GemLinkState[1],
                FlaskCharges = null,
                SalvageSpec = 2
            };
            hero.EnsureArrays();
            Assert.AreEqual(6, hero.Attributes.Length);
            Assert.AreEqual(4, hero.Practice.Length);
            Assert.AreEqual(6, hero.FactionSeals.Length);
            Assert.AreEqual(GameLimits.CurrencyTypes, hero.Currency.Length);
            Assert.AreEqual(GameLimits.EquipmentSlots, hero.Equipment.Length);
            Assert.AreEqual(GameLimits.SkillSlots, hero.SkillBar.Length);
            Assert.IsTrue(hero.SkillBar.All(s => s != null));
            Assert.AreEqual(GameLimits.Flasks, hero.FlaskCharges.Length);
            Assert.AreEqual(2, hero.SalvageSpec);

            var audioEvent = new HarvestAudioEvent { CueId = (int)Cue.BeaconAttune, Position = Vector3.one, Spatial = true };
            Assert.AreEqual((int)Cue.BeaconAttune, audioEvent.CueId);
            Assert.Greater((int)Cue.ClockWarning, (int)Cue.PlunderPop);
        }
    }
}
