using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Presentation
{
    // All emitters share a bounded pool of world-space billboards. No per-hit GameObjects.
    public sealed class VfxPoolDirector : MonoBehaviour
    {
        ParticleSystem pool, rewards;
        VaultFeedback feedback;
        Material sparks;
        IGameEventBus bus;
        readonly System.Random rng = new(741);
        public void Bind(IGameEventBus events)
        {
            if (bus != null)
            {
                feedback.Release();
                feedback = null;
                bus.Unsubscribe<StateChangedEvent>(State);
                Clear();
                bus.Unsubscribe<HitEvent>(Hit);
                bus.Unsubscribe<SkillCastEvent>(Cast);
                bus.Unsubscribe<MonsterKilledEvent>(Kill);
                bus.Unsubscribe<LootDroppedEvent>(Drop);
            }
            bus = events;
            if (bus == null) return;
            if (!pool) Setup();
            feedback = new VaultFeedback(bus, Vault);
            bus.Subscribe<StateChangedEvent>(State);
            bus.Subscribe<HitEvent>(Hit);
            bus.Subscribe<SkillCastEvent>(Cast);
            bus.Subscribe<MonsterKilledEvent>(Kill);
            bus.Subscribe<LootDroppedEvent>(Drop);
        }

        void OnDestroy()
        {
            Bind(null);
            if (pool) Free(pool.gameObject);
            if (rewards) Free(rewards.gameObject);
            Free(sparks);
        }

        static void Free(Object resource)
        {
            if (!resource) return;
            if (Application.isPlaying) Destroy(resource);
            else DestroyImmediate(resource);
        }

        void State(StateChangedEvent e)
        {
            if (e.Current is GameState.Title or GameState.Loading) Clear();
        }

        void Clear()
        {
            if (pool) pool.Clear();
            if (rewards) rewards.Clear();
        }

        void Setup()
        {
            var host = new GameObject("Ember pool");
            host.transform.SetParent(transform,false);
            pool = host.AddComponent<ParticleSystem>();
            pool.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = pool.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 1100;
            main.gravityModifier = .28f;
            main.playOnAwake = false;
            var emission = pool.emission;
            emission.enabled = false;
            var shape = pool.shape;
            shape.enabled = false;
            var size = pool.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1,AnimationCurve.Linear(0,1,1,0));
            var shader = ProceduralTextureLibrary.Load("Ember","Sprites/Default");
            if (shader)
            {
                sparks = new Material(shader);
                host.GetComponent<ParticleSystemRenderer>().sharedMaterial = sparks;
            }
            pool.Play();
            // The extraction summary freezes the world, but its claim animation
            // must play without unpausing combat particles.
            rewards = Instantiate(pool,transform,false);
            rewards.name = "Completion crate";
            var rewardMain = rewards.main;
            rewardMain.useUnscaledTime = true;
            rewardMain.maxParticles = 192;
            rewards.Play();
        }

        static Color Flame(Element e) => e switch
        {
            Element.Fire => new Color(1,.32f,.054f),
            Element.Cold => new Color(.21f,.88f,1),
            Element.Lightning => new Color(.67f,.46f,1),
            Element.Chaos => new Color(.41f,1,.24f),
            _ => new Color(1,.73f,.28f)
        };

        void Cast(SkillCastEvent e)
        {
            var element = e.Skill switch
            {
                SkillId.Fireball or SkillId.IncinerateBeam => Element.Fire,
                SkillId.FrostNova or SkillId.GlacialSpike or SkillId.PhantomArrow => Element.Cold,
                SkillId.ChainLightning or SkillId.ArcaneBlink => Element.Lightning,
                SkillId.VenomTrap or SkillId.RaiseBoneSentinel => Element.Chaos,
                _ => Element.Physical
            };
            if (e.Skill is SkillId.FrostNova or SkillId.WhirlwindCyclone or SkillId.SeismicSlam or SkillId.ArcaneBlink)
                Burst(e.Origin - Vector3.up*.64f, Flame(element), 54, Vector3.zero, true);
            else
                Burst(e.Origin + e.Direction*.95f - Vector3.up*.18f, Flame(element), 10, e.Direction*5);
        }

        void Hit(HitEvent e)
        {
            if (e.Result.Evaded || (e.Hit.Flags & HitFlags.DamageOverTime) != 0) return;
            bool heavy = e.Result.Parried || (e.Hit.Flags & HitFlags.Critical) != 0;
            Burst(e.Hit.Point, e.Result.Parried ? Color.white : Flame(e.Hit.Element),
                heavy ? 27 : 11, -e.Hit.Direction);
        }

        void Kill(MonsterKilledEvent e) =>
            Burst(e.Position + Vector3.up*.64f, new Color(1,.21f,.073f),
                e.Monster?.Rank == MonsterRank.Boss ? 84 : 18, Vector3.up*1.4f);

        void Drop(LootDroppedEvent e)
        {
            var rarity = e.Item?.Rarity ?? Rarity.Common;
            Color tint = rarity switch
            {
                Rarity.Magic => new Color(.17f,.49f,1),
                Rarity.Rare => Color.yellow,
                Rarity.Legendary => Flame(Element.Fire),
                Rarity.Set => new Color(.12f,1,.45f),
                Rarity.Mythic => new Color(1,.05f,.16f),
                _ => Color.white
            };
            Burst(e.Position,tint,6+(int)rarity*5,Vector3.up*2.7f);
        }

        void Vault(VaultEffectEvent e)
        {
            if (!pool || !isActiveAndEnabled) return;
            Vector3 origin = e.Position;
            Color gold = new(1,.63f,.09f), mint = new(.08f,1,.72f), violet = new(.74f,.16f,1);
            switch (e.Cue)
            {
                case Cue.Sonar:
                    // Gravity compensation keeps the twin expanding fronts above the floor.
                    Radial(pool,origin+Vector3.up*.45f,mint,144,18,1.15f,.97f);
                    Radial(pool,origin+Vector3.up*.8f,Color.cyan,96,11,1,.81f);
                    break;
                case Cue.Coins:
                    Burst(origin+Vector3.up*.32f,gold,24,Vector3.up*2.4f);
                    break;
                case Cue.Ore:
                    Burst(origin+Vector3.up*.48f,mint,35,Vector3.up*1.6f);
                    Burst(origin+Vector3.up*.48f,Color.cyan,12,Vector3.up*4);
                    break;
                case Cue.Shatter:
                    Radial(pool,origin+Vector3.up*.82f,violet,64,9,.6f,.67f);
                    Burst(origin+Vector3.up,Flame(Element.Fire),56,Vector3.up*2);
                    break;
                case Cue.Updraft:
                    for (int i = 0; i < 74; ++i)
                    {
                        float angle = i*2.4f;
                        Vector3 outward = new(Mathf.Cos(angle),0,Mathf.Sin(angle));
                        Spark(pool,origin + outward*(.58f+Unit()*.55f),
                            Vector3.up*(10+Unit()*9) + Vector3.Cross(outward,Vector3.up)*1.2f,
                            Color.Lerp(Color.cyan,Color.white,Unit()),.24f+Unit()*.37f,1.12f);
                    }
                    break;
                case Cue.Elixir:
                    for (int i = 0; i < 24; ++i)
                    {
                        Vector3 radial = Quaternion.Euler(0,i*15,0)*Vector3.forward;
                        Spark(pool,origin+radial*.84f,Vector3.up*3-radial*1.8f,
                            mint,.24f+Unit()*.26f,.55f);
                    }
                    Burst(origin+Vector3.up*.92f,mint,13,Vector3.up);
                    break;
                case Cue.Lodestone:
                    for (int i = 0; i < 3; ++i)
                        Radial(pool,origin+Vector3.up*(.35f+i*.52f),violet,48,6-i,2,.98f);
                    Burst(origin+Vector3.up,violet,56,Vector3.up*5);
                    break;
                case Cue.Crate:
                    Radial(rewards,origin,gold,48,4,1,.75f);
                    for (int i = 0; i < 110; ++i)
                    {
                        float angle = i*2.4f, y = Unit()*2-1;
                        float width = Mathf.Sqrt(1-y*y);
                        Vector3 dir = new(Mathf.Cos(angle)*width,y,Mathf.Sin(angle)*width);
                        Spark(rewards,origin,dir*(1+Unit()*3)+Vector3.up,
                            i%4 == 0 ? violet : gold,.12f+Unit()*.27f,.62f+Unit()*.69f);
                    }
                    break;
            }
        }

        static void Radial(ParticleSystem emitter, Vector3 center, Color color, int count,
            float speed, float lift, float life)
        {
            for (int i = 0; i < count; ++i)
            {
                float a = 2*Mathf.PI*i/count;
                Vector3 dir = new(Mathf.Cos(a),0,Mathf.Sin(a));
                Spark(emitter,center+dir*.55f,dir*speed+Vector3.up*lift,color,.73f,life);
            }
        }

        static void Spark(ParticleSystem emitter, Vector3 position, Vector3 velocity, Color color,
            float size, float lifetime)
        {
            emitter.Emit(new ParticleSystem.EmitParams
            {
                position = position, velocity = velocity, startColor = color,
                startSize = size, startLifetime = lifetime
            },1);
        }

        float Unit() => (float)rng.NextDouble();

        public void Burst(Vector3 position, Color color, int count, Vector3 velocity, bool ring = false)
        {
            if (!pool || !isActiveAndEnabled) return;
            count = Mathf.Clamp(count,0,128);
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.PI * 2 * (ring ? i / (float)count : Unit());
                Vector3 dir = new Vector3(Mathf.Cos(a),ring ? .07f : Unit()*2-1,Mathf.Sin(a)).normalized;
                var p = new ParticleSystem.EmitParams
                {
                    position = position + dir * (ring ? .58f : .04f),
                    velocity = velocity + dir * (ring ? 6 : 1 + 3*Unit()),
                    startSize = ring ? .52f : .09f + Unit()*.23f,
                    startLifetime = ring ? .63f : .19f + Unit()*.38f,
                    startColor = Color.Lerp(color,Color.white,.29f*Unit())
                };
                pool.Emit(p,1);
            }
        }
    }
}
