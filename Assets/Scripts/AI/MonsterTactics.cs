using Ashenfall.Core;
using Ashenfall.World;
using UnityEngine;
using static Ashenfall.AI.HazardShape;

namespace Ashenfall.AI
{
    public sealed partial class MonsterActor
    {
        float basePower, baseSpeed, cooldown, recovery, elapsed, nextAffix = 1.5f, nextBlink = 3, nextTrail;
        int side, sequence, affixSequence;
        Vector3 leapStart, leapEnd;
        float leapTime, leapDuration, leapHeight;
        public int AvengerStacks { get; private set; }
        public bool Shielded => Has(EliteAffix.Shielding) && elapsed % 6 >= 4;
        public float Power => basePower * (1 + .2f * AvengerStacks + .12f * (Phase - 1));
        float rushTime;
        public bool Rushing => IsAlive && rushTime > 0;
        public float Speed => baseSpeed * Tempo * (Rushing ? 1.32f : 1);
        internal void Rush(float seconds)
        {
            Engage();
            rushTime = seconds;
        }
        float Tempo => (Has(EliteAffix.Hasted) ? 1.45f : 1) * (Affected(Ailment.Chill) ? .6f : 1)
            * (1 + .08f * AvengerStacks + .1f * (Phase - 1));
        Vector3 Position => transform.position;
        Vector3 Target => director.Target;
        public Vector3 HomePosition { get; private set; }
        public bool ReturningHome { get; private set; }
        float unseen;
        internal int MeleeSequence { get; private set; }

        // Harvest roles. Guards hold a treasury threshold, ranged units keep their perch and
        // patrols walk a local loop until they notice the player.
        internal HarvestSpawnData Harvest { get; private set; }
        public string Role => Harvest?.Role;
        bool Perched => Role == "ranged" && Harvest != null;
        int patrolIndex;
        float patrolPause;
        // Chase limits from the home point: (distance the monster may stray, distance the target may be from home).
        (float stray, float target) Tether => Role switch
        {
            "guard" => (17, 21),
            "ranged" => (6, 24),
            _ => (30, 34)
        };

        // True while an unaggroed patrol is walking its rounds. Returns false as soon as it notices
        // the player so the normal acquisition logic engages it and alerts its pack.
        bool Patrol(float dt, float range)
        {
            var route = Harvest?.Route;
            if (route == null || route.Length < 2 || range > 90) return false;
            var delta = Target - Position;
            delta.y = 0;
            bool near = range < 6.5f;
            bool seen = range < 15.5f && Vector3.Dot(transform.forward, delta.normalized) > -.2f;
            if (near || (seen && !director.Obstructed(Position + Vector3.up * Height * .72f, Target + Vector3.up * 1.15f)))
                return false;
            if (patrolPause > 0)
            {
                patrolPause -= dt;
                return true;
            }
            var goal = route[patrolIndex % route.Length];
            var heading = goal - Position;
            heading.y = 0;
            if (heading.sqrMagnitude < 1.2f)
            {
                patrolIndex = (patrolIndex + 1) % route.Length;
                patrolPause = .8f;
                return true;
            }
            Face(heading);
            Move(heading, Speed * .55f * dt);
            HomePosition = Position;
            return true;
        }

        public void Engage()
        {
            Engaged = true;
            ReturningHome = false;
        }

        public void InterruptMelee()
        {
            // Pending melee telegraphs observe the sequence change on their next tick.
            MeleeSequence++;
            recovery = Mathf.Max(recovery, .5f);
            flinch?.Invoke();
        }

        internal Vector3 TrackSwipe(bool strike)
        {
            var delta = Target - Position;
            Face(delta);
            var aim = Position + transform.forward * 1.1f;
            if (strike)
            {
                // Stop short of the player's capsule or intervening cover.
                delta.y = 0;
                float step = Mathf.Clamp(delta.magnitude - Radius - .34f, 0, 1.1f);
                transform.position = director.Destination(this, transform.forward * step);
                movingTime = .25f;
            }
            return aim;
        }

        bool Leash(float dt, bool visible)
        {
            if (!director.District && (!director.IsVault || IsBoss || Data.Archetype == MonsterArchetype.TreasureGoblin)) return false;
            var home = HomePosition - Position;
            if (!ReturningHome)
            {
                unseen = !visible && home.sqrMagnitude > 36 * 36 ? unseen + dt : 0;
                if (director.District)
                {
                    var (stray, aim) = Tether;
                    if (!director.Safe && home.sqrMagnitude < stray*stray && (Target-HomePosition).sqrMagnitude < aim*aim) return false;
                    leapTime = 0;
                }
                else if (unseen < 3.5f || leapTime > 0) return false;
                ReturningHome = true;
                Engaged = false;
                unseen = rushTime = recovery = 0;
                impulse = Vector3.zero;
                MeleeSequence++;
            }
            if (home.sqrMagnitude < .36f)
            {
                ReturningHome = false;
                return true;
            }
            var heading = director.Navigator.Waypoint(Position, HomePosition) - Position;
            Face(heading);
            Move(heading, Mathf.Min(Speed * dt, home.magnitude));
            return true;
        }

