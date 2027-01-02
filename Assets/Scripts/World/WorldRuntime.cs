using System;
using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;
using static UnityEngine.Vector3;
using static Ashenfall.World.Finish;

namespace Ashenfall.World
{
    public sealed class WorldHooks
    {
        public Action<string,string,Vector3> SourceOpened;
        public Transform Player;
        public Action<Transform, string> Npc;
        public Action<MonsterSpawnData> Spawn;
        public Action<Vector3, MonsterRank> Reward;
        public Func<ItemData, bool> Pickup;
        public Func<Vector3, bool> LivingGuard;
        public Func<int> ToolTier;
        public Func<string, int, bool> CollectResource;
        public Func<string, ItemData> RollEquipment;
        public Func<bool> CanAutoPickup;
        public Func<float> PickupRadius;
        public Action<string> Notify;
        public Action<int> BrazierCompleted; // ObjectiveProps index, after final wave or 8s hold
        public Action<int> PatronCompleted;  // Altars index, after trial kills or 8s hold
    }

    public sealed partial class WorldRuntime : MonoBehaviour
    {
        public DungeonLayoutData Layout { get; private set; }
        public IReadOnlyList<WorldObject> Objects => objects;
        public IReadOnlyList<WorldTarget> Targets => targets;
        public IReadOnlyList<WorldLoot> Loot => loot;
        public bool FortuneActive => fortune > 0;
        public bool GateOpen => !gate || !gate.gameObject.activeSelf;
        public float RiftProgress => required == 0 ? 0 : Mathf.Clamp01(kills / (float)required);
        public LootFilterLevel Filter { get; private set; }
        public bool Paused;
        public Color Background => harvestMaterials.Count > 0 ? HarvestSky : Palette.Fog;
        public Pose Showcase { get; private set; }
        public Pose BossShowcase { get; private set; }

        internal WorldPalette Palette { get; private set; }
        readonly List<WorldObject> objects = new();
        readonly List<WorldTarget> targets = new();
        readonly List<WorldLoot> loot = new();
        readonly HashSet<MonsterSpawnData> pending = new(), wave = new();
        readonly Mesh[] beams = new Mesh[6];
        IGameEventBus bus;
        WorldHooks hooks;
        WorldObject gate, exit, cursed;
        MonsterSpawnData guardian, warden;
        DeterministicRng rng;
        int required, kills, waveIndex;
        float fortune, conduit, pulse, hazardTimer;
        readonly List<Vector3> hazards = new();
        Action restoreLighting;

        static Action CaptureLighting()
        {
            var ambient = RenderSettings.ambientMode;
            var light = RenderSettings.ambientLight;
            var fog = RenderSettings.fog;
            var mode = RenderSettings.fogMode;
            var tint = RenderSettings.fogColor;
            var density = RenderSettings.fogDensity;
            return () =>
            {
                RenderSettings.ambientMode = ambient;
                RenderSettings.ambientLight = light;
                RenderSettings.fog = fog;
                RenderSettings.fogMode = mode;
                RenderSettings.fogColor = tint;
                RenderSettings.fogDensity = density;
            };
        }

        public static WorldRuntime Build(DungeonLayoutData layout, IGameEventBus bus, WorldHooks hooks)
        {
            if (layout == null || layout.Rooms.Count == 0) throw new ArgumentException(nameof(layout));
            if (bus == null) throw new ArgumentNullException(nameof(bus));
            var w = new GameObject(layout.Act.ToString()).AddComponent<WorldRuntime>();
            w.Layout = layout;
            w.bus = bus;
            w.hooks = hooks ?? new WorldHooks();
            w.rng = new DeterministicRng(layout.Seed);
            w.Palette = new WorldPalette(layout.Act, layout.IsVault ? layout.Theme : null);
            w.restoreLighting = CaptureLighting();
            new Architecture(w).Build();
            if (layout.Act == ActId.Sanctuary) w.Sanctuary();
            else if (layout.IsVault) w.BuildVault();
            else w.Dungeon();
            bus.Subscribe<MonsterKilledEvent>(w.OnKill);
            Physics.SyncTransforms();
            return w;
        }

        void OnDisable()
        {
            restoreLighting?.Invoke();
            restoreLighting = null;
        }

        void OnDestroy()
        {
            bus?.Unsubscribe<MonsterKilledEvent>(OnKill);
            Palette?.Dispose();
            foreach (var material in harvestMaterials.Values) WorldPalette.Release(material);
        }

