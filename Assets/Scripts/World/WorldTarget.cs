using System;
using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.World
{
    public enum TargetKind { Dummy, Barrel, Urn, Crate, SecretWall, Spawner }

    public sealed class WorldTarget : MonoBehaviour, IDamageable
    {
        public TargetKind Kind { get; private set; }
        public int SpawnerIndex { get; internal set; } = -1;
        public Transform Transform => transform;
        public Faction Faction => Faction.Enemy;
        public bool IsAlive => Life > 0 && isActiveAndEnabled;
        public float Life { get; private set; }
        public float MaxLife { get; private set; }
        public float Dps { get { Trim(); return total / 3f; } }

        readonly Queue<(float time, float amount)> recent = new();
        float total;
        Action<CombatHitInfo> onBreak;
        IGameEventBus bus;
        TextMesh label;

        internal void Initialize(TargetKind kind, IGameEventBus events, Action<CombatHitInfo> broken)
        {
            Kind = kind;
            bus = events;
            onBreak = broken;
            Life = MaxLife = kind == TargetKind.Dummy ? 100000 : kind == TargetKind.SecretWall ? 25 : kind == TargetKind.Spawner ? 60 : 1;
            if (kind != TargetKind.Dummy) return;
            label = new GameObject("Training meter").AddComponent<TextMesh>();
            label.transform.SetParent(transform, false);
            label.transform.localPosition = Vector3.up * 2.7f;
            label.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            label.GetComponent<MeshRenderer>().sharedMaterial = label.font.material;
            label.fontSize = 48;
            label.characterSize = .058f;
            label.anchor = TextAnchor.MiddleCenter;
            label.color = new Color(1,.82f,.33f);
            label.text = "0 DPS";
        }

        void Trim()
        {
            while (recent.Count > 0 && recent.Peek().time <= Time.time - 3)
                total -= recent.Dequeue().amount;
            if (recent.Count == 0) total = 0;
        }

        void LateUpdate()
        {
            if (!label) return;
            var camera = Camera.main;
            if (camera) label.transform.rotation = camera.transform.rotation;
            label.text = $"{Dps:0} DPS";
        }

        public HitResult TakeDamage(CombatHitInfo hit)
        {
            if (!IsAlive || hit.Damage <= 0) return default;
            if (Kind == TargetKind.Dummy)
            {
                recent.Enqueue((Time.time, hit.Damage));
                total += hit.Damage;
            }
            else Life = Mathf.Max(0, Life - hit.Damage);
            var result = new HitResult { DamageDealt = hit.Damage, Killed = Life <= 0 };
            bus.Publish(new DamageNumberEvent
            {
                Position = transform.position + Vector3.up * 1.7f, Amount = hit.Damage,
                Element = hit.Element, Critical = (hit.Flags & HitFlags.Critical) != 0
            });
            if (result.Killed)
            {
                gameObject.SetActive(false);
                onBreak?.Invoke(hit);
            }
            return result;
        }
    }
}
