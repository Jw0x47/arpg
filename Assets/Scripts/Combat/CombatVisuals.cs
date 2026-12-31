using Ashenfall.Core;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ashenfall.Combat
{
    // Short-lived geometry travels with the simulation. Presentation adds cast/impact particles.
    internal sealed class CombatVisuals
    {
        readonly Dictionary<Color, Material> palette = new();
        readonly List<(Transform model, float life)> flashes = new();
        readonly Mesh shard = new Mesh { name = "Spell crystal" };
        static readonly Color Ice = new(.18f, .89f, 1), Amber = new(1, .3f, .04f),
            Rune = new(.25f, 1, .6f), Gold = new(1, .79f, .36f);

        public CombatVisuals()
        {
            shard.vertices = new[] { Vector3.forward, Vector3.right, Vector3.up, Vector3.left, Vector3.down, Vector3.back };
            shard.triangles = new[] { 0,1,2, 0,2,3, 0,3,4, 0,4,1, 5,2,1, 5,3,2, 5,4,3, 5,1,4 };
            shard.RecalculateNormals();
        }

        static Color Tint(Element e) => e switch
        {
            Element.Fire => Amber, Element.Cold => Ice, Element.Lightning => new Color(.57f,.5f,1),
            Element.Chaos => Rune, _ => Gold
        };

        Material MaterialFor(Color tint)
        {
            if (!palette.TryGetValue(tint, out var material))
            {
                var shader = Shader.Find("Sprites/Default") ?? Shader.Find("Standard");
                material = new Material(shader) { color = tint };
                palette.Add(tint, material);
            }
            return material;
        }

        void Gem(Transform root, Color tint, Vector3 position, Vector3 scale, float tilt = 0)
        {
            var part = new GameObject("Facet");
            part.transform.SetParent(root, false);
            part.transform.localPosition = position;
            part.transform.localScale = scale;
            part.transform.localRotation = Quaternion.Euler(0, 0, tilt);
            part.AddComponent<MeshFilter>().sharedMesh = shard;
            var renderer = part.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = MaterialFor(tint);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        Material flameGlow;

        // From behind a projectile the straight trail is foreshortened. Let the
        // flames rise off its path so the wake remains visible to the caster.
        void Flame(Transform root, float side, float length, float width, bool halo)
        {
            var line = new GameObject("Flame").AddComponent<LineRenderer>();
            line.transform.SetParent(root, false);
            line.useWorldSpace = false;
            line.sharedMaterial = halo ? flameGlow : MaterialFor(Color.white);
            line.startColor = halo ? Amber : new Color(1, .96f, .52f);
            line.endColor = new Color(1, .12f, .01f, 0);
            line.startWidth = width;
            line.endWidth = halo ? width : 0;
            line.positionCount = 7;
            for (int i = 0; i < line.positionCount; i++)
            {
                float t = i / 6f;
                float bend = side * (.065f + .168f * t) + .043f * Mathf.Sin(7 * t);
                line.SetPosition(i, new Vector3(bend, t * length - (halo ? .32f : .05f), -.15f - t * .92f));
            }
        }

        public Transform Projectile(SkillId skill, Vector3 position, Vector3 direction, Element element)
        {
            var root = new GameObject(skill.ToString()).transform;
            root.position = position;
            root.forward = direction;
            if (skill is SkillId.IncinerateBeam or SkillId.ChainLightning) return root;
            bool arrow = skill == SkillId.PhantomArrow;
            bool javelin = skill == SkillId.SpectralThrow;
            float width = arrow ? .045f : javelin ? .075f : .18f;
            Gem(root, Tint(element), Vector3.zero, new Vector3(width, width, arrow ? .55f : javelin ? .85f : .32f));
            Gem(root, Color.white, Vector3.forward * .18f, new Vector3(width * .74f, width * .74f, .25f));
            if (skill == SkillId.Fireball)
            {
                if (!flameGlow)
                    flameGlow = new Material(Resources.Load<Shader>("Shaders/Ember") ??
                        Shader.Find("Sprites/Default") ?? Shader.Find("Standard"));
                Flame(root, 0, .62f, .89f, true);
                Flame(root, 0, .61f, .21f, false);
                Flame(root, -1, .32f, .096f, false);
                Flame(root, 1, .43f, .105f, false);
            }
            if (javelin)
            {
                Gem(root, Ice, Vector3.forward * .71f, new Vector3(.16f, .055f, .33f));
                Gem(root, Ice, Vector3.back * .66f, new Vector3(.1f, .035f, .18f));
            }
            var trail = root.gameObject.AddComponent<TrailRenderer>();
            trail.time = .11f;
            trail.startWidth = width * 1.8f;
            trail.endWidth = 0;
            trail.sharedMaterial = MaterialFor(skill == SkillId.Fireball ? new Color(1, .45f, .08f, .36f) : Tint(element));
            trail.endColor = Color.clear;
            return root;
        }

        public Transform FieldModel(SkillSpec s, Vector3 point)
        {
            var root = new GameObject(s.Skill.ToString()).transform;
            root.position = point;
            if (s.Skill == SkillId.RaiseBoneSentinel)
            {
                Color bone = new(.92f, .85f, .68f);
                Gem(root, bone, Vector3.up * .15f, new Vector3(.24f,.28f,.22f));
                Gem(root, bone, Vector3.down * .04f, new Vector3(.16f,.13f,.15f));
                Gem(root, Rune, Vector3.down * .25f, new Vector3(.13f,.34f,.13f));
                for (int i = -1; i <= 1; i += 2)
                {
                    Gem(root, Color.black, new Vector3(i * .09f,.15f,.14f), new Vector3(.09f,.07f,.05f), i * 20);
                    Gem(root, Ice, new Vector3(i * .09f,.15f,.19f), Vector3.one * .03f);
                    Gem(root, bone, new Vector3(i * .22f,.29f,0), new Vector3(.07f,.27f,.08f), i * -25);
                    for (int j = 0; j < 3; j++)
                        Gem(root, bone, new Vector3(i * .25f,-.19f - j * .11f,0),
                            new Vector3(.24f - j * .04f,.05f,.1f), i * 18);
                }
                return root;
            }
            for (int i = 0; i < 12; i++)
            {
                var offset = Quaternion.Euler(0, i * 137, 0) * Vector3.forward * s.Radius * Mathf.Sqrt(i / 12f);
                if (s.Skill == SkillId.RainOfArrows)
                    Gem(root, Gold, offset, new Vector3(.045f,.85f,.045f));
                else Gem(root, Tint(s.Element), offset, new Vector3(.1f,.15f + .14f * (i % 3),.11f), i * 7);
            }
            return root;
        }

        public void Trace(Vector3 from, Vector3 to, Element e)
        {
            var line = new GameObject("Arc").AddComponent<LineRenderer>();
            line.sharedMaterial = MaterialFor(Tint(e));
            line.startWidth = .14f;
            line.endWidth = .05f;
            line.positionCount = 10;
            for (int i = 0; i < 10; i++)
            {
                var p = Vector3.Lerp(from, to, i / 9f);
                if (e == Element.Lightning && i != 0 && i != 9) p.y += i % 2 == 1 ? .14f : -.14f;
                line.SetPosition(i, p);
            }
            flashes.Add((line.transform, .14f));
        }

        public void Shatter(Vector3 point)
        {
            for (int i = 0; i < 12; i++)
                Trace(point, point + Quaternion.Euler(i * 81, i * 137, 0) * Vector3.forward * 1.6f, Element.Cold);
        }

        public void Tick(float dt)
        {
            for (int i = flashes.Count - 1; i >= 0; i--)
            {
                var (model, life) = flashes[i];
                if (life > dt) flashes[i] = (model, life - dt);
                else { Remove(model); flashes.RemoveAt(i); }
            }
        }

        public static void Remove(Transform t)
        {
            if (t) Free(t.gameObject);
        }

        static void Free(Object obj)
        {
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        public void Clear()
        {
            foreach (var f in flashes) Remove(f.model);
            flashes.Clear();
        }

        public void Dispose()
        {
            Clear();
            Free(shard);
            if (flameGlow) Free(flameGlow);
            foreach (var mat in palette.Values) Free(mat);
        }
    }
}
