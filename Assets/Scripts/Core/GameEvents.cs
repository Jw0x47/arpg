using System;
using System.Collections.Generic;
using UnityEngine;

namespace Ashenfall.Core
{
    public interface IGameEventBus
    {
        void Subscribe<T>(Action<T> listener);
        void Unsubscribe<T>(Action<T> listener);
        void Publish<T>(T message);
    }

    // Session-owned, main-thread delivery. Delegate snapshots allow listeners to unsubscribe
    // during dispatch without changing the current notification.
    public sealed class GameEventBus : IGameEventBus
    {
        readonly Dictionary<Type, Delegate> listeners = new();

        public void Subscribe<T>(Action<T> listener)
        {
            if (listener == null) throw new ArgumentNullException(nameof(listener));
            listeners.TryGetValue(typeof(T), out var current);
            listeners[typeof(T)] = Delegate.Combine(current, listener);
        }

        public void Unsubscribe<T>(Action<T> listener)
        {
            if (!listeners.TryGetValue(typeof(T), out var current)) return;
            var remaining = Delegate.Remove(current, listener);
            if (remaining == null) listeners.Remove(typeof(T));
            else listeners[typeof(T)] = remaining;
        }

        public void Publish<T>(T message)
        {
            if (listeners.TryGetValue(typeof(T), out var current))
                ((Action<T>)current).Invoke(message);
        }
    }

    public struct DamageNumberEvent
    {
        public Vector3 Position;
        public float Amount;
        public Element Element;
        public Ailment? Ailment;
        public bool Critical, Healing, OnPlayer;
    }

    // Includes ward-only hits. SourcePosition is the attacker's world position.
    public struct PlayerDamagedEvent
    {
        public Vector3 SourcePosition;
        public float DamageDealt, Absorbed, MaxLife;
    }

    public struct ThreatIndicatorEvent
    {
        public Vector3 SourcePosition;
        public float Intensity, Duration;
        public bool DamageTaken;
    }

    public struct HitEvent
    {
        public IDamageable Target;
        public CombatHitInfo Hit;
        public HitResult Result;
    }

    public struct MonsterKilledEvent
    {
        public MonsterSpawnData Monster;
        public Vector3 Position;
        public int Level;
        public GameObject Killer;
    }

    public struct LootDroppedEvent
    {
        public ItemData Item;
        public Vector3 Position;
    }

    public struct SkillCastEvent
    {
        public SkillSlot Slot;
        public SkillId Skill;
        public GameObject Caster;
        public Vector3 Origin, Direction;
    }

    public struct ShrineActivatedEvent
    {
        public ShrineType Shrine;
        public float Duration;
    }

    public struct StateChangedEvent
    {
        public GameState Previous, Current;
    }

    public struct PanelRequestedEvent
    {
        public PanelId Panel;
    }

    public struct TravelRequestedEvent
    {
        public ActId Act;
        public int Floor;
        public WaystoneData Waystone;
    }

    public struct EquipmentChangedEvent
    {
        public CharacterState Character;
        public Slot Slot;
    }

    public struct HarvestAudioEvent
    {
        public const int CueBeaconAttune = 48;
        public int CueId;
        public Vector3 Position;
        public bool Spatial;
    }
}