        public void Clear()
        {
            bus.Unsubscribe<MonsterKilledEvent>(OnKill);
            gameObject.SetActive(false);
            WorldPalette.Release(gameObject);
        }

        WorldObject Add(Stonework s, WorldObjectKind kind, string prompt, Action<GameObject> use, float height = 1.4f)
        {
            var obj = s.Root.gameObject.AddComponent<WorldObject>();
            obj.Kind = kind;
            obj.Prompt = prompt;
            obj.Use = use;
            obj.LabelHeight = height;
            objects.Add(obj);
            return obj;
        }

        void Open(PanelId panel) => bus.Publish(new PanelRequestedEvent { Panel = panel });

        public WorldObject Focus(Transform eye, float distance = 4.5f)
        {
            WorldObject best = null;
            float score = float.NegativeInfinity;
            foreach (var obj in objects)
            {
                if (!obj || !obj.Available) continue;
                var aim = obj.Kind == WorldObjectKind.Loot ? obj.LabelPosition :
                    obj.transform.position + up * Mathf.Min(obj.LabelHeight * .65f, 1.55f);
                var delta = aim - eye.position;
                float range = delta.magnitude;
                if (range > distance) continue;
                float dot = Dot(eye.forward, delta.normalized);
                if (dot < (range < 2 ? .05f : .66f)) continue;
                // For clustered boss drops, precise aim wins over proximity.
                float weight = dot >= .995f ? dot : dot - range * .08f;
                // Use the same centre as the loot prompt. At indistinguishable
                // angles the gear beam takes precedence over cosmetic-sized debris.
                if (Layout.IsHarvest && dot > .99999f && obj.Kind == WorldObjectKind.Loot &&
                    obj.TryGetComponent<WorldLoot>(out _)) weight += .00002f;
                if (weight <= score) continue;
                if (Physics.Raycast(eye.position, delta, out var hit, range, ~0, QueryTriggerInteraction.Ignore)
                    && hit.transform != obj.transform && hit.transform != hooks.Player) continue;
                best = obj;
                score = weight;
            }
            return best;
        }

        void Sanctuary()
        {
            Showcase = new Pose(Layout.PlayerSpawn + up * 1.7f, Quaternion.Euler(-6,0,0));
            BountyTable();
            string[] names = { "Brom", "Lyra", "Vesper", "Quartermaster" };
            string[] prompts = { "Forge-Master Brom • Craft & salvage", "Lyra • Vault Abilities & Augments", "Vesper • Gamble", "Quartermaster • Trade" };
            PanelId[] panels = { PanelId.Crafting, PanelId.Gems, PanelId.Gambling, PanelId.Vendor };
            for (int i = 0; i < names.Length; i++)
            {
                var position = Architecture.Vendors[i];
                var booth = new Stonework(Palette,transform,names[i],position,position.x < 0 ? 125 : -125);
                if (hooks.Npc != null) hooks.Npc(booth.Root,names[i]);
                else
                {
                    WorldSculpture.Vendor(booth,i % 2 == 0 ? Cloth : Iron);
                    booth.FinishMesh();
                }
                booth.Solid(up,new Vector3(.91f,2,.8f));
                var panel = panels[i];
                Add(booth,WorldObjectKind.Npc,prompts[i],_ => Open(panel),2.3f);
            }
            var stash = new Stonework(Palette,transform,"Shared Stash",new Vector3(-4.9f,0,-4),65);
            WorldSculpture.Chest(stash,false);
            stash.FinishMesh();
            Add(stash,WorldObjectKind.Stash,"Shared Stash",_ => Open(PanelId.Stash));
            Portal(Layout.Exit,WorldObjectKind.Waypoint,"Vault Portal",
                _ => Signal(VaultInteractionKind.VaultPortal,-1,Layout.Exit)).VaultKind = VaultInteractionKind.VaultPortal;
            Portal(new Vector3(5.6f,0,-4),WorldObjectKind.MapDevice,"Vault Altar",_ => Open(PanelId.MapDevice),-75);
            for (int i = -1; i <= 1; i++)
                Target(new Vector3(i * 3.6f,0,-12),TargetKind.Dummy);
        }

        WorldObject Portal(Vector3 p, WorldObjectKind kind, string prompt, Action<GameObject> action, float yaw = 0)
        {
            var portal = new Stonework(Palette,transform,prompt,p,yaw);
            WorldSculpture.Portal(portal,kind == WorldObjectKind.MapDevice);
            portal.FinishMesh();
            return Add(portal,kind,prompt,action,2);
        }

