using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Progression;
using Ashenfall.UI;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        void EquipmentChanged(EquipmentChangedEvent e)
        {
            if (Hero == e.Character) RefreshStats();
        }

        void RefreshStats()
        {
            Combat.SetStats(ProgressionService.ResolveStats(Hero, blessings));
            Data.Stats = Combat.Stats;
            Data.Nodes.Clear();
            foreach (var node in PassiveTree.Nodes)
                Data.Nodes.Add(new UiNode
                {
                    Id = node.Id, Name = node.Name, Position = node.Position, Description = node.Description,
                    Neighbors = node.Neighbors, Keystone = node.Keystone,
                    Allocated = Hero.PassiveNodes.Contains(node.Id), Available = PassiveTree.CanAllocate(Hero, node.Id)
                });
        }

        void Shrine(ShrineActivatedEvent e) => UI.Notify($"{e.Shrine}  •  {e.Duration:0} seconds");

        bool Pickup(ItemData item)
        {
            if (!Playing) return false;
            bool added = InventoryService.TryAdd(Hero, item);
            if (added && InHarvest) { TrainScavenging(); RecordFind("gear"); }
            if (added) Feed(item.Name, 1, item.Rarity >= Rarity.Legendary ? new Color(1,.55f,.2f) : Color.white);
            else UI.Notify(InHarvest ? "Bag full • I to salvage gear" : "Bag full. Visit the stash or a merchant.");
            return added;
        }

        void Killed(MonsterKilledEvent e)
        {
            TrainDistrictKill(e);
            if (InHarvest && Data.Away && Playing && e.Monster != null)
            {
                Data.RunKills++;
                World.DistrictSpoils(e.Position,e.Monster.Rank);
                if (e.Monster.Rank == MonsterRank.Boss) Data.Journal.Boss = true;
            }
            if (!Running || e.Monster == null) return;
            run.Kills++;
            if (e.Monster.Rank is MonsterRank.Champion or MonsterRank.Rare) run.Champions++;
            if (e.Monster.Archetype == MonsterArchetype.TreasureGoblin)
            {
                VaultGold(rolls.Range(35, 66) + 2 * Monsters.Level);
                Hero.VeiledCrystals += 2;
                Feed("Veiled Crystals", 2, Color.cyan);
            }
            else if (e.Monster.Rank == MonsterRank.Boss && Layout.Objective == VaultObjectiveKind.GuardianHunt)
            {
                ProgressObjective(1);
                UI.Notify("Guardian defeated  •  Three Guardian Hoard chests unsealed");
            }
        }

        void LateUpdate()
        {
            if (Hero != null && InventoryService.DeliverPending(Hero)) UI.Notify("Reserved equipment delivered to your bag.");
            if (!Playing) return;
            if (!Combat.IsAlive || Rig.transform.position.y < -15) Die();
            else
            {
                if (Layout.IsVault) TickVault(Time.deltaTime);
                if (InHarvest)
                {
                    TickDistrict(Time.deltaTime);
                    TickFeed(Time.deltaTime);
                    Data.AreaName = harvest.District(Rig.transform.position);
                }
                if (Playing) RefreshHud();
            }
        }

        string Objective()
        {
            if (!InHarvest) return Layout.IsVault ? VaultHint() : "Use the Vault Portal or choose a crystal at the Vault Altar.";
            if (Data.Journal != null)
            {
                if (!Data.Away) return "B   Choose a contract • Leave to start";
                if (InMarket(Rig.transform.position)) return "G at the gold arch to bank your haul";
                if (Data.Journal.Ready) return "Return to the market arch";
                return Data.Journal.Status;
            }
            if (Data.AreaName != harvest.Name) return World.TreasuryHint(Rig.transform.position);
            if (harvest.ObjectiveCount == 0) return "Explore Harvest and recover provisions.";
            int completed = World.HarvestObjectivesCompleted;
            return completed == harvest.ObjectiveCount ? "Harvest complete • Collect the alchemy reward."
                : $"Attune alchemy beacons • {completed}/{harvest.ObjectiveCount}";
        }

        readonly UiEnemy target = new();

        void RefreshHud()
        {
            var eye = Data.Camera.transform;
            Data.Stats = Combat.Stats;
            Data.Objective = Objective();
            if (Layout.IsVault) RefreshHunter();
            Data.ExperienceFraction = Hero.Level >= GameLimits.MaxLevel ? 1f : (float)Hero.Experience / ProgressionService.RequiredXP(Hero);
            Data.RiftProgress = World.RiftProgress;
            Data.Prompt = World.Focus(eye)?.Prompt;
            Data.Status = Combat.Frozen ? "Frozen" : World.FortuneActive ? "Fortune" :
                Hero.PendingItems.Count > 0 ? $"{Hero.PendingItems.Count} reserved • Free bag space" :
                InHarvest && DistrictProgress.Available(Hero) > 0 ? "P   •   Attribute points available" :
                !InHarvest && Hero.PassivePoints > 0 ? "P   •   Passive points available" :
                InHarvest ? "G   Interact    /    Tab   Map" :
                Hero.Act == ActId.Sanctuary ? "J   Vault Altar    /    G   Interact" : null;
            for (int i = 0; i < GameLimits.SkillSlots; i++)
            {
                var slot = (SkillSlot)i;
                float remaining = Combat.Cooldown(slot);
                Data.Cooldowns[i] = remaining;
                Data.CooldownDurations[i] = remaining > 0 ? remaining / Combat.CooldownFraction(slot) : 0;
            }
            var actor = Monsters.Focus(new Ray(eye.position, eye.forward));
            Data.Target = actor ? target : null;
            if (actor)
            {
                target.Name = actor.DisplayName;
                target.Rank = actor.Data.Rank;
                target.Life = actor.Life;
                target.MaxLife = actor.MaxLife;
                target.Affixes = actor.Affixes;
                target.Phase = actor.IsBoss ? actor.Phase : 0;
            }

            bool boss = false;
            Data.Markers.Clear();
            foreach (var enemy in Monsters.Monsters)
            {
                if (!enemy || !enemy.IsAlive) continue;
                boss |= enemy.IsBoss && enemy.Engaged;
                Data.Markers.Add(new UiMarker
                {
                    Position = enemy.transform.position, Symbol = enemy.IsBoss ? MapSymbol.Boss :
                        enemy.Data.Rank == MonsterRank.Normal ? MapSymbol.Enemy : MapSymbol.Elite
                });
            }
            Sound.SetBoss(boss);
            foreach (var drop in World.Loot)
                if (drop.Visible) Data.Markers.Add(new UiMarker
                {
                    Position = drop.Interaction.LabelPosition, Symbol = MapSymbol.Loot,
                    Label = drop.Item.Name, Rarity = drop.Item.Rarity
                });
            foreach (var obj in World.Objects)
            {
                if (!obj.Available || obj.Kind == WorldObjectKind.Loot) continue;
                // Keep far vendor labels off the foreground bounty board. Their map icons remain visible.
                bool label = Hero.Act == ActId.Sanctuary && (obj.LabelPosition - eye.position).sqrMagnitude <= 121;
                Data.Markers.Add(new UiMarker
                {
                    Position = obj.LabelPosition,
                    Label = label ? (obj.Kind == WorldObjectKind.Npc ? obj.name : obj.Prompt) : null,
                    Symbol = obj.VaultKind is VaultInteractionKind.Monolith or VaultInteractionKind.Brazier or
                        VaultInteractionKind.ScavengerAltar or VaultInteractionKind.Lodestone ? MapSymbol.Waypoint :
                        obj.Kind switch
                    {
                        WorldObjectKind.Shrine => MapSymbol.Shrine,
                        WorldObjectKind.Waypoint or WorldObjectKind.MapDevice => MapSymbol.Waypoint,
                        WorldObjectKind.Npc => MapSymbol.Merchant,
                        WorldObjectKind.Exit or WorldObjectKind.BossGate => MapSymbol.Exit,
                        _ => MapSymbol.Chest
                    }
                });
            }
        }
    }
}
