using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Presentation
{
    public sealed class SpatialAudioDirector : MonoBehaviour
    {
        const int Channels = 24;
        readonly AudioSource[] voices = new AudioSource[Channels];
        readonly AudioSource[] stems = new AudioSource[3];
        readonly float[] levels = new float[3];
        readonly AudioClip[] clips = new AudioClip[System.Enum.GetValues(typeof(Cue)).Length];
        readonly float[] gains = new float[Channels];
        readonly float[] cooldown = new float[System.Enum.GetValues(typeof(Cue)).Length];
        IGameEventBus bus;
        int cursor;
        float musicGain = .6f, effectsGain = 1, combatUntil;
        bool dungeon, boss;
        public MusicLayer Layer => boss ? MusicLayer.Boss :
            dungeon ? MusicLayer.ExplorationCombat : MusicLayer.Sanctuary;

        public void Bind(IGameEventBus events)
        {
            if (bus != null)
            {
                bus.Unsubscribe<StateChangedEvent>(State);
                bus.Unsubscribe<HitEvent>(Hit);
                bus.Unsubscribe<MonsterKilledEvent>(Kill);
                bus.Unsubscribe<SkillCastEvent>(Cast);
                bus.Unsubscribe<LootDroppedEvent>(Drop);
                bus.Unsubscribe<PanelRequestedEvent>(Panel);
                bus.Unsubscribe<ShrineActivatedEvent>(Shrine);
                bus.Unsubscribe<EquipmentChangedEvent>(Equip);
            }
            bus = events;
            if (bus == null) return;
            if (!voices[0]) Setup();
            bus.Subscribe<StateChangedEvent>(State);
            bus.Subscribe<HitEvent>(Hit);
            bus.Subscribe<MonsterKilledEvent>(Kill);
            bus.Subscribe<SkillCastEvent>(Cast);
            bus.Subscribe<LootDroppedEvent>(Drop);
            bus.Subscribe<PanelRequestedEvent>(Panel);
            bus.Subscribe<ShrineActivatedEvent>(Shrine);
            bus.Subscribe<EquipmentChangedEvent>(Equip);
        }

        void OnDestroy()
        {
            Bind(null);
            foreach (var clip in clips) if (clip) Destroy(clip);
            foreach (var stem in stems) if (stem && stem.clip) Destroy(stem.clip);
        }

        AudioSource Source(string label)
        {
            var host = new GameObject(label);
            host.transform.SetParent(transform,false);
            var source = host.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.dopplerLevel = 0;
            source.minDistance = 3;
            source.maxDistance = 32;
            source.rolloffMode = AudioRolloffMode.Linear;
            return source;
        }

        void Setup()
        {
            for (int i = 0; i < voices.Length; i++) voices[i] = Source("Voice " + i);
            for (int i = 0; i < clips.Length; i++) clips[i] = ProceduralAudioLibrary.Sound((Cue)i);
            for (int i = 0; i < stems.Length; i++)
            {
                var source = stems[i] = Source(((MusicLayer)i).ToString());
                source.clip = ProceduralAudioLibrary.Music((MusicLayer)i);
                source.loop = true;
                source.priority = 32;
                source.volume = 0;
            }
            double downbeat = AudioSettings.dspTime + .18;
            foreach (var source in stems) source.PlayScheduled(downbeat);
        }

        public void ApplyOptions(OptionsData options)
        {
            musicGain = Mathf.Clamp01(options.MasterVolume * options.MusicVolume);
            effectsGain = Mathf.Clamp01(options.MasterVolume * options.EffectsVolume);
            for (int i = 0; i < voices.Length; i++)
                if (voices[i]) voices[i].volume = effectsGain * gains[i];
        }

        void Update()
        {
            if (!stems[0]) return;
            for (int i=0;i<stems.Length;i++)
            {
                float target = i == (int)Layer ? 1 : 0;
                // Let the deeper drums bleed into active dungeon encounters.
                if (!boss && dungeon && Time.time < combatUntil && i == (int)MusicLayer.Boss)
                    target = .53f;
                levels[i] = Mathf.MoveTowards(levels[i],target,Time.unscaledDeltaTime*.72f);
                stems[i].volume = musicGain * levels[i] * .59f;
            }
        }

        public void SetBoss(bool active) => boss = active;
        public void SetDungeon(bool active)
        {
            dungeon = active;
            boss = false;
            combatUntil = 0;
        }

        void State(StateChangedEvent e)
        {
            if (e.Current is GameState.Paused or GameState.Loading || e.Previous == GameState.Paused && e.Current is GameState.Dungeon or GameState.Rift)
                return;
            SetDungeon(e.Current is GameState.Dungeon or GameState.Rift);
        }

        void Panel(PanelRequestedEvent e) => Play(Cue.Panel,default,.45f,false);
        void Shrine(ShrineActivatedEvent e) => Play(Cue.Shrine,default,.65f,false);
        void Equip(EquipmentChangedEvent e) => Play(Cue.Equip,default,.46f,false);

        // Cue order follows the append-only Core SkillId and Rarity tables.
        void Cast(SkillCastEvent e) => Play((Cue)e.Skill,e.Origin,.67f);
        void Drop(LootDroppedEvent e) =>
            Play(Cue.Common + (int)(e.Item?.Rarity ?? Rarity.Common), e.Position,.53f);

        void Kill(MonsterKilledEvent e)
        {
            bool defeated = e.Monster?.Rank == MonsterRank.Boss;
            if (defeated) SetBoss(false);
            Play(defeated ? Cue.BossDeath : Cue.Death,e.Position,.67f);
        }

        void Hit(HitEvent e)
        {
            if (e.Result.Evaded || (e.Hit.Flags & HitFlags.DamageOverTime) != 0) return;
            combatUntil = Time.time + 5;
            Cue cue = e.Result.Parried ? Cue.Parry : e.Result.Blocked ? Cue.Guard :
                e.Hit.Faction == Faction.Enemy ? Cue.Hurt :
                (e.Hit.Flags & HitFlags.Critical) != 0 ? Cue.Critical : e.Hit.Element switch
                {
                    Element.Fire => Cue.Sear, Element.Cold => Cue.Crack,
                    Element.Lightning => Cue.Zap, Element.Chaos => Cue.Venom, _ => Cue.Impact
                };
            Play(cue,e.Hit.Point,.61f);
        }

        public void Play(Cue cue, Vector3 position, float gain = 1, bool spatial = true)
        {
            int id = (int)cue;
            if (!isActiveAndEnabled || !voices[0] || Time.unscaledTime < cooldown[id]) return;
            cooldown[id] = Time.unscaledTime + .045f;
            int index = cursor;
            cursor = (cursor+1)%Channels;
            var source = voices[index];
            source.Stop();
            source.transform.position = position;
            source.spatialBlend = spatial ? 1 : 0;
            gains[index] = Mathf.Clamp01(gain);
            source.volume = gains[index]*effectsGain;
            source.pitch = cue >= Cue.Common ? 1 : .96f + index%5*.02f;
            source.clip = clips[id];
            source.Play();
        }
    }
}
