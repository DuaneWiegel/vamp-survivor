// Crimson Vigil 3D: math helpers, random numbers and the broad-phase grid.
// Everything in Sim/ is plain C# with no UnityEngine dependency, so the whole game
// can run headless (see Tools/SimTest) exactly as it runs inside Unity.
using System;
using System.Collections.Generic;

namespace CrimsonVigil
{
    public static class Rng
    {
        static Random r = new Random();
        public static void Seed(int seed) { r = new Random(seed); }
        public static float Value => (float)r.NextDouble();
        public static float Range(float a, float b) => a + (float)r.NextDouble() * (b - a);
        public static int Int(int a, int bInclusive) => r.Next(a, bInclusive + 1);
        public static bool Chance(float p) => r.NextDouble() < p;
        public static T Pick<T>(IList<T> list) => list[r.Next(list.Count)];

        // Weighted sampling without replacement.
        public static List<T> WeightedSample<T>(IList<T> items, IList<float> weights, int n)
        {
            var it = new List<T>(items);
            var w = new List<float>(weights);
            var outList = new List<T>();
            while (outList.Count < n && it.Count > 0)
            {
                float tot = 0;
                foreach (var x in w) tot += x;
                float roll = Value * tot;
                int i = 0;
                for (; i < w.Count - 1; i++) { roll -= w[i]; if (roll <= 0) break; }
                outList.Add(it[i]);
                it.RemoveAt(i);
                w.RemoveAt(i);
            }
            return outList;
        }
    }

    public static class M
    {
        public const float TAU = (float)(Math.PI * 2);
        public const float PI = (float)Math.PI;
        public static float Clamp(float v, float a, float b) => v < a ? a : v > b ? b : v;
        public static float Lerp(float a, float b, float t) => a + (b - a) * t;
        public static float Dist2(float ax, float ay, float bx, float by) { float dx = ax - bx, dy = ay - by; return dx * dx + dy * dy; }
        public static float Hypot(float x, float y) => (float)Math.Sqrt(x * x + y * y);
        public static float Sin(float a) => (float)Math.Sin(a);
        public static float Cos(float a) => (float)Math.Cos(a);
        public static float Atan2(float y, float x) => (float)Math.Atan2(y, x);
        public static float Sqrt(float v) => (float)Math.Sqrt(v);
        public static float Abs(float v) => v < 0 ? -v : v;
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Min(float a, float b) => a < b ? a : b;

        // Deterministic hash -> [0,1) used for procedural decoration.
        public static float Hash2(int x, int y, int s)
        {
            unchecked
            {
                int h = (x * 374761393) ^ (y * 668265263) ^ ((s + 1) * (int)2246822519u);
                h = (h ^ (int)((uint)h >> 13)) * 1274126177;
                h ^= (int)((uint)h >> 16);
                return (uint)h / 4294967296f;
            }
        }

        public static string FmtTime(float t)
        {
            int s = Math.Max(0, (int)Math.Floor(t));
            return (s / 60).ToString("00") + ":" + (s % 60).ToString("00");
        }

        public static string FmtNum(float n)
        {
            double v = Math.Round(n);
            if (v >= 1e6) return (v / 1e6).ToString("0.0") + "M";
            if (v >= 1e4) return (v / 1e3).ToString("0.0") + "k";
            return ((long)v).ToString();
        }

        public static void Compact<T>(List<T> list) where T : IMortal
        {
            int j = 0;
            for (int i = 0; i < list.Count; i++) { var v = list[i]; if (!v.Dead) list[j++] = v; }
            if (j < list.Count) list.RemoveRange(j, list.Count - j);
        }
    }

    public interface IMortal { bool Dead { get; } }

    // Uniform grid for broad-phase collision queries.
    public sealed class SpatialGrid
    {
        readonly float inv;
        readonly Dictionary<long, List<Enemy>> cells = new Dictionary<long, List<Enemy>>();
        readonly List<List<Enemy>> used = new List<List<Enemy>>();

        public SpatialGrid(float cell) { inv = 1f / cell; }

        static long Key(int cx, int cy) => ((long)(cx + 50000) * 100000) + (cy + 50000);

        public void Clear()
        {
            foreach (var a in used) a.Clear();
            used.Clear();
            if (cells.Count > 6000) cells.Clear();
        }

        public void Insert(Enemy e)
        {
            long k = Key((int)Math.Floor(e.x * inv), (int)Math.Floor(e.y * inv));
            if (!cells.TryGetValue(k, out var a)) { a = new List<Enemy>(); cells[k] = a; }
            if (a.Count == 0) used.Add(a);
            a.Add(e);
        }

        public List<Enemy> Query(float x, float y, float r, List<Enemy> outList)
        {
            outList.Clear();
            int x0 = (int)Math.Floor((x - r) * inv), x1 = (int)Math.Floor((x + r) * inv);
            int y0 = (int)Math.Floor((y - r) * inv), y1 = (int)Math.Floor((y + r) * inv);
            for (int cx = x0; cx <= x1; cx++)
                for (int cy = y0; cy <= y1; cy++)
                    if (cells.TryGetValue(Key(cx, cy), out var a)) outList.AddRange(a);
            return outList;
        }
    }
}
