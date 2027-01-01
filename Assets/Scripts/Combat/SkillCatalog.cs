using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Combat
{
    // Snapshot per cast, shared by its echoes, missiles and delayed impacts.
    public struct SkillSpec
    {
        public SkillId Skill;
        public HitFlags Flags;
        public Element Element;
        public Ailment? Status;
        public float Damage, Radius, Cooldown, Cost, Knockback, Leech;
        public float Fire, Cold, Lightning, Chaos;
        public float FreezeDuration;
        public bool SnapChill, Interrupt, GhostVeil;
        public int Projectiles, Chains, Pierce, Fork, Repeats, Summons;
        public bool IsSpell => (Flags & HitFlags.Spell) != 0;
        public bool IsSlam => (Flags & HitFlags.Slam) != 0;

        public SkillSpec(SkillId id, float scale, float radius, float cooldown, float cost,
            HitFlags flags, Element element = Element.Physical, Ailment? status = null, float force = 1) : this()
        {
            Skill = id;
            Damage = scale;
            Radius = radius;
            Cooldown = cooldown;
            Cost = cost;
            Flags = flags;
            Element = element;
            Status = status;
            Knockback = force;
            FreezeDuration = .85f;
            Projectiles = Summons = 1;
        }
    }

    public static class SkillCatalog
    {
        const HitFlags Blade = HitFlags.Melee, Slam = Blade | HitFlags.Slam,
            Missile = HitFlags.Projectile, Spell = HitFlags.Spell, Bolt = Spell | Missile;

        public static SkillSpec Base(SkillId id) => id switch
        {
            SkillId.CleavingStrike => new(id, 1.45f, 3.7f, .46f, 0, Blade),
            SkillId.SeismicSlam => new(id, 3, 4, 1.3f, 8, Slam, force: 6),
            SkillId.WhirlwindCyclone => new(id, .76f, 3.4f, .21f, 1, Blade),
            SkillId.ShieldBash => new(id, 2.1f, 3.5f, 1, 4, Blade, force: 10),
            SkillId.LaceratingThrust => new(id, 1.9f, 5, .49f, 2, Blade, status: Ailment.Bleed),
            SkillId.PhantomArrow => new(id, 1.6f, .19f, .4f, 0, Missile),
            SkillId.RainOfArrows => new(id, 2.6f, 4, 1.25f, 9, Missile, status: Ailment.Bleed),
            SkillId.SpectralThrow => new(id, 1.35f, .4f, .65f, 3, Missile) { Pierce = 3 },
            SkillId.VenomTrap => new(id, 2, 3.5f, 1, 5, Missile, Element.Chaos, Ailment.Poison),
            SkillId.Fireball => new(id, 1.3f, 2, .65f, 2, Bolt, Element.Fire, Ailment.Ignite),
            SkillId.ChainLightning => new(id, 1.65f, .32f, .62f, 5, Bolt, Element.Lightning, Ailment.Shock) { Chains = 3 },
            SkillId.GlacialSpike => new(id, 2, 1.45f, .84f, 6, Bolt, Element.Cold, Ailment.Chill),
            SkillId.FrostNova => new(id, 1.55f, 5.4f, 4.2f, 10, Spell, Element.Cold, Ailment.Freeze),
            SkillId.IncinerateBeam => new(id, .67f, .38f, .14f, 1, Bolt, Element.Fire, Ailment.Ignite) { Pierce = 4 },
            SkillId.RaiseBoneSentinel => new(id, 1, 14, 4, 12, Spell),
            SkillId.LeapSlam => new(id, 2.25f, 4.2f, 3, 8, Slam, force: 7),
            SkillId.ArcaneBlink => new(id, 1.8f, 3.1f, 1.55f, 6, Spell, Element.Lightning),
            SkillId.WhirlingBlades => new(id, 2.2f, 2.6f, 1.25f, 5, Blade, status: Ailment.Bleed),
            _ => throw new System.ArgumentOutOfRangeException(nameof(id))
        };

        public static SkillSpec Resolve(GemLinkState link, CharacterState hero, StatBlock stats)
        {
            var s = Base(link.Skill);
            float area = stats.AreaPercent;
            float speed = s.IsSpell ? stats.CastSpeedPercent : stats.AttackSpeedPercent;
            float bonus = stats.DamagePercent + (s.IsSpell ? stats.SpellDamagePercent :
                (s.Flags & Blade) != 0 ? stats.MeleePhysicalPercent : 0);
            s.Damage *= Mathf.Max(1, stats.Damage) * Mathf.Max(.1f, 1 + bonus * .01f);
            s.Fire = stats.FireDamage;
            s.Cold = stats.ColdDamage;
            s.Lightning = stats.LightningDamage;
            s.Chaos = stats.ChaosDamage;
            s.Leech = stats.LifeLeech;

            if (hero.HasPower(LegendaryPower.ExtraProjectile)) s.Projectiles++;
            if (hero.HasPower(LegendaryPower.ExtraChain)) s.Chains++;
            if (hero.HasPower(LegendaryPower.ExtraBoneSentinel)) s.Summons++;
            if (hero.HasPower(LegendaryPower.EchoOnCast)) s.Repeats++;
            if (s.IsSlam && hero.HasPower(LegendaryPower.AreaOnSlam)) area += 50;
            foreach (var support in link.Supports)
            {
                switch (support)
                {
                    case SupportGemId.MultipleProjectiles:
                        s.Projectiles += 2;
                        if (VaultAbilityCatalog.IsAbility(s.Skill)) s.Damage *= .72f;
                        break;
                    case SupportGemId.Chain: s.Chains += s.Skill == SkillId.ChainLightning ? 3 : 2; break;
                    case SupportGemId.Pierce: s.Pierce += 3; break;
                    case SupportGemId.Fork: s.Fork = 1; break;
                    case SupportGemId.GreaterArea:
                        if (s.Skill == SkillId.LeapSlam) { s.Radius *= 1.45f; s.Knockback = 13; }
                        else if (s.Skill == SkillId.Fireball) { s.Radius *= 1.5f; s.Knockback = 8; }
                        else if (s.Skill == SkillId.FrostNova) { s.Radius *= 1.35f; s.FreezeDuration = 1.45f; }
                        else area += 40;
                        break;
                    case SupportGemId.ConcentratedForce:
                        if (s.Skill == SkillId.SpectralThrow) s.Knockback = 15;
                        else area -= 25;
                        s.Damage *= 1.6f;
                        break;
                    case SupportGemId.FasterAttacksCasting:
                        s.SnapChill = s.Skill == SkillId.FrostNova;
                        s.Interrupt = s.Skill == SkillId.ChainLightning;
                        s.GhostVeil = s.Skill == SkillId.ArcaneBlink;
                        if (s.SnapChill || s.Interrupt || s.GhostVeil) s.Cooldown *= .7f;
                        else speed += 40;
                        break;
                    case SupportGemId.AddedFireDamage when s.Skill == SkillId.LeapSlam:
                        s.Element = Element.Fire;
                        s.Status = Ailment.Ignite;
                        break;
                    case SupportGemId.AddedLightningDamage when s.Skill == SkillId.ArcaneBlink:
                        s.Radius *= 1.5f;
                        s.Status = Ailment.Shock;
                        break;
                    case SupportGemId.SpellEchoMultistrike: s.Repeats++; break;
                    case SupportGemId.LifeLeech: s.Leech += 12; break;
                }
            }
            if (link.Supports.Contains(SupportGemId.AddedFireDamage)) s.Fire += s.Damage * .35f;
            if (link.Supports.Contains(SupportGemId.AddedColdDamage)) s.Cold += s.Damage * .35f;
            if (link.Supports.Contains(SupportGemId.AddedLightningDamage)) s.Lightning += s.Damage * .35f;
            s.Radius *= Mathf.Max(.4f, 1 + area * .01f);
            s.Cooldown /= Mathf.Max(.25f, 1 + (speed + stats.CooldownRecoveryPercent) * .01f);
            return s;
        }
    }
}
