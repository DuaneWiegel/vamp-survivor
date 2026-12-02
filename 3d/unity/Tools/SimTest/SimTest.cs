// Headless balance test for the Crimson Vigil simulation. Not part of the Unity build (it lives
// outside Assets/). Compile it together with Assets/Scripts/Sim/*.cs against any .NET runtime:
//   csc -out:simtest.dll Tools/SimTest/SimTest.cs Assets/Scripts/Sim/*.cs
// Usage: simtest [hunters,comma,separated] [god|-] [seed]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using CrimsonVigil;

static class SimTest
{
    sealed class CountingHooks : NullHooks
    {
        public int levelUps, chests, banners;
        public RunResult end;
        public override void LevelUp(List<Option> o) { levelUps++; }
        public override void Chest(ChestResult r) { chests++; }
        public override void Banner(string t, bool big) { banners++; }
        public override void End(RunResult r) { end = r; }
    }

    static float Score(Game g, Option o)
    {
        if (o.kind == "weapon") { if (!o.isNew) return 10; return g.weapons.Count < 4 ? 8 : 2; }
        if (o.kind == "passive")
        {
            bool evo = g.weapons.Any(w => w.def.EvolvePassive == o.id);
            if (evo) return o.isNew ? 9 : 7;
            if (o.isNew) return new[] { "whetstone", "grimoire", "ring", "mirror" }.Contains(o.id) ? 6 : 3;
            return 5;
        }
        return 0;
    }

    // Circle the origin while pushing away from monsters and shots, and detour for pickups.
    static void Bot(Game g)
    {
        var p = g.player;
        float t = g.time * 0.55f, R = 170;
        float mx = M.Cos(t) * R - p.x, my = M.Sin(t) * R - p.y;
        float ml = M.Hypot(mx, my); if (ml == 0) ml = 1; mx /= ml; my /= ml;
        float fx = 0, fy = 0;
        foreach (var e in g.enemies)
        {
            if (e.dead) continue;
            float rad = 95 + e.r * (e.isBoss ? 3 : 1);
            float dx = p.x - e.x, dy = p.y - e.y, d = M.Hypot(dx, dy); if (d == 0) d = 1;
            if (d < rad) { float w = (rad - d) / rad; fx += dx / d * w; fy += dy / d * w; }
        }
        foreach (var s in g.enemyShots)
        {
            float dx = p.x - s.x, dy = p.y - s.y, d = M.Hypot(dx, dy); if (d == 0) d = 1;
            if (d < 70) { float w = (70 - d) / 70 * 2; fx += dx / d * w; fy += dy / d * w; }
        }
        foreach (var k in g.pickups)
        {
            float dx = k.x - p.x, dy = k.y - p.y, d = M.Hypot(dx, dy); if (d == 0) d = 1;
            if (d < 500) { mx += dx / d * 0.8f; my += dy / d * 0.8f; break; }
        }
        g.inputX = mx + fx * 4; g.inputY = my + fy * 4;
    }

    static int Main(string[] args)
    {
        var hunters = (args.Length > 0 ? args[0] : "mara,corvin,ysolde").Split(',');
        bool god = args.Length > 1 && args[1] == "god";
        int seed = args.Length > 2 ? int.Parse(args[2]) : 1234;
        int failures = 0;
        Rng.Seed(seed);
        foreach (var id in hunters)
        {
            Progress.Data = new SaveData { sound = false };
            var g = new Game();
            var hooks = new CountingHooks();
            g.hooks = hooks;
            g.NewRun(id);
            g.godMode = god;
            var sw = Stopwatch.StartNew();
            int n = 0;
            var samples = new List<string>();
            while (g.state != GameState.Over && g.time < 17 * 60 && n < 17 * 60 * 60 + 500)
            {
                if (g.state == GameState.Play) Bot(g);
                if (g.state == GameState.Chest) g.CloseChest();
                if (g.state == GameState.LevelUp) g.ApplyOption(g.levelOptions.OrderByDescending(o => Score(g, o)).First());
                g.Update(1 / 60f);
                n++;
                if (n % 3600 == 0) samples.Add($"{Math.Round(g.time / 60)}m L{g.level} hp{Math.Round(g.player.hp)}/{g.player.maxHp} e{g.enemies.Count} k{g.kills}");
            }
            double ms = sw.Elapsed.TotalMilliseconds;
            Console.WriteLine($"== {id}: state={g.state} time={M.FmtTime(g.time)} level={g.level} kills={g.kills} gold={Math.Round(g.gold)} victory={g.result?.victory} " +
                              $"ms/simsec={ms / (n / 60.0):0.00} levelups={hooks.levelUps} chests={hooks.chests} banners={hooks.banners}");
            Console.WriteLine("   weapons: " + string.Join(", ", g.weapons.Select(w => $"{w.def.Name} L{w.level} dmg{Math.Round(w.dmgDone)}")));
            Console.WriteLine("   relics:  " + string.Join(", ", g.passives.Select(p => $"{p.def.Name} L{p.level}")));
            Console.WriteLine("   hurt by: " + string.Join(", ", g.hurtBy.Select(kv => $"{kv.Key} {Math.Round(kv.Value)}")));
            Console.WriteLine("   " + string.Join(" | ", samples));
            if (g.state != GameState.Over || hooks.end == null) { Console.WriteLine("   !! run did not end"); failures++; }
            if (god && !(g.result?.victory ?? false)) { Console.WriteLine("   !! god-mode run did not win"); failures++; }
        }
        return failures;
    }
}
