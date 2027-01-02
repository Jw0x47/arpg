using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Progression;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        void TickFeed(float seconds)
        {
            var feed = Vault.PlunderFeed;
            for (int i = feed.Count - 1; i >= 0; i--)
                if ((feed[i].RemainingSeconds -= seconds) <= 0) feed.RemoveAt(i);
        }

        // Check the original marker even if a defender has chased the player out of the district.
        bool GuardAlive(Vector3 marker)
        {
            foreach (var actor in Monsters.Monsters)
                if (actor && actor.IsAlive && actor.Data.Position == marker) return true;
            return false;
        }

        ItemData DistrictEquipment(string role)
        {
            float roll = rolls.NextFloat() - Mathf.Clamp(Data.Stats.ItemRarityPercent / 1000f, 0, .12f);
            bool prize = role is "guarded" or "discovery";
            var rarity = prize ? (roll < .08f ? Rarity.Legendary : roll < .69f ? Rarity.Rare : Rarity.Magic)
                : roll < .08f ? Rarity.Rare : roll < .45f ? Rarity.Magic : Rarity.Common;
            return items.Generate(Hero.Level, rarity);
        }

        bool CollectDistrictResource(string kind, int count)
        {
            if (!InHarvest || !Playing || !Combat.IsAlive) return false;
            // Seals are exact tokens. They are unscaled and ride the normal extraction rollback.
            if (FactionSealCatalog.TryParseKind(kind, out int seal))
            {
                if (count <= 0 || !DistrictProgress.AddSeals(Hero, seal, count)) return false;
                Feed(FactionSealCatalog.Name(seal), count, FactionSealCatalog.Tint(seal));
                TrainScavenging();
                RecordFind("seal");
                return true;
            }
            // Assayer's Lens: one extra Scrap per smashed container. Returns false when unequipped.
            if (kind == "smashbonus")
            {
                int bonus = FieldSalvage.SmashBonusScrap(Hero);
                if (bonus <= 0 || Hero.Scrap > int.MaxValue - bonus) return false;
                Hero.Scrap += bonus;
                Feed("Scrap", bonus, Color.yellow);
                return true;
            }
            int amount = ScalePlunder(count);
            switch (kind)
            {
                case "nails": return TryCollectJunk(0, count);
                case "cloth": return TryCollectJunk(1, count);
                case "glass": return TryCollectJunk(2, count);
                case "gold":
                    Hero.Gold += amount;
                    Feed("Gold", amount, Color.yellow);
                    break;
                case "materials":
                    Hero.ArcaneDust += amount;
                    Feed("Arcane dust", amount, Color.cyan);
                    break;
                case "crystal":
                    Hero.VeiledCrystals += amount;
                    Feed("Veiled crystal", amount, Color.cyan);
                    break;
                case "supplies":
                    Hero.Currency[(int)CurrencyOrbId.Essence] += amount;
                    Feed("Essence", amount, Color.green);
                    GrantPotionCharge();
                    break;
                case "knowledge":
                    if (ProgressionService.GainXP(Hero, amount) > 0) RefreshStats();
                    Feed("Study XP", amount, Color.magenta);
                    break;
                case "relic":
                    var orb = (CurrencyOrbId)rolls.Range((int)CurrencyOrbId.Regal, (int)CurrencyOrbId.Exalted + 1);
                    Hero.Currency[(int)orb] += amount;
                    Feed(orb.ToString(), amount, Color.yellow);
                    break;
                default: return false;
            }
            TrainScavenging();
            RecordFind(kind);
            return true;
        }
    }
}
