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
        VaultFeedback feedback;
        readonly AudioSource[] hums = new AudioSource[6];
        readonly int[] cages = new int[6];
        int nextHum;
        bool paused;
        int cursor;
        float musicGain = .6f, effectsGain = 1, combatUntil;
        bool dungeon, boss;
        public MusicLayer Layer => boss ? MusicLayer.Boss :
            dungeon ? MusicLayer.ExplorationCombat : MusicLayer.Sanctuary;

        public void Bind(IGameEventBus events)
        {
            if (bus != null)
            {
                feedback.Release();
                feedback = null;
                bus.Unsubscribe<SpawnerEvent>(Cage);
                bus.Unsubscribe<VaultCompletedEvent>(Complete);
                bus.Unsubscribe<StateChangedEvent>(State);
                ClearVault();
                bus.Unsubscribe<HitEvent>(Hit);
                bus.Unsubscribe<PlayerDamagedEvent>(Hurt);
                bus.Unsubscribe<PlunderPopEvent>(Pop);
                bus.Unsubscribe<MonsterKilledEvent>(Kill);
                bus.Unsubscribe<SkillCastEvent>(Cast);
                bus.Unsubscribe<LootDroppedEvent>(Drop);
                bus.Unsubscribe<PanelRequestedEvent>(Panel);
                bus.Unsubscribe<ShrineActivatedEvent>(Shrine);
                bus.Unsubscribe<EquipmentChangedEvent>(Equip);
                bus.Unsubscribe<HarvestAudioEvent>(Harvest);
            }
            bus = events;
            if (bus == null) return;
            if (!voices[0]) Setup();
            feedback = new VaultFeedback(bus, VaultSound);
            bus.Subscribe<SpawnerEvent>(Cage);
            bus.Subscribe<VaultCompletedEvent>(Complete);
            bus.Subscribe<StateChangedEvent>(State);
            bus.Subscribe<HitEvent>(Hit);
            bus.Subscribe<PlayerDamagedEvent>(Hurt);
            bus.Subscribe<PlunderPopEvent>(Pop);
            bus.Subscribe<MonsterKilledEvent>(Kill);
            bus.Subscribe<SkillCastEvent>(Cast);
            bus.Subscribe<LootDroppedEvent>(Drop);
            bus.Subscribe<PanelRequestedEvent>(Panel);
            bus.Subscribe<ShrineActivatedEvent>(Shrine);
            bus.Subscribe<EquipmentChangedEvent>(Equip);
            bus.Subscribe<HarvestAudioEvent>(Harvest);
        }

        void OnDestroy()
        {
            Bind(null);
            foreach (var voice in voices) if (voice) Free(voice.gameObject);
            foreach (var hum in hums) if (hum) Free(hum.gameObject);
            foreach (var clip in clips) Free(clip);
            foreach (var stem in stems)
            {
                if (!stem) continue;
                Free(stem.clip);
                Free(stem.gameObject);
            }
        }

        static void Free(Object resource)
        {
            if (!resource) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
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
            for (int i = 0; i < hums.Length; i++)
            {
                var hum = hums[i] = Source("Runic hum " + i);
                hum.clip = clips[(int)Cue.CageHum];
                hum.loop = true;
                hum.volume = effectsGain*.39f;
                hum.spatialBlend = 1;
                hum.maxDistance = 18;
                cages[i] = -1;
            }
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
            foreach (var hum in hums) if (hum) hum.volume = effectsGain*.39f;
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

        // Harvest cues arrive from gameplay glue and must outlive vault clean-up and pauses.
        bool VaultClip(AudioClip clip)
        {
            int index = System.Array.IndexOf(clips, clip);
            return index >= (int)Cue.Sonar && index < (int)Cue.BeaconAttune;
        }

        public int HarvestCuesHandled { get; private set; }
        public Cue? LastHarvestCue { get; private set; }

        void Harvest(HarvestAudioEvent e)
        {
            if ((uint)e.CueId >= clips.Length || e.CueId < (int)Cue.BeaconAttune) return;
            var cue = (Cue)e.CueId;
            HarvestCuesHandled++;
            LastHarvestCue = cue;
            float gain = cue switch { Cue.ClockWarning => .9f, Cue.SalvageCrunch => .72f, _ => .8f };
            Play(cue, e.Position, gain, e.Spatial);
        }

        // Convenience for expedition glue that thinks in layers rather than booleans.
        public void SetMusicLayer(MusicLayer layer)
        {
            SetDungeon(layer != MusicLayer.Sanctuary);
            if (layer == MusicLayer.Boss) SetBoss(true);
        }

        public void SetBoss(bool active) => boss = active;
        public void SetDungeon(bool active)
        {
            dungeon = active;
            boss = false;
            combatUntil = 0;
        }

        void VaultSound(VaultEffectEvent e)
        {
            if (!paused || e.Cue == Cue.Crate) Play(e.Cue, e.Position, .76f);
        }

        void Cage(SpawnerEvent e)
        {
            if (!isActiveAndEnabled || e.SpawnerIndex < 0) return;
            int index = System.Array.IndexOf(cages, e.SpawnerIndex);
            if (e.Kind is SpawnerEventKind.Activated or SpawnerEventKind.Wave)
            {
                if (index >= 0) return;
                index = System.Array.IndexOf(cages, -1);
                if (index < 0) index = nextHum++ % hums.Length;
                cages[index] = e.SpawnerIndex;
                var hum = hums[index];
                hum.Stop();
                hum.transform.position = e.Position + Vector3.up;
                hum.Play();
                if (paused) hum.Pause();
            }
            else if (index >= 0)
            {
                hums[index].Stop();
                cages[index] = -1;
            }
        }

        void Complete(VaultCompletedEvent _) => ClearVault();

        void ClearVault()
        {
            paused = false;
            System.Array.Fill(cages, -1);
            foreach (var hum in hums) if (hum) hum.Stop();
            foreach (var voice in voices)
                if (voice && voice.clip && VaultClip(voice.clip))
                    voice.Stop();
        }

        void State(StateChangedEvent e)
        {
            if (e.Current is GameState.Loading or GameState.Title or GameState.Sanctuary or GameState.Dead or GameState.Victory)
                ClearVault();
            bool pause = e.Current == GameState.Paused;
            if (pause != paused)
            {
                paused = pause;
                foreach (var hum in hums)
                    if (pause) hum.Pause(); else hum.UnPause();
                foreach (var voice in voices)
                {
                    if (!voice.clip || !VaultClip(voice.clip)) continue;
                    if (pause) voice.Pause(); else voice.UnPause();
                }
            }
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

        void Hurt(PlayerDamagedEvent e)
        {
            if (e.DamageDealt > 0 || e.Absorbed > 0) Play(Cue.Hurt,default,.96f,false);
        }

        void Pop(PlunderPopEvent e)
        {
            if (!paused) Play(Cue.PlunderPop,e.Position,.48f,true,Mathf.Clamp(e.Pitch,1f,1.36f));
        }

        void Hit(HitEvent e)
        {
            if (e.Result.Evaded || (e.Hit.Flags & HitFlags.DamageOverTime) != 0) return;
            combatUntil = Time.time + 5;
            // PlayerDamagedEvent handles the crunch even for ward absorption or ongoing damage.
            if (e.Hit.Faction == Faction.Enemy && !e.Result.Blocked) return;
            Cue cue = e.Result.Blocked ? Cue.Guard :
                (e.Hit.Flags & HitFlags.Critical) != 0 ? Cue.Critical : e.Hit.Element switch
                {
                    Element.Fire => Cue.Sear, Element.Cold => Cue.Crack,
                    Element.Lightning => Cue.Zap, Element.Chaos => Cue.Venom, _ => Cue.Impact
                };
            Play(cue,e.Hit.Point,.61f);
        }

        public void Play(Cue cue, Vector3 position, float gain = 1, bool spatial = true) =>
            Play(cue,position,gain,spatial,1);

        void Play(Cue cue, Vector3 position, float gain, bool spatial, float pitch)
        {
            int id = (int)cue;
            if (!isActiveAndEnabled || !voices[0] || Time.unscaledTime < cooldown[id]) return;
            // Fountain arrivals can share a frame. Keep every pitch in the sequence.
            if (cue != Cue.PlunderPop) cooldown[id] = Time.unscaledTime + .045f;
            int index = cursor;
            cursor = (cursor+1)%Channels;
            var source = voices[index];
            source.Stop();
            source.transform.position = position;
            source.spatialBlend = spatial ? 1 : 0;
            gains[index] = Mathf.Clamp01(gain);
            source.volume = gains[index]*effectsGain;
            source.pitch = cue >= Cue.Common ? pitch : .96f + index%5*.02f;
            source.clip = clips[id];
            source.Play();
        }
    }
}
