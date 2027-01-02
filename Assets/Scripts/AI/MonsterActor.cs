using System;
using System.Collections.Generic;
using Ashenfall.Core;
using Ashenfall.Combat;
using Ashenfall.World;
using UnityEngine;

namespace Ashenfall.AI
{
    public sealed partial class MonsterActor : MonoBehaviour, IDamageable, IMeleeInterruptible
    {
        struct Wound
        {
            public Ailment Type;
            public float Time, DamagePerSecond, Accrued;
            public GameObject Source;
        }

        readonly List<Wound> wounds = new();
        MonsterDirector director;
        Action attack, flinch, die;
        CapsuleCollider body;
        LineRenderer aura;
        Vector3 impulse;
        float corpseTime, movingTime, freezeImmune;
        LineRenderer[] shards;
        bool dead;

        public Transform Transform => transform;
        public Faction Faction => Faction.Enemy;
        public bool IsAlive => !dead && Life > 0;
        public float Life { get; private set; }
        public float MaxLife { get; private set; }
        public float Height { get; private set; }
        public float Radius => body.radius;
        public MonsterSpawnData Data { get; private set; }
        public IReadOnlyList<EliteAffix> Affixes => Data.Affixes;
        public MonsterActor Summoner { get; internal set; }
        public bool IsBoss => Data.Rank == MonsterRank.Boss;
        public Transform Crown { get; internal set; }
        public bool Engaged { get; private set; }
        public int Phase => !IsBoss || Life > MaxLife * .67f ? 1 : Life > MaxLife * .34f ? 2 : 3;
        public bool Shattered { get; private set; }
        internal bool Expired => dead && corpseTime <= 0;
        public string DisplayName => IsBoss ? Data.Boss switch
        {
            BossId.Malakor => "Malakor, the Bone Sovereign",
            BossId.Vaelith => "Vaelith, Archon of Rime",
            BossId.Ignaroth => "Ignaroth, the Shattered Titan",
            _ => "Astral Rift Guardian"
        } : Crown ? "Crown Champion • " + Data.Archetype : Data.Archetype switch
        {
            MonsterArchetype.TreasureGoblin => "Treasure Goblin",
            MonsterArchetype.ShieldKnight => "Shield Knight",
            MonsterArchetype.BeamCultist => "Beam Cultist",
            _ => Data.Archetype.ToString()
        };

        internal void Initialize(MonsterDirector owner, MonsterSpawnData data)
        {
            director = owner;
            Data = data;
            Harvest = data as HarvestSpawnData;
            HomePosition = transform.position;
            var (height, life, speed, power) = data.Archetype switch
            {
                MonsterArchetype.Swarmer => (1.34f, 55, 5.8f, 22),
                MonsterArchetype.Archer => (1.82f, 72, 3.8f, 26),
                MonsterArchetype.Summoner => (2.1f, 112, 2.3f, 24),
                MonsterArchetype.Hound => (1.1f, 68, 6.7f, 27),
                MonsterArchetype.ShieldKnight => (2.05f, 140, 4.1f, 33),
                MonsterArchetype.Wisp => (1.55f, 62, 4.8f, 25),
                MonsterArchetype.Bomber => (1.46f, 52, 5.9f, 52),
                MonsterArchetype.Golem => (2.55f, 210, 3.0f, 48),
                MonsterArchetype.BeamCultist => (1.94f, 88, 2.4f, 25),
                MonsterArchetype.Gargoyle => (1.8f, 108, 5.2f, 31),
                MonsterArchetype.Revenant => (1.95f, 118, 5.0f, 30),
                MonsterArchetype.Brute => (2.25f, 155, 4.6f, 38),
                _ => (1.26f, 180, 4.85f, 0)
            };
            if (IsBoss)
            {
                height = data.Boss == BossId.Ignaroth ? 4.8f : 3.9f;
                life = data.Boss == BossId.AstralRiftGuardian ? 1320 : 950;
                speed = 4.2f;
                power = 42;
            }
            Height = height;
            float rank = data.Rank == MonsterRank.Rare ? 3.0f : data.Rank == MonsterRank.Champion ? 1.85f : 1f;
            int level = owner.Level - 1;
            float hpScale = 1f + .14f * level + .0068f * level * level;
            float powerScale = 1f + .10f * level + .0020f * level * level;
            MaxLife = Life = life * rank * hpScale * (owner.Has(WaystoneModifier.MonsterLife) ? 1.4f : 1f);
            basePower = power * Mathf.Sqrt(rank) * powerScale * (owner.Has(WaystoneModifier.MonsterDamage) ? 1.3f : 1f);
            baseSpeed = speed * (owner.Has(WaystoneModifier.MonsterSpeed) ? 1.25f : 1);
            body = gameObject.AddComponent<CapsuleCollider>();
            body.height = Height;
            body.center = Vector3.up * (Height / 2);
            body.radius = Mathf.Clamp(Height * .245f, .33f, 1.14f);
            Face(owner.Target - transform.position);
            cooldown = owner.Random.NextFloat() * .45f;
            side = owner.Random.Chance(.5f) ? 1 : -1;
            if (data.Rank != MonsterRank.Normal)
                aura = owner.Line(transform, "Rank", 32, true);
        }

