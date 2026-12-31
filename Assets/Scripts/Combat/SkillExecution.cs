using System;
using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Combat
{
    public sealed partial class CombatEngine
    {
        sealed class Missile
        {
            public SkillSpec Spec;
            public Vector3 Point, Velocity;
            public float Range = 45;
            public Transform Model;
            public readonly HashSet<IDamageable> Seen = new();
        }

        sealed class Field
        {
            public SkillSpec Spec;
            public Vector3 Point;
            public Transform Model;
            public float Life, Timer;
        }

        readonly List<Missile> shots = new();
        readonly List<Field> fields = new();
        readonly List<(float delay, bool travel, Action action)> pending = new();
        CombatVisuals visuals;
        CombatVisuals Visuals => visuals ??= new CombatVisuals();
        float travelTime, travelDuration, travelLength;
        Vector3 heading;
        float launchY;
        bool plunging;
        SkillSpec? travelSkill;
        readonly HashSet<IDamageable> passed = new();

        public int ProjectileCount => shots.Count;
        public int SentinelCount { get; private set; }
        public bool Traveling => travelTime > 0;
        public bool Dashing => Traveling && !travelSkill.HasValue;
        public WeaponType MainHand
        {
            get
            {
                var item = Hero.Equipment[(int)Slot.MainHand];
                return ItemData.IsEmpty(item) ? WeaponType.None : item.Weapon;
            }
        }

        void SyncWeapon()
        {
            var link = Hero.SkillBar[(int)SkillSlot.LMB];
            link.HasSkill = true;
            link.Skill = VaultAbilityCatalog.WeaponAttack(MainHand);
            link.Supports.Clear();
        }

        public SkillSpec Preview(SkillSlot slot)
        {
            if (slot == SkillSlot.LMB) SyncWeapon();
            var s = SkillCatalog.Resolve(Hero.SkillBar[(int)slot], Hero, Stats);
            if (slot != SkillSlot.LMB) return s;
            s.Cost = 0;
            if (MainHand is WeaponType.Warhammer or WeaponType.Greatsword)
            {
                s.Radius *= 1.25f;
                s.Knockback = 10;
            }
            if (s.Skill == SkillId.GlacialSpike) s.Cooldown *= .55f;
            return s;
        }

        public void ClearEffects()
        {
            pending.Clear();
            foreach (var shot in shots) CombatVisuals.Remove(shot.Model);
            shots.Clear();
            foreach (var field in fields) CombatVisuals.Remove(field.Model);
            fields.Clear();
            passed.Clear();
            travelTime = SentinelCount = 0;
            visuals?.Clear();
        }

        public bool TryPowerShot(Vector3 origin, Vector3 direction, float draw) =>
            MainHand == WeaponType.Bow && draw > 0 && TryCast(SkillSlot.LMB, origin, direction, Mathf.Clamp01(draw));

        public bool TryCast(SkillSlot slot, Vector3 origin, Vector3 direction) => TryCast(slot, origin, direction, 0);

        bool TryCast(SkillSlot slot, Vector3 origin, Vector3 direction, float bowDraw)
        {
            int i = (int)slot;
            if (slot != SkillSlot.LMB && (!VaultAbilityCatalog.IsAbilitySlot(slot) || !Hero.SkillBar[i].HasSkill))
                return false;
            if (!IsAlive || Paused || Frozen || Blocking || Traveling || cooldown[i] > 0 ||
                direction.sqrMagnitude < .001f) return false;
            var s = Preview(slot);
            if (bowDraw > 0)
            {
                s.Pierce += 3;
                s.Damage *= 1 + bowDraw * 1.5f;
            }
            bool blood = Hero.Keystones.Contains(KeystoneId.BloodPact);
            if (blood ? Life <= s.Cost : Mana < s.Cost) return false;
            if (blood) Hero.Life -= s.Cost;
            else Hero.Mana -= s.Cost;
            if (s.Element is Element.Fire or Element.Cold or Element.Lightning)
            {
                if (previous.HasValue && Hero.Keystones.Contains(KeystoneId.ElementalEquilibrium))
                    s.Damage *= previous == s.Element ? .8f : 1.4f;
                previous = s.Element;
            }

            cooldown[i] = period[i] = s.Cooldown;
            direction.Normalize();
            Cast(slot, s, origin, direction);
            for (int n = 1; n <= s.Repeats; n++)
            {
                Vector3 offset = origin - transform.position;
                bool travel = s.Skill >= SkillId.LeapSlam;
                pending.Add((n * (travel ? .55f : .18f), travel,
                    () => Cast(slot, s, transform.position + offset, direction)));
            }
            return true;
        }

        void Cast(SkillSlot slot, SkillSpec s, Vector3 origin, Vector3 direction)
        {
            Bus.Publish(new SkillCastEvent
            {
                Slot = slot, Skill = s.Skill, Origin = origin, Direction = direction, Caster = gameObject
            });
            var chest = transform.position + Vector3.up;
            var flat = Horizontal(direction);
            switch (s.Skill)
            {
                case SkillId.CleavingStrike:
                case SkillId.LaceratingThrust:
                case SkillId.ShieldBash:
                    Burst(s, chest, direction, s.Skill == SkillId.CleavingStrike ? 0f :
                        s.Skill == SkillId.ShieldBash ? .57f : .89f);
                    break;
                case SkillId.SeismicSlam:
                    Impact(s, chest, flat);
                    break;
                case SkillId.WhirlwindCyclone:
                case SkillId.FrostNova:
                    if (s.SnapChill)
                    {
                        // Refresh only the temporary layer and consume it before equipment ward.
                        Hero.Ward -= coldWard;
                        coldWard = MaxLife * .15f;
                        Hero.Ward += coldWard;
                        coldWardTime = 3;
                    }
                    Burst(s, chest);
                    break;
                case SkillId.LeapSlam:
                case SkillId.ArcaneBlink:
                case SkillId.WhirlingBlades:
                    if (!Traveling)
                    {
                        bool blink = s.Skill == SkillId.ArcaneBlink;
                        // A steep downward aim shortens the leap for near-vertical plunges.
                        Vector3 aimDirection = blink ? direction : flat;
                        if (s.IsSlam && direction.y < 0) aimDirection = Vector3.ProjectOnPlane(direction, Vector3.up);
                        StartTravel(aimDirection, blink ? .075f : s.IsSlam ? .46f : .26f, blink ? 8 : 6, s);
                        if (blink)
                        {
                            blinkTime = s.GhostVeil ? 2.6f : 1.75f;
                            blinkSpeed = s.GhostVeil ? 40 : 25;
                        }
                    }
                    break;
                case SkillId.RaiseBoneSentinel:
                    for (int i = 0; i < s.Summons; i++)
                    {
                        if (SentinelCount >= s.Summons * (1 + s.Repeats))
                        {
                            int index = fields.FindIndex(f => f.Spec.Skill == SkillId.RaiseBoneSentinel);
                            if (index >= 0) RemoveField(index);
                        }
                        AddField(s, chest + transform.right * (SentinelCount % 2 == 0 ? 1 : -1), 22);
                    }
                    break;
                case SkillId.RainOfArrows:
                case SkillId.VenomTrap:
                    var aim = AimPoint(origin, direction, 14);
                    var floor = AimPoint(aim + Vector3.up * .2f, Vector3.down, 8);
                    if (floor.y >= chest.y - 5) aim = floor;
                    else aim.y = transform.position.y;
                    for (int i = 0; i < s.Projectiles; i++)
                    {
                        var p = aim + Vector3.Cross(Vector3.up, flat) * Spread(i, s.Projectiles) * 2;
                        AddField(s, p + Vector3.up * .18f, s.Skill == SkillId.VenomTrap ? 10 : .42f);
                    }
                    break;
                default:
                    for (int i = 0; i < s.Projectiles; i++)
                        Fire(s, origin, Quaternion.AngleAxis(Spread(i, s.Projectiles) * 10, Vector3.up) * direction);
                    break;
            }
        }

        static float Spread(int i, int count) => i - (count - 1) * .5f;

        Vector3 AimPoint(Vector3 from, Vector3 direction, float range)
        {
            foreach (var h in Physics.RaycastAll(from, direction, range, -1, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(transform)) range = Mathf.Min(range, h.distance - .06f);
            return from + direction * range;
        }

        Vector3 Horizontal(Vector3 v)
        {
            v.y = 0;
            return v.sqrMagnitude < .001f ? transform.forward : v.normalized;
        }

        public bool TryDash(Vector3 direction)
        {
            if (!IsAlive || Paused || Frozen || Traveling || DashCooldown > 0) return false;
            SetBlocking(false);
            DashCooldown = (Hero.Keystones.Contains(KeystoneId.TempestStep) ? .55f : 1.1f) /
                Mathf.Max(.25f, 1 + Stats.CooldownRecoveryPercent * .01f);
            Vector3 aim = direction.sqrMagnitude < .001f ? transform.forward : direction.normalized;
            StartTravel(aim, .17f, 4.6f, null);
            if (Has(LegendaryPower.PhasingOnDash)) phase = 2;
            Dashed?.Invoke(heading);
            return true;
        }

        void StartTravel(Vector3 direction, float duration, float length, SkillSpec? skill)
        {
            passed.Clear();
            heading = direction;
            launchY = transform.position.y;
            plunging = false;
            travelTime = travelDuration = duration;
            travelLength = length;
            travelSkill = skill;
            immunity = duration + .06f;
        }

        void MoveStep(float dt)
        {
            if (plunging)
            {
                Descend(dt);
                return;
            }
            float remaining = travelTime;
            float start = 1 - remaining / travelDuration;
            travelTime = Mathf.Max(0, travelTime - dt);
            float end = 1 - travelTime / travelDuration;
            Vector3 delta = heading * ((end - start) * travelLength);
            if (travelSkill?.Skill == SkillId.LeapSlam)
                delta.y = 6 * (end * (1 - end) - start * (1 - start));
            // SmoothStep clamps level and downward aim to zero lift.
            if (!travelSkill.HasValue)
                delta.y += Mathf.SmoothStep(0, .85f, heading.y) * (end - start);
            bool trail = !travelSkill.HasValue && Has(LegendaryPower.FireTrailOnDash);
            for (int i = Mathf.FloorToInt(start * 5); trail && i < Mathf.FloorToInt(end * 5); i++)
                AddField(Proc(SkillId.Fireball, Element.Fire, .65f, 1.3f, Ailment.Ignite),
                    transform.position + Vector3.up * .15f + heading * ((i / 5f - start) * travelLength), 2);
            MoveBy?.Invoke(delta);
            Vector3 p = transform.position + Vector3.up;
            if (!travelSkill.HasValue) return;
            var s = travelSkill.Value;
            if (s.Skill == SkillId.WhirlingBlades)
            {
                foreach (var t in Nearby(p, s.Radius))
                    if (passed.Add(t)) Strike(s, t, heading);
            }
            else if (!Traveling && s.Skill == SkillId.LeapSlam)
            {
                // Probe after collision-resolved travel, so hitting a wall cannot select
                // a floor on the far side. Keep the motor suspended until touchdown.
                float depth = float.PositiveInfinity;
                foreach (var hit in Physics.RaycastAll(transform.position + Vector3.up * .2f,
                    Vector3.down, 32, -1, QueryTriggerInteraction.Ignore))
                {
                    if (hit.collider.transform.IsChildOf(transform) || hit.collider.GetComponentInParent<IDamageable>() != null) continue;
                    depth = Mathf.Min(depth, hit.distance - .2f);
                }
                if (depth > .06f && float.IsFinite(depth))
                {
                    plunging = true;
                    travelTime = depth / PlungeSpeed;
                    if (dt > remaining) Descend(dt - remaining);
                }
                else LandSlam();
            }
            else if (!Traveling) Impact(s, p, heading);
        }

        const float PlungeSpeed = 42;

        void Descend(float dt)
        {
            float fall = Mathf.Min(dt, travelTime) * PlungeSpeed;
            float before = transform.position.y;
            travelTime = Mathf.Max(0, travelTime - dt);
            MoveBy?.Invoke(Vector3.down * fall);
            if (!Traveling || before - transform.position.y < fall - .01f) LandSlam();
        }

        void LandSlam()
        {
            plunging = false;
            travelTime = 0;
            var slam = ScalePlunge(travelSkill.Value, launchY - transform.position.y);
            Impact(slam, transform.position + Vector3.up, Horizontal(heading));
        }

        public static SkillSpec ScalePlunge(SkillSpec slam, float drop)
        {
            float fraction = Mathf.Clamp01(drop / 13f);
            float multiplier = 1 + .75f * fraction;
            slam.Damage *= multiplier;
            slam.Fire *= multiplier;
            slam.Cold *= multiplier;
            slam.Lightning *= multiplier;
            slam.Chaos *= multiplier;
            slam.Radius *= 1 + .45f * fraction;
            return slam;
        }

        void Impact(SkillSpec s, Vector3 p, Vector3 direction)
        {
            Burst(s, p);
            if (s.IsSlam && Has(LegendaryPower.MagmaWaveOnSlam))
            {
                var wave = Proc(SkillId.Fireball, Element.Fire, 1.5f, 1.8f, Ailment.Ignite);
                wave.Pierce = 20;
                Fire(wave, p, direction);
            }
        }

        void Fire(SkillSpec s, Vector3 origin, Vector3 direction, IDamageable ignore = null)
        {
            float speed = s.Skill switch
            {
                SkillId.Fireball => 17,
                SkillId.SpectralThrow => 19,
                SkillId.ChainLightning or SkillId.IncinerateBeam => 120,
                _ => 32
            };
            var shot = new Missile
            {
                Spec = s, Point = origin, Velocity = direction * speed,
                Model = Visuals.Projectile(s.Skill, origin, direction, s.Element)
            };
            if (ignore != null) shot.Seen.Add(ignore);
            if (s.Skill is SkillId.ChainLightning or SkillId.IncinerateBeam)
            {
                shot.Range = s.Skill == SkillId.ChainLightning ? 28 : 18;
                Fly(shot, 1);
                CombatVisuals.Remove(shot.Model);
            }
            else shots.Add(shot);
        }

        void Split(SkillSpec s, Vector3 point, Vector3 direction, IDamageable target, bool legendary)
        {
            s.Fork = 0;
            s.Damage *= .66f;
            if (legendary)
            {
                s.Skill = SkillId.PhantomArrow;
                s.Flags |= HitFlags.LegendaryProc;
                s.Radius = .2f;
            }
            for (int sign = -1; sign <= 1; sign += 2)
                Fire(s, point, Quaternion.AngleAxis(sign * 25, Vector3.up) * direction, target);
        }

        bool Fly(Missile m, float dt)
        {
            var s = m.Spec;
            bool explosive = s.Skill is SkillId.Fireball or SkillId.GlacialSpike;
            float radius = explosive ? .13f * s.Radius : s.Radius;
            float length = Mathf.Min(m.Range, m.Velocity.magnitude * dt);
            var direction = m.Velocity.normalized;
            Vector3 end = m.Point + direction * length;
            var hits = Physics.SphereCastAll(m.Point, radius, direction, length, -1, QueryTriggerInteraction.Collide);
            Array.Sort(hits, (a,b) => a.distance.CompareTo(b.distance));
            bool stopped = false;
            foreach (var h in hits)
            {
                if (!h.collider) continue;
                var target = h.collider.GetComponentInParent<IDamageable>();
                if (target == null ? h.collider.isTrigger : !Valid(target) || !m.Seen.Add(target)) continue;
                var p = m.Point + direction * h.distance;
                if (target != null)
                {
                    Strike(s, target, direction);
                    if (s.Fork > 0) Split(s, p, direction, target, false);
                    if (s.Chains > 0) Chain(s, p, m.Seen, s.Chains);
                }
                if (explosive && (s.Flags & HitFlags.LegendaryProc) == 0) Burst(s, p, except: target);
                if (target != null && m.Spec.Pierce-- > 0) continue;
                end = p;
                stopped = true;
                break;
            }
            if (s.Skill is SkillId.IncinerateBeam or SkillId.ChainLightning) Visuals.Trace(m.Point, end, s.Element);
            m.Range -= length;
            m.Model.position = m.Point = end;
            if (s.Skill == SkillId.SpectralThrow) m.Model.Rotate(0, 0, dt * 360);
            return stopped || m.Range <= 0;
        }

        void AddField(SkillSpec spec, Vector3 point, float lifetime)
        {
            bool sentinel = spec.Skill == SkillId.RaiseBoneSentinel;
            if (sentinel) SentinelCount++;
            fields.Add(new Field
            {
                Spec = spec, Point = point, Model = Visuals.FieldModel(spec, point), Life = lifetime,
                Timer = spec.Skill == SkillId.RainOfArrows ? .35f : .15f
            });
        }

        void RemoveField(int i)
        {
            if (fields[i].Spec.Skill == SkillId.RaiseBoneSentinel) SentinelCount--;
            CombatVisuals.Remove(fields[i].Model);
            fields.RemoveAt(i);
        }

        bool TickField(Field f, float dt)
        {
            var s = f.Spec;
            f.Timer -= dt;
            f.Life -= dt;
            if (s.Skill == SkillId.RaiseBoneSentinel)
            {
                Vector3 anchor = transform.position + Vector3.up * 1.4f +
                    transform.right * (fields.IndexOf(f) % 2 == 0 ? 1.25f : -1.25f);
                f.Model.position = f.Point = Vector3.MoveTowards(f.Point, anchor, 7 * dt);
                if (f.Timer <= 0)
                {
                    f.Timer = .25f;
                    var t = Nearest(f.Point, s.Radius);
                    if (t != null)
                    {
                        var destination = Center(t);
                        f.Model.LookAt(destination);
                        Visuals.Trace(f.Point, destination, Element.Cold);
                        Strike(s, t, (destination - f.Point).normalized);
                        f.Timer = .8f;
                    }
                }
            }
            else
            {
                if (s.Skill == SkillId.RainOfArrows) f.Model.position = f.Point + Vector3.up * (f.Timer * 21);
                if (f.Timer <= 0)
                {
                    f.Timer = .35f;
                    if (s.Skill != SkillId.VenomTrap || Nearest(f.Point, s.Radius * .72f) != null)
                    {
                        Burst(s, f.Point);
                        if (s.Skill != SkillId.Fireball) return true;
                    }
                }
            }
            return f.Life <= 0;
        }

        void AdvanceSkills(float dt)
        {
            if (Traveling) MoveStep(dt);
            for (int i = pending.Count - 1; i >= 0; i--)
            {
                var (delay, travel, action) = pending[i];
                // A long plunge can outlast the normal echo delay.
                if (delay > dt || (travel && Traveling)) pending[i] = (delay - dt, travel, action);
                else { pending.RemoveAt(i); action(); }
            }
            for (int i = fields.Count - 1; i >= 0; i--)
                if (TickField(fields[i], dt)) RemoveField(i);
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var shot = shots[i];
                if (!Fly(shot, dt)) continue;
                CombatVisuals.Remove(shot.Model);
                shots.RemoveAt(i);
            }
        }
    }
}
