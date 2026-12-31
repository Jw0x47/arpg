using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;
using static Ashenfall.Core.LegendaryPower;

namespace Ashenfall.Combat
{
    public interface IMeleeInterruptible
    {
        void InterruptMelee();
    }

    public sealed partial class CombatEngine
    {
        static bool Valid(IDamageable t) => t != null && (t is not Object obj || obj) && t.IsAlive && t.Faction != Faction.Player;

        static Vector3 Center(IDamageable target)
        {
            var c = target.Transform.GetComponent<Collider>();
            return c ? c.bounds.center : target.Transform.position + Vector3.up;
        }

        // Character colliders may be triggers. Only solid world geometry occludes attacks.
        bool Clear(Vector3 from, Vector3 to)
        {
            var ray = to - from;
            foreach (var h in Physics.RaycastAll(from, ray, ray.magnitude, -1, QueryTriggerInteraction.Ignore))
                if (h.collider && h.collider.GetComponentInParent<IDamageable>() == null) return false;
            return true;
        }

        IEnumerable<IDamageable> Nearby(Vector3 from, float radius)
        {
            var seen = new HashSet<IDamageable>();
            foreach (var c in Physics.OverlapSphere(from, radius, -1, QueryTriggerInteraction.Collide))
            {
                if (!c) continue;
                var target = c.GetComponentInParent<IDamageable>();
                if (Valid(target) && seen.Add(target) && Clear(from, Center(target))) yield return target;
            }
        }

        IDamageable Nearest(Vector3 from, float radius, HashSet<IDamageable> skip = null)
        {
            IDamageable best = null;
            float distance = float.PositiveInfinity;
            foreach (var t in Nearby(from, radius))
            {
                if (skip != null && skip.Contains(t)) continue;
                float d = (Center(t) - from).sqrMagnitude;
                if (d < distance) { best = t; distance = d; }
            }
            return best;
        }

        void Burst(SkillSpec s, Vector3 from, Vector3 direction = default, float arc = -1,
            IDamageable except = null)
        {
            foreach (var target in Nearby(from, s.Radius))
            {
                if (target == except) continue;
                var delta = Center(target) - from;
                if (arc > -1 && delta.sqrMagnitude > 1.3f && Vector3.Dot(direction, delta.normalized) < arc) continue;
                Strike(s, target, delta.normalized);
            }
        }

        int procDepth;

        // Kill events can be dispatched synchronously inside the receiver's TakeDamage.
        HitResult Deliver(IDamageable target, CombatHitInfo hit)
        {
            bool secondary = !(new LegendaryContext { Hit = hit }).CanTrigger;
            if (secondary) procDepth++;
            HitResult result;
            try { result = target.TakeDamage(hit); }
            finally { if (secondary) procDepth--; }
            Bus.Publish(new HitEvent { Hit = hit, Target = target, Result = result });
            return result;
        }

        void Strike(SkillSpec s, IDamageable target, Vector3 direction)
        {
            if (!Valid(target)) return;
            var stats = Stats;
            var point = Center(target);
            bool proc = (s.Flags & (HitFlags.LegendaryProc | HitFlags.Reflected)) != 0;
            bool crit = !proc && rng.Chance(stats.CritChance * .01f);
            float factor = crit ? stats.CritMultiplier : 1;
            var hit = new CombatHitInfo
            {
                Point = point, Source = gameObject, Faction = Faction.Player, Direction = direction,
                Damage = s.Damage * factor, Knockback = s.Knockback, Skill = s.Skill,
                Element = s.Element, Flags = s.Flags | (crit ? HitFlags.Critical : 0),
                Ailment = s.Status, AilmentDuration = s.Status == Ailment.Freeze ? s.FreezeDuration : 3
            };
            var result = Deliver(target, hit);
            if (proc || result.Evaded || result.Parried) return;

            if (s.Interrupt && target is IMeleeInterruptible guard) guard.InterruptMelee();

            // Keep distinct resistance rolls for added elements. Additional components
            // never roll another crit, knock back, or trigger the item a second time.
            float total = result.DamageDealt;
            void Extra(Element element, float damage, Ailment ailment)
            {
                if (damage <= 0 || !Valid(target)) return;
                var part = hit;
                part.Element = element;
                part.Flags |= HitFlags.LegendaryProc;
                part.Knockback = 0;
                part.Damage = damage * factor;
                part.Ailment = ailment;
                total += Deliver(target, part).DamageDealt;
            }
            Extra(Element.Fire, s.Fire, Ailment.Ignite);
            Extra(Element.Cold, s.Cold, Ailment.Chill);
            Extra(Element.Lightning, s.Lightning, Ailment.Shock);
            Extra(Element.Chaos, s.Chaos, Ailment.Poison);
            if (total <= 0) return;
            if (IsAlive)
            {
                Heal(total * s.Leech * .01f);
                if (Has(WardOnHit)) Hero.Ward = Mathf.Min(stats.MaxWard, Ward + 5);
            }
            if (Has(IgniteOnHit)) ApplyStatus(target, hit, Ailment.Ignite);
            if (Has(BleedOnMelee) && (s.Flags & HitFlags.Melee) != 0) ApplyStatus(target, hit, Ailment.Bleed);
            if (crit)
            {
                if (Has(PoisonOnCrit)) ApplyStatus(target, hit, Ailment.Poison);
                if (Has(FreezeOnCrit)) ApplyStatus(target, hit, Ailment.Freeze);
                if (Has(FlaskOnCrit)) Refill(1);
                if (Has(ChainLightningOnCrit))
                {
                    var lightning = Proc(SkillId.ChainLightning, Element.Lightning, 1, 8, Ailment.Shock);
                    Chain(lightning, point, new HashSet<IDamageable>(), 3);
                }
                if (Has(SplitArrowsOnCrit) && s.Skill is SkillId.PhantomArrow or SkillId.RainOfArrows)
                    Split(s, point, direction, target, true);
            }
        }

