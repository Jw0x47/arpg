using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Combat;
using Ashenfall.Player;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests
{
    public sealed class PlayerCombatTarget : MonoBehaviour, IDamageable
    {
        public Transform Transform => transform;
        public Faction Faction => Faction.Enemy;
        public bool IsAlive => Life > 0;
        public float Life { get; set; } = 1000;
        public float MaxLife => 1000;
        public readonly List<CombatHitInfo> Hits = new();
        public HitResult TakeDamage(CombatHitInfo hit)
        {
            Hits.Add(hit);
            Life -= hit.Damage;
            if (!IsAlive)
                hit.Source.GetComponent<CombatEngine>().Bus.Publish(new MonsterKilledEvent
                    { Killer = hit.Source, Position = transform.position });
            return new HitResult { DamageDealt = hit.Damage, Killed = !IsAlive };
        }
    }

    public sealed class PlayerCombatTests
    {
        GameObject root;
        CombatEngine engine;
        CharacterState hero;
        GameEventBus bus;
        StatBlock stats;
        Vector3 origin;
        PlayerCombatTarget Target(float z = 2, float x = 0)
        {
            var go = new GameObject("Target");
            go.transform.SetParent(root.transform);
            go.transform.position = origin + new Vector3(x, 0, z);
            go.AddComponent<BoxCollider>();
            Physics.SyncTransforms();
            return go.AddComponent<PlayerCombatTarget>();
        }

        [SetUp]
        public void Setup()
        {
            root = new GameObject("Combat fixture");
            origin = new Vector3(90, 50, 90);
            hero = CharacterState.Create(Class.Vanguard, "Test");
            bus = new GameEventBus();
            stats = StatBlock.Baseline;
            stats.CritChance = 0;
            engine = new GameObject("Player").AddComponent<CombatEngine>();
            engine.transform.SetParent(root.transform);
            engine.transform.position = origin - Vector3.up;
            engine.Initialize(hero, stats, bus);
            engine.MoveBy = delta => engine.transform.position += delta;
        }

        [TearDown]
        public void Cleanup() => Object.DestroyImmediate(root);

        bool Cast(SkillId skill, params SupportGemId[] supports)
        {
            var link = new GemLinkState { HasSkill = true, Skill = skill };
            foreach (var s in supports) Assert.IsTrue(link.TryLink(s));
            hero.SkillBar[0] = link;
            return engine.TryCast(0, origin, Vector3.forward);
        }

        void Equip(params LegendaryPower[] powers) =>
            hero.Equipment[0] = new ItemData { Id = "Test", Powers = new List<LegendaryPower>(powers) };

        static CombatHitInfo Incoming(Ailment? status = null, float damage = 10) =>
            new() { Faction = Faction.Enemy, Damage = damage, Ailment = status, AilmentDuration = 2 };

        [Test]
        public void CastAndResolveEverySkill([Values] SkillId skill)
        {
            var t = Target(skill is SkillId.LeapSlam or SkillId.ArcaneBlink ? 7 : 2);
            int casts = 0;
            bus.Subscribe<SkillCastEvent>(e => { Assert.AreEqual(skill, e.Skill); casts++; });
            Assert.IsTrue(Cast(skill));
            Assert.IsFalse(Cast(skill));
            Assert.AreEqual(1, engine.CooldownFraction(0));
            for (int i = 0; i < 36; i++) engine.Tick(.02f);
            Assert.AreEqual(1, casts);
            Assert.Less(t.Life, t.MaxLife);
        }

        [Test]
        public void VolleyBranchesOnContactAndPierces()
        {
            var first = Target();
            var rear = Target(5);
            Assert.IsTrue(Cast(SkillId.PhantomArrow, SupportGemId.MultipleProjectiles, SupportGemId.Pierce, SupportGemId.Fork));
            Assert.AreEqual(3, engine.ProjectileCount);
            engine.Tick(.08f);
            Assert.Greater(engine.ProjectileCount, 3);
            Assert.Less(first.Life, 1000);
            engine.Tick(.12f);
            Assert.Less(rear.Life, 1000);
        }

        [Test]
        public void EchoAndChainFindSeparateTargets()
        {
            var a = Target();
            var b = Target(3, 4);
            Assert.IsTrue(Cast(SkillId.PhantomArrow, SupportGemId.Chain, SupportGemId.SpellEchoMultistrike));
            engine.Tick(.1f);
            engine.Tick(.11f);
            Assert.AreEqual(2, a.Hits.Count);
            Assert.AreEqual(2, b.Hits.Count);
        }

        [Test]
        public void ElementalComponentsRespectTheirOwnElement()
        {
            var t = Target();
            Cast(SkillId.CleavingStrike, SupportGemId.AddedFireDamage, SupportGemId.AddedColdDamage,
                SupportGemId.AddedLightningDamage);
            CollectionAssert.AreEqual(new[] { Element.Physical,Element.Fire,Element.Cold,Element.Lightning },
                t.Hits.ConvertAll(h => h.Element));
        }

        [Test]
        public void AreaSpeedForceAndLeech()
        {
            var t = Target(4.6f);
            hero.Life = 50;
            Cast(SkillId.CleavingStrike, SupportGemId.GreaterArea, SupportGemId.FasterAttacksCasting, SupportGemId.LifeLeech);
            Assert.Less(t.Life, 1000);
            Assert.Greater(hero.Life, 50);
            var fast = engine.Preview(0);
            hero.SkillBar[0].Supports.Clear();
            hero.SkillBar[0].TryLink(SupportGemId.ConcentratedForce);
            var force = engine.Preview(0);
            Assert.Greater(force.Damage, fast.Damage);
            Assert.Less(force.Radius, fast.Radius);
            Assert.Less(fast.Cooldown, force.Cooldown);
        }

        [Test]
        public void GuardHasWindowAndCannotBeSpammed()
        {
            engine.SetBlocking(true);
            Assert.IsTrue(engine.TakeDamage(Incoming()).Parried);
            engine.SetBlocking(false);
            engine.SetBlocking(true);
            Assert.IsFalse(engine.Parrying);
            Assert.AreEqual(3, engine.TakeDamage(Incoming()).DamageDealt, .001f);
            engine.Tick(.6f);
            engine.SetBlocking(false);
            engine.SetBlocking(true);
            Assert.IsTrue(engine.Parrying);
        }

        [Test]
        public void WardAndManaShieldAfterResistance()
        {
            stats.MaxWard = 5;
            stats.FireResistance = 80;
            engine.SetStats(stats);
            engine.RestoreFull();
            Equip(LegendaryPower.ManaShield);
            var hit = Incoming(null, 80);
            hit.Element = Element.Fire;
            var result = engine.TakeDamage(hit);
            Assert.AreEqual(9, result.DamageDealt, .001f);
            Assert.AreEqual(44, engine.Mana, .001f);
            Assert.AreEqual(0, engine.Ward);
        }

        [Test]
        public void DashEvadesAndTempestStepShortensCooldown()
        {
            hero.Keystones.Add(KeystoneId.TempestStep);
            Equip(LegendaryPower.PhasingOnDash, LegendaryPower.FireTrailOnDash);
            var t = Target(0);
            Assert.IsTrue(engine.TryDash(Vector3.right));
            Assert.IsTrue(engine.TakeDamage(Incoming()).Evaded);
            Assert.IsTrue(engine.Phasing);
            engine.Tick(.2f);
            Assert.Less(t.Life, 1000);
            Assert.AreEqual(origin.x + 4.6f, engine.transform.position.x, .01f);
            engine.Tick(.4f);
            Assert.IsTrue(engine.TryDash(Vector3.back));
        }

        [Test]
        public void AilmentsStackAmplifyAndExpire()
        {
            engine.TakeDamage(Incoming(Ailment.Poison));
            engine.TakeDamage(Incoming(Ailment.Poison));
            engine.TakeDamage(Incoming(Ailment.Ignite));
            engine.TakeDamage(Incoming(Ailment.Bleed));
            engine.Moving = true;
            engine.Tick(.5f);
            Assert.AreEqual(52.8f, engine.Life, .001f);
            engine.TakeDamage(Incoming(Ailment.Chill));
            Assert.Less(engine.MovementMultiplier, 1);
            engine.TakeDamage(Incoming(Ailment.Freeze));
            Assert.IsFalse(Cast(SkillId.CleavingStrike));
            engine.TakeDamage(Incoming(Ailment.Shock));
            Assert.AreEqual(13, engine.TakeDamage(Incoming()).DamageDealt, .001f);
            engine.RestoreFull();
            engine.TakeDamage(Incoming(Ailment.Freeze));
            engine.Tick(2.1f);
            Assert.IsFalse(engine.Frozen);
        }

        [Test]
        public void AllFlasksConsumeAndRefillOnKills()
        {
            engine.RestoreFull();
            hero.Life = hero.Mana = 1;
            for (int i = 0; i < 5; i++) Assert.IsTrue(engine.UseFlask((FlaskId)i));
            Assert.Greater(engine.Life, 1);
            Assert.Greater(engine.Mana, 1);
            Assert.Greater(engine.Stats.Armor, 0);
            Assert.Greater(engine.Stats.CritChance, 0);
            Assert.Greater(engine.MovementMultiplier, 1);
            for (int i = 0; i < 3; i++) bus.Publish(new MonsterKilledEvent { Killer = engine.gameObject });
            CollectionAssert.AreEqual(new[] { 3,3,3,3,3 }, hero.FlaskCharges);
            engine.Tick(6);
            Assert.IsFalse(engine.Phasing);
        }

        [Test]
        public void BloodPactCannotKillCaster()
        {
            hero.Keystones.Add(KeystoneId.BloodPact);
            hero.Life = 2;
            Assert.IsFalse(Cast(SkillId.Fireball));
            hero.Life = 3;
            Assert.IsTrue(Cast(SkillId.Fireball));
            Assert.AreEqual(1, hero.Life);
            Assert.AreEqual(50, hero.Mana);
        }

        [Test]
        public void CorpseChainStopsAfterOneGeneration()
        {
            Equip(LegendaryPower.CorpseExplosionOnKill);
            var first = Target();
            var second = Target(5);
            var last = Target(8);
            first.Life = second.Life = 1;
            Cast(SkillId.CleavingStrike);
            Assert.IsFalse(second.IsAlive);
            Assert.AreEqual(1000, last.Life);
        }

        [Test]
        public void ExtraSentinelAndEchoExpire()
        {
            Equip(LegendaryPower.ExtraBoneSentinel, LegendaryPower.EchoOnCast);
            Cast(SkillId.RaiseBoneSentinel);
            engine.Tick(.2f);
            Assert.AreEqual(4, engine.SentinelCount);
            engine.Tick(23);
            Assert.Zero(engine.SentinelCount);
        }

        [Test]
        public void ShieldRestPoseIgnoresSwingEvenWithMovingCamera()
        {
            var rig = root.AddComponent<FirstPersonCameraRig>();
            hero.Equipment[(int)Slot.MainHand] = new ItemData { Id = "Axe", Weapon = WeaponType.Axe };
            hero.Equipment[(int)Slot.OffHand] = new ItemData { Id = "Shield", Weapon = WeaponType.TowerShield };
            rig.Initialize(hero, stats, bus, new OptionsData());
            rig.SetLook(130, -42);
            var view = rig.View;
            view.SampleSwing(0);
            var rest = view.OffHandLocalPos;
            Assert.True(view.IsOffHandVisible);
            Assert.AreEqual(-.46f, rest.y, .0001);
            for (int step = 1; step <= 20; ++step)
            {
                rig.SetLook(130 + step, -42 + step);
                view.SampleSwing(step / 20f);
                Assert.AreEqual(rest, view.OffHandLocalPos);
            }
            view.ReleaseSwingSample();
        }

        [Test]
        public void DashOnEitherSideOfHorizonIsContinuousAcrossTimeSteps()
        {
            foreach (int hz in new[] { 30, 60, 144 })
            foreach (float degrees in new[] { -1f, 0f, 1f })
            {
                var direction = Quaternion.Euler(-degrees, 0, 0) * Vector3.forward;
                var start = engine.transform.position;
                Assert.True(engine.TryDash(direction));
                for (int i = 0; i < hz && engine.Dashing; ++i) engine.Tick(1f / hz);
                var delta = engine.transform.position - start;
                Assert.AreEqual(4.6f * direction.z, delta.z, .001);
                Assert.AreEqual(4.6f * direction.y, delta.y, .001);
                engine.Tick(2);
            }
        }

        [Test]
        public void RigBuildsEquipmentAndClampsAngles()
        {
            var rig = root.AddComponent<FirstPersonCameraRig>();
            rig.Initialize(hero, stats, bus, new OptionsData { FieldOfView = 150 });
            rig.SetLook(45, 120);
            Assert.AreEqual(86, rig.Pitch);
            Assert.AreEqual(110, rig.Camera.fieldOfView);
            foreach (WeaponType type in System.Enum.GetValues(typeof(WeaponType)))
            {
                hero.Equipment[0] = new ItemData { Id = "model", Weapon = type };
                rig.View.Animate(.1f, 1, 1, .5f);
                Assert.AreEqual(type, rig.View.MainHand);
                Assert.IsNotEmpty(rig.View.GetComponentsInChildren<MeshRenderer>());
            }
            rig.SetInputEnabled(false);
            Assert.IsFalse(rig.InputEnabled);
        }

        [Test]
        public void ElementalEquilibriumTracksCastElement()
        {
            hero.Keystones.Add(KeystoneId.ElementalEquilibrium);
            var t = Target();
            Cast(SkillId.Fireball);
            engine.Tick(.6f);
            Cast(SkillId.Fireball);
            engine.Tick(.6f);
            Cast(SkillId.GlacialSpike);
            engine.Tick(.6f);
            Assert.AreEqual(15, t.Hits[0].Damage);
            Assert.AreEqual(12, t.Hits[1].Damage, .001f);
            Assert.AreEqual(28, t.Hits[2].Damage, .001f);
        }

        [Test]
        public void SimultaneousCritPowersDoNotRecurse()
        {
            stats.CritChance = 100;
            stats.MaxWard = 50;
            engine.SetStats(stats);
            Equip(LegendaryPower.ChainLightningOnCrit, LegendaryPower.PoisonOnCrit,
                LegendaryPower.FreezeOnCrit, LegendaryPower.IgniteOnHit, LegendaryPower.BleedOnMelee,
                LegendaryPower.WardOnHit, LegendaryPower.FlaskOnCrit);
            var t = Target();
            Cast(SkillId.CleavingStrike);
            Assert.AreEqual(6, t.Hits.Count);
            Assert.IsTrue(t.Hits.Exists(h => h.Ailment == Ailment.Shock));
            Assert.IsTrue(t.Hits.Exists(h => h.Ailment == Ailment.Poison));
            Assert.AreEqual(5, hero.Ward);
            Assert.AreEqual(1, hero.FlaskCharges[0]);
        }

        [Test]
        public void SolidWallStopsMeleeAndMissiles()
        {
            var t = Target(3);
            var wall = new GameObject("Wall");
            wall.transform.SetParent(root.transform);
            wall.transform.position = origin + Vector3.forward * 1.25f;
            wall.AddComponent<BoxCollider>().size = new Vector3(4,4,.2f);
            Physics.SyncTransforms();
            Cast(SkillId.CleavingStrike);
            engine.Tick(1);
            Cast(SkillId.PhantomArrow, SupportGemId.Pierce);
            engine.Tick(.25f);
            Assert.Zero(t.Hits.Count);
            Assert.Zero(engine.ProjectileCount);
        }

        [Test]
        public void MotorStepsOverStairAndJumpsAfterLeavingGround()
        {
            var ground = new GameObject("Floor");
            ground.transform.SetParent(root.transform);
            ground.transform.position = origin - Vector3.up * 1.5f;
            ground.AddComponent<BoxCollider>().size = new Vector3(8,1,8);
            var step = new GameObject("Step");
            step.transform.SetParent(root.transform);
            step.transform.position = origin + Vector3.forward * 2 - Vector3.up * .86f;
            step.AddComponent<BoxCollider>().size = new Vector3(4,.28f,2);
            var motor = engine.gameObject.AddComponent<FirstPersonMotor>();
            motor.Initialize(engine);
            Physics.SyncTransforms();
            for (int i = 0; i < 22; i++) motor.Step(Vector2.up, false, false, false, .02f);
            Assert.Greater(motor.transform.position.z, origin.z + 1.6f);
            Assert.Greater(motor.transform.position.y, origin.y - .8f);
            step.SetActive(false);
            ground.SetActive(false);
            motor.Step(Vector2.zero, false, false, false, .02f);
            float y = motor.transform.position.y;
            motor.Step(Vector2.zero, false, true, false, .02f);
            Assert.Greater(motor.transform.position.y, y);
        }
    }
}
