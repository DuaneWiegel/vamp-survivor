// Crimson Vigil 3D: small procedural meshes (flat discs, rings, slash crescents) and textures
// (graveyard ground, soft particle dot, pixel-art icons) built in code, so the project needs no image files.
using System.Collections.Generic;
using UnityEngine;

namespace CrimsonVigil.View
{
    public static class MeshKit
    {
        // Flat unit disc on the XZ plane (radius 1), facing up.
        public static Mesh Disc(int segs)
        {
            var v = new List<Vector3> { Vector3.zero };
            var uv = new List<Vector2> { new Vector2(0.5f, 0.5f) };
            var col = new List<Color> { Color.white };
            var tri = new List<int>();
            for (int i = 0; i <= segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2;
                v.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
                uv.Add(new Vector2(Mathf.Cos(a) * 0.5f + 0.5f, Mathf.Sin(a) * 0.5f + 0.5f));
                col.Add(new Color(1, 1, 1, 0.35f)); // brighter centre, softer rim
                if (i > 0) { tri.Add(0); tri.Add(i + 1); tri.Add(i); }
            }
            return Build("Disc", v, uv, col, tri);
        }

        // Flat ring between radius inner..1.
        public static Mesh Ring(int segs, float inner)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var col = new List<Color>();
            var tri = new List<int>();
            for (int i = 0; i <= segs; i++)
            {
                float a = i / (float)segs * Mathf.PI * 2;
                var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                v.Add(d * inner); v.Add(d);
                uv.Add(new Vector2(i / (float)segs, 0)); uv.Add(new Vector2(i / (float)segs, 1));
                col.Add(new Color(1, 1, 1, 0.2f)); col.Add(Color.white);
                if (i > 0)
                {
                    int b = i * 2;
                    tri.Add(b - 2); tri.Add(b); tri.Add(b - 1);
                    tri.Add(b - 1); tri.Add(b); tri.Add(b + 1);
                }
            }
            return Build("Ring", v, uv, col, tri);
        }

        // A sword-swipe crescent lying flat, sweeping toward +X, about 1 unit wide and 0.5 deep.
        public static Mesh Crescent(int segs)
        {
            var v = new List<Vector3>();
            var uv = new List<Vector2>();
            var col = new List<Color>();
            var tri = new List<int>();
            for (int i = 0; i <= segs; i++)
            {
                float k = i / (float)segs;
                float a = Mathf.Lerp(-1.25f, 1.25f, k);
                float thick = Mathf.Sin(k * Mathf.PI) * 0.22f + 0.01f;
                var outer = new Vector3(Mathf.Cos(a) * 0.5f, 0, Mathf.Sin(a) * 0.5f);
                var inner = new Vector3(Mathf.Cos(a) * (0.5f - thick), 0, Mathf.Sin(a) * (0.5f - thick) * 0.9f);
                v.Add(inner); v.Add(outer);
                uv.Add(new Vector2(k, 0)); uv.Add(new Vector2(k, 1));
                float alpha = Mathf.Clamp01(k * 1.6f); // the leading edge is the brightest
                col.Add(new Color(1, 1, 1, alpha * 0.4f)); col.Add(new Color(1, 1, 1, alpha));
                if (i > 0)
                {
                    int b = i * 2;
                    tri.Add(b - 2); tri.Add(b); tri.Add(b - 1);
                    tri.Add(b - 1); tri.Add(b); tri.Add(b + 1);
                    // back faces too, so the camera never sees it culled
                    tri.Add(b - 2); tri.Add(b - 1); tri.Add(b);
                    tri.Add(b - 1); tri.Add(b + 1); tri.Add(b);
                }
            }
            return Build("Crescent", v, uv, col, tri);
        }