        internal void Avenge()
        {
            if (Has(EliteAffix.Avenger)) AvengerStacks = Mathf.Min(5, AvengerStacks + 1);
        }

        void Face(Vector3 delta)
        {
            delta.y = 0;
            if (delta.sqrMagnitude > .001f) transform.rotation = Quaternion.LookRotation(delta);
        }

        void Move(Vector3 direction, float distance)
        {
            direction.y = 0;
            direction.Normalize();
            foreach (var other in director.Monsters)
            {
                if (other == null || other == this || !other.IsAlive) continue;
                Vector3 away = Position - other.Position;
                float buffer = Radius + other.Radius + .22f;
                if (away.sqrMagnitude < buffer * buffer)
                    direction += away.normalized * (1 - away.magnitude / buffer) * 3;
            }
            Vector3 step = direction.normalized * distance;
            var next = director.Destination(this, step);
            if ((next - Position).sqrMagnitude < distance * distance * .1f)
            {
                Vector3 tangent = Vector3.Cross(Vector3.up, step) * side;
                next = director.Destination(this, tangent);
                if (next == Position) side = -side;
            }
            if (next != Position) movingTime = .25f;
            transform.position = next;
        }

        void Blink(float distance)
        {
            Vector3 goal = Target + Quaternion.AngleAxis(115 * side, Vector3.up) * transform.forward * distance;
            Vector3 next = director.Destination(this, goal - Position);
            if ((next - goal).sqrMagnitude > 4 || (next - Target).sqrMagnitude < 2) return;
            transform.position = next;
            Face(Target - Position);
            side *= -1;
        }

        void Leap(float duration, float height, float radius, float scale, Element element)
        {
            leapStart = Position;
            leapEnd = director.Destination(this, Target - Position - transform.forward * (Radius + .4f));
            leapDuration = leapTime = duration;
            leapHeight = height;
            Cast(Impact, leapEnd, radius, duration, scale, element, null, HitFlags.Slam | HitFlags.Melee);
            recovery = duration + .35f;
        }

        void Cast(HazardShape shape, Vector3 aim, float radius, float delay, float scale, Element element,
            Ailment? ailment = null, HitFlags flags = HitFlags.Spell, float duration = 0)
        {
            director.Cast(new MonsterHazard(this, shape, aim, radius, delay, scale, element, ailment, flags, duration));
        }

        void Shoot(float angle, Element element, Ailment? ailment = null)
        {
            // Aim is expressed at the floor, while the projectile travels from hand to chest.
            Vector3 start = Position + Vector3.up * (Height * .62f - .9f);
            var aim = start + Quaternion.AngleAxis(angle, Vector3.up) * (Target - start).normalized * 27;
            Cast(Bolt, aim, .16f, .32f, 1, element, ailment, HitFlags.Projectile);
        }

        void Sweep(float time = 2.7f) =>
            Cast(Rotor, Position + transform.forward * 8, .24f, .85f, .78f, Element.Lightning, Ailment.Shock, HitFlags.Spell, time);

        void TickAffixes(bool visible)
        {
            if (Has(EliteAffix.Molten) && elapsed >= nextTrail && movingTime > 0)
            {
                nextTrail = elapsed + 1.5f;
                Cast(Impact, Position, 1.35f, .6f, .45f, Element.Fire, Ailment.Ignite, HitFlags.Spell, 1.4f);
            }
            if (!visible) return;
            if (Has(EliteAffix.Teleporter) && elapsed >= nextBlink && recovery <= 0)
            {
                nextBlink = elapsed + 5;
                Blink(2.5f);
            }
            if (elapsed < nextAffix) return;
            nextAffix = elapsed + 2.9f;
            for (int i = 0; i < 3; ++i)
            {
                int index = affixSequence++ % 3;
                if (index == 0 && Has(EliteAffix.ArcaneLaserBeam)) Sweep();
                else if (index == 1 && Has(EliteAffix.Mortar)) Cast(Mortar, Target, 2.35f, 1.25f, 1.25f, Element.Fire, Ailment.Ignite);
                else if (index == 2 && Has(EliteAffix.FrozenPulse)) Cast(Impact, Position, 4.5f, 1, 1, Element.Cold, Ailment.Freeze);
                else continue;
                break;
            }
        }

