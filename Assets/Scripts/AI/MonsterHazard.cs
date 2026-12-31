using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.AI
{
    public enum HazardShape { Impact, Mortar, Bolt, Beam, Rotor, Detonation, Molten, MeleeSwipe }

    // The marker and collision test share the same aim, including for moving beams.
    public sealed class MonsterHazard
    {
        public MonsterActor Caster { get; }
        public HazardShape Shape { get; }
        public Vector3 Origin { get; }
        public Vector3 Aim { get; private set; }
        public float Radius { get; }
        public float Delay { get; }
        public float Age { get; private set; }
        public Element Element { get; }
        readonly Ailment? ailment;
        readonly float damage, duration;
        readonly HitFlags flags;
        readonly int meleeSequence;
        const float BoltSpeed = 26;
        LineRenderer outline, core;
        float nextHit;
        bool resolved;

        internal MonsterHazard(MonsterActor caster, HazardShape shape, Vector3 aim, float radius,
            float delay, float multiplier, Element element, Ailment? ailment, HitFlags flags, float duration)
        {
            Caster = caster;
            meleeSequence = caster.MeleeSequence;
            Origin = caster.transform.position;
            Shape = shape;
            Aim = aim;
            Radius = radius;
            Delay = delay;
            damage = caster.Power * multiplier;
            Element = element;
            this.ailment = ailment;
            this.flags = flags;
            this.duration = duration;
        }

        bool Linear => Shape == HazardShape.Beam || Shape == HazardShape.Rotor || Shape == HazardShape.Bolt;

        internal static void Ring(LineRenderer line, Vector3 center, float radius, Color color, float width)
        {
            if (line == null) return;
            line.widthMultiplier = width;
            line.startColor = line.endColor = color;
            for (int i = 0; i < line.positionCount; i++)
            {
                float a = i * (Mathf.PI * 2 / line.positionCount);
                line.SetPosition(i, center + new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)) * radius);
            }
        }

        static void Stroke(LineRenderer line, Vector3 a, Vector3 b, Color color, float width)
        {
            if (line == null) return;
            line.widthMultiplier = width;
            line.startColor = line.endColor = color;
            line.SetPosition(0, a);
            line.SetPosition(1, b);
        }

        internal void Draw(MonsterDirector director)
        {
            outline = director.Line(null, Shape.ToString(), Linear ? 2 : 40, !Linear);
            bool ring = !Linear && Shape != HazardShape.Mortar;
            core = director.Line(null, "Fuse", ring ? 32 : 2, ring);
            Render(out _, out _);
        }

        void Render(out Vector3 a, out Vector3 b)
        {
            float time = Mathf.Max(0, Age - Delay);
            float fuse = Mathf.Clamp01(Age / Delay);
            Color color = Element switch
            {
                Element.Cold => new Color(.23f, .92f, 1),
                Element.Lightning => new Color(.85f, .4f, 1),
                Element.Fire => new Color(1, .34f, .04f),
                Element.Chaos => new Color(.55f, 1, .15f),
                _ => new Color(1, .15f, .08f)
            };
            a = Origin + Vector3.up * (Shape == HazardShape.Rotor ? .9f : Caster.Height * .62f);
            b = Aim + Vector3.up * .9f;
            if (Linear)
            {
                if (Shape == HazardShape.Rotor)
                {
                    var arm = Quaternion.AngleAxis(time * 85, Vector3.up) * (b - a);
                    b = a + arm;
                    a -= arm;
                }
                if (Shape == HazardShape.Bolt && Age >= Delay)
                {
                    Vector3 end = b;
                    b = Vector3.MoveTowards(a, end, BoltSpeed * time);
                    a = Vector3.MoveTowards(a, end, Mathf.Max(0, BoltSpeed * time - 1.1f));
                }
                float width = Age < Delay ? .045f : Radius * 1.3f;
                Stroke(outline, a, b, color, width);
                Stroke(core, a, b, Color.Lerp(color, Color.white, fuse), width * .36f);
                return;
            }

            Vector3 center = Aim + Vector3.up * .085f;
            Ring(outline, center, Radius, color, Age < Delay ? .075f : .18f);
            if (Shape == HazardShape.Mortar)
            {
                Vector3 ball = Vector3.Lerp(a, center, fuse) + Vector3.up * (16 * fuse * (1 - fuse));
                Stroke(core, ball, ball + Vector3.up * .42f, color, .31f);
            }
            else Ring(core, center, Radius * Mathf.Max(.05f, fuse), Color.Lerp(color, Color.white, .45f), .045f);
        }

        internal bool Tick(MonsterDirector director, float dt)
        {
            if (Caster == null || (!Caster.IsAlive && Shape != HazardShape.Molten && !resolved)) return true;
            if (Age < Delay && (flags & HitFlags.Melee) != 0 && meleeSequence != Caster.MeleeSequence) return true;
            if (Age < Delay && Caster.IsAlive && Caster.Affected(Ailment.Freeze)) return false;
            Age += dt;
            if (!resolved && Shape == HazardShape.MeleeSwipe) Aim = Caster.TrackSwipe(Age >= Delay);
            Render(out Vector3 a, out Vector3 b);
            if (Age < Delay) return false;
            if (resolved) return Age >= Delay + .16f;

            Vector3 feet = director.Target;
            Vector3 chest = feet + Vector3.up * .9f;
            bool inRange;
            Vector3 source = Origin;
            if (Linear)
            {
                Vector3 span = b - a;
                float t = Mathf.Clamp01(Vector3.Dot(chest - a, span) / Mathf.Max(.001f, span.sqrMagnitude));
                var contact = a + t * span;
                inRange = (contact - chest).sqrMagnitude <= (Radius + .3f) * (Radius + .3f);
                if (Shape == HazardShape.Bolt && director.Obstructed(a, b)) return true;
            }
            else
            {
                var delta = feet - Aim;
                inRange = Mathf.Abs(delta.y) < 1.65f && delta.x * delta.x + delta.z * delta.z <= Radius * Radius;
                if (Shape != HazardShape.MeleeSwipe) source = Aim;
            }

            if (inRange && Age >= nextHit && !director.Obstructed(source + Vector3.up * .9f, chest))
            {
                nextHit = Age + .55f;
                var result = director.Player.TakeDamage(new CombatHitInfo
                {
                    Source = Caster.gameObject, Faction = Faction.Enemy, Damage = damage, Point = chest,
                    Direction = (feet - Origin).normalized, Element = Element, Flags = flags,
                    Knockback = (flags & HitFlags.Slam) != 0 ? 5 : 0,
                    Ailment = ailment, AilmentDuration = ailment == Ailment.Freeze ? .55f : 2
                });
                if (director.Player == null) return true;
                if (Caster != null) Caster.Drain(result.DamageDealt);
                if (Shape == HazardShape.Bolt) return true;
            }
            if (Shape == HazardShape.Bolt) return Age >= Delay + Vector3.Distance(Origin, Aim) / BoltSpeed + .08f;
            if (duration > 0) return Age >= Delay + duration;
            resolved = true;
            if (Shape == HazardShape.Detonation && Caster != null) Caster.Detonate();
            return false;
        }

        internal void Release()
        {
            if (outline != null) MonsterDirector.Dispose(outline.gameObject);
            if (core != null) MonsterDirector.Dispose(core.gameObject);
        }
    }
}
