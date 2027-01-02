using System;
using System.Collections.Generic;
using UnityEngine;
using Ashenfall.Core;

namespace Ashenfall.UI
{
    // Original line art in a 32-unit grid. Rasterize at double density once per symbol.
    sealed class UiArt : IDisposable
    {
        public readonly Texture2D Above, Below, Glass, Disc, Ring, Haze, Slate, Edge, Jewel;
        readonly List<Texture2D> textures = new();
        readonly Dictionary<string, Texture2D> symbols = new();
        readonly Texture2D[] sweeps = new Texture2D[41];

        public UiArt()
        {
            Above = Paint(32, (p, d) => Alpha(16*Mathf.Min(1-p.y,(1+p.y-2*Mathf.Abs(p.x))*.4472f)));
            Below = Paint(32, (p, d) => Alpha(16*Mathf.Min(1+p.y,(1-p.y-2*Mathf.Abs(p.x))*.4472f)));
            Jewel = Paint(64, (p, d) => Alpha((1 - Mathf.Abs(p.x) - Mathf.Abs(p.y)) * 32));
            Disc = Paint(128, (p, d) => Alpha(64 - d * 64));
            Ring = Paint(128, (p, d) => Alpha(Mathf.Min(64 - d * 64, d * 64 - 60)));
            Haze = Paint(128, (p, d) => Alpha(Mathf.Pow(Mathf.Max(0, 1 - d), 2)));
            Glass = Paint(128, (p, d) =>
            {
                var c = Alpha(64 - d * 64);
                float light = Mathf.Clamp01(1 - (p + new Vector2(.32f,.46f)).magnitude * 3);
                return new Color(1, 1, 1, c.a * (.55f * light + .35f * Mathf.Pow(d, 8)));
            });
            Slate = Paint(128, (p, d) =>
            {
                float v = .68f + Mathf.PerlinNoise(p.x * 6, p.y * 3) * .14f - p.y * .14f
                    + .09f * Mathf.Repeat(Mathf.Sin(p.x * 322 + p.y * 121) * 997, 1);
                return new Color(v, v, v);
            });
            Edge = Paint(128, (p, d) => Alpha(.20f + Mathf.Min(1, d * d * .65f)));
        }

        static Color Alpha(float a) => new(1, 1, 1, Mathf.Clamp01(a));

        Texture2D Paint(int size, Func<Vector2, float, Color> sample)
        {
            var pixels = new Color32[size * size];
            for (int i = 0; i < pixels.Length; ++i)
            {
                Vector2 p = new Vector2(i % size + .5f, size - i / size - .5f) * (2f / size) - Vector2.one;
                pixels[i] = sample(p, p.magnitude);
            }
            return Store(size, pixels);
        }

        Texture2D Store(int size, Color32[] pixels)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false) {
                wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            t.SetPixels32(pixels);
            t.Apply(false, true);
            textures.Add(t);
            return t;
        }

        public Texture2D Sweep(float fraction)
        {
            int i = Mathf.Clamp(Mathf.CeilToInt(fraction * 40), 1, 40);
            return sweeps[i] ??= Paint(64, (p, d) =>
                Alpha(Mathf.Repeat(Mathf.Atan2(-p.x, -p.y) / (2 * Mathf.PI), 1) <= i / 40f ? 1 : 0));
        }

        public Texture2D Icon(string path)
        {
            if (symbols.TryGetValue(path, out var texture)) return texture;
            var pixels = new Color32[64 * 64];
            foreach (var stroke in path.Split('/'))
            {
                var coords = stroke.Split(' ');
                Vector2 At(int i) => new(int.Parse(coords[i]) * 2, int.Parse(coords[i+1]) * 2);
                for (int i = 2; i < coords.Length; i += 2)
                {
                    var a = At(i - 2);
                    var b = At(i);
                    var ab = b - a;
                    for (int y = 0; y < 64; ++y)
                    for (int x = 0; x < 64; ++x)
                    {
                        var ap = new Vector2(x + .5f, y + .5f) - a;
                        float u = Mathf.Clamp01(Vector2.Dot(ap, ab) / Mathf.Max(1, ab.sqrMagnitude));
                        float intensity = Mathf.Clamp01(2.05f - (ap - ab * u).magnitude);
                        int index = (63-y) * 64 + x;
                        if (intensity > pixels[index].a / 255f) pixels[index] = Alpha(intensity);
                    }
                }
            }
            return symbols[path] = Store(64, pixels);
        }

        public void Dispose()
        {
            foreach (var t in textures) UnityEngine.Object.Destroy(t);
        }

