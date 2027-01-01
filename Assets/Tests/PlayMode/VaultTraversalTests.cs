using System.Linq;
using Ashenfall.Core;
using Ashenfall.Game;
using Ashenfall.Player;
using Ashenfall.World;
using NUnit.Framework;
using UnityEngine;

namespace Ashenfall.Tests.PlayMode
{
    public sealed class VaultTraversalTests : MainSceneFixture
    {
        const float Frame = 1f / 60;
        FirstPersonMotor Motor => Game.Rig.Motor;
        Vector3 Feet => Motor.transform.position;

        void Step(bool jump = false, float dt = Frame) => Motor.Step(Vector2.zero, false, jump, false, dt);

        void FinishTravel()
        {
            for (int i = 0; i < 90 && Game.Combat.Traveling; ++i) Game.Combat.Tick(Frame);
            Assert.False(Game.Combat.Traveling);
        }

        [TestCase(0f, 0f, 4.6f)]
        [TestCase(5f, -.400916f, 4.582496f)]
        [TestCase(-5f, .419161f, 4.582496f)]
        [TestCase(-30f, 2.725f, 3.983717f)]
        public void AimDashIgnoresStrafeAndLiftsOnlyAboveHorizon(float pitch, float height, float horizontal)
        {
            StartHero(Class.Vanguard);
            var start = Vector3.up * 40;
            Motor.Teleport(start);
            Game.Rig.SetLook(90, pitch);
            Motor.Step(Vector2.left, false, false, true, Frame);
            Assert.True(Motor.Dashing);
            Assert.True(Game.Combat.Invulnerable);
            FinishTravel();
            var travel = Feet - start;
            Assert.AreEqual(horizontal, travel.x, .002);
            Assert.AreEqual(height, travel.y, .002);
            Assert.AreEqual(0, travel.z, .002);
            Assert.False(Motor.TryDash(Vector3.back));
        }

        [TestCase(false, 1)]
        [TestCase(true, 2)]
        public void JumpBudgetResetsOnlyOnLanding(bool tempest, int jumps)
        {
            StartHero(Class.Vanguard);
            if (tempest) Hero.Keystones.Add(KeystoneId.TempestStep);
            for (int i = 0; i < 10; ++i) Step();
            Assert.True(Motor.Grounded);
            Step(true);
            Assert.AreEqual(jumps, Motor.AirJumpsRemaining);
            for (int i = 0; i <= jumps; ++i)
            {
                for (int t = 0; t < 23; t++) Step();
                Assert.False(Motor.Grounded);
                float y = Feet.y;
                Step(true);
                if (i < jumps) Assert.Greater(Feet.y, y + .1f);
                else Assert.Less(Feet.y, y);
                Assert.AreEqual(Mathf.Max(0, jumps - i - 1), Motor.AirJumpsRemaining);
            }
            for (int i = 0; i < 100 && !Motor.Grounded; ++i) Step();
            Assert.True(Motor.Grounded);
            Assert.AreEqual(jumps, Motor.AirJumpsRemaining);
        }

        [Test]
        public void MantleRequiresHeadroomAndClimbsSmoothly()
        {
            StartHero(Class.Vanguard);
            var start = Vector3.up * 40;
            void Box(Vector3 center, Vector3 size)
            {
                var box = new GameObject("Mantle test surface").AddComponent<BoxCollider>();
                box.transform.SetParent(Game.transform);
                box.transform.position = start + center;
                box.size = size;
            }
            Box(Vector3.down * .5f, new Vector3(16, 1, 16));
            Box(new Vector3(0, .6f, 3), new Vector3(12, 1.2f, 4));
            Box(new Vector3(3, 3, 3), new Vector3(3, 1, 4));
            Physics.SyncTransforms();
            foreach (bool blocked in new[] { true, false })
            {
                Motor.Teleport(start + Vector3.right * (blocked ? 3 : 0));
                bool climbed = false;
                for (int i = 0; i < 48; i++)
                {
                    float y = Feet.y;
                    Motor.Step(Vector2.up, false, false, false, Frame);
                    Assert.Less(Feet.y - y, .28f, "Teleported up the lip");
                    climbed |= Motor.Mantling;
                }
                Assert.AreEqual(!blocked, climbed);
                Assert.False(Motor.Mantling);
                Assert.AreEqual(start.y + (blocked ? 0 : 1.2f), Feet.y, .08);
                Assert.AreEqual(!blocked, Feet.z > 1);
            }
        }

