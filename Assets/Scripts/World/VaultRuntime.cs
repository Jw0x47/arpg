using System;
using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;
using static UnityEngine.Vector3;
using UseKind = Ashenfall.Core.VaultInteractionKind;

namespace Ashenfall.World
{
    public sealed partial class WorldRuntime
    {
        public Pose OmegaShowcase { get; private set; }
        public bool LodestoneEnabled => lodestone && lodestone.Available;

        sealed class Cage
        {
            public WorldTarget Target;
            public int Remaining;
            public bool Activated, Finished;
            public float Delay;
        }

        sealed class Trial
        {
            public WorldObject Prop;
            public int RemainingWaves, Size, Living;
        }

        readonly List<Cage> cages = new();
        readonly Dictionary<MonsterSpawnData, Trial> defenders = new();
        readonly List<WorldObject> vaultChests = new();
        readonly List<(GameObject source, HunterBeaconData beacon)> markers = new();
        WorldObject lodestone;
        GameObject guardianMarker;
        int touchingPad = -1;

        void Mark(GameObject source, UseKind kind, string label, float height, VaultChestKind chest = default)
        {
            markers.Add((source,new HunterBeaconData { Kind = kind, ChestKind = chest, Label = label,
                Position = source.transform.position + up*height }));
        }

        // Caller owns the list. Refill during a pulse to remove consumed targets without allocating per frame.
        public void CollectHunterBeacons(HunterFilter filter, List<HunterBeaconData> output)
        {
            output.Clear();
            foreach (var (source,beacon) in markers)
            {
                if (!source || !source.activeInHierarchy) continue;
                bool match = filter switch
                {
                    HunterFilter.All => true,
                    HunterFilter.Objectives => beacon.Kind is UseKind.Monolith or UseKind.Brazier or UseKind.Lodestone
                        or UseKind.ScavengerAltar or UseKind.ExtractionPortal ||
                        beacon.Kind == UseKind.Guardian && Layout.Objective == VaultObjectiveKind.GuardianHunt,
                    HunterFilter.Spawners => beacon.Kind == UseKind.Spawner,
                    HunterFilter.Ornate => beacon.Kind == UseKind.Chest && beacon.ChestKind == VaultChestKind.Ornate,
                    HunterFilter.Gilded => beacon.Kind == UseKind.Chest && beacon.ChestKind == VaultChestKind.Gilded,
                    HunterFilter.Living => beacon.Kind == UseKind.Chest && beacon.ChestKind == VaultChestKind.Living,
                    _ => false
                };
                if (match) output.Add(beacon);
            }
        }

        void Signal(UseKind kind, int index, Vector3 p) =>
            bus.Publish(new VaultInteractionEvent { Kind = kind, Index = index, Position = p });

        WorldObject Bind(Stonework s, UseKind kind, int index, string label, float height,
            WorldObjectKind type = WorldObjectKind.Vault)
        {
            s.FinishMesh();
            var obj = Add(s,type,label,null,height);
            obj.VaultKind = kind;
            obj.VaultIndex = index;
            obj.Use = _ => UseVault(obj);
            if (kind != UseKind.BountyTable)
                Mark(obj.gameObject,kind,label,height,kind == UseKind.Chest ? Layout.Chests[index].Kind : default);
            return obj;
        }

        void BountyTable()
        {
            var table = new Stonework(Palette,transform,"Bounty Table",new Vector3(-2.7f,0,.6f),-24);
            WorldSculpture.Table(table);
            Bind(table,UseKind.BountyTable,-1,"Bounty Table",2.9f,WorldObjectKind.BountyTable);
        }

        public Pose VaultView(int roomIndex)
        {
            var room = Layout.Rooms[roomIndex];
            var eye = room.Center + new Vector3(1,1.72f,-13);
            var aim = room.Center + new Vector3(7,4,-3);
            if (room.Tier == VaultRoomTier.Boss)
            {
                eye = room.Center + new Vector3(0,1.72f,-10);
                aim = Layout.BossSpawn + up*2.65f;
            }
            else if (room.Tier == VaultRoomTier.Omega)
            {
                if (room.Template == VaultRoomTemplate.MotherlodeOmega)
                {
                    eye = room.Center + new Vector3(-10,-4.28f,1);
                    aim = room.Center + new Vector3(-11,-3,10);
                }
                else
                {
                    bool living = room.Template == VaultRoomTemplate.LivingCanopyOmega;
                    eye = room.Center + (living ? new Vector3(-6,14.72f,-9) : new Vector3(2.5f,15.5f,-9));
                    aim = room.Center + (living ? new Vector3(-10,14.4f,-2) : new Vector3(1.9f,13.56f,-2));
                }
            }
            return new Pose(eye,Quaternion.LookRotation(aim-eye));
        }

