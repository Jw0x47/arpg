using Ashenfall.Core;
using UnityEngine;

namespace Ashenfall.Presentation
{
    // All emitters share a bounded pool of world-space billboards. No per-hit GameObjects.
    public sealed class VfxPoolDirector : MonoBehaviour
    {
        ParticleSystem pool;
        Material sparks;
        IGameEventBus bus;
        readonly System.Random rng = new(741);
        public void Bind(IGameEventBus events)
        {
            if (bus != null)
            {
                bus.Unsubscribe<HitEvent>(Hit);
                bus.Unsubscribe<SkillCastEvent>(Cast);
                bus.Unsubscribe<MonsterKilledEvent>(Kill);
                bus.Unsubscribe<LootDroppedEvent>(Drop);
            }
            bus = events;
            if (bus == null) return;
            if (!pool) Setup();
            bus.Subscribe<HitEvent>(Hit);
            bus.Subscribe<SkillCastEvent>(Cast);
            bus.Subscribe<MonsterKilledEvent>(Kill);
            bus.Subscribe<LootDroppedEvent>(Drop);
        }

        void OnDestroy()
        {
            Bind(null);
            if (sparks) Destroy(sparks);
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
