using System;
using UnityEngine;

namespace Ashenfall.Core
{
    public enum Faction { Neutral, Player, Enemy }

    [Flags]
    public enum HitFlags
    {
        None = 0, Melee = 1, Projectile = 2, Spell = 4, Slam = 8, Critical = 16,
        DamageOverTime = 32, LegendaryProc = 64, Reflected = 128
    }

    public struct CombatHitInfo
    {
        public GameObject Source;
        public Faction Faction;
        public SkillId? Skill;
        public Vector3 Point, Direction;
        public float Damage, Knockback;
        public Element Element;
        public HitFlags Flags;
        public Ailment? Ailment;
        public float AilmentDuration;
    }

    public struct HitResult
    {
        public float DamageDealt, Absorbed;
        public bool Evaded, Blocked, Parried, Killed;
    }

    public interface IDamageable
    {
        Transform Transform { get; }
        Faction Faction { get; }
        bool IsAlive { get; }
        float Life { get; }
        float MaxLife { get; }
        HitResult TakeDamage(CombatHitInfo hit);
    }

    public interface IInteractable
    {
        string Prompt { get; }
        void Interact(GameObject actor);
    }

    public enum LegendaryTrigger { Cast, Hit, Crit, Kill, IncomingHit, Block, Parry, Dash, Summon }

    // Combat dispatches equipped powers synchronously. Set LegendaryProc on secondary hits
    // and check CanTrigger before dispatching to prevent recursive procs.
    public struct LegendaryContext
    {
        public CharacterState Character;
        public IDamageable Target;
        public CombatHitInfo Hit;
        public HitResult Result;
        public Vector3 Position;
        public int ExtraProjectiles, ExtraChains, ExtraSummons;
        public float AreaPercent;
        public bool Echo;

        public bool CanTrigger => (Hit.Flags & (HitFlags.LegendaryProc | HitFlags.Reflected)) == 0;
    }

    public interface ILegendaryEffect
    {
        LegendaryPower Power { get; }
        void Apply(LegendaryTrigger trigger, ref LegendaryContext context);
    }
}