        public const string Star = "16 1 19 12 30 16 19 19 16 31 13 19 2 16 13 12 16 1/6 6 9 9/23 23 26 26/6 26 9 23/23 9 26 6";
        public const string Crystal = "16 2 27 12 16 30 5 12 16 2/16 2 12 12 16 30 20 12 16 2/5 12 27 12";
        public const string Shield = "16 2 28 7 26 20 16 30 6 20 4 7 16 2/16 6 16 25/9 11 23 11/9 16 16 22 23 16";
        public const string Arrow = "4 28 26 6/18 7 29 3 25 14 24 8 18 7/4 22 10 16 10 22 16 22 10 28 4 28 4 22";
        public const string Bow = "4 28 26 6/20 6 28 4 26 12/3 5 14 7 22 10 25 18 27 29 3 5/5 9 23 27";
        public const string Blade = "4 28 10 22/5 18 14 27/9 20 23 4 29 3 28 9 12 23/23 9 11 21";
        public const string Axe = "4 28 27 5/11 6 17 8 24 15 26 22 30 15 29 9 23 3 17 2 11 6";
        public const string Hammer = "4 28 18 14/11 8 17 2 30 15 24 21 11 8/15 6 26 17/3 25 7 29";
        public const string Staff = "5 28 20 13/17 4 23 2 29 8 27 14 18 15 17 4/21 8 23 6 26 9 24 11 21 8/12 14 17 19";
        public const string Flame = "16 2 23 11 23 17 27 13 28 20 24 27 16 30 8 27 4 20 6 12 10 16 10 10 16 2/16 28 12 23 17 14 21 23 16 28";
        public const string Flask = "11 3 21 3 21 6 11 6 11 3/13 6 13 12 7 18 7 24 11 29 21 29 25 24 25 18 19 12 19 6/8 18 14 20 24 18/11 22 13 25";
        public const string Circle = "16 3 23 5 28 11 28 21 23 27 16 29 9 27 4 21 4 11 9 5 16 3/9 11 16 7 23 11 16 15 9 11";
        public static readonly string[] Skills = {
            Blade, Hammer, "3 11 9 5 20 3 28 8 30 16 24 24 14 26 7 21 7 14 14 9 21 11 23 16 17 20 13 17/24 24 18 30",
            Shield, "3 28 25 6/14 11 29 3 21 18/4 20 14 30/19 5 4 16", Bow,
            "10 4 4 18 9 14/16 10 10 27 17 22/26 6 20 23 27 18", Axe,
            "16 3 30 26 2 26 16 3/12 14 20 14 16 22 12 14/6 6 9 9/26 6 23 9",
            Flame, "20 2 5 18 15 17 11 30 28 11 17 12 20 2", Crystal,
            "16 2 16 30/4 9 28 23/4 23 28 9/10 6 16 11 22 6/10 26 16 21 22 26/5 15 11 14 10 8/27 17 21 18 22 24",
            "4 28 27 5/3 22 19 6/10 29 27 12/19 3 29 3 29 13",
            "10 22 4 18 4 10 10 4 22 4 28 10 28 18 22 22 21 28 11 28 10 22/9 13 13 15 9 17 9 13/23 13 19 15 23 17 23 13/16 23 16 28",
            "3 24 8 11 16 6 24 11 28 24 20 19/28 24 29 16/16 13 10 24 16 21 22 24 16 13",
            Star, "3 19 17 4 24 3 8 20 3 19/8 29 24 12 29 13 15 28 8 29/5 14 14 23/18 9 27 18"
        };
        public const string Bag = "4 11 7 8 25 8 28 11 28 25 25 28 7 28 4 25 4 11/4 13 10 19 22 19 28 13/13 17 19 17 19 22 13 22 13 17/11 8 11 5 13 3 19 3 21 5 21 8";
        public const string Magnet = "5 4 5 17 7 24 12 28 20 28 25 24 27 17 27 4 21 4 21 17 20 20 17 22 15 22 12 20 11 17 11 4 5 4/5 10 11 10/21 10 27 10";
        static readonly string[] Armor = {
            Blade, Shield, "5 24 5 10 10 5 22 5 27 10 27 24 20 28 20 18 25 15 7 15 12 18 12 28 5 24/16 5 16 24",
            "4 6 11 3 16 9 21 3 28 6 24 16 24 26 16 29 8 26 8 16 4 6/8 12 16 17 24 12/16 17 16 26",
            "8 28 8 21 3 12 6 10 11 15 11 4 15 4 15 12 15 2 19 2 19 12 19 4 23 4 23 13 23 7 27 7 27 19 22 24 22 28 8 28",
            "12 4 26 4 24 27 4 27 4 22 14 16 12 4/12 9 25 9/5 23 24 23",
            "4 3 9 12 16 16 23 12 28 3/16 16 22 22 16 29 10 22 16 16", Circle, Bag, Magnet
        };
        public static string Gear(Slot slot, WeaponType weapon = WeaponType.None) => weapon switch
        {
            WeaponType.Axe => Axe, WeaponType.Warhammer => Hammer, WeaponType.Staff or WeaponType.Wand => Staff,
            WeaponType.Bow => Bow, WeaponType.HeaterShield or WeaponType.TowerShield => Shield,
            WeaponType.Greatsword or WeaponType.Dagger => Blade, _ => Armor[(int)slot]
        };
    }

    // Logical pixels, top-left origin. Only the backing array uses bottom-up texture rows.
    sealed class UiCanvasBuffer : IDisposable
    {
        readonly Color32[] pixels;
        readonly int width,height;
        Texture2D texture;

        public UiCanvasBuffer(int width,int height)
        {
            this.width=width;
            this.height=height;
            pixels=new Color32[width*height];
        }

        public void Clear() => Array.Clear(pixels,0,pixels.Length);

        public Texture2D Upload()
        {
            texture ??= new Texture2D(width,height,TextureFormat.RGBA32,false)
                { hideFlags=HideFlags.HideAndDontSave,wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear };
            texture.SetPixels32(pixels);
            texture.Apply(false);
            return texture;
        }

        public void Dispose() { if(texture) UnityEngine.Object.Destroy(texture); }

        public Color32 Pixel(int x,int y) => pixels[(height-1-y)*width+x];
        public void SetPixel(int x,int y,Color32 color) => pixels[(height-1-y)*width+x]=color;

        void Paint(int x,int y,Color32 color,float coverage)
        {
            if(coverage<=0) return;
            int index=(height-1-y)*width+x;
            if(coverage>=1 && color.a==255) { pixels[index]=color; return; }
            Color src=color, dst=pixels[index];
            float alpha=src.a*Mathf.Min(1,coverage);
            float combined=alpha+dst.a*(1-alpha);
            if(combined<=0) return;
            Color result=Color.LerpUnclamped(dst,src,alpha/combined);
            result.a=combined;
            pixels[index]=result;
        }

        public void Stroke(Vector2 a,Vector2 b,float width,Color color)
        {
            Vector2 v=b-a;
            Box((a+b)*.5f,new Vector2(v.magnitude*.5f,width*.5f),Mathf.Atan2(v.y,v.x),color,color,0);
        }

        // Sample signed distance to the nearest edge at pixel centres, including
        // a one-pixel coverage ramp on both the outline and the interior.
        public void Box(Vector2 center,Vector2 half,float angle,Color32 fill,Color32 edge,float border)
        {
            float c=Mathf.Cos(angle),s=Mathf.Sin(angle);
            float dx=Mathf.Abs(half.x*c)+Mathf.Abs(half.y*s)+1;
            float dy=Mathf.Abs(half.y*c)+Mathf.Abs(half.x*s)+1;
            int x0=Mathf.Max(0,Mathf.FloorToInt(center.x-dx)), x1=Mathf.Min(width,Mathf.CeilToInt(center.x+dx));
            int y0=Mathf.Max(0,Mathf.FloorToInt(center.y-dy)), y1=Mathf.Min(height,Mathf.CeilToInt(center.y+dy));
            for(int y=y0;y<y1;y++)
            for(int x=x0;x<x1;x++)
            {
                float u=x+.5f-center.x,v=y+.5f-center.y;
                float coverage=.5f+Mathf.Min(half.x-Mathf.Abs(u*c+v*s),half.y-Mathf.Abs(v*c-u*s));
                if(coverage<=0) continue;
                Color32 color=border<=0 || coverage>=border+1 ? fill :
                    coverage<=border ? edge : Color32.Lerp(edge,fill,coverage-border);
                Paint(x,y,color,coverage);
            }
        }

        // Draw filled triangles and dots directly so elevation never depends on font coverage.
        public void Elevation(Vector2 center,float delta,float radius,Color color)
        {
            int sign=delta>2.5f ? 1 : delta< -2.5f ? -1 : 0;
            int x0=Mathf.Max(0,Mathf.FloorToInt(center.x-radius-1)), x1=Mathf.Min(width,Mathf.CeilToInt(center.x+radius+1));
            int y0=Mathf.Max(0,Mathf.FloorToInt(center.y-radius-1)), y1=Mathf.Min(height,Mathf.CeilToInt(center.y+radius+1));
            for(int y=y0;y<y1;y++)
            for(int x=x0;x<x1;x++)
            {
                float u=x+.5f-center.x,v=y+.5f-center.y;
                float inset=sign==0 ? radius*.72f-Mathf.Sqrt(u*u+v*v) :
                    Mathf.Min(radius-sign*v,(radius+sign*v-2*Mathf.Abs(u))*.4472f);
                Paint(x,y,color,inset+.5f);
            }
        }
    }
}
