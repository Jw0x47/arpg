using System;
using Ashenfall.Core;
using NUnit.Framework;

namespace Ashenfall.Tests.EditMode
{
    public class StatAndRandomTests
    {
        [Test]
        public void BlockEntropyCapsChanceAtSeventyFivePercent()
        {
            float entropy = .5f;
            Assert.False(StatMath.Block(-20, ref entropy));
            Assert.AreEqual(.5f, entropy);
            int blocked = 0;
            for (int i = 0; i < 100; i++)
                if (StatMath.Block(120, ref entropy)) blocked++;
            Assert.AreEqual(75, blocked);
            Assert.AreEqual(.5f, entropy);
        }

        [Test]
        public void EveryAffixMapsToAnAdditiveStat()
        {
            foreach (StatId id in Enum.GetValues(typeof(StatId)))
            {
                var stats = new StatBlock();
                stats.Add(id, 3);
                Assert.AreEqual(6f, typeof(StatBlock).GetField(id.ToString()).GetValue(stats + stats), id.ToString());
            }
        }

        [Test]
        public void ResolveAppliesAttributeBonusesWithoutMutatingRawStats()
        {
            var raw = StatBlock.Baseline + new StatBlock { Strength = 10, Intelligence = 20, Dexterity = 30 };
            var stats = StatMath.Resolve(raw);
            Assert.AreEqual(100, raw.MaxLife);
            Assert.AreEqual(120, stats.MaxLife);
            Assert.AreEqual(5, stats.MeleePhysicalPercent);
            Assert.AreEqual(90, stats.MaxMana);
            Assert.AreEqual(10, stats.SpellDamagePercent);
            Assert.AreEqual(2, stats.ColdResistance);
            Assert.AreEqual(0, stats.ChaosResistance);
            Assert.AreEqual(60, stats.Evasion);
            Assert.AreEqual(6, stats.AttackSpeedPercent);
            Assert.AreEqual(6, stats.CastSpeedPercent);
            Assert.AreEqual(8, stats.CritChance);
        }

        [TestCase(Element.Fire)]
        [TestCase(Element.Cold)]
        [TestCase(Element.Lightning)]
        [TestCase(Element.Chaos)]
        public void ResistanceCapsCanBeRaised(Element element)
        {
            var raw = StatBlock.Baseline;
            raw.FireResistance = raw.ColdResistance = raw.LightningResistance = raw.ChaosResistance = 120;
            Assert.AreEqual(25, StatMath.Mitigate(100, element, StatMath.Resolve(raw)), .001);
            raw.ResistanceCap += 5;
            Assert.AreEqual(20, StatMath.Mitigate(100, element, StatMath.Resolve(raw)), .001);
        }

        [TestCase(0, 100, 100)]
        [TestCase(500, 100, 50)]
        [TestCase(500, 300, 225)]
        [TestCase(1000000, 100, 10)]
        [TestCase(0, 0, 0)]
        public void ArmorDiminishesAgainstHeavyHits(float armor, float hit, float expected)
        {
            Assert.AreEqual(expected, StatMath.Mitigate(hit, Element.Physical, new StatBlock { Armor = armor }), .001);
        }

        [Test]
        public void EqualAccuracyAndEvasionAlternate()
        {
            float entropy = .2f;
            for (int i = 0; i < 20; ++i)
                Assert.AreEqual(i % 2 == 1, StatMath.Evade(50, 50, ref entropy));
        }

        [Test]
        public void ZeroSeedSequenceAndResumeAreStable()
        {
            var rng = new DeterministicRng(0);
            Assert.AreEqual(0x92ca2f0eu, rng.NextUInt());
            var resumed = new DeterministicRng(rng.State);
            Assert.AreEqual(0x3cd6e3f3u, rng.NextUInt());
            Assert.AreEqual(0x3cd6e3f3u, resumed.NextUInt());
            Assert.AreEqual(0x1b147dccu, resumed.NextUInt());
        }

        [TestCase(-9, -8)]
        [TestCase(-3, 4)]
        [TestCase(int.MinValue, int.MaxValue)]
        public void RandomBoundsAreHalfOpen(int min, int max)
        {
            var rng = new DeterministicRng(-1);
            for (int i = 0; i < 256; ++i)
            {
                Assert.That(rng.Range(min, max), Is.InRange(min, max - 1));
                Assert.That(rng.NextFloat(), Is.GreaterThanOrEqualTo(0f).And.LessThan(1f));
            }
        }

        [Test]
        public void EmptyRangeThrows()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DeterministicRng(42).Range(5, 5));
        }
    }
}