        void Dungeon()
        {
            Vector3 At(int room, float x, float z) => Layout.Rooms[room].Center + new Vector3(x,0,z);
            Showcase = new Pose(At(1,0,-8.5f) + up * 1.67f, Quaternion.identity);
            BossShowcase = new Pose(Layout.BossSpawn + back * 9 + up * 1.7f, Quaternion.Euler(-5,0,0));
            foreach (var unit in Layout.Spawns)
            {
                if (unit.Rank == MonsterRank.Boss) guardian = unit;
                else if (unit.Archetype != MonsterArchetype.TreasureGoblin)
                {
                    pending.Add(unit);
                    if (unit.Rank == MonsterRank.Rare) warden = unit;
                }
            }
            if (Layout.Act == ActId.AstralRift) required = Mathf.CeilToInt(pending.Count * .72f);
            foreach (var link in Layout.Connections)
            {
                var p = (link.Start + link.End) * .5f;
                float yaw = Quaternion.LookRotation(link.End - link.Start).eulerAngles.y;
                if (link.Type == ConnectionType.SecretWall) Target(p,TargetKind.SecretWall,yaw);
                if (link.Type != ConnectionType.BossGate) continue;
                var bars = new Stonework(Palette,transform,"Portcullis",p,yaw);
                for (int j = -6; j <= 6; j++)
                {
                    bars.Pillar(right * (j * .48f),.09f,.1f,7,Iron);
                    bars.Pillar(right * (j * .48f) + up * 6.6f,.17f,.01f,.68f,Gold);
                }
                for (int j = 0; j < 4; j++)
                    bars.Box(up * (j * 2 + .3f),new Vector3(6,.24f,.3f),Bronze);
                bars.Box(up * 2.35f,new Vector3(1.3f,1.3f,.48f),Gold,tilt:45);
                bars.Box(up * 2.35f,new Vector3(1,1,.52f),Coal,tilt:45);
                bars.Solid(up * 3.5f,new Vector3(6,7,.55f));
                bars.FinishMesh();
                string prompt = required > 0 ? "Slay monsters to fill the Rift" : "Defeat the rare warden";
                gate = Add(bars,WorldObjectKind.BossGate,prompt,_ => hooks.Notify?.Invoke(prompt),2);
            }
            exit = Portal(Layout.Exit,WorldObjectKind.Exit,guardian == null ? "Descend to floor 2" : "Return to Emberhold",
                _ => bus.Publish(new TravelRequestedEvent
                {
                    Act = guardian == null ? Layout.Act : ActId.Sanctuary, Floor = guardian == null ? 2 : 1
                }));
            if (guardian != null) exit.gameObject.SetActive(false);

            int first = rng.Range(0,5);
            Shrine(At(0,-4,2), (ShrineType)first);
            Shrine(At(1,5,5), (ShrineType)((first+1)%5));
            Shrine(At(2,4,5), (ShrineType)((first+2)%5));
            Shrine(At(4,-5,-5), (ShrineType)((first+3)%5));
            Shrine(At(6,-5,5), (ShrineType)((first+4)%5));
            Chest(At(1,-5,5),false);
            Chest(At(7,0,0),false);
            Chest(At(6,0,0),true);
            if (Layout.Rooms.Count > 8) Chest(At(8,4,4),false);
            foreach (int i in new[] { 1, 4, 6 })
            {
                Target(At(i,-5,-3), TargetKind.Barrel);
                Target(At(i,5,-4), TargetKind.Crate);
                Target(At(i,5.4f,-2.5f), TargetKind.Urn);
                if (Layout.Waystone?.Modifiers.Contains(WaystoneModifier.ElementalHazards) == true)
                {
                    var center = At(i,0,1);
                    hazards.Add(center);
                    var s = new Stonework(Palette,transform,"Scorching sigil",center);
                    s.Ring(up * .06f,2.3f,.13f,.04f,Coal,16,true);
                    s.Ring(up * .06f,1,.08f,.04f,Flame,6,true);
                    s.FinishMesh();
                }
            }
        }

        void Target(Vector3 p, TargetKind kind, float yaw = 0)
        {
            var s = new Stonework(Palette,transform,kind.ToString(),p,yaw);
            WorldSculpture.Target(s,kind);
            s.FinishMesh();
            var target = s.Root.gameObject.AddComponent<WorldTarget>();
            targets.Add(target);
            target.Initialize(kind,bus,hit =>
            {
                if (kind == TargetKind.Barrel)
                    Blast(p + up * .6f,4.5f,Element.Fire,55 + 8 * (int)Layout.Act,hit.Source,false);
                else if (kind == TargetKind.SecretWall) hooks.Notify?.Invoke("Secret vault discovered");
                else hooks.Reward?.Invoke(p,MonsterRank.Normal);
            });
        }