        [TestCase(30)]
        [TestCase(60)]
        [TestCase(144)]
        public void ContactWithGeneratedPadLaunchesThirteenMetresOnceAndLandingIsSafe(int hz)
        {
            StartHero(Class.Vanguard);
            Assert.True(Game.OpenVault(0));
            var pad = Game.Layout.Updrafts.First(p => p.RoomIndex == 0);
            int events = 0;
            Game.Events.Subscribe<VaultInteractionEvent>(e => { if (e.Kind == VaultInteractionKind.Updraft) events++; });
            Motor.Teleport(pad.Position);
            Game.World.TickVault(Frame);
            Game.World.TickVault(Frame);
            Assert.AreEqual(1, events);
            float apex = 0, life = Hero.Life;
            for (int i = 0; i < hz * 3; ++i)
            {
                Step(dt: 1f / hz);
                apex = Mathf.Max(apex, Feet.y - pad.Position.y);
            }
            Assert.AreEqual(13, apex, .01);
            Assert.True(Motor.Grounded);
            Assert.AreEqual(pad.Position.y, Feet.y, .1);
            Assert.AreEqual(life, Hero.Life);
        }

        [Test]
        public void BlinkTravelsEightMetresAlongPitchedCamera()
        {
            StartHero();
            Assert.True(VaultAbilityCatalog.TryEquip(Hero, SkillSlot.F, SkillId.ArcaneBlink, SupportGemId.FasterAttacksCasting));
            Motor.Teleport(Vector3.up * 40);
            var start = Feet;
            Game.Rig.SetLook(33, -65);
            var heading = Eye.forward;
            Assert.True(Game.Combat.TryCast(SkillSlot.F, Eye.position, heading));
            Assert.True(Game.Combat.Phasing);
            FinishTravel();
            Assert.Greater(Feet.y - start.y, 7);
            Assert.Less(Vector3.Distance(start + heading * 8, Feet), .002f);
        }

        [TestCase(0, false)]
        [TestCase(13, true)]
        public void LeapOnlyHitsDistantDummyWhenPlungingAndAfterTouchdown(int height, bool farHit)
        {
            StartHero(Class.Vanguard);
            var near = Game.World.Targets[0];
            var far = Game.World.Targets[1];
            var origin = Game.Layout.PlayerSpawn;
            near.transform.position = origin + Vector3.right * 2;
            far.transform.position = origin + Vector3.left * 7.1f;
            Motor.Teleport(origin + Vector3.up * height);
            Physics.SyncTransforms();
            Assert.True(Game.Combat.TryCast(SkillSlot.Q, Eye.position, Vector3.down));
            Game.Combat.Tick(.4f);
            Assert.Zero(near.Dps);
            Assert.Zero(far.Dps);
            FinishTravel();
            Assert.AreEqual(origin.y, Feet.y, .1);
            Assert.Positive(near.Dps);
            Assert.AreEqual(farHit, far.Dps > 0);
        }

