using UnityEngine;

namespace Ashenfall.Presentation
{
    public static class ProceduralTextureLibrary
    {
        static Texture2D albedo, bump;
        static Material[] materials;
        public static Texture2D Albedo { get { EnsureMaps(); return albedo; } }
        public static Texture2D Bump { get { EnsureMaps(); return bump; } }

        internal static Shader Load(string name, string fallback)
        {
            var shader = Resources.Load<Shader>("Shaders/" + name);
            return shader && shader.isSupported ? shader : Shader.Find(fallback);
        }

        public static void Dress(Transform joint, Mesh mesh)
        {
            if (materials == null || !materials[0])
            {
                Shader shader = Load("Forged", "Standard");
                if (!shader) return;
                materials = new[] { new Material(shader), new Material(shader) };
                foreach (var material in materials)
                {
                    material.mainTexture = Albedo;
                    material.SetTexture("_BumpMap", Bump);
                }
                if (shader.name == "Ashenfall/Forged")
                    materials[1].SetFloat("_Edge", 1);
            }
            joint.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = joint.gameObject.AddComponent<MeshRenderer>();
            if (mesh.subMeshCount == 1) renderer.sharedMaterial = materials[0];
            else renderer.sharedMaterials = materials;
        }

        static void EnsureMaps()
        {
            if (albedo && bump) return;
            const int size = 128;
            var random = new System.Random(153);
            var heights = new float[size * size];
            // Periodic value noise across five scales. Neighbours wrap at both seams.
            for (int period = 4; period <= 64; period *= 2)
            {
                var field = new float[period*period];
                for (int i = 0; i < field.Length; i++) field[i] = (float)random.NextDouble() - .5f;
                float Value(int x, int y) => field[x % period + (y % period) * period];
                for (int i = 0; i < heights.Length; i++)
                {
                    float u = (i % size) * period / (float)size, v = (i / size) * period / (float)size;
                    int x = (int)u, y = (int)v;
                    heights[i] += Mathf.Lerp(Mathf.Lerp(Value(x,y), Value(x+1,y), u-x),
                        Mathf.Lerp(Value(x,y+1), Value(x+1,y+1), u-x), v-y) / Mathf.Sqrt(period);
                }
            }
            float H(int x, int y) => heights[(x + size) % size + (y + size) % size * size];
            var surface = new Color32[heights.Length];
            var normals = new Color32[heights.Length];
            for (int i = 0; i < heights.Length; i++)
            {
                int x = i % size, y = i / size;
                float grain = .86f + heights[i] * .42f;
                surface[i] = new Color(grain, grain, grain, 1);
                var n = new Vector3(H(x-1,y)-H(x+1,y), H(x,y-1)-H(x,y+1), 1).normalized;
                normals[i] = new Color(.5f + n.x*.5f, .5f + n.y*.5f, .5f + n.z*.5f);
            }
            Texture2D Map(string label, Color32[] pixels, bool linear)
            {
                var tex = new Texture2D(size, size, TextureFormat.RGBA32, true, linear)
                    { name = label, wrapMode = TextureWrapMode.Repeat };
                tex.SetPixels32(pixels);
                tex.Apply();
                return tex;
            }
            albedo = Map("Hammered grain", surface, false);
            bump = Map("Hammered normals", normals, true);
        }
    }
}
