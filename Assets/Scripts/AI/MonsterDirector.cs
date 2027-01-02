using System;
using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Presentation;
using UnityEngine;

namespace Ashenfall.AI
{
    public sealed class MonsterDirector : MonoBehaviour
    {
        readonly List<MonsterActor> monsters = new();
        readonly List<MonsterHazard> hazards = new();
        readonly RaycastHit[] hits = new RaycastHit[32];
        DungeonLayoutData layout;
        Action<MonsterActor> buildModel;
        Material material;
        Transform container;
        int generation, spawnIndex;
        Vector3 brazier;
        float rushRemaining;
        const float RushRadius = 23f;

        public IReadOnlyList<MonsterActor> Monsters => monsters;
        public IReadOnlyList<MonsterHazard> Hazards => hazards;
        public SpatialNavigator3D Navigator { get; private set; }
        public IDamageable Player { get; private set; }
        public int Level { get; private set; }
        public bool Paused { get; set; }
        public bool AutoTick { get; set; } = true;
        internal IGameEventBus Bus { get; private set; }
        internal DeterministicRng Random { get; private set; }
        internal Vector3 Target => Player.Transform.position;
        public Func<Vector3,bool> Sanctuary { get; set; }
        internal bool District => layout.IsHarvest;
        internal bool Safe => Sanctuary?.Invoke(Target) == true;
        internal bool IsVault => layout.IsVault;
        internal bool Has(WaystoneModifier mod) => layout.Waystone?.Modifiers?.Contains(mod) == true ||
            (layout.IsVault && layout.Modifiers?.Contains(mod) == true);

        public void Initialize(DungeonLayoutData layout, IDamageable player, IGameEventBus bus,
            Action<MonsterActor> buildModel = null, int level = 0)
        {
            Clear();
            Navigator = new SpatialNavigator3D(layout);
            this.layout = layout;
            Player = player ?? throw new ArgumentNullException(nameof(player));
            Bus = bus ?? throw new ArgumentNullException(nameof(bus));
            if (layout.IsVault) Bus.Subscribe<VaultInteractionEvent>(Interaction);
            this.buildModel = buildModel;
            Random = new DeterministicRng(layout.Seed);
            spawnIndex = 0;
            Level = level > 0 ? level : layout.Act == ActId.AstralRift
                ? 30 + 2 * (layout.Waystone?.Tier ?? 1)
                : Mathf.Max(1, 1 + 9 * ((int)layout.Act - 1) + 4 * (layout.Floor - 1));
            container = new GameObject("Hostiles").transform;
            container.SetParent(transform, false);
            Paused = false;
        }

        public void SpawnLayout()
        {
            foreach (var data in layout.Spawns)
                if (layout.IsVault || data.Rank != MonsterRank.Boss || data.Boss != BossId.AstralRiftGuardian)
                    Spawn(data, standing: true);
        }

        void Interaction(VaultInteractionEvent e)
        {
            if (e.Kind != VaultInteractionKind.Brazier || Paused) return;
            brazier = e.Position;
            rushRemaining = 20;
            foreach (var actor in monsters)
                if (actor && actor.IsAlive) Rush(actor);
        }

        void Rush(MonsterActor actor)
        {
            if (rushRemaining > 0 && !actor.IsBoss &&
                (actor.transform.position-brazier).sqrMagnitude <= RushRadius*RushRadius)
                actor.Rush(rushRemaining);
        }

        public MonsterActor Spawn(MonsterSpawnData data) => Spawn(data, standing: false);

        MonsterActor Spawn(MonsterSpawnData data, bool standing)
        {
            if (container == null) throw new InvalidOperationException("Initialize the encounter before spawning.");
            if (data == null) throw new ArgumentNullException(nameof(data));
            int spawnSeed = unchecked(layout.Seed + ++spawnIndex * 7919);
            if (data.Rank == MonsterRank.Champion || data.Rank == MonsterRank.Rare)
            {
                data.Affixes ??= new List<EliteAffix>();
                if (data.Affixes.Count == 0)
                {
                    var roll = new DeterministicRng(spawnSeed);
                    int count = data.Rank == MonsterRank.Champion ? roll.Range(1, 3) : roll.Range(2, 5);
                    while (data.Affixes.Count < count)
                    {
                        var affix = (EliteAffix)roll.Range(0, 9);
                        if (!data.Affixes.Contains(affix)) data.Affixes.Add(affix);
                    }
                }
            }
            var root = new GameObject();
            root.transform.SetParent(container, false);
            root.transform.position = data.Position;
            var actor = root.AddComponent<MonsterActor>();
            actor.Initialize(this, data);
            if (layout.IsVault && !actor.IsBoss)
            {
                // World schedules cage and defence waves. Never re-spawn them
                // from a bus notification or wait for sight across a floor.
                if (!standing) actor.Engage();
                Rush(actor);
                if (data.Rank == MonsterRank.Champion)
                    actor.Crown = ArticulatedModelBuilder.Crown(root.transform,actor.Height);
            }
            root.name = actor.DisplayName;
            monsters.Add(actor);
            buildModel?.Invoke(actor);
            return actor;
        }