        public void BindAnimation(Action attack, Action flinch, Action die)
        {
            this.attack = attack;
            this.flinch = flinch;
            this.die = die;
        }

        public bool Has(EliteAffix affix) => Data.Affixes?.Contains(affix) == true;
        public bool Affected(Ailment type)
        {
            foreach (var w in wounds)
                if (w.Type == type) return true;
            return false;
        }

        void Apply(Ailment type, float duration, float strength, GameObject source)
        {
            if (type == Ailment.Freeze && freezeImmune > 0)
            {
                type = Ailment.Chill;
                duration = Mathf.Max(1.2f, duration);
            }
            if (type == Ailment.Freeze && IsBoss) duration = Mathf.Min(.4f, duration);
            float accrued = 0;
            float dps = Mathf.Max(1, strength * (type == Ailment.Poison ? .14f : .24f));
            if (type != Ailment.Poison)
            {
                for (int i = 0; i < wounds.Count; ++i)
                {
                    var prev = wounds[i];
                    if (prev.Type != type) continue;
                    duration = Mathf.Max(duration, prev.Time);
                    accrued = prev.Accrued;
                    dps = Mathf.Max(dps, prev.DamagePerSecond);
                    wounds.RemoveAt(i);
                    break;
                }
            }
            wounds.Add(new Wound { Type = type, DamagePerSecond = dps, Time = duration, Source = source, Accrued = accrued });
        }

        void TickAilments(float dt)
        {
            for (int i = wounds.Count - 1; i >= 0; --i)
            {
                var wound = wounds[i];
                wound.Accrued += Mathf.Min(dt, wound.Time);
                wound.Time -= dt;
                float tick = wound.Accrued;
                if (wound.Time <= 0)
                {
                    if (wound.Type == Ailment.Freeze) freezeImmune = 1.6f;
                    wounds.RemoveAt(i);
                }
                else
                {
                    if (tick >= .25f) wound.Accrued = 0;
                    wounds[i] = wound;
                    if (tick < .25f) continue;
                }
                if (wound.Type != Ailment.Ignite && wound.Type != Ailment.Poison && wound.Type != Ailment.Bleed) continue;
                TakeDamage(new CombatHitInfo
                {
                    Flags = HitFlags.DamageOverTime, Source = wound.Source, Faction = Faction.Player,
                    Element = wound.Type == Ailment.Poison ? Element.Chaos :
                        wound.Type == Ailment.Ignite ? Element.Fire : Element.Physical,
                    Ailment = wound.Type,
                    Damage = wound.DamagePerSecond * tick *
                        (wound.Type == Ailment.Bleed && movingTime > 0 ? 2 : 1)
                });
                if (!IsAlive) return;
            }
        }

