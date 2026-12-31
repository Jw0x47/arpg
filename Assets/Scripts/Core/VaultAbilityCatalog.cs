using System;
using System.Collections.Generic;

namespace Ashenfall.Core
{
    public sealed class VaultAbility
    {
        public readonly SkillId Skill;
        public readonly string Name, Summary;
        public readonly SupportGemId AugmentA, AugmentB;
        public readonly string NameA, SummaryA, NameB, SummaryB;

        internal VaultAbility(SkillId skill, string name, string summary,
            SupportGemId a, string nameA, string summaryA,
            SupportGemId b, string nameB, string summaryB)
        {
            Skill = skill;
            Name = name;
            Summary = summary;
            AugmentA = a;
            NameA = nameA;
            SummaryA = summaryA;
            AugmentB = b;
            NameB = nameB;
            SummaryB = summaryB;
        }
    }

    public static class VaultAbilityCatalog
    {
        public static readonly IReadOnlyList<VaultAbility> All = Array.AsReadOnly(new VaultAbility[]
        {
            new(SkillId.LeapSlam, "Vault Leap", "Leap and slam harder from greater heights.",
                SupportGemId.GreaterArea, "Tremor", "+45% radius and heavy knockback.",
                SupportGemId.AddedFireDamage, "Magma Crater", "Ignite enemies in a burst of fire."),
            new(SkillId.FrostNova, "Frost Nova", "Freeze nearby enemies in a ring of ice.",
                SupportGemId.GreaterArea, "Deep Freeze", "+40% radius and 2.4s freeze.",
                SupportGemId.FasterAttacksCasting, "Snap Chill", "30% faster cooldown and temporary Cold Ward."),
            new(SkillId.SpectralThrow, "Piercing Javelin", "Hurl a javelin through a line of enemies.",
                SupportGemId.MultipleProjectiles, "Javelin Volley", "Throw three javelins in a fan.",
                SupportGemId.ConcentratedForce, "Impaling Spear", "+60% damage and heavy knockback."),
            new(SkillId.Fireball, "Ember Fireball", "Launch a fireball that explodes on impact.",
                SupportGemId.MultipleProjectiles, "Cinder Scatter", "Launch three fireballs.",
                SupportGemId.GreaterArea, "Concussive Blast", "+50% radius and knockback."),
            new(SkillId.ChainLightning, "Chain Lightning", "Arc lightning between enemies.",
                SupportGemId.Chain, "Arc Surge", "Lightning jumps three more times.",
                SupportGemId.FasterAttacksCasting, "Static Overload", "Faster cooldown and interrupts melee attacks."),
            new(SkillId.ArcaneBlink, "Phase Blink", "Blink where you aim and phase for 1.75s at +25% speed.",
                SupportGemId.FasterAttacksCasting, "Ghost Veil", "2.6s phasing, +40% sprint and shorter cooldown.",
                SupportGemId.AddedLightningDamage, "Storm Blink", "Shock enemies in a wider wave on arrival.")
        });

        public static VaultAbility Get(SkillId skill)
        {
            for (int i = 0; i < All.Count; i++)
                if (All[i].Skill == skill) return All[i];
            return null;
        }

        public static bool IsAbility(SkillId skill) => Get(skill) != null;
        public static bool IsAbilitySlot(SkillSlot slot) => slot is SkillSlot.Q or SkillSlot.E or SkillSlot.F;

        public static SkillId WeaponAttack(WeaponType weapon) => weapon switch
        {
            WeaponType.Bow => SkillId.PhantomArrow,
            WeaponType.Staff or WeaponType.Wand => SkillId.GlacialSpike,
            _ => SkillId.CleavingStrike
        };

        public static bool TryEquip(CharacterState hero, SkillSlot slot, SkillId skill, SupportGemId augment)
        {
            var ability = Get(skill);
            if (!IsAbilitySlot(slot) || ability == null ||
                (augment != ability.AugmentA && augment != ability.AugmentB)) return false;
            hero.SkillBar[(int)slot] = new GemLinkState { HasSkill = true, Skill = skill, Supports = { augment } };
            return true;
        }

        // Explicit reset for new heroes or migration. Keep learned legacy skills and supports.
        public static void ApplyDefaults(CharacterState hero)
        {
            var (starter, q, e, f) = hero.Class switch
            {
                Class.Vanguard => (WeaponType.Axe, SkillId.LeapSlam, SkillId.SpectralThrow, SkillId.FrostNova),
                Class.Spellweaver => (WeaponType.Staff, SkillId.Fireball, SkillId.FrostNova, SkillId.ArcaneBlink),
                Class.Shadowblade => (WeaponType.Bow, SkillId.SpectralThrow, SkillId.ArcaneBlink, SkillId.ChainLightning),
                _ => throw new ArgumentOutOfRangeException(nameof(hero.Class))
            };
            foreach (var ability in All)
            {
                if (!hero.Skills.Contains(ability.Skill)) hero.Skills.Add(ability.Skill);
                if (!hero.Supports.Contains(ability.AugmentA)) hero.Supports.Add(ability.AugmentA);
                if (!hero.Supports.Contains(ability.AugmentB)) hero.Supports.Add(ability.AugmentB);
            }
            // Starter gear is equipped by Progression after character creation.
            var main = hero.Equipment[(int)Slot.MainHand];
            var attack = WeaponAttack(ItemData.IsEmpty(main) ? starter : main.Weapon);
            hero.SkillBar[(int)SkillSlot.LMB] = new GemLinkState { HasSkill = true, Skill = attack };
            hero.SkillBar[(int)SkillSlot.RMB] = new GemLinkState();
            hero.SkillBar[(int)SkillSlot.R] = new GemLinkState();
            TryEquip(hero, SkillSlot.Q, q, Get(q).AugmentA);
            TryEquip(hero, SkillSlot.E, e, Get(e).AugmentA);
            TryEquip(hero, SkillSlot.F, f, Get(f).AugmentA);
        }
    }
}
