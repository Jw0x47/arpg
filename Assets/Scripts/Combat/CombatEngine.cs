using System;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Combat
{
    [DisallowMultipleComponent]
    public sealed partial class CombatEngine : MonoBehaviour, IDamageable
    {
        public const int MaxCharges = 3;
        public CharacterState Hero { get; private set; }
        public IGameEventBus Bus { get; private set; }
        public Transform Transform => transform;
        public Faction Faction => Faction.Player;
        public bool IsAlive => Hero != null && !Hero.IsDead && Life > 0;
        public float Life => Hero.Life;
        public float MaxLife => baseline.MaxLife;
        public float Mana => Hero.Mana;
        public float Ward => Hero.Ward;
        public bool Moving { get; set; }
        public bool Paused { get; set; }
        public float RecoveryMultiplier { get; set; } = 1;
        public bool Blocking { get; private set; }
        public bool Parrying => Blocking && guardAge < .22f;
        public bool Frozen => StatusTime(Ailment.Freeze) > 0;
        public bool Phasing => phase > 0 || blinkTime > 0;
        public float MovementMultiplier => Frozen ? 0 :
            (Blocking ? .55f : 1) * (StatusTime(Ailment.Chill) > 0 ? .55f : 1) *
            Mathf.Max(.1f, 1 + Stats.MoveSpeedPercent * .01f);
        public float DashCooldown { get; private set; }
        public bool Invulnerable => immunity > 0 || ShrineTime(ShrineType.Invulnerability) > 0;
        public Action<Vector3> MoveBy;
        public event Action<Vector3> Dashed;

        StatBlock baseline;
        DeterministicRng rng;
        readonly float[] cooldown = new float[6], period = new float[6],
            shrine = new float[5], status = new float[6], potency = new float[6];
        float guardAge, guardRecovery, entropy, wardDelay, immunity, phase, dotClock;
        int poisonStacks;
        float potionTime;
        float blinkTime, blinkSpeed, coldWardTime, coldWard;
        Element? previous;

        public StatBlock Stats
        {
            get
            {
                var s = baseline;
                if (blinkTime > 0) s.MoveSpeedPercent += blinkSpeed;
                s.MaxWard += coldWard;
                if (ShrineTime(ShrineType.Haste) > 0) s.MoveSpeedPercent += 45;
                if (ShrineTime(ShrineType.Frenzy) > 0)
                {
                    s.AttackSpeedPercent += 40;
                    s.CastSpeedPercent += 40;
                    s.DamagePercent += 50;
                }
                if (StatusTime(Ailment.Chill) > 0)
                {
                    s.AttackSpeedPercent -= 30;
                    s.CastSpeedPercent -= 30;
                }
                return s;
            }
        }

        public void Initialize(CharacterState hero, StatBlock resolved, IGameEventBus bus, int seed = 1)
        {
            if (Hero != null) throw new InvalidOperationException("Combat already initialized");
            Hero = hero;
            Bus = bus;
            rng = new DeterministicRng(seed);
            entropy = rng.NextFloat();
            SetStats(resolved);
            Bus.Subscribe<MonsterKilledEvent>(OnKill);
            Bus.Subscribe<ShrineActivatedEvent>(OnShrine);
        }

        void OnDestroy()
        {
            Bus?.Unsubscribe<MonsterKilledEvent>(OnKill);
            Bus?.Unsubscribe<ShrineActivatedEvent>(OnShrine);
            ClearEffects();
            visuals?.Dispose();
        }

        public void SetStats(StatBlock resolved)
        {
            baseline = resolved;
            SyncWeapon();
            Hero.Life = Mathf.Clamp(Life, 0, MaxLife);
            Hero.Mana = Mathf.Clamp(Mana, 0, baseline.MaxMana);
            Hero.Ward = Mathf.Clamp(Ward, 0, baseline.MaxWard + coldWard);
        }

        public void RestoreFull()
        {
            ClearEffects();
            Hero.Life = MaxLife;
            Hero.Mana = baseline.MaxMana;
            Hero.Ward = baseline.MaxWard;
            Hero.IsDead = false;
            Refill();
            foreach (var a in new[] { cooldown, status, shrine, potency }) Array.Clear(a, 0, a.Length);
            Blocking = false;
            previous = null;
            poisonStacks = 0;
            potionTime = blinkTime = coldWardTime = coldWard = 0;
            DashCooldown = guardRecovery = phase = immunity = wardDelay = dotClock = 0;
        }

        public float Cooldown(SkillSlot slot) => cooldown[(int)slot];
        public float CooldownFraction(SkillSlot slot) => Cooldown(slot) / Mathf.Max(.001f, period[(int)slot]);
        public float StatusTime(Ailment id) => status[(int)id];
        public float FlaskTime(FlaskId id) => id == FlaskId.Crimson ? potionTime : 0;
        public float ShrineTime(ShrineType id) => shrine[(int)id];
        bool Has(LegendaryPower id) => Hero.HasPower(id);
        void OnShrine(ShrineActivatedEvent e)
        {
            shrine[(int)e.Shrine] = e.Duration;
            Refill(1);
        }

        void Refill(int amount = MaxCharges) =>
            Hero.FlaskCharges[0] = Mathf.Clamp(Hero.FlaskCharges[0] + amount, 0, MaxCharges);

        void Heal(float amount) => Hero.Life = Mathf.Min(MaxLife, Life + amount * RecoveryMultiplier);
        void RecoverMana(float amount) => Hero.Mana = Mathf.Min(baseline.MaxMana, Mana + amount * RecoveryMultiplier);

        public bool UseFlask(FlaskId id)
        {
            if (id != FlaskId.Crimson || !IsAlive || Paused || Hero.FlaskCharges[0] <= 0) return false;
            if (Life >= MaxLife && StatusTime(Ailment.Bleed) <= 0 && StatusTime(Ailment.Poison) <= 0) return false;
            Heal(MaxLife * .45f);
            status[(int)Ailment.Bleed] = status[(int)Ailment.Poison] = 0;
            poisonStacks = 0;
            Hero.FlaskCharges[0]--;
            potionTime = 3;
            return true;
        }

        public void SetBlocking(bool held)
        {
            held &= IsAlive && !Paused && !Frozen && MainHand != WeaponType.Bow;
            if (held && !Blocking)
            {
                guardAge = guardRecovery > 0 ? 1 : 0;
                guardRecovery = .55f;
            }
            Blocking = held;
        }

        public HitResult TakeDamage(CombatHitInfo hit)
        {
            var r = new HitResult();
            if (!IsAlive || Paused || Invulnerable || hit.Faction == Faction.Player)
                return new HitResult { Evaded = true };

            bool direct = (hit.Flags & HitFlags.DamageOverTime) == 0;
            var stats = Stats;
            Vector3 source = hit.Source ? hit.Source.transform.position : transform.position - hit.Direction;
            Vector3 toward = Vector3.ProjectOnPlane(source - transform.position, Vector3.up);
            bool guarded = direct && Blocking &&
                Vector3.Dot(transform.forward, toward.normalized) >= Mathf.Cos(52.5f * Mathf.Deg2Rad);
            if (guarded && Parrying) r.Blocked = r.Parried = true;
            else if (direct && StatMath.Evade(stats.Evasion, 130 + Hero.Level * 8, ref entropy)) r.Evaded = true;
            else r.Blocked = guarded;

            if (!r.Evaded && !r.Parried)
            {
                float damage = StatMath.Mitigate(hit.Damage, hit.Element, stats);
                if (StatusTime(Ailment.Shock) > 0) damage *= 1.3f;
                if (r.Blocked) damage *= 1 - Mathf.Lerp(.65f, .85f, stats.BlockChance * .01f);
                if (Has(LegendaryPower.ManaShield))
                {
                    float shield = Mathf.Min(Mana, damage * .3f);
                    Hero.Mana -= shield;
                    damage -= shield;
                    r.Absorbed += shield;
                }
                float ward = Mathf.Min(Ward, damage);
                Hero.Ward -= ward;
                coldWard = Mathf.Max(0, coldWard - ward);
                r.Absorbed += ward;
                r.DamageDealt = Mathf.Min(Life, damage - ward);
                Hero.Life -= r.DamageDealt;
                r.Killed = Hero.IsDead = Life <= 0;
                wardDelay = 3;
                if (direct && !r.Blocked && hit.Ailment.HasValue) Inflict(hit);
                if (direct && hit.Knockback > 0 && !r.Blocked)
                    MoveBy?.Invoke(Vector3.ProjectOnPlane(hit.Direction, Vector3.up).normalized * hit.Knockback * .14f);
                if (r.Killed && Frozen) Visuals.Shatter(transform.position + Vector3.up);
            }
            if (direct && !r.Evaded)
            {
                React(hit, r);
                if (!r.Parried)
                    Bus.Publish(new ThreatIndicatorEvent
                    {
                        SourcePosition = source,
                        Duration = .65f, Intensity = Mathf.Clamp01(.25f + hit.Damage / MaxLife), DamageTaken = true
                    });
            }
            if (r.DamageDealt > 0 || r.Absorbed > 0)
            {
                Bus.Publish(new PlayerDamagedEvent
                {
                    SourcePosition = source, DamageDealt = r.DamageDealt, Absorbed = r.Absorbed, MaxLife = MaxLife
                });
                Bus.Publish(new DamageNumberEvent
                {
                    Position = transform.position + Vector3.up, Amount = r.DamageDealt + r.Absorbed, OnPlayer = true,
                    Element = hit.Element, Ailment = hit.Ailment, Critical = (hit.Flags & HitFlags.Critical) != 0
                });
            }
            Bus.Publish(new HitEvent { Target = this, Hit = hit, Result = r });
            return r;
        }

        void Inflict(CombatHitInfo hit)
        {
            int i = (int)hit.Ailment.Value;
            if (hit.Ailment == Ailment.Poison) poisonStacks = Mathf.Min(10, poisonStacks + 1);
            if (hit.Ailment == Ailment.Freeze) SetBlocking(false);
            if (status[i] <= 0) potency[i] = 0;
            status[i] = Mathf.Max(status[i], hit.AilmentDuration > 0 ? hit.AilmentDuration : 3);
            potency[i] = Mathf.Max(potency[i], Mathf.Max(2, hit.Damage * .24f));
        }

        void Dot(Ailment a, Element element, float scale)
        {
            if (StatusTime(a) <= 0) return;
            TakeDamage(new CombatHitInfo
            {
                Point = transform.position, Element = element, Damage = potency[(int)a] * scale * .5f,
                Flags = HitFlags.DamageOverTime, Faction = Faction.Enemy, Ailment = a
            });
        }

        void Update() => Tick(Time.deltaTime);

        public void Tick(float dt)
        {
            if (!Paused) visuals?.Tick(dt);
            if (!IsAlive || Paused || dt <= 0) return;
            guardAge += dt;
            guardRecovery -= dt;
            wardDelay -= dt;
            immunity -= dt;
            phase -= dt;
            blinkTime -= dt;
            coldWardTime -= dt;
            if (coldWardTime <= 0 && coldWard > 0)
            {
                Hero.Ward -= coldWard;
                coldWard = 0;
            }
            DashCooldown = Mathf.Max(0, DashCooldown - dt);
            dotClock += dt;
            while (dotClock >= .5f)
            {
                dotClock -= .5f;
                Dot(Ailment.Ignite, Element.Fire, 1);
                Dot(Ailment.Poison, Element.Chaos, poisonStacks);
                Dot(Ailment.Bleed, Element.Physical, Moving ? 3 : 1);
            }
            if (!IsAlive) return;
            Decay(cooldown, dt);
            float potionSeconds = Mathf.Min(dt, potionTime);
            potionTime -= potionSeconds;
            Decay(status, dt);
            Decay(shrine, dt);
            if (StatusTime(Ailment.Poison) <= 0) poisonStacks = 0;
            Heal(baseline.LifeRegen * dt + MaxLife * .05f * potionSeconds);
            RecoverMana((3 + baseline.ManaRegen) * dt);
            if (wardDelay <= 0) Hero.Ward = Mathf.Min(baseline.MaxWard + coldWard, Ward + baseline.MaxWard * .24f * dt * RecoveryMultiplier);
            AdvanceSkills(dt);
        }

        static void Decay(float[] timers, float dt)
        {
            for (int i = 0; i < timers.Length; i++) timers[i] = Mathf.Max(0, timers[i] - dt);
        }
    }
}
