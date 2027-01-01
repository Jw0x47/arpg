using System.Collections.Generic;
using Ashenfall.AI;
using Ashenfall.Core;
using Ashenfall.Combat;
using Ashenfall.Items;
using Ashenfall.Player;
using Ashenfall.Progression;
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
            hero.SkillBar[(int)SkillSlot.Q] = link;
            return engine.TryCast(SkillSlot.Q, origin, Vector3.forward);
        }

        void Equip(params LegendaryPower[] powers) =>
            hero.Equipment[0] = new ItemData { Id = "Test", Powers = new List<LegendaryPower>(powers) };

        static CombatHitInfo Incoming(Ailment? status = null, float damage = 10) =>
            new() { Faction = Faction.Enemy, Direction = Vector3.back, Damage = damage, Ailment = status, AilmentDuration = 2 };

        [Test]
        public void CastAndResolveEverySkill([Values] SkillId skill)
        {
            var t = Target(skill is SkillId.LeapSlam or SkillId.ArcaneBlink ? 7 : 2);
            int casts = 0;
            bus.Subscribe<SkillCastEvent>(e => { Assert.AreEqual(skill, e.Skill); casts++; });
            Assert.IsTrue(Cast(skill));
            Assert.IsFalse(Cast(skill));
            Assert.AreEqual(1, engine.CooldownFraction(SkillSlot.Q));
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
            var fast = engine.Preview(SkillSlot.Q);
            hero.SkillBar[(int)SkillSlot.Q].Supports.Clear();
            hero.SkillBar[(int)SkillSlot.Q].TryLink(SupportGemId.ConcentratedForce);
            var force = engine.Preview(SkillSlot.Q);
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
            Assert.AreEqual(3.5f, engine.TakeDamage(Incoming()).DamageDealt, .001f);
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
            Assert.AreEqual(52.975f, engine.Life, .001f);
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
        public void PotionCleansesHealsAndRefillsOnlyFromShrinesAndSanctuary()
        {
            engine.RestoreFull();
            engine.TakeDamage(Incoming(Ailment.Poison));
            engine.TakeDamage(Incoming(Ailment.Bleed));
            hero.Life = 10;
            Assert.False(engine.UseFlask(FlaskId.Azure));
            Assert.True(engine.UseFlask(FlaskId.Crimson));
            Assert.AreEqual(55, hero.Life, .001f);
            Assert.Zero(engine.StatusTime(Ailment.Poison));
            Assert.Zero(engine.StatusTime(Ailment.Bleed));
            engine.Tick(3.5f);
            Assert.AreEqual(70 + .35f * 3.5f, hero.Life, .001f);
            for (int i = 0; i < 3; i++) bus.Publish(new MonsterKilledEvent { Killer = engine.gameObject });
            Assert.AreEqual(2, hero.FlaskCharges[0]);
            bus.Publish(new ShrineActivatedEvent());
            bus.Publish(new ShrineActivatedEvent());
            Assert.AreEqual(3, hero.FlaskCharges[0]);
            hero.FlaskCharges[0] = 0;
            engine.RestoreFull();
            Assert.AreEqual(3, hero.FlaskCharges[0]);
        }

        [Test]
        public void ActiveGuardRequiresFrontalHitAndScalesWithBlockStat()
        {
            stats.BlockChance = 100;
            engine.SetStats(stats);
            Assert.False(engine.TakeDamage(Incoming()).Blocked);
            engine.SetBlocking(true);
            engine.Tick(.21f);
            var hit = Incoming();
            hit.Direction = Quaternion.Euler(0, 53, 0) * Vector3.back;
            Assert.False(engine.TakeDamage(hit).Blocked);
            hit.Direction = Quaternion.Euler(0, 52, 0) * Vector3.back;
            Assert.True(engine.TakeDamage(hit).Parried);
            engine.Tick(.02f);
            Assert.AreEqual(1.5f, engine.TakeDamage(hit).DamageDealt, .001f);
        }

        [Test]
        public void WardOnlyHitsPublishBothDamageEvents()
        {
            stats.MaxWard = 15;
            engine.SetStats(stats);
            engine.RestoreFull();
            int numbers = 0, hits = 0;
            bus.Subscribe<DamageNumberEvent>(e => { if (e.OnPlayer && e.Amount == 10) numbers++; });
            bus.Subscribe<PlayerDamagedEvent>(e =>
            {
                hits++;
                Assert.AreEqual(10, e.Absorbed);
                Assert.Zero(e.DamageDealt);
                Assert.AreEqual(engine.transform.position + Vector3.forward, e.SourcePosition);
            });
            engine.TakeDamage(Incoming());
            Assert.AreEqual(1, numbers);
            Assert.AreEqual(1, hits);
        }

        [TestCase(WeaponType.Axe, SkillId.CleavingStrike)]
        [TestCase(WeaponType.Greatsword, SkillId.CleavingStrike)]
        [TestCase(WeaponType.Warhammer, SkillId.CleavingStrike)]
        [TestCase(WeaponType.Dagger, SkillId.CleavingStrike)]
        [TestCase(WeaponType.Staff, SkillId.GlacialSpike)]
        [TestCase(WeaponType.Wand, SkillId.GlacialSpike)]
        public void EquippedWeaponDrivesFreeAttack(WeaponType weapon, SkillId attack)
        {
            hero.Equipment[0] = new ItemData { Id = "weapon", Weapon = weapon };
            hero.Mana = 0;
            Assert.True(engine.TryCast(SkillSlot.LMB, origin, Vector3.forward));
            Assert.AreEqual(attack, hero.SkillBar[0].Skill);
            var spec = engine.Preview(SkillSlot.LMB);
            Assert.Zero(spec.Cost);
            if (weapon is WeaponType.Warhammer or WeaponType.Greatsword)
            {
                Assert.AreEqual(3.7f * 1.25f, spec.Radius, .001f);
                Assert.Greater(spec.Knockback, 7);
            }
        }

        [Test]
        public void AllPlayerWeaponsCanGuardAndSwallowtailSplitsTwinBladesOnCrit()
        {
            foreach (WeaponType weapon in new[]
            {
                WeaponType.Axe, WeaponType.Dagger, WeaponType.Greatsword, WeaponType.Warhammer, WeaponType.Staff, WeaponType.Wand, WeaponType.Bow
            })
            {
                hero.Equipment[0] = new ItemData { Id = "w-" + weapon, Weapon = weapon };
                engine.SetBlocking(true);
                Assert.True(engine.Blocking, weapon.ToString());
                engine.SetBlocking(false);
            }

            hero.Equipment[0] = new ItemData
            {
                Id = "swallowtail", Slot = Slot.MainHand, Weapon = WeaponType.Dagger,
                Powers = { LegendaryPower.SplitArrowsOnCrit }
            };
            stats.CritChance = 100;
            engine.SetStats(stats);
            var center = Target(2, 0);
            var leftFlank = Target(5, -1.4f);
            var rightFlank = Target(5, 1.4f);
            Assert.True(engine.TryCast(SkillSlot.LMB, origin, Vector3.forward));
            Assert.AreEqual(2, engine.ProjectileCount);
            engine.Tick(.25f);
            Assert.Less(leftFlank.Life, leftFlank.MaxLife);
            Assert.Less(rightFlank.Life, rightFlank.MaxLife);
            Assert.AreEqual(SkillId.SpectralThrow, leftFlank.Hits[0].Skill);
            Assert.AreNotEqual(0, (int)(leftFlank.Hits[0].Flags & HitFlags.LegendaryProc));
            Assert.AreEqual(1, center.Hits.Count);
        }

        [Test]
        public void CleaveHitsEntireVisibleClusterOnce()
        {
            var targets = new[] { Target(1, -2), Target(1, 2), Target(2), Target(3) };
            Assert.True(engine.TryCast(SkillSlot.LMB, origin, Vector3.forward));
            foreach (var target in targets) Assert.AreEqual(1, target.Hits.Count);
        }

        [Test]
        public void NovaAugmentsFreezeOrGrantTemporaryWard()
        {
            var t = Target(7);
            Assert.True(Cast(SkillId.FrostNova, SupportGemId.GreaterArea));
            Assert.AreEqual(1.45f, t.Hits[0].AilmentDuration, .001f);
            engine.Tick(4.3f);
            Assert.True(Cast(SkillId.FrostNova, SupportGemId.FasterAttacksCasting));
            Assert.AreEqual(4.2f * .7f, engine.Cooldown(SkillSlot.Q), .001f);
            Assert.Positive(engine.Ward);
            Assert.AreEqual(10, engine.TakeDamage(Incoming()).Absorbed);
            engine.Tick(3);
            Assert.Zero(engine.Ward);
        }

        [TestCase(SupportGemId.FasterAttacksCasting, 2.6f, 1.4f)]
        [TestCase(SupportGemId.AddedLightningDamage, 1.75f, 1.25f)]
        public void BlinkAugmentsExpireOnTime(SupportGemId support, float seconds, float speed)
        {
            var target = Target(8, 4);
            Assert.True(Cast(SkillId.ArcaneBlink, support));
            engine.Tick(seconds - .01f);
            Assert.True(engine.Phasing);
            Assert.AreEqual(speed, engine.MovementMultiplier, .001f);
            if (support == SupportGemId.AddedLightningDamage) Assert.AreEqual(Ailment.Shock, target.Hits[0].Ailment);
            else Assert.IsEmpty(target.Hits);
            engine.Tick(.02f);
            Assert.False(engine.Phasing);
            Assert.AreEqual(1, engine.MovementMultiplier);
        }

        [Test]
        public void SpellweaverStartsWithoutWardAndLegacyBaselineRegeneratesOnce()
        {
            var mage = ProgressionService.Create(Class.Spellweaver, "Mage");
            Assert.Zero(mage.Ward);
            Assert.Zero(ProgressionService.ResolveStats(mage).MaxWard);
            Assert.AreEqual(.35f, ProgressionService.ResolveStats(mage).LifeRegen);
            mage.BaseStats.LifeRegen = 0;
            Assert.AreEqual(.35f, ProgressionService.ResolveStats(mage).LifeRegen);
        }

        [Test]
        public void LeapAndRangedAugmentsMatchCatalog()
        {
            SkillSpec Preview(SkillId id, SupportGemId augment)
            {
                Assert.True(VaultAbilityCatalog.TryEquip(hero, SkillSlot.E, id, augment));
                return engine.Preview(SkillSlot.E);
            }
            var tremor = Preview(SkillId.LeapSlam, SupportGemId.GreaterArea);
            Assert.AreEqual(4.2f * 1.45f, tremor.Radius, .001f);
            Assert.Greater(tremor.Knockback, 7);
            var magma = Preview(SkillId.LeapSlam, SupportGemId.AddedFireDamage);
            Assert.AreEqual(Element.Fire, magma.Element);
            Assert.AreEqual(Ailment.Ignite, magma.Status);
            Assert.AreEqual(3, Preview(SkillId.Fireball, SupportGemId.MultipleProjectiles).Projectiles);
            var blast = Preview(SkillId.Fireball, SupportGemId.GreaterArea);
            Assert.AreEqual(3, blast.Radius);
            Assert.Greater(blast.Knockback, 1);
            var volley = Preview(SkillId.SpectralThrow, SupportGemId.MultipleProjectiles);
            var spear = Preview(SkillId.SpectralThrow, SupportGemId.ConcentratedForce);
            Assert.AreEqual(3, volley.Projectiles);
            Assert.AreEqual((volley.Damage / .72f) * 1.6f, spear.Damage, .001f);
            Assert.Greater(spear.Knockback, volley.Knockback);
            Assert.AreEqual(6, Preview(SkillId.ChainLightning, SupportGemId.Chain).Chains);
        }

        [Test]
        public void WardHitKicksCameraAndFlinchesOnlyMainHand()
        {
            var rig = root.AddComponent<FirstPersonCameraRig>();
            stats.MaxWard = 20;
            hero.Ward = 20;
            rig.Initialize(hero, stats, bus, new OptionsData());
            var grip = rig.View.Overlay.transform.Find("Right grip");
            var left = rig.View.OffHandLocalPos;
            var right = grip.localPosition;
            rig.Combat.TakeDamage(Incoming());
            rig.View.Animate(0, 0, 0, 0);
            Assert.That(rig.Trauma, Is.InRange(.42f, .92f));
            Assert.AreEqual(left, rig.View.OffHandLocalPos);
            Assert.Less(grip.localPosition.y, right.y);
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
            Assert.True(Cast(SkillId.Fireball));
            engine.Tick(.7f);
            Assert.True(Cast(SkillId.Fireball));
            engine.Tick(.7f);
            Assert.True(Cast(SkillId.GlacialSpike));
            engine.Tick(.7f);
            Assert.AreEqual(13, t.Hits[0].Damage, .001f);
            Assert.AreEqual(10.4f, t.Hits[1].Damage, .001f);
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

        [Test]
        public void CombatScalingKeepsPacksDangerousAndPreventsUndergearedOneShotsAcrossLevels1To50()
        {
            var director = new GameObject("ScalingDirector").AddComponent<MonsterDirector>();
            director.transform.SetParent(root.transform);
            foreach (int level in new[] { 1, 15, 35, 50 })
            {
                director.Initialize(new DungeonLayoutData { Act = ActId.AstralRift, Seed = 77 }, engine, bus, level: level);
                var swarmer = director.Spawn(new MonsterSpawnData { Archetype = MonsterArchetype.Swarmer, Position = Vector3.forward * 5 });
                var archer = director.Spawn(new MonsterSpawnData { Archetype = MonsterArchetype.Archer, Position = Vector3.forward * 8 });
                var brute = director.Spawn(new MonsterSpawnData { Archetype = MonsterArchetype.Brute, Position = Vector3.forward * 10 });
                Assert.Greater(archer.MaxLife, swarmer.MaxLife);

                // Undergeared hero (starter gear at level 1, or Rare gear 14 levels behind).
                var under = ProgressionService.Create(Class.Vanguard, "Under");
                under.Level = level;
                if (level > 15)
                {
                    var underLoot = new ItemGenerator(level * 17 + 3);
                    foreach (Slot slot in System.Enum.GetValues(typeof(Slot)))
                        under.Equipment[(int)slot] = underLoot.Generate(Mathf.Max(1, level - 14), Rarity.Rare, slot);
                }
                var underStats = ProgressionService.ResolveStats(under);
                foreach (var skill in new[] { SkillId.LeapSlam, SkillId.FrostNova, SkillId.Fireball })
                {
                    var spec = SkillCatalog.Resolve(new GemLinkState { HasSkill = true, Skill = skill }, under, underStats);
                    Assert.Less(spec.Damage, swarmer.MaxLife, $"Lv {level} undergeared {skill} should not 1-shot Swarmer");
                }

                // On-level hero (starter gear at level 1, Rare gear at level 15/35/50).
                var geared = ProgressionService.Create(Class.Vanguard, "Geared");
                geared.Level = level;
                if (level > 1)
                {
                    var loot = new ItemGenerator(level * 13 + 7);
                    foreach (Slot slot in System.Enum.GetValues(typeof(Slot)))
                        geared.Equipment[(int)slot] = loot.Generate(level, Rarity.Rare, slot);
                }
                var gearedStats = ProgressionService.ResolveStats(geared);
                var cleave = SkillCatalog.Resolve(new GemLinkState { HasSkill = true, Skill = SkillId.CleavingStrike }, geared, gearedStats);
                Assert.GreaterOrEqual(Mathf.CeilToInt(swarmer.MaxLife / cleave.Damage), 2, $"Lv {level} Cleave vs Swarmer");
                Assert.GreaterOrEqual(Mathf.CeilToInt(brute.MaxLife / cleave.Damage), 4, $"Lv {level} Cleave vs Brute");

                float ehp = gearedStats.MaxLife + gearedStats.MaxWard;
                float swarmerHit = StatMath.Mitigate(swarmer.Power, Element.Physical, gearedStats);
                float bruteHit = StatMath.Mitigate(brute.Power, Element.Physical, gearedStats);
                Assert.GreaterOrEqual(swarmerHit, ehp * .10f, $"Lv {level} Swarmer hit {swarmerHit:F1} vs EHP {ehp:F1}");
                Assert.GreaterOrEqual(bruteHit, ehp * .22f, $"Lv {level} Brute hit {bruteHit:F1} vs EHP {ehp:F1}");
            }
        }
    }
}