        internal void Tick(float dt)
        {
            if (dead)
            {
                corpseTime -= dt;
                if (Shattered) ScatterIce(1.35f - corpseTime);
                return;
            }
            if (Crown)
            {
                Crown.localRotation = Quaternion.Euler(0,elapsed*46,0);
                Crown.localPosition = Vector3.up * (Height+.38f+.055f*Mathf.Sin(elapsed*3));
            }
            rushTime = Mathf.Max(0,rushTime-dt);
            if (aura != null)
            {
                Color tint = Shielded ? Color.white : IsBoss ? new Color(1, .15f, .08f) :
                    Data.Rank == MonsterRank.Champion ? new Color(.12f, .54f, 1) : new Color(1, .74f, .12f);
                MonsterHazard.Ring(aura, Position + Vector3.up * (Shielded ? Height * .5f : .09f),
                    Radius * 1.23f, tint, Shielded ? .16f : .065f);
            }
            var delta = Target - Position;
            float range = delta.magnitude;
            if (wounds.Count > 0) TickAilments(dt);
            if (dead || Affected(Ailment.Freeze)) return;
            if (freezeImmune > 0) freezeImmune = Mathf.Max(0, freezeImmune - dt);
            if (!Engaged && !ReturningHome && Patrol(dt, range)) return;
            if (!Engaged && !ReturningHome && range > (IsBoss ? 24 : 21)) return;
            bool visible = !ReturningHome &&
                !director.Obstructed(Position + Vector3.up * Height * .72f, Target + Vector3.up * 1.15f);
            if (Leash(dt, visible)) return;
            if (!Engaged && !visible) return;
            bool newlyEngaged = !Engaged;
            Engage();
            if (newlyEngaged) director.AlertPack(this);
            movingTime -= dt;
            if (leapTime > 0)
            {
                leapTime = Mathf.Max(0, leapTime - dt);
                float t = 1 - leapTime / leapDuration;
                transform.position = Vector3.Lerp(leapStart, leapEnd, t) + Vector3.up * (4 * leapHeight * t * (1 - t));
                movingTime = .25f;
            }
            else if (impulse.sqrMagnitude > .01f)
            {
                transform.position = director.Destination(this, impulse * dt);
                impulse *= Mathf.Exp(-6 * dt);
                movingTime = .25f;
            }
            elapsed += dt;
            cooldown -= dt * Tempo;
            recovery -= dt;
            if (Data.Affixes?.Count > 0) TickAffixes(visible);
            if (leapTime > 0 || recovery > 0) return;

            delta = Target - Position;
            range = delta.magnitude;
            if (!IsBoss && Data.Archetype == MonsterArchetype.TreasureGoblin)
            {
                Face(-delta);
                Move(-delta + Vector3.Cross(delta, Vector3.up) * (.55f * Mathf.Sin(elapsed * 2)), Speed * dt);
                return;
            }

            float reach = IsBoss ? 16 : Data.Archetype switch
            {
                MonsterArchetype.Archer or MonsterArchetype.BeamCultist => 20,
                MonsterArchetype.Wisp or MonsterArchetype.Summoner => 13,
                MonsterArchetype.Gargoyle or MonsterArchetype.Hound => 7,
                MonsterArchetype.Brute => 2.55f,
                MonsterArchetype.Golem => 3.1f,
                _ => Radius + 1.42f
            };
            bool ranged = reach >= 13;
            if (Perched && (!visible || range > reach))
            {
                Face(delta);
                return;
            }
            if (!visible || range > reach || (!ranged && Mathf.Abs(delta.y) > 1.35f))
            {
                var heading = director.Navigator.Waypoint(Position, Target) - Position;
                Face(heading);
                Move(heading, Speed * dt);
                return;
            }
            Face(delta);
            if (cooldown > 0)
            {
                if (ranged && !IsBoss && !Perched && range < 5) Move(-delta, Speed * dt * .65f);
                else if (IsBoss && range > 4) Move(delta, Speed * dt);
                else if (!ranged && range > Radius + 1.1f) Move(delta, Speed * dt);
                return;
            }
            attack?.Invoke();
            recovery = .6f;
            if (IsBoss) BossAttack(range);
            else RegularAttack();
            sequence++;
        }

