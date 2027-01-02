using System;
using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Items;
using Ashenfall.Presentation;
using Ashenfall.Progression;
using Ashenfall.UI;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.Game
{
    public sealed partial class AshenfallGameDirector
    {
        const float FieldDuration = 20 * 60;
        const string MarketClaim = "market/";
        HarvestDesign catalogue;
        SaveData departure;
        readonly HashSet<int> visited = new();
        bool InMarket(Vector3 p)
        {
            var room = Layout.Rooms[harvest.Start];
            var v = p-room.Center;
            return Mathf.Abs(v.x) <= room.Size.x*.5f && Mathf.Abs(v.z) <= room.Size.z*.5f;
        }

        void PrepareDistrict()
        {
            int seed = SaveData.ActiveDistrictSeed(Current.Seed, Hero.DistrictRoll);
            harvest = catalogue.ForSeed(seed);
            Data.Layout = harvest.CreateLayout(harvest.Seed);
            Data.Harvest = harvest;
            Data.DistrictNames = harvest.RoomNames;
            Data.DistrictFactions = harvest.RoomFactions;
            Data.Away = false;
            Data.DistrictSeconds = FieldDuration;
            Data.RunFinds = Data.RunKills = 0;
            Data.RunFailure = null;
            Data.ReturnPoint = Layout.PlayerSpawn + Vector3.right * 3;
            Data.ExtractionPoints.Clear();
            Data.ExtractionPoints.Add(Data.ReturnPoint);
            if (harvest.WildArchPoints != null) Data.ExtractionPoints.AddRange(harvest.WildArchPoints);
            visited.Clear();
            departure = null;
            var book = Data.Journal = new ExpeditionJournal { BeaconGoal = harvest.ObjectiveCount };
            book.ConfigureTargets(harvest.BeaconRoomNames, harvest.KeeperRoomName);
            book.Select = i =>
            {
                if (Data.Away || (uint)i >= book.Titles.Length || book != Data.Journal) return;
                book.Choice = i;
                Data.Contract = book.Titles[i];
                UpdateJournal();
            };
            book.Continue = () =>
            {
                if (book == Data.Journal && book.Banked && UI.Panel == PanelId.VaultSummary)
                    RestartDistrict(Current);
            };
            book.Choice = Hero.DistrictRoll % book.Titles.Length;
            Data.Contract = book.Titles[book.Choice];
            items = new ItemGenerator(harvest.Seed);
            rolls = new DeterministicRng(harvest.Seed ^ 8351);
        }

        int DistrictIndex(Vector3 p)
        {
            for (int i=0; i<Layout.Rooms.Count; i++)
            {
                var room = Layout.Rooms[i];
                var v = p-room.Center;
                if (Mathf.Abs(v.x) <= room.Size.x*.5f && Mathf.Abs(v.z) <= room.Size.z*.5f) return i;
            }
            return -1;
        }

        void InstallMarket()
        {
            Monsters.Sanctuary = InMarket;
            Combat.InSafety = () => InHarvest && InMarket(Rig.transform.position);
            World.RegisterMarket(Data.ReturnPoint, () =>
            {
                if (Data.Away) BankDistrict();
                else ShowPanel(PanelId.Bingo);
            }, () =>
            {
                if (Data.Away) UI.Notify("Secure your haul at the gold arch first.");
                else ShowPanel(PanelId.Stash);
            }, Hero.CompletedQuests, InMarket);
            World.RegisterWildArches(harvest.WildArchPoints, () =>
            {
                if (Data.Away) BankDistrict();
                else UI.Notify("Leave Market Square to start an expedition.");
            });
        }

        void SourceOpened(string id, string role, Vector3 position)
        {
            if (InMarket(position) && !Hero.CompletedQuests.Contains(MarketClaim+id))
                Hero.CompletedQuests.Add(MarketClaim+id);
            if (!Data.Away) return;
            var j = Data.Journal;
            j.Caches++;
            if (role=="discovery") j.Secrets++;
            if (role=="guarded") j.Treasuries++;
        }

        void RecordFind(string kind)
        {
            if (!Data.Away || !InHarvest || !Playing) return;
            var j = Data.Journal;
            Data.RunFinds++;
            switch (kind)
            {
                case "gear": j.Gear++; break;
                case "junk": j.Junk++; break;
                case "supplies": j.Supplies=true; break;
                case "materials": j.Dust=true; break;
                case "gold": j.Gold=true; break;
            }
        }

        void UpdateJournal()
        {
            var j = Data.Journal;
            bool wasReady = j.Ready;
            j.Beacons = World.HarvestObjectivesCompleted;
            j.Areas = visited.Count;
            j.UpdateMarks(Data.RunKills,Data.RunFinds);
            if (j.Ready && !wasReady && Data.Away) UI.Notify("Contract complete • Return to the market arch");
        }

        // Save the departure loadout before crediting any field rewards. No mid-run
        // save, salvage or crafting operation can bank unextracted items.
        void BeginDistrict()
        {
            var checkpoint = Copy(Current);
            if (!storage.Save(checkpoint))
            {
                Rig.Motor.Teleport(Layout.PlayerSpawn);
                Pause(GameState.Paused,PanelId.Pause);
                StorageError();
                return;
            }
            departure = checkpoint;
            Data.Away = true;
            Sound?.SetDungeon(true);
            World.SetReturnReady();
            UI.Notify(Data.Contract+"   •   20 minutes   •   B for journal");
        }

        static SaveData Copy(SaveData value) => JsonUtility.FromJson<SaveData>(JsonUtility.ToJson(value));

        public void TickDistrict(float seconds)
        {
            if (!InHarvest || !Playing || !Combat.IsAlive || !float.IsFinite(seconds) || seconds < 0) return;
            var p = Rig.transform.position;
            if (!Data.Away && !InMarket(p)) BeginDistrict();
            if (Data.Away)
            {
                int area = DistrictIndex(p);
                if (area >= 0 && area != harvest.Start) visited.Add(area);
                if (!Data.Options.RelaxedVaultTimer)
                {
                    float before = Data.DistrictSeconds;
                    Data.DistrictSeconds = Mathf.Max(0,before-seconds);
                    if (Data.DistrictSeconds <= 0) { FailDistrict(true); return; }
                    if ((before>180 && Data.DistrictSeconds<=180) || (before>60 && Data.DistrictSeconds<=60) ||
                        (before>15 && Data.DistrictSeconds<=15))
                    {
                        PublishHarvestAudio(Cue.ClockWarning);
                        UI.Notify("Time is short • Follow the map back to Market Square");
                    }
                }
            }
            UpdateJournal();
        }

        void FailDistrict(bool timeout)
        {
            if (!Playing) return;
            var reset = departure ?? Copy(Current);
            reset.Options = Current.Options;
            reset.Character.IsDead = reset.Character.Hardcore;
            if (reset.Character.IsDead) reset.Character.Life = 0;
            Hero.IsDead = true;
            Hero.Life = 0;
            Data.RunFailure = timeout ? "Time expired" : "Fallen in battle";
            Current = reset;
            departure = null;
            Data.Away = false;
            Sound?.SetDungeon(false);
            Pause(GameState.Dead);
            Save();
        }

        void RestartDistrict(SaveData save)
        {
            Rig.gameObject.SetActive(false);
            Destroy(Rig.gameObject);
            Rig = null;
            StartHero(save);
        }

        bool NearExtractionArch(Vector3 p)
        {
            if ((p - Data.ReturnPoint).sqrMagnitude <= 25f) return true;
            for (int i = 0; i < Data.ExtractionPoints.Count; i++)
                if ((p - Data.ExtractionPoints[i]).sqrMagnitude <= 25f) return true;
            return false;
        }

        public bool BankDistrict()
        {
            if (!InHarvest || !Playing || !Data.Away || !Combat.IsAlive || Data.DistrictSeconds<=0 ||
                !NearExtractionArch(Rig.transform.position)) return false;
            UpdateJournal();
            var j = Data.Journal;
            // Returning without taking on any risk never refreshes market supplies.
            if (j.Areas==0 || (Data.RunFinds==0 && Data.RunKills==0 && !j.Ready))
            {
                UI.Notify("Explore a district and collect a find before returning.");
                return false;
            }
            var candidate = Copy(Current);
            var hero = candidate.Character;
            hero.DistrictRoll = hero.DistrictRoll == int.MaxValue ? 0 : hero.DistrictRoll+1;
            j.Bonus = j.Ready ? 100 + (j.Choice==2 ? Math.Max(0,j.Lines-1)*25 : 0) : 0;
            j.Xp = Math.Min(100, j.Areas*10 + j.Treasuries*10) + (j.Ready ? 90 : 0);
            if (j.Ready)
            {
                hero.ExpeditionsWon++;
                var gear = new ItemGenerator(Layout.Seed ^ 0x742fab ^ j.Choice).Generate(hero.Level,Rarity.Rare);
                if (!InventoryService.TryAdd(hero,gear)) hero.PendingItems.Add(gear);
                j.Prize = gear.Name + (hero.PendingItems.Contains(gear) ? "   •   Reserved until you have space" : "");
            }
            hero.Gold += j.Bonus;
            ProgressionService.GainXP(hero,j.Xp);
            hero.CompletedQuests.RemoveAll(k => k != null && k.StartsWith(MarketClaim,StringComparison.Ordinal));
            if (!storage.Save(candidate)) return StorageError();
            Current = Data.Saves[candidate.SlotIndex] = candidate;
            Data.Hero = hero;
            departure = null;
            Data.Away = false;
            Sound?.SetDungeon(false);
            PublishHarvestAudio(Cue.ArchBank);
            j.Banked = true;
            Pause(GameState.Paused,PanelId.VaultSummary);
            return true;
        }
    }
}