        public MonsterActor Focus(Ray ray, float range = 50)
        {
            if (Physics.Raycast(ray, out var hit, range, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                && hit.collider.TryGetComponent<MonsterActor>(out var actor) && actor.IsAlive && monsters.Contains(actor))
                return actor;
            foreach (var monster in monsters)
                if (monster != null && monster.IsAlive && monster.IsBoss && monster.Engaged) return monster;
            return null;
        }

        internal void AlertPack(MonsterActor source)
        {
            if (source == null) return;
            Vector3 origin = source.transform.position;
            Vector3 eye = origin + Vector3.up * .9f;
            // Guards call for help across their courtyard, patrols only their own squad, perches stay quiet.
            float radius = source.Role switch { "guard" => 12f, "patrol" => 8f, "ranged" => 6f, _ => 9.5f };
            foreach (var other in monsters)
            {
                if (other == null || other == source || !other.IsAlive || other.IsBoss || other.Engaged) continue;
                Vector3 pos = other.transform.position;
                if (Mathf.Abs(pos.y - origin.y) > 3.5f || (pos - origin).sqrMagnitude > radius * radius) continue;
                if (!Obstructed(eye, pos + Vector3.up * .9f)) other.Engage();
            }
        }

        internal void Summon(MonsterActor parent, MonsterArchetype kind, int limit)
        {
            int count = 0;
            foreach (var actor in monsters)
                if (actor != null && actor.IsAlive && actor.Summoner == parent) ++count;
            if (count >= limit) return;
            var offset = Quaternion.Euler(0, Random.Range(0, 360), 0) * Vector3.forward * (parent.Radius + 1.3f);
            var child = Spawn(new MonsterSpawnData { Archetype = kind, Position = Destination(parent, offset) });
            child.Summoner = parent;
            child.Engage();
        }

        internal void Killed(MonsterActor victim, GameObject killer)
        {
            var position = victim.transform.position;
            foreach (var actor in monsters)
                if (actor != null && actor.IsAlive && (actor.transform.position - position).sqrMagnitude < 144)
                    actor.Avenge();
            Bus.Publish(new MonsterKilledEvent { Monster = victim.Data, Position = position, Killer = killer, Level = Level });
        }

        internal void Cast(MonsterHazard hazard)
        {
            hazards.Add(hazard);
            hazard.Draw(this);
            Bus.Publish(new ThreatIndicatorEvent
            {
                SourcePosition = hazard.Caster.transform.position,
                Intensity = hazard.Caster.IsBoss ? 1 : .65f, Duration = hazard.Delay
            });
        }

        internal LineRenderer Line(Transform parent, string label, int points, bool loop)
        {
            if (material == null)
            {
                Shader shader = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                if (shader == null) return null;
                material = new Material(shader);
            }
            var line = new GameObject(label).AddComponent<LineRenderer>();
            line.transform.SetParent(parent != null ? parent : container, false);
            line.sharedMaterial = material;
            line.loop = loop;
            line.positionCount = points;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            return line;
        }

        // Ignore bodies for sight but stop at solid world geometry, including closed gates.
        internal bool Obstructed(Vector3 from, Vector3 to, float radius = 0)
        {
            Vector3 delta = to - from;
            if (delta.sqrMagnitude < .0001f) return false;
            int count = radius > 0
                ? Physics.SphereCastNonAlloc(from, radius, delta.normalized, hits, delta.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(from, delta.normalized, hits, delta.magnitude,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                var collider = hits[i].collider;
                if (!collider.TryGetComponent<MonsterActor>(out _) && !collider.transform.IsChildOf(Player.Transform))
                    return true;
            }
            return false;
        }

        internal Vector3 Destination(MonsterActor actor, Vector3 delta)
        {
            var from = actor.transform.position;
            var next = Navigator.Project(from + delta, actor.Radius);
            var up = Vector3.up * Mathf.Max(.8f, actor.Radius + .4f);
            if (Mathf.Abs(next.y - from.y) > Mathf.Max(.46f, delta.magnitude * .85f)
                || Obstructed(from + up, next + up, actor.Radius * .86f)) return from;
            return next;
        }

        void Update()
        {
            if (AutoTick && !Paused && container != null) Step(Time.deltaTime);
        }

        // Substeps keep fast leaps, knockback and rotating beams stable at low frame rates.
        public void Step(float seconds)
        {
            if (Paused) return;
            int current = generation;
            while (seconds > 0 && current == generation && Player != null && Player.Transform != null && Player.IsAlive)
            {
                float dt = Mathf.Min(seconds, .05f);
                seconds -= dt;
                rushRemaining = Mathf.Max(0,rushRemaining-dt);
                for (int i = monsters.Count - 1; i >= 0; --i)
                {
                    var actor = monsters[i];
                    if (actor != null) actor.Tick(dt);
                    if (generation != current) return;
                    if (actor == null || actor.Expired)
                    {
                        monsters.RemoveAt(i);
                        if (actor != null) Dispose(actor.gameObject);
                    }
                }
                for (int i = hazards.Count - 1; i >= 0; --i)
                {
                    var hazard = hazards[i];
                    bool finished = hazard.Tick(this, dt);
                    if (generation != current) return;
                    if (!finished) continue;
                    hazard.Release();
                    hazards.RemoveAt(i);
                }
            }
        }

        internal static void Dispose(UnityEngine.Object value)
        {
            if (value == null) return;
            if (Application.isPlaying) Destroy(value);
            else DestroyImmediate(value);
        }

        public void Clear()
        {
            Sanctuary = null;
            generation++;
            if (layout?.IsVault == true) Bus?.Unsubscribe<VaultInteractionEvent>(Interaction);
            rushRemaining = 0;
            if (container != null)
            {
                foreach (var actor in monsters)
                    if (actor != null) actor.Retire();
                container.gameObject.SetActive(false);
                Dispose(container.gameObject);
                container = null;
            }
            monsters.Clear();
            hazards.Clear();
            Dispose(material);
            material = null;
            Player = null;
            Bus = null;
            buildModel = null;
        }

        void OnDestroy() => Clear();
    }
}
