using System.Collections.Generic;
using System.Linq;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class SkillTests : MainSceneFixture
    {
        IReadOnlyList<WorldTarget> Targets => Game.World.Targets;
        Vector3 Aim => Targets[1].transform.position + Vector3.up * 1.4f;

        [TestCase(Class.Vanguard, SkillId.CleavingStrike, SkillId.ShieldBash, SkillId.LeapSlam)]
        [TestCase(Class.Shadowblade, SkillId.PhantomArrow, SkillId.WhirlingBlades, SkillId.VenomTrap)]
        [TestCase(Class.Spellweaver, SkillId.Fireball, SkillId.FrostNova, SkillId.ArcaneBlink)]
        public void StarterHitsAndRespectsCooldown(Class hero, SkillId primary, SkillId secondary, SkillId utility)
        {
            StartHero(hero);
            CollectionAssert.AreEqual(new[] { primary, secondary, utility }, Hero.SkillBar.Take(3).Select(s => s.Skill));
            Game.Rig.Motor.Teleport(Targets[1].transform.position + Vector3.forward * 3);
            Cast(Aim);
            Assert.IsFalse(Game.Combat.TryCast(SkillSlot.LMB, Eye.position, Eye.forward));
            Game.Combat.Tick(.6f);
            Assert.Greater(Targets[1].Dps, 0);
            Assert.Zero(Game.Combat.Cooldown(SkillSlot.LMB));
        }

        void Arrow(SupportGemId support)
        {
            StartHero(Class.Shadowblade);
            Game.ShowPanel(PanelId.Gems);
            if (support != SupportGemId.Pierce)
            {
                Game.Actions.Unlink(SkillSlot.LMB, SupportGemId.Pierce);
                Game.Actions.LearnSupport(support);
                Game.Actions.Link(SkillSlot.LMB, support);
            }
            CollectionAssert.AreEqual(new[] { support }, Hero.SkillBar[0].Supports);
            Game.ShowPanel(PanelId.None);
            Game.Rig.Motor.Teleport(Vector3.back * 2);
        }

        void Flanks(float offset)
        {
            Targets[0].transform.position = new Vector3(-offset, 0, -12);
            Targets[2].transform.position = new Vector3(offset, 0, -12);
        }

        [Test]
        public void MultishotHitsBothSidesBeforeExpiry()
        {
            Arrow(SupportGemId.MultipleProjectiles);
            Flanks(1.76f);
            Cast(Aim);
            Assert.AreEqual(3, Game.Combat.ProjectileCount);
            Game.Combat.Tick(.2f);
            Assert.IsTrue(Targets.All(t => t.Dps == 0));
            Game.Combat.Tick(.2f);
            Assert.IsTrue(Targets.All(t => t.Dps > 0));
            Assert.Zero(Game.Combat.ProjectileCount);
        }

        [Test]
        public void ChainTurnsAcrossBothFlanksExactlyOnce()
        {
            Arrow(SupportGemId.Chain);
            var hits = new List<IDamageable>();
            Game.Events.Subscribe<HitEvent>(e => hits.Add(e.Target));
            Cast(Aim);
            Game.Combat.Tick(.5f);
            CollectionAssert.AreEquivalent(Targets, hits);
            Assert.IsTrue(Targets.All(t => t.Dps > 0));
        }

        [Test]
        public void PierceDamagesCollinearTargetsInOrder()
        {
            Arrow(SupportGemId.Pierce);
            Targets[0].transform.position = Vector3.back * 6;
            Targets[1].transform.position = Vector3.back * 9;
            Targets[2].transform.position = Vector3.back * 12;
            var hits = new List<IDamageable>();
            Game.Events.Subscribe<HitEvent>(e => hits.Add(e.Target));
            Cast(Aim);
            Game.Combat.Tick(.15f);
            Assert.AreEqual(1, hits.Count);
            Game.Combat.Tick(.25f);
            CollectionAssert.AreEqual(Targets, hits);
            Assert.IsTrue(Targets.All(t => t.Dps > 0));
        }

        [Test]
        public void ForkCreatesTwoDelayedSideHitsFromFirstImpact()
        {
            Arrow(SupportGemId.Fork);
            Targets[1].transform.position = Vector3.back * 7;
            Flanks(2.6f);
            Cast(Aim);
            Game.Combat.Tick(.16f);
            Assert.Greater(Targets[1].Dps, 0);
            Assert.Zero(Targets[0].Dps + Targets[2].Dps);
            Assert.AreEqual(2, Game.Combat.ProjectileCount);
            Game.Combat.Tick(.25f);
            Assert.IsTrue(Targets.All(t => t.Dps > 0));
        }

        [Test]
        public void GreaterAreaReachesBeyondUnlinkedCleave()
        {
            StartHero(Class.Vanguard);
            Game.ShowPanel(PanelId.Gems);
            Game.Actions.Unlink(SkillSlot.LMB, SupportGemId.GreaterArea);
            Game.ShowPanel(PanelId.None);
            Cast(Aim);
            Assert.Zero(Targets[1].Dps);
            Game.Combat.Tick(.6f);
            Game.ShowPanel(PanelId.Gems);
            Game.Actions.Link(SkillSlot.LMB, SupportGemId.GreaterArea);
            Game.ShowPanel(PanelId.None);
            Cast(Aim);
            Assert.Greater(Targets[1].Dps, 0);
        }

        [Test]
        public void LeechReturnsTwelvePercentOnlyAfterImpact()
        {
            Arrow(SupportGemId.LifeLeech);
            Damage(60);
            float injured = Hero.Life;
            Cast(Aim);
            Assert.AreEqual(injured, Hero.Life);
            Game.Combat.Tick(.5f);
            Assert.Greater(Hero.Life, injured);
            Assert.That(Hero.Life - injured, Is.EqualTo(Targets[1].Dps * 3 * .12f).Within(.001f));
        }

        [Test]
        public void JumpLandsAndDashEvadesOnlyDuringItsImmunityWindow()
        {
            StartHero(Class.Vanguard);
            var motor = Game.Rig.Motor;
            const float dt = 1f / 60;
            for (int i = 0; i < 10; i++) motor.Step(Vector2.zero, false, false, false, dt);
            Assert.IsTrue(motor.Grounded);
            motor.Step(Vector2.up, true, true, false, dt);
            for (int i = 0; i < 18; i++) motor.Step(Vector2.up, true, false, false, dt);
            Assert.IsTrue(motor.Sprinting);
            Assert.Greater(motor.transform.position.y, 1);
            for (int i = 0; i < 50; i++) motor.Step(Vector2.zero, false, false, false, dt);
            Assert.IsTrue(motor.Grounded);
            float start = motor.transform.position.z;
            Assert.IsTrue(motor.TryDash(Vector3.forward));
            Assert.IsTrue(Damage(50).Evaded);
            for (int i = 0; i < 18; ++i) Game.Combat.Tick(dt);
            Assert.AreEqual(4.6f, motor.transform.position.z - start, .05f);
            Assert.IsFalse(motor.TryDash(Vector3.forward));
            Assert.Greater(Damage(50).DamageDealt, 0);
        }

        [Test]
        public void FlasksRestoreResourcesAndUtilityBuffsExpire()
        {
            StartHero(Class.Spellweaver);
            var combat = Game.Combat;
            Damage(65);
            Cast(Aim);
            float mana = Hero.Mana, life = Hero.Life;
            var before = combat.Stats;
            foreach (FlaskId flask in System.Enum.GetValues(typeof(FlaskId)))
            {
                Assert.IsTrue(combat.UseFlask(flask));
                Assert.AreEqual(2, Hero.FlaskCharges[(int)flask]);
            }
            Assert.Greater(Hero.Mana, mana);
            Assert.Greater(Hero.Life, life);
            Assert.IsTrue(combat.Phasing);
            Assert.Greater(combat.Stats.Armor, before.Armor);
            Assert.Greater(combat.Stats.MoveSpeedPercent, before.MoveSpeedPercent);
            Assert.Greater(combat.Stats.CritChance, before.CritChance);
            combat.Tick(5.1f);
            Assert.IsFalse(combat.Phasing);
            Assert.AreEqual(before, combat.Stats);
        }

        [Test]
        public void LegendaryParryFreezesAttackerAndPreventsDamage()
        {
            StartHero(Class.Vanguard);
            Equip(new ItemGenerator(97).Legendary(1, LegendaryPower.FrostNovaOnParry));
            var attacker = Game.Monsters.Spawn(new MonsterSpawnData
            {
                Position = Game.Rig.transform.position + Vector3.forward * 3, Archetype = MonsterArchetype.Golem
            });
            Physics.SyncTransforms();
            float before = Hero.Life;
            Game.Combat.SetBlocking(true);
            var result = Game.Combat.TakeDamage(new CombatHitInfo
            {
                Damage = 100, Faction = Faction.Enemy, Source = attacker.gameObject, Flags = HitFlags.Melee
            });
            Assert.IsTrue(result.Parried);
            Assert.AreEqual(before, Hero.Life);
            Assert.Less(attacker.Life, attacker.MaxLife);
            Assert.IsTrue(attacker.Affected(Ailment.Freeze));
        }
    }
}
