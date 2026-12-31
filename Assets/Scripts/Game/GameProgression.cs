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
            UI.Notify(added ? "Collected  •  " + item.Name : "Bag full. Visit the stash or a merchant.");
            if (added && victory) Save();
            return added;
        }

        void Reward(Vector3 point, MonsterRank rank)
        {
            var stone = Layout.IsVault ? null : Layout.Waystone;
            bool guardian = (Layout.IsVault || stone != null) && rank == MonsterRank.Boss;
            int level = stone != null ? GameLimits.MaxLevel + stone.Tier : Monsters.Level;
            float rarity = Combat.Stats.ItemRarityPercent + (World.FortuneActive ? 100 : 0) + (stone?.ItemRarityPercent ?? 0);
            int count = rank switch { MonsterRank.Boss => 4, MonsterRank.Rare => 2, _ => 1 };
            float extra = count * (stone?.ItemQuantityPercent ?? 0) * .01f;
            count += Mathf.FloorToInt(extra) + (rolls.Chance(extra % 1) ? 1 : 0);
            for (int i = 0; i < count; i++)
                World.Drop(items.RollDrop(level, rank, rarity, guardian && i == 0), point);
        }

        void Killed(MonsterKilledEvent e)
        {
            if (!Playing || e.Monster == null || !Combat.IsAlive) return;
            var rank = e.Monster.Rank;
            bool treasure = e.Monster.Archetype == MonsterArchetype.TreasureGoblin;
            int weight = treasure ? 5 : rank switch
            {
                MonsterRank.Boss => 12, MonsterRank.Rare => 5, MonsterRank.Champion => 2, _ => 1
            };
            int before = Hero.ParagonLevel;
            int gold = weight * (rolls.Range(3, 8) + e.Level);
            int xp = weight * (22 + 5 * e.Level);
            Hero.Gold += gold;
            int levels = ProgressionService.GainXP(Hero, xp);
            if (levels > 0 || before != Hero.ParagonLevel)
            {
                RefreshStats();
                UI.Notify(levels > 0 ? $"Level {Hero.Level}  •  Spend passive points with P" : $"Mastery {Hero.ParagonLevel}");
            }

            if (treasure) Reward(e.Position, MonsterRank.Rare);
            if (rank != MonsterRank.Normal || treasure || rolls.Chance(.34f)) Reward(e.Position, rank);
            if (Layout.IsVault)
            {
                VaultKill(e, gold, xp);
                return;
            }
            if (rank != MonsterRank.Boss) return;

            victory = true;
            ProgressionService.DefeatBoss(Hero, e.Monster.Boss);
            if (e.Monster.Boss == BossId.AstralRiftGuardian)
                Hero.Waystones.Add(items.Waystone(Layout.Waystone.Tier + 1));
            RefreshStats();
            Pause(GameState.Victory);
            Save();
        }

        void LateUpdate()
        {
            if (Hero != null && InventoryService.DeliverPending(Hero)) UI.Notify("Reserved equipment delivered to your bag.");
            if (!Playing) return;
            if (!Combat.IsAlive || Rig.transform.position.y < -15) Die();
            else
            {
                if (Layout.IsVault) TickVault(Time.deltaTime);
                if (Playing) RefreshHud();
            }
        }

        string Objective()
        {
            if (Layout.IsVault) return VaultHint();
            if (victory) return "Claim your spoils and return through the portal.";
            if (Hero.Act == ActId.Sanctuary)
            {
                if (Hero.Waypoints.Contains(ActId.AstralRift)) return "Use the Astral Map Device to open a Rift.";
                if (Hero.Waypoints.Contains(ActId.CinderforgeCaldera)) return "Take the waypoint to Cinderforge Caldera.";
                if (Hero.Waypoints.Contains(ActId.FrostspireBastion)) return "Take the waypoint to Frostspire Bastion.";
                return "Visit the Bounty Table or take the waypoint to the Catacombs.";
            }
            if (Layout.Waystone != null)
                return World.GateOpen ? "Defeat the Astral Rift Guardian." : "Hunt monsters to awaken the Guardian.";
            if (Hero.Floor == 1) return "Cross the upper bridge and descend to floor 2.";
            if (!World.GateOpen) return "Defeat the rare warden to open the gate.";
            return Hero.Act switch
            {
                ActId.SunkenCatacombs => "Slay Malakor, the Bone Sovereign.",
                ActId.FrostspireBastion => "Defeat Vaelith, Archon of Rime.",
                _ => "Destroy Ignaroth, the Shattered Titan."
            };
        }

        readonly UiEnemy target = new();

        void RefreshHud()
        {
            var eye = Data.Camera.transform;
            Data.Stats = Combat.Stats;
            Data.Objective = Objective();
            if (Layout.IsVault) RefreshHunter();
            Data.ExperienceFraction = (float)Hero.Experience / ProgressionService.RequiredXP(Hero);
            Data.RiftProgress = World.RiftProgress;
            Data.Prompt = World.Focus(eye)?.Prompt;
            Data.Status = Combat.Frozen ? "Frozen" : Combat.Parrying ? "Parry" :
                Combat.Blocking ? "Guarding" : World.FortuneActive ? "Fortune" :
                Hero.PendingItems.Count > 0 ? $"{Hero.PendingItems.Count} reserved • Free bag space" :
                Hero.PassivePoints > 0 ? "P   •   Passive points available" :
                Hero.Act == ActId.Sanctuary ? "J   Enter Vault    /    G   Bounty Table" : null;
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
