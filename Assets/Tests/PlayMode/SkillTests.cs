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

        [TestCase(WeaponType.Axe, SkillId.CleavingStrike)]
        [TestCase(WeaponType.Dagger, SkillId.CleavingStrike)]
        [TestCase(WeaponType.Wand, SkillId.CleavingStrike)]
        public void StarterHitsAndRespectsCooldown(WeaponType weapon, SkillId primary)
        {
            StartHero();
            if (weapon != WeaponType.Axe)
                Equip(new ItemData { Id = "test-" + weapon, Name = weapon.ToString(), Slot = Slot.MainHand, Weapon = weapon });
            Assert.Zero(Game.Combat.Preview(SkillSlot.LMB).Cost);
            Assert.AreEqual(primary, Hero.SkillBar[0].Skill);
            Game.Rig.Motor.Teleport(Targets[1].transform.position + Vector3.forward * 3);
            Cast(Aim);
            Assert.IsFalse(Game.Combat.TryCast(SkillSlot.LMB, Eye.position, Eye.forward));
            Game.Combat.Tick(.6f);
            Assert.Greater(Targets[1].Dps, 0);
            Assert.Zero(Game.Combat.Cooldown(SkillSlot.LMB));
        }

        [Test]
        public void PiercingJavelinPiercesCollinearTargetsInOrder()
        {
            StartHero();
            Game.ShowPanel(PanelId.Gems);
            Game.Actions.Vault.EquipAbility(SkillSlot.Q, SkillId.SpectralThrow, SupportGemId.ConcentratedForce);
            Game.ShowPanel(PanelId.None);
            Assert.AreEqual(SupportGemId.ConcentratedForce, Hero.SkillBar[(int)SkillSlot.Q].Supports.Single());
            Game.Rig.Motor.Teleport(Vector3.back * 2);
            for (int i = 0; i < 3; i++) Targets[i].transform.position = Vector3.back * (6 + 3 * i);
            var hits = new List<IDamageable>();
            Game.Events.Subscribe<HitEvent>(e => hits.Add(e.Target));
            Look(Aim);
            Assert.True(Game.Combat.TryCast(SkillSlot.Q, Eye.position, Eye.forward));
            Game.Combat.Tick(.6f);
            CollectionAssert.AreEqual(Targets, hits);
        }

        [TestCase(SkillSlot.RMB, SkillId.ArcaneBlink)]
        [TestCase(SkillSlot.Q, SkillId.Fireball)]
        [TestCase(SkillSlot.E, SkillId.FrostNova)]
        [TestCase(SkillSlot.F, SkillId.ArcaneBlink)]
        public void ActiveSlotsCastBothAugments(SkillSlot slot, SkillId skill)
        {
            StartHero();
            var ability = VaultAbilityCatalog.Get(skill);
            foreach (var augment in new[] { ability.AugmentA, ability.AugmentB })
            {
                Game.ShowPanel(PanelId.Gems);
                Game.Actions.Vault.EquipAbility(slot, skill, augment);
                Game.ShowPanel(PanelId.None);
                Assert.AreEqual(augment, Hero.SkillBar[(int)slot].Supports.Single());
                Cast(Aim, slot);
                Assert.Positive(Game.Combat.Cooldown(slot));
                if (skill == SkillId.Fireball) Assert.AreEqual(augment == ability.AugmentA ? 3 : 1, Game.Combat.ProjectileCount);
                if (skill == SkillId.ArcaneBlink) Assert.True(Game.Combat.Phasing);
                if (skill == SkillId.FrostNova && augment == ability.AugmentB) Assert.Positive(Hero.Ward);
                Game.Combat.RestoreFull();
            }
        }

        [Test]
        public void JumpLandsAndDashEvadesOnlyDuringItsImmunityWindow()
        {
            StartHero();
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
        public void SinglePotionHealsInstantlyThenOverThreeSeconds()
        {
            StartHero();
            var combat = Game.Combat;
            Damage(combat.MaxLife * .8f);
            float injured = Hero.Life;
            Assert.False(combat.UseFlask(FlaskId.Granite));
            Assert.False(combat.TryCast(SkillSlot.R, Eye.position, Eye.forward));
            Assert.True(combat.UseFlask(FlaskId.Crimson));
            Assert.AreEqual(2, Hero.FlaskCharges[0]);
            Assert.AreEqual(injured + combat.MaxLife * .45f, Hero.Life, .01f);
            combat.Tick(3);
            Assert.AreEqual(injured + combat.MaxLife * .6f + 1.05f, Hero.Life, .02f);
        }

        [Test]
        public void LegendaryBlockFreezesAttackerWithCooldown()
        {
            StartHero();
            Equip(new ItemGenerator(97).Legendary(1, LegendaryPower.FrostNovaOnParry));
            var stats = Game.Combat.Stats;
            stats.Evasion = 0;
            stats.BlockChance = 75;
            Game.Combat.SetStats(stats);
            var attacker = Game.Monsters.Spawn(new MonsterSpawnData
            {
                Position = Game.Rig.transform.position + Vector3.forward * 3, Archetype = MonsterArchetype.Golem
            });
            Physics.SyncTransforms();
            var hit = new CombatHitInfo { Damage = 10, Faction = Faction.Enemy, Source = attacker.gameObject, Flags = HitFlags.Melee };
            var result = Game.Combat.TakeDamage(hit);
            Assert.True(result.Blocked);
            Assert.Positive(result.DamageDealt);
            Assert.True(attacker.Affected(Ailment.Freeze));
            float life = attacker.Life;
            Assert.True(Game.Combat.TakeDamage(hit).Blocked);
            Assert.AreEqual(life, attacker.Life);
            Game.Combat.Tick(2.5f);
            Game.Combat.TakeDamage(hit);
            Assert.True(Game.Combat.TakeDamage(hit).Blocked);
            Assert.Less(attacker.Life, life);
        }
    }
}