        [Test]
        public void EveryPoiHasAWalkableSurfaceAndPadTasksRequireDistinctLaunches()
        {
            int seed = Enumerable.Range(0, 50).First(i => VaultChallenges.GenerateBingo(i)
                .Tiles.Any(t => t.Kind == VaultProgressKind.Updrafts));
            StartHero(Class.Vanguard);
            Assert.True(Game.OpenVault(seed));
            var map = Game.Layout;
            foreach (var poi in map.Pois)
            {
                var hits = Physics.RaycastAll(poi.Position + Vector3.up * .3f, Vector3.down, .5f,
                    ~0, QueryTriggerInteraction.Ignore);
                Assert.True(hits.Any(h => h.normal.y > .9f && Mathf.Abs(h.point.y - poi.Position.y) < .05f &&
                    !h.collider.GetComponentInParent<WorldTarget>() &&
                    !h.collider.GetComponentInParent<WorldObject>()), $"{poi.Kind} at {poi.Position}");
            }
            var tile = Game.Data.Vault.Bingo.Tiles.Single(t => t.Kind == VaultProgressKind.Updrafts);
            foreach (int index in new[] { 0, 0, 1 })
            {
                Motor.Teleport(map.Updrafts[index].Position);
                Game.World.TickVault(Frame);
                Assert.AreEqual(index + 1, tile.Progress);
                Motor.Teleport(map.PlayerSpawn);
                Game.World.TickVault(Frame);
            }
            Assert.True(tile.Complete);
        }

        [Test]
        public void ControllerWalksAllGeneratedStairsWithoutJumpingOrMantling()
        {
            StartHero(Class.Vanguard);
            Assert.True(Game.OpenVault(0));
            foreach (var room in Game.Layout.Rooms)
            foreach (var (x, y, z, endY, endZ) in new[] {
                (-9, -6f, -17, 0f, -3), (9, 0f, 2, 6.5f, 15), (-9, 6.5f, 2, 13f, 15) })
            {
                Motor.Teleport(room.Center + new Vector3(x, y, z));
                int onSlope = 0;
                for (int i = 0; i < 240 && Feet.z < room.Center.z + endZ; ++i)
                {
                    Motor.Step(Vector2.up, false, false, false, Frame);
                    Assert.False(Motor.Mantling);
                    if (Feet.y > y + .5f && Feet.y < endY - .5f) ++onSlope;
                }
                Assert.Greater(onSlope, 30, $"{room.Template} from {y}, stopped at {Feet - room.Center}");
                Assert.GreaterOrEqual(Feet.z - room.Center.z, endZ);
                Assert.AreEqual(endY, Feet.y, .12);
            }
        }

        [TestCase(-9, -6, -17, 0, -2)]
        [TestCase(9, 0, 1, 6.5f, 16)]
        [TestCase(-9, 6.5f, 1, 13, 16)]
        public void MeleePursuitClimbsThePhysicalRamp(int x, float from, int z, float to, int goalZ)
        {
            StartHero(Class.Vanguard);
            Assert.True(Game.OpenVault(0));
            var center = Game.Layout.Rooms[1].Center;
            Motor.Teleport(center + new Vector3(x, to, goalZ));
            var actor = Game.Monsters.Spawn(new MonsterSpawnData {
                Archetype = MonsterArchetype.Swarmer, Position = center + new Vector3(x, from, z) });
            Physics.SyncTransforms();
            int steps = 0;
            for (int i = 0; i < 240 && Vector3.Distance(actor.transform.position, Feet) > 2; ++i)
            {
                Game.Monsters.Step(.05f);
                var p = actor.transform.position;
                if (p.y > from + .5f && p.y < to - .5f)
                {
                    ++steps;
                    Assert.True(Physics.Raycast(p + Vector3.up * .35f, Vector3.down, out var floor, .6f,
                        ~0, QueryTriggerInteraction.Ignore));
                    Assert.AreEqual(p.y, floor.point.y, .15f);
                }
            }
            Assert.Greater(steps, 10);
            Assert.AreEqual(to, actor.transform.position.y, .2f);
            Assert.LessOrEqual(Vector3.Distance(actor.transform.position, Feet), 2, actor.transform.position.ToString());
        }
    }
}