        void BuildVault()
        {
            for (int i = 0; i < Layout.Rooms.Count; ++i)
            {
                switch (Layout.Rooms[i].Tier)
                {
                    case VaultRoomTier.Common when i == 1: Showcase = VaultView(i); break;
                    case VaultRoomTier.Omega: OmegaShowcase = VaultView(i); break;
                    case VaultRoomTier.Boss: BossShowcase = VaultView(i); break;
                }
            }
            for (int i = 0; i < Layout.Updrafts.Count; ++i)
            {
                var pad = new Stonework(Palette,transform,"Arcane Updraft",Layout.Updrafts[i].Position);
                WorldSculpture.Pad(pad);
                pad.FinishMesh();
                Mark(pad.Root.gameObject,UseKind.Updraft,"Updraft",.5f);
            }
            for (int i = 0; i < Layout.DungeonDoors.Count; ++i)
            {
                var door = new Stonework(Palette,transform,"Skull Gate",Layout.DungeonDoors[i].Position);
                WorldSculpture.SkullDoor(door);
                Bind(door,UseKind.DungeonDoor,i,"Unseal Champion chamber",2.6f);
            }
            for (int i = 0; i < Layout.Spawners.Count; ++i)
            {
                var data = Layout.Spawners[i];
                var s = new Stonework(Palette,transform,"Runic Cage",data.Position);
                WorldSculpture.Cage(s,data.Champion);
                s.FinishMesh();
                var t = s.Root.gameObject.AddComponent<WorldTarget>();
                var cage = new Cage { Target = t, Remaining = data.WaveBudget };
                cages.Add(cage);
                targets.Add(t);
                t.SpawnerIndex = i;
                t.Initialize(TargetKind.Spawner,bus,_ => FinishCage(cage,SpawnerEventKind.Shattered));
                t.gameObject.SetActive(data.DungeonDoorIndex < 0);
                Mark(t.gameObject,UseKind.Spawner,data.Champion ? "Champion Cage" : "Runic Cage",2.7f);
            }
            for (int i = 0; i < Layout.Chests.Count; ++i)
            {
                var chest = Layout.Chests[i];
                string label = $"{chest.Kind} Chest";
                var s = new Stonework(Palette,transform,label,chest.Position);
                WorldSculpture.Reliquary(s,chest.Kind);
                var obj = Bind(s,UseKind.Chest,i,label,1.7f,WorldObjectKind.Chest);
                vaultChests.Add(obj);
                obj.gameObject.SetActive(chest.DungeonDoorIndex < 0 && chest.AltarIndex < 0);
            }
            for (int i = 0; i < Layout.Pois.Count; ++i)
            {
                var poi = Layout.Pois[i];
                if (poi.Kind is PoiKind.Combat or PoiKind.Treasure) continue; // Marked by their cages/chests.
                var (kind,label) = poi.Kind switch
                {
                    PoiKind.CoinPile => (UseKind.CoinPile,"Gold Pile"),
                    PoiKind.VaultOre => (UseKind.VaultOre,"Vault Ore"),
                    _ => (UseKind.Hourglass,"Clockwork Hourglass • +90s")
                };
                var s = new Stonework(Palette,transform,label,poi.Position);
                WorldSculpture.Relic(s,kind,default);
                Bind(s,kind,i,label,kind == UseKind.Hourglass ? 2.5f : 1.1f);
            }
            for (int i = 0; i < Layout.Altars.Count; ++i)
            {
                var data = Layout.Altars[i];
                string label = $"Trial of {data.Patron} • {data.RequiredKills} kills";
                var s = new Stonework(Palette,transform,label,data.Position);
                WorldSculpture.Relic(s,UseKind.PatronAltar,data.Patron);
                Bind(s,UseKind.PatronAltar,i,label,2.8f);
            }
            for (int i = 0; i < Layout.ObjectiveProps.Count; ++i)
            {
                var prop = Layout.ObjectiveProps[i];
                string label = prop.Kind switch
                {
                    UseKind.ExtractionPortal => "Extract • Return to Emberhold",
                    UseKind.Monolith => "Ignite Monolith",
                    UseKind.Brazier => "Light & defend Brazier",
                    UseKind.ScavengerAltar => "Scavenger Altar",
                    UseKind.Lodestone => "Purple Lodestone",
                    _ => "Guardian"
                };
                var s = new Stonework(Palette,transform,label,prop.Position);
                if (prop.Kind == UseKind.Guardian)
                {
                    guardianMarker = s.Root.gameObject;
                    Mark(guardianMarker,prop.Kind,label,3);
                    continue;
                }
                bool portal = prop.Kind == UseKind.ExtractionPortal;
                if (portal) WorldSculpture.Portal(s,false);
                else WorldSculpture.Relic(s,prop.Kind,default);
                var obj = Bind(s,prop.Kind,i,label,2.6f,portal ? WorldObjectKind.Exit : WorldObjectKind.Vault);
                if (prop.Kind == UseKind.Lodestone)
                {
                    lodestone = obj;
                    obj.gameObject.SetActive(false);
                }
            }
        }