        static Mesh Build(string name, List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.SetUVs(0, uv);
            m.SetColors(col);
            m.SetTriangles(tri, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }

    public static class TextureKit
    {
        // Mossy night grass with dirt patches and a few flagstones. Tiles seamlessly.
        public static Texture2D Ground(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "Ground", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, anisoLevel = 4 };
            var px = new Color[n * n];
            var grassA = new Color(0.16f, 0.22f, 0.17f);
            var grassB = new Color(0.11f, 0.16f, 0.13f);
            var dirt = new Color(0.2f, 0.16f, 0.15f);
            var stone = new Color(0.27f, 0.26f, 0.3f);
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = x / (float)n, v = y / (float)n;
                    float large = Fbm(u, v, 4, 3);
                    float fine = Fbm(u, v, 32, 2);
                    var c = Color.Lerp(grassB, grassA, Mathf.Clamp01(large * 1.4f - 0.2f));
                    c = Color.Lerp(c, dirt, Mathf.SmoothStep(0, 1, (Fbm(u + 0.37f, v + 0.11f, 3, 3) - 0.58f) * 6));
                    c *= 0.85f + fine * 0.3f;
                    // blades: tiny bright specks
                    if (M.Hash2(x, y, 5) > 0.985f) c = Color.Lerp(c, new Color(0.32f, 0.42f, 0.28f), 0.7f);
                    px[y * n + x] = new Color(c.r, c.g, c.b, 1);
                }
            // a few square flagstones
            for (int i = 0; i < 5; i++)
            {
                int cx = (int)(M.Hash2(i, 1, 21) * n), cy = (int)(M.Hash2(i, 2, 21) * n), s = n / 14 + (int)(M.Hash2(i, 3, 21) * n / 18);
                for (int y = -s; y <= s; y++)
                    for (int x = -s; x <= s; x++)
                    {
                        int xx = ((cx + x) % n + n) % n, yy = ((cy + y) % n + n) % n;
                        bool edge = Mathf.Abs(x) >= s - 1 || Mathf.Abs(y) >= s - 1;
                        float k = 0.85f + M.Hash2(xx, yy, 9) * 0.15f;
                        px[yy * n + xx] = edge ? Color.Lerp(px[yy * n + xx], Color.black, 0.5f) : Color.Lerp(px[yy * n + xx], stone * k, 0.85f);
                    }
            }
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        static float Fbm(float u, float v, int freq, int oct)
        {
            float sum = 0, amp = 0.5f, norm = 0;
            for (int o = 0; o < oct; o++)
            {
                sum += TileNoise(u, v, freq) * amp;
                norm += amp;
                amp *= 0.5f;
                freq *= 2;
            }
            return sum / norm;
        }

        // Value noise on a periodic lattice, so the texture repeats without seams.
        static float TileNoise(float u, float v, int f)
        {
            float x = u * f, y = v * f;
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3 - 2 * fx);
            fy = fy * fy * (3 - 2 * fy);
            float H(int a, int b) => M.Hash2(((a % f) + f) % f, ((b % f) + f) % f, f);
            return Mathf.Lerp(Mathf.Lerp(H(x0, y0), H(x0 + 1, y0), fx), Mathf.Lerp(H(x0, y0 + 1), H(x0 + 1, y0 + 1), fx), fy);
        }

        public static Texture2D SoftDot(int n)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { name = "SoftDot", wrapMode = TextureWrapMode.Clamp };
            var px = new Color[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n * 2 - 1, dy = (y + 0.5f) / n * 2 - 1;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1 - d);
                    a = a * a;
                    px[y * n + x] = new Color(1, 1, 1, a);
                }
            t.SetPixels(px);
            t.Apply();
            return t;
        }

        static readonly Dictionary<string, Texture2D> icons = new Dictionary<string, Texture2D>();

        // The 12x12 pixel-art icons from the 2D version, as point-filtered textures.
        public static Texture2D Icon(string id)
        {
            if (id == null) return null;
            if (icons.TryGetValue(id, out var cached)) return cached;
            if (!IconArt.All.TryGetValue(id, out var def)) { icons[id] = null; return null; }
            int h = def.rows.Length, w = def.rows[0].Length;
            var t = new Texture2D(w, h, TextureFormat.RGBA32, false) { name = "icon_" + id, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                string row = def.rows[y];
                for (int x = 0; x < w; x++)
                {
                    char ch = x < row.Length ? row[x] : '.';
                    Color c = Color.clear;
                    if (ch != '.' && ch != ' ')
                    {
                        if (def.pal.TryGetValue(ch, out var hex)) c = ModelLibrary.Hex(hex);
                        else if (ch == 'O') c = ModelLibrary.Hex("#140b14");
                        else c = Color.magenta;
                    }
                    px[(h - 1 - y) * w + x] = c; // texture rows run bottom-up
                }
            }
            t.SetPixels(px);
            t.Apply();
            icons[id] = t;
            return t;
        }

        static Texture2D white;
        public static Texture2D White
        {
            get
            {
                if (!white)
                {
                    white = new Texture2D(2, 2) { name = "White" };
                    white.SetPixels(new[] { Color.white, Color.white, Color.white, Color.white });
                    white.Apply();
                }
                return white;
            }
        }
    }
}