        void ApplyStatus(IDamageable target, CombatHitInfo hit, Ailment ailment)
        {
            if (!Valid(target) || hit.Ailment == ailment) return;
            hit.Source = gameObject;
            hit.Faction = Faction.Player;
            hit.Point = Center(target);
            hit.Knockback = hit.Damage = 0;
            hit.Flags = HitFlags.LegendaryProc;
            hit.Ailment = ailment;
            hit.AilmentDuration = ailment == Ailment.Freeze ? 1 : 3;
            target.TakeDamage(hit);
        }

        SkillSpec Proc(SkillId id, Element element, float scale, float radius, Ailment status)
            => new SkillSpec(id, Stats.Damage * scale, radius, 0, 0, HitFlags.LegendaryProc, element, status);

        void React(CombatHitInfo hit, HitResult result)
        {
            if (!(new LegendaryContext { Hit = hit }).CanTrigger) return;
            if (result.Parried && Has(FrostNovaOnParry))
                Burst(Proc(SkillId.FrostNova, Element.Cold, 2, 6, Ailment.Freeze), transform.position + Vector3.up);
            if (!hit.Source) return;
            var attacker = hit.Source.GetComponentInParent<IDamageable>();
            if (result.Parried && Valid(attacker))
            {
                if (attacker is IMeleeInterruptible guard) guard.InterruptMelee();
                hit.Ailment = null;
                ApplyStatus(attacker, hit, Ailment.Chill);
            }
            if (result.Blocked && Has(ShockOnBlock)) ApplyStatus(attacker, hit, Ailment.Shock);
            if (Has(Thorns) && Valid(attacker))
            {
                hit.Flags = HitFlags.Reflected | HitFlags.LegendaryProc;
                hit.Element = Element.Physical;
                hit.Damage = hit.Damage * .4f + Stats.Damage * .5f;
                hit.Direction = -hit.Direction;
                hit.Source = gameObject;
                hit.Point = Center(attacker);
                hit.Faction = Faction.Player;
                hit.Ailment = null;
                Deliver(attacker, hit);
            }
        }

        void OnKill(MonsterKilledEvent e)
        {
            if (!IsAlive || e.Killer != gameObject) return;
            if (procDepth > 0) return;
            if (Has(LeechOnKill)) Heal(MaxLife * .1f);
            if (Has(ManaOnKill)) RecoverMana(baseline.MaxMana * .15f);
            if (Has(CorpseExplosionOnKill))
                Burst(Proc(SkillId.Fireball, Element.Fire, 2, 4, Ailment.Ignite), e.Position + Vector3.up * .6f);
        }

        void Chain(SkillSpec s, Vector3 point, HashSet<IDamageable> seen, int count)
        {
            while (count-- > 0)
            {
                var next = Nearest(point, 8, seen);
                if (next == null) break;
                seen.Add(next);
                Vector3 end = Center(next);
                Visuals.Trace(point, end, s.Element);
                s.Damage *= .86f;
                Strike(s, next, (end - point).normalized);
                point = end;
            }
        }
    }
}