        public void EnableLodestone()
        {
            if (lodestone && lodestone.Use != null) lodestone.gameObject.SetActive(true);
        }

        void UseVault(WorldObject obj)
        {
            var kind = obj.VaultKind.Value;
            int index = obj.VaultIndex;
            var p = obj.transform.position;
            if (hooks.Spawn == null && kind is (UseKind.PatronAltar or UseKind.Brazier)) return;
            if (kind is not (UseKind.BountyTable or UseKind.ExtractionPortal or UseKind.ScavengerAltar))
            {
                obj.Use = null; // Consume before publishing to the synchronous session bus.
                if (kind is not (UseKind.Brazier or UseKind.PatronAltar or UseKind.Monolith))
                    obj.gameObject.SetActive(false);
            }
            if (kind is UseKind.Chest or UseKind.CoinPile or UseKind.VaultOre)
            {
                bus.Publish(new VaultLootEvent { Kind = kind, Index = index, Position = p,
                    ChestKind = kind == UseKind.Chest ? Layout.Chests[index].Kind : default });
                return;
            }
            Signal(kind,index,p);
            if (!isActiveAndEnabled) return;
            switch (kind)
            {
                case UseKind.DungeonDoor:
                    for (int i = 0; i < cages.Count; ++i)
                        if (Layout.Spawners[i].DungeonDoorIndex == index) cages[i].Target.gameObject.SetActive(true);
                    RevealChests(index,true);
                    break;
                case UseKind.Monolith:
                    Ignite(obj);
                    break;
                case UseKind.Brazier:
                    Ignite(obj);
                    Defend(new Trial { Prop = obj, RemainingWaves = Layout.ObjectiveProps[index].DefenseWaves, Size = 3 });
                    break;
                case UseKind.PatronAltar:
                    Defend(new Trial { Prop = obj, RemainingWaves = 1, Size = Layout.Altars[index].RequiredKills });
                    break;
            }
        }

        void Ignite(WorldObject obj)
        {
            var s = new Stonework(Palette,obj.transform,"Sacred fire",up*(obj.VaultKind == UseKind.Monolith ? 4 : 1.85f));
            s.Pillar(zero,.59f,.01f,2.1f,Finish.Flame,6);
            s.Pillar(zero,.67f,.01f,1.2f,Finish.Heart,5);
            s.FinishMesh();
            markers.RemoveAll(m => m.source == obj.gameObject);
        }

        void RevealChests(int index, bool door)
        {
            for (int i = 0; i < vaultChests.Count; ++i)
            {
                var data = Layout.Chests[i];
                if ((door ? data.DungeonDoorIndex : data.AltarIndex) == index)
                    vaultChests[i].gameObject.SetActive(true);
            }
        }