        void Shrine(Vector3 p, ShrineType type)
        {
            var s = new Stonework(Palette,transform,type.ToString(),p);
            WorldSculpture.Shrine(s,type);
            s.FinishMesh();
            var shrine = Add(s,WorldObjectKind.Shrine,type == ShrineType.ConduitLightning ? "Conduit Lightning Shrine" : $"{type} Shrine", actor =>
            {
                s.Root.gameObject.SetActive(false);
                float duration = type == ShrineType.Invulnerability ? 8 : 30;
                if (type == ShrineType.Fortune) fortune = duration;
                if (type == ShrineType.ConduitLightning)
                {
                    if (!hooks.Player && actor) hooks.Player = actor.transform;
                    conduit = duration;
                    pulse = 0;
                }
                bus.Publish(new ShrineActivatedEvent { Shrine = type, Duration = duration });
            },3.2f);
            shrine.Shrine = type;
        }

        void Chest(Vector3 p, bool curse)
        {
            var s = new Stonework(Palette,transform,curse ? "Cursed chest" : "Chest",p);
            WorldSculpture.Chest(s,curse);
            s.FinishMesh();
            if (!curse)
            {
                Add(s,WorldObjectKind.Chest,"Open chest",_ =>
                {
                    s.Root.gameObject.SetActive(false);
                    hooks.Reward?.Invoke(p,MonsterRank.Champion);
                });
            }
            else cursed = Add(s,WorldObjectKind.CursedChest,"Cursed chest • Survive three waves",_ =>
            {
                if (hooks.Spawn == null) return;
                cursed.Use = null;
                NextWave();
            });
        }

        void NextWave()
        {
            var center = cursed.transform.position;
            if (++waveIndex > 3)
            {
                cursed.gameObject.SetActive(false);
                hooks.Reward?.Invoke(center,MonsterRank.Rare);
                hooks.Notify?.Invoke("Curse lifted");
                return;
            }
            hooks.Notify?.Invoke($"Cursed chest • Wave {waveIndex}/3");
            var pack = new List<MonsterSpawnData>();
            for (int j = 0; j < waveIndex + 2; j++)
            {
                var data = new MonsterSpawnData
                {
                    Position = center + Quaternion.Euler(0,360f*j/(waveIndex+2),0) * forward * 3.7f,
                    Archetype = (MonsterArchetype)rng.Range(0,12)
                };
                pack.Add(data);
                wave.Add(data);
            }
            foreach (var unit in pack) hooks.Spawn(unit);
        }

        void OnKill(MonsterKilledEvent e)
        {
            if (e.Monster == null || !isActiveAndEnabled) return;
            if (Layout.IsVault) { VaultKill(e.Monster); return; }
            if (wave.Remove(e.Monster) && wave.Count == 0) NextWave();
            if (e.Monster == guardian) exit.gameObject.SetActive(true);
            if (!pending.Remove(e.Monster) || GateOpen) return;
            if (required == 0 ? e.Monster != warden : ++kills < required) return;
            gate.gameObject.SetActive(false);
            hooks.Notify?.Invoke("The sealed gate opens");
            if (required > 0) hooks.Spawn?.Invoke(guardian);
        }

        void Update()
        {
            if (Paused || Time.deltaTime <= 0) return;
            fortune = Mathf.Max(0,fortune - Time.deltaTime);
            conduit = Mathf.Max(0,conduit - Time.deltaTime);
            if (!hooks.Player) return;
            if (Layout.IsVault) TickVault(Time.deltaTime);
            if (conduit > 0 && (pulse -= Time.deltaTime) <= 0)
            {
                pulse = .72f;
                Blast(hooks.Player.position + up,11,Element.Lightning,28 + 12 * (int)Layout.Act,hooks.Player.gameObject,true);
            }
            if (hazards.Count > 0 && (hazardTimer -= Time.deltaTime) <= 0)
            {
                hazardTimer = 1;
                foreach (var p in hazards)
                    if ((p - hooks.Player.position).sqrMagnitude <= 2.3f * 2.3f)
                        Blast(p,2.3f,Element.Fire,9 + Layout.Waystone.Tier,gameObject,false);
            }
        }

