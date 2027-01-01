using System;
using Ashenfall.Core;
using Ashenfall.Items;
using UnityEngine;

namespace Ashenfall.Progression
{
    public static class ProgressionService
    {
        public static CharacterState Create(string name, bool hardcore = false) =>
            CreateInternal(CharacterState.Create(name, hardcore));

        public static CharacterState Create(Class heroClass, string name, bool hardcore = false) =>
            CreateInternal(CharacterState.Create(heroClass, name, hardcore));

        static CharacterState CreateInternal(CharacterState hero)
        {
            ItemGenerator.EquipStarter(hero);
            hero.Waypoints.Add(ActId.Sanctuary);
            hero.Gold = 100;
            for (int i = 0; i < hero.Currency.Length; i++) hero.Currency[i] = 1;
            for (int i = 0; i < hero.FlaskCharges.Length; i++) hero.FlaskCharges[i] = 3;
            var stats = ResolveStats(hero);
            hero.Life = stats.MaxLife;
            hero.Mana = stats.MaxMana;
            hero.Ward = stats.MaxWard;
            return hero;
        }

        public static StatBlock ResolveStats(CharacterState hero, StatBlock temporary = default)
        {
            var raw = hero.BaseStats;
            // Pre-v3 saves serialize the old zero baseline. Preserve all additive bonuses.
            if (raw.LifeRegen == 0) raw.LifeRegen = StatBlock.Baseline.LifeRegen;
            raw += ItemCatalog.EquipmentStats(hero) + temporary;
            raw += new StatBlock { Strength = 6, Dexterity = 6, Intelligence = 6, Armor = 20, Evasion = 20, ManaRegen = 1.5f };
            raw.MaxLife += (hero.Level - 1) * 7 + 2f * hero.ParagonLevel;
            raw.MaxMana += (hero.Level - 1) * 2;
            raw.Damage += hero.Level - 1;
            raw.DamagePercent += hero.ParagonLevel;
            foreach (int id in hero.PassiveNodes)
                if ((uint)id < PassiveTree.Nodes.Length) raw += PassiveTree.Nodes[id].Bonus;

            bool iron = hero.Keystones.Contains(KeystoneId.IronBulwark);
            if (iron)
            {
                raw.Armor *= 2;
                raw.ResistanceCap += 5;
            }
            if (hero.Keystones.Contains(KeystoneId.BloodPact)) raw.LifeLeech += 5;
            if (hero.Keystones.Contains(KeystoneId.TempestStep)) raw.MoveSpeedPercent += 20;

            // Apply conversions after resolving the attributes that feed life, mana and evasion.
            var result = StatMath.Resolve(raw);
            if (iron) result.Evasion = 0;
            if (hero.Keystones.Contains(KeystoneId.GlassSovereign))
            {
                result.DamagePercent += 80;
                result.MaxLife = Mathf.Max(1, result.MaxLife * .5f);
            }
            if (hero.Keystones.Contains(KeystoneId.ArcaneCapacitor))
            {
                result.MaxWard += result.MaxMana;
                result.MaxMana *= .5f;
            }
            return result;
        }

        // Experience is progress within the current level. Mastery has a fixed XP cost per rank.
        public static int RequiredXP(CharacterState hero) => 60 + 40 * hero.Level;

        public static int GainXP(CharacterState hero, long amount)
        {
            if (amount <= 0 || hero.IsDead) return 0;
            long xp = Math.Min(hero.Experience, long.MaxValue - amount) + amount;
            int levels = 0;
            while (hero.Level < GameLimits.MaxLevel && xp >= RequiredXP(hero))
            {
                xp -= RequiredXP(hero);
                hero.Level++;
                hero.PassivePoints++;
                levels++;
            }
            if (hero.Level == GameLimits.MaxLevel)
            {
                int cost = RequiredXP(hero);
                hero.ParagonLevel += (int)Math.Min(int.MaxValue - hero.ParagonLevel, xp / cost);
                xp %= cost;
            }
            hero.Experience = xp;
            return levels;
        }

        public static bool RewardSkillBook(CharacterState hero, string questId)
        {
            if (string.IsNullOrWhiteSpace(questId) || hero.CompletedQuests.Contains(questId) || hero.IsDead) return false;
            hero.CompletedQuests.Add(questId);
            hero.PassivePoints++;
            return true;
        }

        // First kill rewards only. Game grants repeatable loot and guardian Waystones separately.
        public static bool DefeatBoss(CharacterState hero, BossId boss)
        {
            if (hero.IsDead || (uint)boss > (uint)BossId.AstralRiftGuardian || hero.DefeatedBosses.Contains(boss)) return false;
            hero.DefeatedBosses.Add(boss);
            RewardSkillBook(hero, "victory." + boss);
            var waypoint = boss switch
            {
                BossId.Malakor => ActId.FrostspireBastion,
                BossId.Vaelith => ActId.CinderforgeCaldera,
                _ => ActId.AstralRift
            };
            if (!hero.Waypoints.Contains(waypoint)) hero.Waypoints.Add(waypoint);
            if (boss == BossId.Ignaroth) hero.Waystones.Add(new WaystoneData { Tier = 1, Seed = 101 });
            return true;
        }
    }
}