        public void TickVault(float deltaTime)
        {
            if (!Layout.IsVault || !hooks.Player || Paused || !isActiveAndEnabled || deltaTime <= 0) return;
            var p = hooks.Player.position;
            int pad = -1;
            for (int i = 0; i < Layout.Updrafts.Count; ++i)
            {
                var d = p - Layout.Updrafts[i].Position;
                if (d.y >= -.22f && d.y <= .38f && d.x*d.x+d.z*d.z <= 1.44f) { pad = i; break; }
            }
            int last = touchingPad;
            touchingPad = pad;
            if (pad >= 0 && pad != last) Signal(UseKind.Updraft,pad,Layout.Updrafts[pad].Position);
            if (LodestoneEnabled && (lodestone.transform.position-p).sqrMagnitude <= 2.25f)
            {
                lodestone.Interact(hooks.Player.gameObject);
                return;
            }
            for (int i = 0; i < cages.Count; ++i)
            {
                var cage = cages[i];
                if (!cage.Target.IsAlive || cage.Finished) continue;
                var data = Layout.Spawners[i];
                if (!cage.Activated)
                {
                    if ((data.Position-p).sqrMagnitude > data.ActivationRadius*data.ActivationRadius) continue;
                    cage.Activated = true;
                    Report(cage,SpawnerEventKind.Activated);
                }
                if (cage.Finished || (cage.Delay -= deltaTime) > 0) continue;
                if (cage.Remaining == 0) { FinishCage(cage,SpawnerEventKind.Fizzled); continue; }
                cage.Delay = 4;
                --cage.Remaining;
                Report(cage,SpawnerEventKind.Wave);
                for (int j = 0; j < data.WaveSize && !cage.Finished; ++j)
                    hooks.Spawn?.Invoke(Enemy(data.Position,j,data.WaveSize,data.Champion && j == 0));
            }
        }

        void Report(Cage cage, SpawnerEventKind kind)
        {
            int index = cage.Target.SpawnerIndex;
            bus.Publish(new SpawnerEvent { Kind = kind, SpawnerIndex = index,
                WavesRemaining = cage.Remaining, Position = Layout.Spawners[index].Position });
        }

        void FinishCage(Cage cage, SpawnerEventKind kind)
        {
            if (cage.Finished) return;
            cage.Finished = true;
            cage.Target.gameObject.SetActive(false);
            Report(cage,kind);
        }

        MonsterSpawnData Enemy(Vector3 center, int j, int count, bool champion)
        {
            // A 2m circle fits on the narrowest occupied gallery. Rotate away from props and walls.
            Vector3 p = center;
            for (int attempt = 0; attempt < 12; ++attempt)
            {
                var next = center + Quaternion.Euler(0,360f*j/count+30*attempt,0)*forward*2;
                if (!Physics.Raycast(next+up*.4f,down,.7f,~0,QueryTriggerInteraction.Ignore) ||
                    Physics.CheckCapsule(next+up*.5f,next+up*1.6f,.44f,~0,QueryTriggerInteraction.Ignore)) continue;
                p = next;
                break;
            }
            var monster = new MonsterSpawnData { Position = p, Archetype = (MonsterArchetype)rng.Range(0,12),
                Rank = champion ? MonsterRank.Champion : MonsterRank.Normal };
            if (champion) monster.Affixes.Add((EliteAffix)rng.Range(0,9));
            return monster;
        }

        void Defend(Trial trial)
        {
            trial.Living = trial.Size;
            --trial.RemainingWaves;
            hooks.Notify?.Invoke($"{trial.Prop.name} • Defeat the guardians");
            for (int j = 0; j < trial.Size; ++j)
            {
                var unit = Enemy(trial.Prop.transform.position,j,trial.Size,j == 0);
                defenders.Add(unit,trial);
                hooks.Spawn(unit);
            }
        }

        void VaultKill(MonsterSpawnData unit)
        {
            if (unit.Rank == MonsterRank.Boss && guardianMarker) guardianMarker.SetActive(false);
            if (!defenders.Remove(unit,out var trial) || --trial.Living > 0) return;
            if (trial.RemainingWaves > 0) { Defend(trial); return; }
            int index = trial.Prop.VaultIndex;
            if (trial.Prop.VaultKind == UseKind.Brazier) hooks.BrazierCompleted?.Invoke(index);
            else
            {
                trial.Prop.gameObject.SetActive(false);
                RevealChests(index,false);
                hooks.PatronCompleted?.Invoke(index);
            }
        }
    }
}