        void Blast(Vector3 center, float range, Element element, float amount, GameObject source, bool enemiesOnly)
        {
            var struck = new HashSet<IDamageable>();
            foreach (var c in Physics.OverlapSphere(center,range,~0,QueryTriggerInteraction.Ignore))
            {
                var target = c.GetComponentInParent<IDamageable>();
                if (target == null || !target.IsAlive || !struck.Add(target)) continue;
                if (enemiesOnly && (target.Faction != Faction.Enemy || target is WorldTarget)) continue;
                var point = c.ClosestPoint(center);
                var hit = new CombatHitInfo
                {
                    Source = source ? source : gameObject, Damage = amount, Knockback = enemiesOnly ? 0 : 5,
                    Element = element, Flags = HitFlags.LegendaryProc, Point = point,
                    Faction = target.Faction == Faction.Player ? Faction.Enemy : Faction.Player,
                    Direction = (point - center).normalized
                };
                var result = target.TakeDamage(hit);
                if (target.Faction != Faction.Player)
                    bus.Publish(new HitEvent { Hit = hit, Result = result, Target = target });
            }
        }

        public void SetFilter(LootFilterLevel level)
        {
            Filter = level;
            foreach (var l in loot)
                l.gameObject.SetActive(WorldLoot.Matches(l.Item.Rarity,level));
        }

        public LootFilterLevel CycleFilter()
        {
            SetFilter((LootFilterLevel)(((int)Filter + 1) % 4));
            return Filter;
        }

        Vector3 LandingPoint(Vector3 position, float aimHeight = .825f)
        {
            var origin = position + up * .52f;
            var direction = Quaternion.Euler(0,rng.NextFloat() * 360,0) * forward;
            float distance = .7f + rng.NextFloat() * 1.4f;
            if (Layout.IsHarvest)
                return StreetLanding(position, direction, distance, aimHeight);
            // Only use architecture as ground. A dying monster or another pickup
            // must never catch a drop above the floor or carry it into the void.
            foreach (var block in Physics.RaycastAll(origin,direction,distance,~0,QueryTriggerInteraction.Ignore))
                if (Ground(block.collider) || block.collider.GetComponent<WorldTarget>()?.Kind == TargetKind.SecretWall ||
                    block.collider.GetComponent<WorldObject>()?.Kind == WorldObjectKind.BossGate)
                    distance = Mathf.Min(distance,Mathf.Max(0,block.distance - .35f));
            var landing = position;
            float closest = float.MaxValue;
            const float probeHeight = 2;
            foreach (var hit in Physics.RaycastAll(origin + direction * distance + up * probeHeight,down,6,~0,QueryTriggerInteraction.Ignore))
                if (hit.distance < closest && hit.normal.y > .7f && Ground(hit.collider))
                {
                    closest = hit.distance;
                    landing = hit.point;
                }

            bool Ground(Collider c) => c.transform.IsChildOf(transform) && !c.GetComponent<WorldObject>() && !c.GetComponent<WorldTarget>();

            return landing;
        }

        public WorldLoot Drop(ItemData item, Vector3 position)
        {
            if (ItemData.IsEmpty(item)) throw new ArgumentException("A drop requires an item ID",nameof(item));
            var origin = position + up * .52f;
            var landing = LandingPoint(position);
            var s = new Stonework(Palette,transform,item.Name,origin);
            int index = (int)item.Rarity;
            if (!beams[index])
            {
                WorldSculpture.Beam(s,item.Rarity);
                beams[index] = s.FinishMesh();
            }
            else s.FinishMesh(beams[index]);
            s.Solid(up * .45f,new Vector3(.6f,.9f,.6f)).isTrigger = true;
            var drop = s.Root.gameObject.AddComponent<WorldLoot>();
            drop.Item = item;
            drop.World = this;
            drop.Hooks = hooks;
            drop.Origin = origin;
            drop.Landing = landing + up * .045f;
            drop.Interaction = Add(s,WorldObjectKind.Loot,item.Name,_ =>
            {
                if (hooks.Pickup == null || !hooks.Pickup(item)) return;
                drop.Collected = true;
                loot.Remove(drop);
                objects.Remove(drop.Interaction);
                drop.gameObject.SetActive(false);
                WorldPalette.Release(drop.gameObject);
            },.78f);
            loot.Add(drop);
            drop.gameObject.SetActive(WorldLoot.Matches(item.Rarity,Filter));
            bus.Publish(new LootDroppedEvent { Item = item, Position = drop.Landing });
            return drop;
        }
    }
}