        void RegularAttack()
        {
            cooldown = 1.6f;
            Vector3 front = Position + transform.forward * (Radius + .72f);
            switch (Data.Archetype)
            {
                case MonsterArchetype.Swarmer:
                    Cast(MeleeSwipe, front, 1.35f, .22f, 1, Element.Physical, null, HitFlags.Melee);
                    cooldown = .88f;
                    break;
                case MonsterArchetype.Archer:
                    Shoot(0, Element.Physical);
                    cooldown = 1.75f;
                    break;
                case MonsterArchetype.Summoner:
                    director.Summon(this, MonsterArchetype.Swarmer, 3);
                    Cast(Mortar, Target, 1.65f, 1.2f, .8f, Element.Chaos, Ailment.Poison);
                    cooldown = 4f;
                    break;
                case MonsterArchetype.Hound:
                    Leap(.53f, .9f, 1.6f, 1, Element.Physical);
                    cooldown = 1.55f;
                    break;
                case MonsterArchetype.ShieldKnight:
                    Cast(MeleeSwipe, front, 1.55f, .28f, 1, Element.Physical, null, HitFlags.Melee | HitFlags.Slam);
                    recovery = .95f;
                    cooldown = 2.05f;
                    break;
                case MonsterArchetype.Wisp:
                    Blink(5);
                    Shoot(0, Element.Lightning, Ailment.Shock);
                    cooldown = 2.2f;
                    break;
                case MonsterArchetype.Bomber:
                    Cast(Detonation, Position, 3, .9f, 1, Element.Fire, Ailment.Ignite);
                    recovery = 2;
                    break;
                case MonsterArchetype.Golem:
                    Cast(Impact, Position, 3.65f, 1.05f, 1, Element.Physical, null, HitFlags.Melee | HitFlags.Slam);
                    recovery = 1.35f;
                    cooldown = 2.6f;
                    break;
                case MonsterArchetype.BeamCultist:
                    Cast(Beam, Target, .35f, .85f, .85f, Element.Lightning, Ailment.Shock, HitFlags.Spell, 1.35f);
                    recovery = 1.85f;
                    cooldown = 3.1f;
                    break;
                case MonsterArchetype.Gargoyle:
                    Leap(.95f, 2.5f, 2.35f, 1.2f, Element.Cold);
                    cooldown = 2.5f;
                    break;
                case MonsterArchetype.Revenant:
                    Cast(MeleeSwipe, front, 1.45f, .25f, 1, Element.Physical, Ailment.Bleed, HitFlags.Melee);
                    Cast(Impact, front, 1.65f, 1, .6f, Element.Chaos);
                    recovery = .95f;
                    cooldown = 1.95f;
                    break;
                case MonsterArchetype.Brute:
                    Cast(MeleeSwipe, front, 1.65f, .30f, 1, Element.Physical, null, HitFlags.Melee | HitFlags.Slam);
                    cooldown = 1.95f;
                    break;
            }
        }

        void BossAttack(float range)
        {
            int phase = Phase;
            cooldown = 2.7f;
            recovery = 1.1f;
            switch (Data.Boss)
            {
                case BossId.Malakor:
                    // Bone volleys alternate with a widening grave eruption and a rising court.
                    if (sequence % 2 == 0)
                    {
                        for (int i = -phase; i <= phase; i++) Shoot(i * 13, Element.Physical, Ailment.Bleed);
                    }
                    else
                    {
                        Cast(Impact, Target, 2 + .5f * phase, 1.15f, 1.25f, Element.Chaos, Ailment.Poison);
                        director.Summon(this, phase == 3 ? MonsterArchetype.Revenant : MonsterArchetype.Swarmer, phase + 1);
                        if (phase >= 2) director.Summon(this, MonsterArchetype.Archer, phase + 1);
                    }
                    break;
                case BossId.Vaelith:
                    if (sequence % 2 == 0)
                    {
                        if (phase >= 2) Blink(6);
                        Cast(Impact, Target, 2.4f, 1.1f, 1.25f, Element.Cold, Ailment.Freeze);
                        if (phase == 3) Cast(Impact, Position, 5, 1.4f, 1, Element.Cold, Ailment.Chill);
                    }
                    else
                    {
                        for (int i = 1 - phase; i < phase; i++)
                            Cast(Beam, Position + Quaternion.AngleAxis(20 * i, Vector3.up) * (Target - Position),
                                .42f, .95f, .7f, Element.Cold, Ailment.Chill, HitFlags.Spell, 1.25f);
                        recovery = 2.2f;
                    }
                    break;
                case BossId.Ignaroth:
                    if (range > 5 && sequence % 2 == 0) Leap(1.2f, 1.9f, 3.4f, 1.35f, Element.Fire);
                    else Cast(Impact, Position, 5.5f, 1.1f, 1.4f, Element.Fire, Ailment.Ignite, HitFlags.Slam);
                    for (int i = 1; i < phase; i++)
                        Cast(Mortar, Target + transform.right * (i == 1 ? 1 : -2), 2.5f, 1.2f + .5f * i, 1, Element.Fire, Ailment.Ignite);
                    break;
                case BossId.AstralRiftGuardian:
                    if (sequence % 2 == 0) Sweep(2 + phase);
                    else
                    {
                        Blink(5);
                        Cast(Impact, Target, 3, .95f, 1.35f, Element.Chaos, Ailment.Poison);
                    }
                    if (phase >= 2) Cast(Mortar, Target, 2.2f, 1.55f, .85f, Element.Cold, Ailment.Chill);
                    if (phase == 3) director.Summon(this, MonsterArchetype.Wisp, 2);
                    break;
            }
        }
    }
}
