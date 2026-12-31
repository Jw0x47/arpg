using System;
using System.Collections;
using System.IO;
using System.Linq;
using Ashenfall.AI;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Progression;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        internal void RunVerification(string directory)
        {
            if (!automated) throw new InvalidOperationException("Requires isolated storage.");
            StartCoroutine(Verify(directory));
        }

        IEnumerator Verify(string directory)
        {
            bool failed = false;
            void Inspect(string message, string stack, LogType type)
            {
                if (type is LogType.Exception or LogType.Error or LogType.Assert) failed = true;
            }
            Application.logMessageReceived += Inspect;
            var routine = directory == null ? Smoke() : Showcase(directory);
            while (!failed)
            {
                try
                {
                    if (!routine.MoveNext()) break;
                }
                catch (Exception ex)
                {
                    Debug.LogException(ex);
                    failed = true;
                    break;
                }
                yield return routine.Current;
            }
            Application.logMessageReceived -= Inspect;
            if (Directory.Exists(storage.DirectoryPath)) Directory.Delete(storage.DirectoryPath, true);
            if (!failed)
                Debug.Log(directory == null ? "ASHENFALL_BATCH_SMOKE_PASS" : "ASHENFALL_VISUAL_SHOWCASE_PASS");
            Application.Quit(failed ? 1 : 0);
        }

        static void Require(bool condition, string step)
        {
            if (!condition) throw new InvalidOperationException("Verification failed: " + step);
        }

        void Aim(Vector3 feet, Vector3 target)
        {
            Rig.Motor.Teleport(feet);
            var angles = Quaternion.LookRotation(target - Data.Camera.transform.position).eulerAngles;
            Rig.SetLook(angles.y, Mathf.DeltaAngle(0, angles.x));
            Physics.SyncTransforms();
        }

        bool CastPrimary()
        {
            var eye = Data.Camera.transform;
            return Combat.TryCast(SkillSlot.LMB, eye.position, eye.forward);
        }

        // Use the same line of sight and distance constraints as the G key.
        void Use(WorldObject obj)
        {
            Aim(obj.transform.position - Vector3.forward * 2.3f, obj.LabelPosition);
            Require(World.Focus(Data.Camera.transform) == obj && Interact(), "Interact with " + obj.Prompt);
        }

        void Use(WorldObjectKind kind) => Use(World.Objects.First(obj => obj.Kind == kind && obj.Available));

        IEnumerator Smoke()
        {
            yield return null;
            Require(State == GameState.Title && NewGame(0, Class.Spellweaver, false, 701), "create");
            Require(State == GameState.Sanctuary && World.Targets.Count == 3, "sanctuary");
            var dummy = World.Targets[1];
            Aim(Layout.PlayerSpawn, dummy.Transform.position + Vector3.up);
            Require(CastPrimary() && Combat.ProjectileCount >= 3, "multishot");
            Combat.Tick(.4f);
            Require(dummy.Dps > 0, "training DPS");
            Use(World.Objects.First(obj => obj.name == "Lyra"));
            Require(UI.Panel == PanelId.Gems && Combat.Paused && Monsters.Paused && World.Paused, "gemcutter");
            Actions.LearnSkill(SkillId.ChainLightning);
            Actions.LearnSupport(SupportGemId.Chain);
            Actions.Socket(SkillSlot.E, SkillId.ChainLightning);
            Actions.Link(SkillSlot.E, SupportGemId.Chain);
            Require(Hero.SkillBar[3].Supports.Contains(SupportGemId.Chain) && Hero.Gold == 60, "gem purchase");
            ShowPanel(PanelId.None);
            Use(World.Objects.First(obj => obj.name == "Quartermaster"));
            Actions.Buy(Data.Stock.FindIndex(item => item.Rarity == Rarity.Magic));
            Require(Hero.Inventory.Count == 1 && Hero.Gold < 60, "vendor");
            Actions.Sell(0);
            Require(Hero.Inventory.Count == 0, "sell");
            ShowPanel(PanelId.None);
            // Sell the starter coat to fund a roll after the two gem purchases.
            ShowPanel(PanelId.Inventory);
            Actions.Unequip(Slot.Chest);
            Require(Hero.Inventory.Count == 1, "unequip");
            ShowPanel(PanelId.None);
            Use(World.Objects.First(obj => obj.name == "Quartermaster"));
            Actions.Sell(0);
            ShowPanel(PanelId.None);
            Use(World.Objects.First(obj => obj.name == "Vesper"));
            Actions.Gamble(Slot.Helm);
            Require(Hero.Inventory.Count == 1 && Hero.Inventory[0].Slot == Slot.Helm, "gamble");
            ShowPanel(PanelId.None);
            Use(World.Objects.First(obj => obj.name == "Brom"));
            Actions.Craft(0, CurrencyOrbId.SocketChisel, EssenceType.Ember);
            Require(Hero.Inventory[0].Sockets == 1 && Hero.Currency[(int)CurrencyOrbId.SocketChisel] == 0, "craft");
            Actions.Salvage(0);
            Require(Hero.Inventory.Count == 0 && Hero.Scrap > 0, "salvage");
            ShowPanel(PanelId.None);
            Use(WorldObjectKind.Waypoint);
            Actions.Travel(ActId.SunkenCatacombs);
            Require(Save() && ReturnToTitle() && Continue(0) && Current.Seed == 701 &&
                Hero.SkillBar[3].Skill == SkillId.ChainLightning, "continue");

            var pack = Monsters.Monsters.First(m => m.Data.Rank == MonsterRank.Champion);
            Aim(pack.transform.position + Vector3.back * 5, pack.transform.position + Vector3.up * pack.Height * .5f);
            for (int shot = 0; shot < 15 && pack.IsAlive; shot++)
            {
                Require(CastPrimary(), "attack champion");
                Combat.Tick(.65f);
            }
            Require(!pack.IsAlive && Hero.Experience > 0 && World.Loot.Count > 0, "kill with skill");
            for (int act = 1; act <= 3; act++)
            {
                if (act > 1) Require(Travel((ActId)act), "waypoint " + act);
                Require(Hero.Floor == 1 && Hero.Act == (ActId)act && State == GameState.Dungeon, "entrance");
                Use(WorldObjectKind.Exit);
                Require(Hero.Floor == 2 && !World.GateOpen, "sealed floor");
                yield return null;
                Defeat(Monsters.Monsters.First(m => m.Data.Rank == MonsterRank.Rare));
                Require(World.GateOpen, "rare warden");
                VerifyBoss();
                Require(Hero.DefeatedBosses.Count == act, "boss progress");
                yield return null;
            }
            for (int tier = 1; tier <= 2; tier++)
            {
                Use(WorldObjectKind.MapDevice);
                if (tier == 1) Actions.RerollWaystone(0);
                Require(OpenRift(0) && State == GameState.Rift && Layout.Waystone.Tier == tier &&
                    World.RiftProgress == 0 && !World.GateOpen, "open rift");
                foreach (var enemy in Monsters.Monsters.ToArray())
                {
                    Defeat(enemy);
                    if (World.GateOpen) break;
                }
                Require(World.RiftProgress == 1 && World.GateOpen, "summon guardian");
                VerifyBoss();
                Require(Hero.Waystones.Single().Tier == tier + 1 && Hero.DefeatedBosses.Count == 4, "guardian reward");
                yield return null;
            }
            ShowPanel(PanelId.Passives);
            var life = Combat.MaxLife;
            Actions.Allocate(1);
            Require(Combat.MaxLife > life && Data.Nodes[1].Allocated, "passive");
            ShowPanel(PanelId.None);
            Use(WorldObjectKind.Stash);
            var id = Hero.Inventory[0].Id;
            Actions.Deposit(2, 0);
            ShowPanel(PanelId.None);
            FatalBlow();
            Require(Respawn() && Combat.IsAlive && ReturnToTitle(), "normal respawn");
            Require(NewGame(1, Class.Vanguard, true, 19), "hardcore");
            Use(WorldObjectKind.Stash);
            Actions.Withdraw(2, 0);
            Require(Hero.Inventory.Single().Id == id, "shared stash");
            ShowPanel(PanelId.None);
            FatalBlow();
            Require(!Respawn() && ReturnToTitle() && !Continue(1) && Data.Saves[1].Character.IsDead, "memorial");
            yield return null;
            Require(FindObjectsByType<AudioListener>(FindObjectsSortMode.None).Length == 1 &&
                FindObjectsByType<WorldRuntime>(FindObjectsSortMode.None).Length == 1, "session teardown");
            Debug.Log("Six floors, three wardens, three act bosses, two rifts, five boss pickups, stash and memorial verified.");
        }

        void FatalBlow()
        {
            Combat.TakeDamage(new CombatHitInfo { Faction = Faction.Enemy, Damage = 100000, Flags = HitFlags.DamageOverTime });
            Require(State == GameState.Dead, "death");
        }

        void Defeat(MonsterActor actor)
        {
            actor.TakeDamage(new CombatHitInfo
            {
                Source = Rig.gameObject, Faction = Faction.Player, Damage = actor.MaxLife, Flags = HitFlags.DamageOverTime
            });
            Require(!actor.IsAlive, "kill " + actor.DisplayName);
        }

        void VerifyBoss()
        {
            var boss = Monsters.Monsters.Single(m => m.IsBoss);
            int previousDrops = World.Loot.Count;
            Defeat(boss);
            Require(State == GameState.Victory && ContinueVictory(), "victory");
            var rewards = World.Loot.Skip(previousDrops).OrderByDescending(l => l.Item.Rarity);
            if (boss.Data.Boss == BossId.AstralRiftGuardian)
                Require(rewards.Any(l => l.Item.Rarity is Rarity.Legendary or Rarity.Mythic), "guardian treasure");
            var drop = rewards.First();
            foreach (var loot in World.Loot) loot.Land();
            int count = Hero.Inventory.Count;
            Use(drop.Interaction);
            Require(Hero.Inventory.Count == count + 1, "claim treasure");
            Use(WorldObjectKind.Exit);
            Require(State == GameState.Sanctuary, "return");
        }

        IEnumerator Showcase(string directory)
        {
            Directory.CreateDirectory(directory);
            Screen.SetResolution(1280, 720, false);
            Time.captureFramerate = 30;
            var end = new WaitForEndOfFrame();
            yield return null;
            UI.SelectClass(Class.Vanguard);
            yield return end;
            Capture(directory, "01-title-class-select");
            Require(NewGame(0, Class.Vanguard, false, 701), "showcase hero");
            Data.Options.FieldOfView = Data.Camera.fieldOfView = 82;
            Rig.Motor.Teleport(Layout.PlayerSpawn + Vector3.forward * 2.4f);
            Rig.SetLook(0, 6);
            yield return null;
            yield return end;
            Capture(directory, "02-emberhold-sanctuary-hub");

            Require(ReturnToTitle() && NewGame(2, Class.Shadowblade, false, 701), "shadowblade");
            Require(Travel(ActId.SunkenCatacombs), "catacombs");
            var hall = Layout.Rooms[1].Center;
            var elite = Monsters.Monsters.First(m => m.Data.Rank == MonsterRank.Champion);
            Aim(hall + new Vector3(-1.7f, 0, -7.3f), elite.transform.position + Vector3.up * elite.Height * .6f);
            yield return null;
            Require(CastPrimary(), "phantom arrow");
            for (int i = 0; i < 6; i++) yield return null;
            Require(elite.Life < elite.MaxLife, "arrow hit");
            yield return end;
            Capture(directory, "03-act1-catacombs-combat");

            Require(ReturnToTitle() && NewGame(1, Class.Spellweaver, false, 404), "spellweaver");
            Data.Options.FieldOfView = Data.Camera.fieldOfView = 75;
            ProgressionService.DefeatBoss(Hero, BossId.Malakor);
            Require(Travel(ActId.FrostspireBastion), "frostspire");
            var stairs = Layout.Connections[1];
            var direction = (stairs.End - stairs.Start).normalized;
            Aim(stairs.Start - Vector3.right * Mathf.Sign(direction.x) * 3.4f,
                stairs.End + Vector3.up * 2.9f);
            yield return null;
            Require(CastPrimary(), "fireball");
            for (int i = 0; i < 6; i++) yield return null;
            Require(Combat.ProjectileCount >= 3, "multiple projectiles in flight");
            yield return end;
            Capture(directory, "04-act2-frostspire-multishot");

            ProgressionService.DefeatBoss(Hero, BossId.Vaelith);
            Hero.Inventory.Add(items.Legendary(16, LegendaryPower.ChainLightningOnCrit));
            InventoryService.TryEquip(Hero, Hero.Inventory.Count - 1, Events);
            Require(Travel(ActId.CinderforgeCaldera), "cinderforge");
            Use(WorldObjectKind.Exit);
            Defeat(Monsters.Monsters.First(m => m.Data.Rank == MonsterRank.Rare));
            UI.Bind(Data, Actions, Events);
            var boss = Monsters.Monsters.Single(m => m.IsBoss);
            Aim(Layout.BossSpawn + Vector3.back * 9.6f, Layout.BossSpawn + Vector3.up * 2.4f);
            boss.Engage();
            for (int i = 0; i < 8; i++) yield return null;
            yield return end;
            Require(boss.IsAlive && Data.Target?.Rank == MonsterRank.Boss, "live boss");
            Capture(directory, "05-act3-cinderforge-boss");

            Travel(ActId.Sanctuary);
            Hero.Inventory.Clear();
            PrepareBuild();
            ShowPanel(PanelId.Inventory);
            UI.SelectItem(0);
            yield return null;
            yield return end;
            Capture(directory, "06-inventory-paperdoll-tooltips");
            ShowPanel(PanelId.Gems);
            UI.SelectSkill(0);
            yield return null;
            yield return end;
            Capture(directory, "07-skill-gems-support-links");
            ShowPanel(PanelId.Passives);
            UI.SelectNode(40);
            yield return null;
            yield return end;
            Capture(directory, "08-passive-constellation-web");
        }

        void PrepareBuild()
        {
            ProgressionService.GainXP(Hero, 14500);
            Hero.Gold = 1740;
            for (int i = 0; i < GameLimits.EquipmentSlots; i++)
                Hero.Equipment[i] = items.Generate(24, i % 3 == 0 ? Rarity.Legendary : Rarity.Rare, (Slot)i);
            Hero.Equipment[0] = items.Legendary(24, LegendaryPower.ChainLightningOnCrit);
            Hero.Inventory.Add(items.Legendary(27, LegendaryPower.ExtraBoneSentinel, true));
            for (int i = 0; i < 24; i++) Hero.Inventory.Add(items.Generate(25, (Rarity)(i % 5)));
            foreach (var id in new[] { 0, 1, 2, 3, 4, 8, 9, 12, 13, 14, 16, 17, 20, 24, 28, 29, 32, 40, 44 })
                Require(PassiveTree.TryAllocate(Hero, id), "allocate " + id);
            RefreshStats();
            ShowPanel(PanelId.Gems);
            foreach (var id in new[] { SkillId.ChainLightning, SkillId.GlacialSpike, SkillId.RaiseBoneSentinel })
            {
                InventoryService.BuyGem(Hero, id);
                Socket((SkillSlot)(Hero.Skills.Count - 1), id);
            }
            foreach (var id in new[] { SupportGemId.Chain, SupportGemId.AddedFireDamage, SupportGemId.GreaterArea,
                SupportGemId.AddedColdDamage, SupportGemId.FasterAttacksCasting, SupportGemId.Pierce })
                InventoryService.BuyGem(Hero, id);
            Actions.Link(SkillSlot.LMB, SupportGemId.Chain);
            Actions.Link(SkillSlot.LMB, SupportGemId.AddedFireDamage);
            Actions.Link(SkillSlot.RMB, SupportGemId.GreaterArea);
            Actions.Link(SkillSlot.RMB, SupportGemId.AddedColdDamage);
            Actions.Link(SkillSlot.E, SupportGemId.Chain);
            Actions.Link(SkillSlot.R, SupportGemId.Pierce);
            Actions.Link(SkillSlot.F, SupportGemId.FasterAttacksCasting);
            Combat.RestoreFull();
            UI.Bind(Data, Actions, Events);
        }

        static void Capture(string directory, string name)
        {
            Require(Screen.width == 1280 && Screen.height == 720, "resolution");
            var frame = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            frame.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            File.WriteAllBytes(Path.Combine(directory, name + ".png"), frame.EncodeToPNG());
            Destroy(frame);
            Debug.Log("Captured " + name);
        }
    }
}
