using System;
using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Presentation
{
    // Game supplies the position when there is no world anchor on the Core event
    // (elixir gain, lodestone reveal, successful crate claim).
    public readonly struct VaultEffectEvent
    {
        public readonly Cue Cue;
        public readonly Vector3 Position;
        public VaultEffectEvent(Cue cue, Vector3 position)
        {
            Cue = cue;
            Position = position;
        }
    }

    // Both directors can bind independently. Translate only terminal loot events,
    // never interaction requests for the same object.
    internal sealed class VaultFeedback
    {
        readonly Action<VaultEffectEvent> play;
        readonly IGameEventBus bus;

        public VaultFeedback(IGameEventBus bus, Action<VaultEffectEvent> play)
        {
            this.bus = bus;
            this.play = play;
            bus.Subscribe(play);
            bus.Subscribe<HunterPulseEvent>(Pulse);
            bus.Subscribe<VaultInteractionEvent>(Contact);
            bus.Subscribe<VaultLootEvent>(Loot);
            bus.Subscribe<SpawnerEvent>(Cage);
        }

        public void Release()
        {
            bus.Unsubscribe(play);
            bus.Unsubscribe<HunterPulseEvent>(Pulse);
            bus.Unsubscribe<VaultInteractionEvent>(Contact);
            bus.Unsubscribe<VaultLootEvent>(Loot);
            bus.Unsubscribe<SpawnerEvent>(Cage);
        }

        void Pulse(HunterPulseEvent e) => play(new VaultEffectEvent(Cue.Sonar, e.Origin));

        void Contact(VaultInteractionEvent e)
        {
            if (e.Kind == VaultInteractionKind.Updraft)
                play(new VaultEffectEvent(Cue.Updraft, e.Position));
        }

        void Loot(VaultLootEvent e)
        {
            if (e.Kind == VaultInteractionKind.CoinPile) play(new VaultEffectEvent(Cue.Coins, e.Position));
            if (e.Kind == VaultInteractionKind.VaultOre) play(new VaultEffectEvent(Cue.Ore, e.Position));
        }

        void Cage(SpawnerEvent e)
        {
            if (e.Kind == SpawnerEventKind.Shattered)
                play(new VaultEffectEvent(Cue.Shatter, e.Position));
        }
    }
}