        public HitResult TakeDamage(CombatHitInfo hit)
        {
            if (!IsAlive || hit.Faction == Faction.Enemy || director == null) return default;
            if (director.Safe && hit.Source && hit.Faction == Faction.Player) return default;
            bool dot = (hit.Flags & HitFlags.DamageOverTime) != 0;
            if (!dot)
            {
                Engage();
                director.AlertPack(this);
            }
            var result = new HitResult();
            float damage = Mathf.Max(0, hit.Damage) * (Affected(Ailment.Shock) ? 1.3f : 1);
            Vector3 incoming = hit.Direction;
            if (incoming.sqrMagnitude == 0 && hit.Source != null) incoming = transform.position - hit.Source.transform.position;
            if (!dot && Shielded) return new HitResult { Blocked = true, Absorbed = damage };
            if (!dot && !IsBoss && Data.Archetype == MonsterArchetype.ShieldKnight &&
                recovery <= 0 && !Affected(Ailment.Freeze) && Vector3.Dot(transform.forward, incoming.normalized) < -.45f)
            {
                result.Blocked = true;
                result.Absorbed = damage * .8f;
                damage -= result.Absorbed;
            }
            if (!dot && hit.Ailment.HasValue)
                Apply(hit.Ailment.Value, hit.AilmentDuration > 0 ? hit.AilmentDuration : 2, damage, hit.Source);
            result.DamageDealt = Mathf.Min(damage, Life);
            Life -= result.DamageDealt;
            result.Killed = Life <= 0;
            if (result.DamageDealt > 0 || hit.Ailment.HasValue)
            {
                director.Bus.Publish(new DamageNumberEvent
                {
                    Position = transform.position + Vector3.up * Height, Amount = result.DamageDealt,
                    Critical = (hit.Flags & HitFlags.Critical) != 0, Element = hit.Element, Ailment = hit.Ailment
                });
            }
            if (result.Killed) Die(hit.Source);
            else if (!dot && result.DamageDealt > 0)
            {
                incoming.y = 0;
                impulse += incoming.normalized * hit.Knockback * (IsBoss ? .12f : 1);
                flinch?.Invoke();
            }
            return result;
        }

        // Disable synchronously when changing zones. Destroy is deferred in Play Mode.
        internal void Retire() => dead = true;

        internal void Detonate() => Die(gameObject);

        void Die(GameObject killer)
        {
            if (dead) return;
            dead = true;
            Life = 0;
            corpseTime = 1.35f;
            body.enabled = false;
            if (Crown) Crown.gameObject.SetActive(false);
            if (aura != null) aura.enabled = false;
            Shattered = Affected(Ailment.Freeze);
            if (Shattered)
            {
                shards = new LineRenderer[12];
                for (int i = 0; i < shards.Length; i++)
                    shards[i] = director.Line(transform, "Ice shard", 2, false);
                ScatterIce(0);
            }
            if (Has(EliteAffix.Molten))
                Cast(HazardShape.Molten, transform.position, 3, 1, 1.7f, Element.Fire, Ailment.Ignite);
            die?.Invoke();
            director.Killed(this, killer);
        }

        void ScatterIce(float time)
        {
            float fade = Mathf.Clamp01(1 - time * 1.5f);
            transform.localScale = Vector3.one * Mathf.Max(.001f, 1 - time * 6);
            for (int i = 0; i < shards.Length; i++)
            {
                var shard = shards[i];
                if (shard == null) continue;
                Vector3 velocity = Quaternion.Euler(-15 - i % 4 * 12, 137 * i, 0) * Vector3.forward * 4;
                Vector3 point = Position + Vector3.up * (Height * (.25f + i % 3 * .22f) - 8 * time * time) + velocity * time;
                shard.widthMultiplier = .12f * fade;
                shard.startColor = Color.cyan;
                shard.endColor = Color.white;
                shard.SetPosition(0, point);
                shard.SetPosition(1, point + velocity * .065f * fade);
            }
        }

        internal void Drain(float amount)
        {
            if (!IsAlive || amount <= 0 || !Has(EliteAffix.Vampiric) || Life >= MaxLife) return;
            float heal = Mathf.Min(MaxLife - Life, amount * .65f);
            Life += heal;
            director.Bus.Publish(new DamageNumberEvent
                { Position = transform.position + Vector3.up * Height, Amount = heal, Healing = true });
        }
    }
}
