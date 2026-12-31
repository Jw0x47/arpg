using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Progression
{
    public sealed class PassiveNode
    {
        public int Id;
        public string Name, Description, Ring;
        public Vector2 Position;
        public int[] Neighbors;
        public KeystoneId? Keystone;
        public StatBlock Bonus;
    }

    public static class PassiveTree
    {
        const int Spokes = 12;
        static readonly string[] Rings = { "Martial", "Arcana", "Shadow", "Hybrid" };
        public static readonly PassiveNode[] Nodes = Build();

        static PassiveNode[] Build()
        {
            var nodes = new PassiveNode[GameLimits.PassiveNodes];
            void Add(int id, string name, string description, StatBlock bonus = default, KeystoneId? key = null)
            {
                int ring = id / Spokes;
                int start = ring * Spokes;
                float angle = Mathf.PI * 2 * (id % Spokes) / Spokes;
                var neighbors = new List<int> { start + (id + Spokes - 1) % Spokes, start + (id + 1) % Spokes };
                if (ring > 0) neighbors.Add(id - Spokes);
                if (ring < Rings.Length - 1) neighbors.Add(id + Spokes);
                nodes[id] = new PassiveNode
                {
                    Id = id, Name = name, Description = description, Ring = Rings[ring], Bonus = bonus,
                    Keystone = key, Neighbors = neighbors.ToArray(),
                    Position = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)) * ((ring + 1f) / Rings.Length)
                };
            }

            Add(0, "Anvil", "+8 Strength", new() { Strength = 8 });
            Add(1, "Heartwood", "+20 Life", new() { MaxLife = 20 });
            Add(2, "Rampart", "+40 Armor", new() { Armor = 40 });
            Add(3, "Brace", "+5% Block", new() { BlockChance = 5 });
            Add(4, "Resolve", "+2 Life per second", new() { LifeRegen = 2 });
            Add(5, "Backswing", "+12% Melee physical damage", new() { MeleePhysicalPercent = 12 });
            Add(6, "Honed Edge", "+4 Damage", new() { Damage = 4 });
            Add(7, "Drumbeat", "+7% Attack speed", new() { AttackSpeedPercent = 7 });
            Add(8, "Reach", "+12% Area", new() { AreaPercent = 12 });
            Add(9, "Ember Skin", "+15% Fire resistance", new() { FireResistance = 15 });
            Add(10, "Grit", "+5 Strength and Dexterity", new() { Strength = 5, Dexterity = 5 });
            Add(11, "Feast", "+2% Life leech", new() { LifeLeech = 2 });

            Add(12, "Insight", "+10 Intelligence", new() { Intelligence = 10 });
            Add(13, "Cistern", "+25 Mana", new() { MaxMana = 25 });
            Add(14, "Veil", "+30 Ward", new() { MaxWard = 30 });
            Add(15, "Permafrost", "+18% Cold resistance", new() { ColdResistance = 18 });
            Add(16, "Arc Flash", "+6 Lightning damage", new() { LightningDamage = 6 });
            Add(17, "Kindling", "+6 Fire damage", new() { FireDamage = 6 });
            Add(18, "Rime", "+6 Cold damage", new() { ColdDamage = 6 });
            Add(19, "Fluency", "+9% Cast speed", new() { CastSpeedPercent = 9 });
            Add(20, "Ley Lines", "+16% Spell damage", new() { SpellDamagePercent = 16 });
            Add(21, "Still Mind", "+3 Mana per second", new() { ManaRegen = 3 });
            Add(22, "Grounding", "+18% Lightning resistance", new() { LightningResistance = 18 });
            Add(23, "Chronicle", "+10% Cooldown recovery", new() { CooldownRecoveryPercent = 10 });

            Add(24, "Reflex", "+12 Dexterity", new() { Dexterity = 12 });
            Add(25, "Silhouette", "+55 Evasion", new() { Evasion = 55 });
            Add(26, "Ambush", "+6% Critical chance", new() { CritChance = 6 });
            Add(27, "Rupture", "+0.35 Critical multiplier", new() { CritMultiplier = .35f });
            Add(28, "Toxin", "+7 Chaos damage", new() { ChaosDamage = 7 });
            Add(29, "Antidote", "+18% Chaos resistance", new() { ChaosResistance = 18 });
            Add(30, "Pursuit", "+9% Movement speed", new() { MoveSpeedPercent = 9 });
            Add(31, "Cutpurse", "+30% Item rarity", new() { ItemRarityPercent = 30 });
            Add(32, "Flurry", "+12% Attack speed", new() { AttackSpeedPercent = 12 });
            Add(33, "Hollow Point", "+14% Damage", new() { DamagePercent = 14 });
            Add(34, "Nightfall", "+8 Dexterity and Intelligence", new() { Dexterity = 8, Intelligence = 8 });
            Add(35, "Quickening", "+14% Cooldown recovery", new() { CooldownRecoveryPercent = 14 });

            Add(36, "Blood Pact", "Spend life for skills. +5% Life leech.", key: KeystoneId.BloodPact);
            Add(37, "Twin Hearts", "+35 Life and Ward", new() { MaxLife = 35, MaxWard = 35 });
            Add(38, "Iron Bulwark", "Double armor and +5% maximum resistances. No evasion.", key: KeystoneId.IronBulwark);
            Add(39, "Prism", "+15% Fire, Cold and Lightning resistance", new() { FireResistance = 15, ColdResistance = 15, LightningResistance = 15 });
            Add(40, "Elemental Equilibrium", "Switch Fire, Cold or Lightning for +40% damage. Repeat for -20%.", key: KeystoneId.ElementalEquilibrium);
            Add(41, "Convergence", "+22% Spell and melee physical damage", new() { SpellDamagePercent = 22, MeleePhysicalPercent = 22 });
            Add(42, "Glass Sovereign", "+80% Damage. Half maximum life.", key: KeystoneId.GlassSovereign);
            Add(43, "Shards", "+5% Crit chance and +0.25 Crit multiplier", new() { CritChance = 5, CritMultiplier = .25f });
            Add(44, "Arcane Capacitor", "Convert half maximum mana to twice as much ward.", key: KeystoneId.ArcaneCapacitor);
            Add(45, "Resonance", "+12% Attack and cast speed", new() { AttackSpeedPercent = 12, CastSpeedPercent = 12 });
            Add(46, "Tempest Step", "+20% Movement speed. Half dash cooldown.", key: KeystoneId.TempestStep);
            Add(47, "Triune", "+10 to all attributes", new() { Strength = 10, Dexterity = 10, Intelligence = 10 });
            return nodes;
        }

        public static bool CanAllocate(CharacterState hero, int id)
        {
            if ((uint)id >= Nodes.Length || hero.PassivePoints < 1 || hero.PassiveNodes.Contains(id)) return false;
            if (id < Spokes) return true;
            foreach (int neighbor in Nodes[id].Neighbors)
                if (hero.PassiveNodes.Contains(neighbor)) return true;
            return false;
        }

        public static bool TryAllocate(CharacterState hero, int id)
        {
            if (!CanAllocate(hero, id)) return false;
            hero.PassivePoints--;
            hero.PassiveNodes.Add(id);
            if (Nodes[id].Keystone is KeystoneId key && !hero.Keystones.Contains(key)) hero.Keystones.Add(key);
            return true;
        }
    }
}
