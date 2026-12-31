using System.Collections.Generic;
using UnityEngine;

namespace Ashenfall.Presentation
{
    // Batch all the plates on one articulated joint. Alpha stores the self-lit fraction.
    public sealed class ProceduralMeshLibrary
    {
        readonly List<Vector3> vertices = new();
        readonly List<Color32> colors = new();
        readonly List<Vector2> uv = new();
        readonly List<int> faces = new(), bevels = new();

        public Mesh Bake(string name)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0, uv);
            mesh.subMeshCount = bevels.Count > 0 ? 2 : 1;
            mesh.SetTriangles(faces, 0);
            if (bevels.Count > 0) mesh.SetTriangles(bevels, 1);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            return mesh;
        }

        // Octagonal, chamfered armor plate. Top scale also allows blades, horns and coats.
        public void Plate(Vector3 center, Vector3 size, Color color, Vector3 rotation = default,
            float taper = 1, float bevel = .13f, float corner = .42f)
        {
            var q = Quaternion.Euler(rotation);
            var radius = size * .5f;
            float inset = Mathf.Min(radius.x, radius.y, radius.z) * bevel;
            float cut = Mathf.Clamp01(1 - corner);
            Vector3 Point(int index, int ring)
            {
                float x = index switch { 0 or 3 => -cut, 1 or 2 => -1, 4 or 7 => cut, _ => 1 };
                float z = index switch { 0 or 7 => -1, 1 or 6 => -cut, 2 or 5 => cut, _ => 1 };
                float y = ring < 2 ? -1 : 1;
                float shrink = ring == 0 || ring == 3 ? inset : 0;
                float width = y > 0 ? taper : 1;
                return center + q * new Vector3(x * (radius.x - shrink) * width,
                    y * (radius.y - inset + shrink), z * (radius.z - shrink) * width);
            }

            // Clockwise when viewed from above.
            for (int ring = 0; ring < 3; ring++)
            {
                bool trim = ring != 1;
                if (trim && inset == 0) continue;
                for (int i = 0; i < 8; i++)
                {
                    int a = i, b = (i + 1) % 8;
                    Quad(Point(a, ring), Point(b, ring), Point(b, ring + 1), Point(a, ring + 1),
                        color, trim ? bevels : faces);
                }
            }
            for (int side = 0; side < 2; side++)
            {
                int ring = side * 3;
                for (int i = 0; i < 3; i++)
                {
                    Vector3 P(int n) => Point(side == 0 ? 7 - n : n, ring);
                    Quad(P(0), P(i*2+1), P(i*2+2), P(i*2+3), color, faces);
                }
            }
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Color color, List<int> indices)
        {
            int start = vertices.Count;
            vertices.Add(a); vertices.Add(b); vertices.Add(c); vertices.Add(d);
            for (int i = 0; i < 4; i++) colors.Add(color);
            float u = (b - a).magnitude, v = (d - a).magnitude;
            uv.Add(Vector2.zero); uv.Add(new Vector2(u, 0));
            uv.Add(new Vector2(u, v)); uv.Add(new Vector2(0, v));
            indices.Add(start); indices.Add(start+1); indices.Add(start+2);
            indices.Add(start); indices.Add(start+2); indices.Add(start+3);
        }
    }
}
