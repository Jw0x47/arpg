using System.Collections.Generic;
using Ashenfall.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace Ashenfall.Player
{
    // All parts are built in grip space (+Y blade axis, +Z forward).
    internal sealed class Armory
    {
        internal const int Layer = 30;
        readonly Dictionary<int, Material> colors = new();
        readonly Dictionary<(float, int), Mesh> shapes = new();
        const int Ink = 0x17202c, Edge = 0xd2eeff, Steel = 0x66839a, Brass = 0xe7a446,
            Leather = 0x633527, Ember = 0xff5e14, Aqua = 0x2defef, Bone = 0xffdfa2, Plum = 0x862936;

        public static Transform Joint(Transform parent, string name, Vector3 position = default)
        {
            var node = new GameObject(name) { layer = Layer }.transform;
            node.SetParent(parent, false);
            node.localPosition = position;
            return node;
        }

        Material Finish(int tint)
        {
            if (colors.TryGetValue(tint, out var material)) return material;
            Color c = new Color32((byte)(tint >> 16), (byte)(tint >> 8), (byte)tint, 255);
            material = new Material(Shader.Find("Standard") ?? Shader.Find("Sprites/Default")) { color = c };
            bool metal = tint == Brass || tint == Steel || tint == Edge;
            material.SetFloat("_Metallic", metal ? .48f : .08f);
            material.SetFloat("_Glossiness", metal ? .63f : .27f);
            material.EnableKeyword("_EMISSION");
            material.SetColor("_EmissionColor", c * (tint == Aqua || tint == Ember ? 1.15f : .19f));
            colors.Add(tint, material);
            return material;
        }

        // Flat-shaded tapered octagons with chamfered collars and capped ends.
        Mesh Shape(float taper, int sides)
        {
            if (shapes.TryGetValue((taper, sides), out var cached)) return cached;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Vector3 Ring(int level, int index)
            {
                float angle = (index + .5f) * Mathf.PI * 2 / sides;
                float y = level switch { 0 => -.5f, 1 => -.45f, 2 => .45f, _ => .5f };
                float r = (level < 2 ? 1 : taper) * (level is 0 or 3 ? .42f : .5f);
                return new Vector3(Mathf.Sin(angle) * r, y, Mathf.Cos(angle) * r);
            }
            void Face(Vector3 a, Vector3 b, Vector3 c)
            {
                triangles.Add(vertices.Count);
                triangles.Add(vertices.Count + 1);
                triangles.Add(vertices.Count + 2);
                vertices.Add(a); vertices.Add(b); vertices.Add(c);
            }
            for (int i = 0; i < sides; i++)
            {
                Face(Vector3.down * .5f, Ring(0,i+1), Ring(0,i));
                Face(Vector3.up * .5f, Ring(3,i), Ring(3,i+1));
                for (int j = 0; j < 3; j++)
                {
                    var a = Ring(j,i);
                    var b = Ring(j,i+1);
                    var c = Ring(j+1,i+1);
                    var d = Ring(j+1,i);
                    Face(a,b,c); Face(c,d,a);
                }
            }
            var mesh = new Mesh { name = "Forged bevel", vertices = vertices.ToArray(), triangles = triangles.ToArray() };
            mesh.RecalculateNormals();
            shapes.Add((taper, sides), mesh);
            return mesh;
        }

        Transform Part(Transform root, int tint, float x, float y, float z,
            float w, float h, float d, float angle = 0, float taper = 1, int sides = 8)
        {
            var part = Joint(root, "Forge", new Vector3(x,y,z));
            part.localScale = new Vector3(w,h,d);
            part.localRotation = Quaternion.Euler(0,0,angle);
            part.gameObject.AddComponent<MeshFilter>().sharedMesh = Shape(taper, sides);
            var renderer = part.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = Finish(tint);
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            return part;
        }

        public Transform Hand(Transform wrist, int sign, List<Transform> fingers)
        {
            var sleeve = Joint(wrist, "Vambrace");
            Part(sleeve, Ink, 0,-.27f,0, .23f,.63f,.20f,0,.67f);
            for (int i = 0; i < 3; i++)
            {
                float width = .16f + i * .026f;
                Part(sleeve, Steel, 0,-.065f - i*.074f,0,width,.070f,width,0,.86f);
                Part(sleeve, Brass, 0,-.03f - i*.074f,0,width + .008f,.018f,width + .008f);
            }
            Part(sleeve, Plum, 0,0,0,.144f,.08f,.14f);
            var palm = Joint(wrist, "Palm");
            Part(palm, Leather, .036f * sign,0,-.018f,.127f,.17f,.14f);
            Part(palm, Ink, .070f * sign,0,-.012f,.090f,.156f,.156f);
            Part(palm, Brass, .063f * sign,0,-.082f,.07f,.079f,.027f,45);
            Part(palm, Aqua, .063f * sign,0,-.096f,.037f,.041f,.018f,45);
            for (int i = 0; i < 4; i++)
            {
                var knuckle = Joint(palm, "Knuckle", new Vector3(sign*.042f,.056f - i*.037f,.035f));
                fingers.Add(knuckle);
                Part(knuckle, Steel, -sign*.026f,0,0,.098f,.038f,.055f);
                Part(knuckle, Brass, -sign*.054f,0,0,.019f,.034f,.063f);
                var tip = Joint(knuckle, "Finger", new Vector3(-sign*.071f,0,-.023f));
                Part(tip, Leather, 0,0,0,.052f,.037f,.077f);
            }
            Part(palm, Leather,-.015f*sign,.04f,-.051f,.065f,.124f,.063f, -sign*53);
            Part(palm, Brass,-.046f*sign,.06f,-.051f,.071f,.04f,.071f,-sign*53);
            return sleeve;
        }

        public void Weapon(Transform root, WeaponType type)
        {
            if (type == WeaponType.None) return;
            if (type is WeaponType.HeaterShield or WeaponType.TowerShield)
            {
                Shield(root, type == WeaponType.TowerShield);
                return;
            }
            Part(root, Leather,0,0,0,.050f,.39f,.050f);
            for (int i = 0; i < 5; i++)
                Part(root, Brass,0,-.16f + i*.078f,0,.062f,.016f,.062f);
            Part(root, Brass,0,-.21f,0,.104f,.092f,.09f,0,.6f);
            switch (type)
            {
                case WeaponType.Greatsword:
                case WeaponType.Dagger:
                case WeaponType.Bow:
                    bool shortBlade = type is WeaponType.Dagger or WeaponType.Bow;
                    float length = shortBlade ? .4f : .96f;
                    float width = shortBlade ? .11f : .16f;
                    Part(root, Edge,0,.19f + length/2,0,width,length,.055f,0,.54f);
                    Part(root, Steel,0,.19f + length/2,-.008f,width*.74f,length - .016f,.060f,0,.53f);
                    Part(root, Edge,0,.26f+length,0,width*.54f,.16f,.03f,0,.01f);
                    Part(root, Ink,0,.191f+length*.38f,-.034f,.035f,length*.74f,.017f,0,.36f);
                    for (int i = 0; i < 4; i++)
                        Part(root, Aqua,0,.28f + i*.077f,-.044f,.017f,.041f,.011f,30);
                    for (int i = -1; i <= 1; i += 2)
                        Part(root, Brass,.095f*i,.173f,0,.074f,.247f,.095f,i*-64, .32f);
                    Part(root, Brass,0,.184f,-.025f,.151f,.15f,.112f,45);
                    Part(root, Ember,0,.184f,-.088f,.081f,.082f,.042f,45);
                    break;
                case WeaponType.Axe:
                case WeaponType.Warhammer:
                    Part(root, Leather,0,.4f,0,.069f,.54f,.07f);
                    Part(root, Brass,0,.47f,0,.092f,.1f,.095f);
                    Part(root, Steel,0,.63f,0,.26f,.25f,.2f);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        bool axe = type == WeaponType.Axe;
                        Part(root, Brass,i*.12f,.63f,0,.236f,.065f,.23f,-90*i);
                        Part(root, Ink,i*.196f,.63f,0,.224f,.13f,.190f,-90*i,axe ? 1.7f : 1);
                        Part(root, Edge,i*.28f,.63f,0,axe ? .39f : .25f,.055f,.22f,-90*i,axe ? 1.17f : 1);
                    }
                    Part(root, Ember,0,.63f,-.107f,.119f,.119f,.05f,45);
                    break;
                case WeaponType.Staff:
                case WeaponType.Wand:
                    bool staff = type == WeaponType.Staff;
                    float h = staff ? .65f : .39f;
                    Part(root, Leather,0,staff ? .04f : .19f,0,.076f,staff ? 1.34f : .39f,.08f,0,.72f);
                    for (int i = 0; i < 5; i++)
                        Part(root, i % 2 == 0 ? Brass : Aqua,0,h-.048f*i,0,.165f-i*.02f,.046f,.165f-i*.02f);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        Part(root, Brass,i*.090f,h+.105f,0,.074f,.278f,.086f,-i*24,.15f);
                        Part(root, Aqua,0,h+.148f+i*.0815f,0,.155f,.163f,.15f,i==1?0:180,.04f,6);
                    }
                    Part(root, Bone,0,h+.15f,-.079f,.038f,.096f,.04f,12);
                    break;
            }
        }

        void Shield(Transform root, bool tower)
        {
            float h = tower ? .76f : .61f;
            float t = tower ? .9f : .49f;
            Part(root, Brass,0,0,.14f,.59f,h,.135f,180,t);
            Part(root, Ink,0,0,.114f,.535f,h-.057f,.127f,180,t);
            Part(root, Steel,0,0,.09f,.481f,h-.099f,.11f,180,t);
            Part(root, Brass,0,0,.032f,.05f,h-.11f,.046f);
            for (int i = -1; i <= 1; i += 2)
            {
                Part(root, Brass,.092f*i,.086f,.029f,.038f,.219f,.038f,-i*49);
                Part(root, Bone,.17f*i,h*.36f,.026f,.035f,.035f,.054f);
            }
            Part(root, Brass,0,0,.01f,.206f,.207f,.091f,45);
            Part(root, Plum,0,0,-.02f,.15f,.15f,.078f,45);
            Part(root, Ember,0,0,-.061f,.07f,.106f,.043f,45);
        }

        public static void Free(Object obj)
        {
            if (Application.isPlaying) Object.Destroy(obj);
            else Object.DestroyImmediate(obj);
        }

        public void Dispose()
        {
            foreach (var mat in colors.Values) Free(mat);
            foreach (var shape in shapes.Values) Free(shape);
        }
    }
}
