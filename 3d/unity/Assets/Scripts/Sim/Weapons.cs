// Crimson Vigil 3D: weapon behaviours. Port of src/weapons.js.
using System.Collections.Generic;

namespace CrimsonVigil
{
    public static class Weapons
    {
        public static List<Enemy> NearestEnemies(Game g, float x, float y, int n, float maxD)
        {
            var best = new List<Enemy>(n);
            var bestD = new List<float>(n);
            float md2 = maxD * maxD;
            if (n <= 0) return best;
            foreach (var e in g.enemies)
            {
                if (e.dead) continue;
                float d2 = M.Dist2(x, y, e.x, e.y);
                if (d2 > md2) continue;
                if (best.Count < n || d2 < bestD[best.Count - 1])
                {
                    int i = bestD.Count;
                    while (i > 0 && bestD[i - 1] > d2) i--;
                    best.Insert(i, e); bestD.Insert(i, d2);
                    if (best.Count > n) { best.RemoveAt(n); bestD.RemoveAt(n); }
                }
            }
            return best;
        }

        static Enemy NearestExcept(Game g, float x, float y, float maxD, HashSet<Enemy> skip)
        {
            Enemy best = null;
            float bd = maxD * maxD;
            foreach (var e in g.enemies)
            {
                if (e.dead || skip.Contains(e)) continue;
                float d2 = M.Dist2(x, y, e.x, e.y);
                if (d2 < bd) { bd = d2; best = e; }
            }
            return best;
        }

        // Damage everything in a circle. slowT > 0 also slows what it hits. Returns the number hit.
        public static int DamageArea(Game g, WeaponInst w, float x, float y, float R, float dmg, float kb, float slowT = 0)
        {
            var near = g.grid.Query(x, y, R + g.maxR, g.q2);
            int n = 0;
            for (int i = 0; i < near.Count; i++)
            {
                var e = near[i];
                if (e.dead) continue;
                float rr = R + e.r;
                float dx = e.x - x, dy = e.y - y;
                if (dx * dx + dy * dy < rr * rr)
                {
                    float d = M.Hypot(dx, dy); if (d == 0) d = 1;
                    if (slowT > 0) e.slowT = slowT;
                    g.Hit(e, dmg, w, dx / d, dy / d, kb);
                    n++;
                }
            }
            g.CheckBraziers(x, y, R);
            return n;
        }

        public static void Update(Game g, WeaponInst w, WStats st, float dt)
        {
            switch (w.def.Kind)
            {
                case WeaponKind.Bolt: Bolt(g, w, st, dt); break;
                case WeaponKind.Slash: Slash(g, w, st, dt); break;
                case WeaponKind.Dagger: Dagger(g, w, st, dt); break;
                case WeaponKind.Orbit: Orbit(g, w, st, dt); break;
                case WeaponKind.Aura: Aura(g, w, st, dt); break;
                case WeaponKind.Axe: Axe(g, w, st, dt); break;
                case WeaponKind.Lightning: Lightning(g, w, st, dt); break;
                case WeaponKind.Flask: Flask(g, w, st, dt); break;
            }
        }

        static void Bolt(Game g, WeaponInst w, WStats st, float dt)
        {
            var s = w.state; var p = g.player;
            w.timer -= dt;
            if (w.timer <= 0)
            {
                var targets = NearestEnemies(g, p.x, p.y, (int)st.amount, 650);
                if (targets.Count == 0) w.timer = 0.15f;
                else { w.timer = st.cooldown; s.targets = targets; s.queue = (int)st.amount; s.qt = 0; s.i = 0; }
            }
            if (s.queue > 0)
            {
                s.qt -= dt;
                if (s.qt <= 0)
                {
                    s.qt = 0.07f;
                    s.queue--;
                    Enemy t = s.targets[s.i++ % s.targets.Count];
                    if (t == null || t.dead) { var n = NearestEnemies(g, p.x, p.y, 1, 650); t = n.Count > 0 ? n[0] : null; }
                    if (t != null)
                    {
                        float a = M.Atan2(t.y - p.y, t.x - p.x);
                        float sp = 380 * st.speed;
                        g.projectiles.Add(new Projectile
                        {
                            kind = ProjKind.Bolt, w = w, x = p.x, y = p.y - 6, vx = M.Cos(a) * sp, vy = M.Sin(a) * sp, sp = sp,
                            r = 7 * st.area, dmg = st.damage, pierce = (int)st.pierce, life = 2.2f, maxLife = 2.2f, kb = st.knockback,
                            homing = st.homing, evolved = w.def.Evolved, rot = a, scale = st.area,
                        });
                        g.hooks.Sound("bolt");
                    }
                }
            }
        }

        static void Slash(Game g, WeaponInst w, WStats st, float dt)
        {
            var s = w.state;
            w.timer -= dt;
            if (w.timer <= 0) { w.timer = st.cooldown; s.queue = (int)st.amount; s.qt = 0; s.n = 0; s.side = g.player.faceX; }
            if (s.queue > 0)
            {
                s.qt -= dt;
                if (s.qt <= 0)
                {
                    s.qt = 0.14f;
                    s.queue--;
                    float dir = s.n % 2 == 0 ? s.side : -s.side;
                    int row = s.n / 2;
                    DoSlash(g, w, st, dir, row);
                    s.n++;
                }
            }
        }

        static void DoSlash(Game g, WeaponInst w, WStats st, float dir, int row)
        {
            var p = g.player;
            bool evo = w.def.Evolved;
            float W = 76 * st.area, H = (evo ? 32 : 26) * st.area;
            float ox = dir * W * 0.85f;
            float oy = -6 + (row % 2 == 0 ? -1 : 1) * (float)System.Math.Ceiling(row / 2f) * H * 1.6f;
            float cx = p.x + ox, cy = p.y + oy;
            var near = g.grid.Query(cx, cy, W + g.maxR, g.q2);
            float healed = 0;
            for (int i = 0; i < near.Count; i++)
            {
                var e = near[i];
                if (e.dead) continue;
                if (M.Abs(e.x - cx) < W + e.r && M.Abs(e.y - cy) < H + e.r)
                {
                    g.Hit(e, st.damage, w, dir, 0, st.knockback);
                    if (st.lifesteal > 0 && healed < 4) { g.Heal(0.5f); healed += 0.5f; }
                }
            }
            g.CheckBraziers(cx, cy, W);
            g.effects.Add(new Effect { kind = FxKind.Slash, ox = ox, oy = oy, dir = dir, W = W, H = H, life = 0.22f, evolved = evo });
            g.hooks.Sound("slash");
        }

        static void Dagger(Game g, WeaponInst w, WStats st, float dt)
        {
            var s = w.state; var p = g.player;
            w.timer -= dt;
            if (w.timer <= 0) { w.timer = st.cooldown; s.queue = (int)st.amount; s.qt = 0; s.n = 0; }
            if (s.queue <= 0) return;
            float baseA = M.Atan2(p.dirY, p.dirX);
            if (w.def.Evolved)
            {
                int n = s.queue;
                s.queue = 0;
                for (int i = 0; i < n; i++) SpawnDagger(g, w, st, baseA + (i - (n - 1) / 2f) * 0.14f, 0);
                g.hooks.Sound("dagger");
                return;
            }
            s.qt -= dt;
            if (s.qt <= 0)
            {
                s.qt = 0.06f;
                s.queue--;
                float off = (s.n % 2 == 1 ? 1 : -1) * (float)System.Math.Ceiling(s.n / 2f) * 7;
                SpawnDagger(g, w, st, baseA + Rng.Range(-0.04f, 0.04f), off);
                s.n++;
                g.hooks.Sound("dagger");
            }
        }

        static void SpawnDagger(Game g, WeaponInst w, WStats st, float a, float off)
        {
            var p = g.player;
            float sp = 540 * st.speed;
            float c = M.Cos(a), s = M.Sin(a);
            g.projectiles.Add(new Projectile
            {
                kind = ProjKind.Dagger, w = w, x = p.x - s * off, y = p.y - 4 + c * off, vx = c * sp, vy = s * sp,
                r = 6 * st.area, dmg = st.damage, pierce = (int)st.pierce, life = 1.1f, maxLife = 1.1f, kb = st.knockback, rot = a,
                evolved = w.def.Evolved, scale = st.area,
            });
        }

        static void Orbit(Game g, WeaponInst w, WStats st, float dt)
        {
            var s = w.state; var p = g.player;
            if (s.orbs == null) { s.orbs = new List<Orb>(); s.fade = 0; s.ang = 0; }
            if (!s.active)
            {
                w.timer -= dt;
                s.fade = M.Max(0, s.fade - dt * 4);
                if (w.timer <= 0) { s.active = true; s.left = 3 * st.duration; }
            }
            else
            {
                s.left -= dt;
                s.fade = M.Min(1, s.fade + dt * 4);
                if (s.left <= 0 && st.eternal <= 0) { s.active = false; w.timer = st.cooldown; }
            }
            int n = System.Math.Max(1, (int)st.amount);
            float R = 74 * st.area, rr = 12 * st.area;
            s.ang += dt * 2.7f * st.speed;
            s.R = R; s.rr = rr;
            while (s.orbs.Count < n) s.orbs.Add(new Orb());
            if (s.orbs.Count > n) s.orbs.RemoveRange(n, s.orbs.Count - n);
            for (int i = 0; i < n; i++)
            {
                float a = s.ang + i * M.TAU / n;
                var o = s.orbs[i];
                o.x = p.x + M.Cos(a) * R;
                o.y = p.y + M.Sin(a) * R;
                if (!s.active) continue;
                var near = g.grid.Query(o.x, o.y, rr + g.maxR, g.q2);
                for (int k = 0; k < near.Count; k++)
                {
                    var e = near[k];
                    if (e.dead) continue;
                    float r2 = rr + e.r;
                    if (M.Dist2(o.x, o.y, e.x, e.y) < r2 * r2 && g.CanHit(e, w.uid, 0.5f))
                    {
                        float dx = e.x - p.x, dy = e.y - p.y, d = M.Hypot(dx, dy); if (d == 0) d = 1;
                        g.Hit(e, st.damage, w, dx / d, dy / d, st.knockback);
                    }
                }
                g.CheckBraziers(o.x, o.y, rr);
            }
        }

        static void Aura(Game g, WeaponInst w, WStats st, float dt)
        {
            var s = w.state; var p = g.player;
            s.R = 58 * st.area;
            s.pulse = M.Max(0, s.pulse - dt * 3);
            s.spin += dt * 0.6f;
            w.timer -= dt;
            if (w.timer <= 0)
            {
                w.timer = st.cooldown;
                s.pulse = 1;
                int n = DamageArea(g, w, p.x, p.y, s.R, st.damage, st.knockback, st.slow > 0 ? 0.8f : 0);
                if (st.heal > 0 && n > 0) g.Heal(0.6f);
            }
        }

        static void Axe(Game g, WeaponInst w, WStats st, float dt)
        {
            var s = w.state; var p = g.player;
            w.timer -= dt;
            if (w.timer <= 0) { w.timer = st.cooldown; s.queue = (int)st.amount; s.qt = 0; s.n = 0; }
            if (s.queue > 0)
            {
                s.qt -= dt;
                if (s.qt <= 0)
                {
                    s.qt = 0.11f;
                    s.queue--;
                    float side = (s.n % 2 == 0 ? 1 : -1) * p.faceX;
                    float vx = side * (50 + s.n * 45 + Rng.Range(0, 40));
                    float vy = -Rng.Range(440, 520) * M.Sqrt(st.speed);
                    bool big = w.def.Evolved;
                    g.projectiles.Add(new Projectile
                    {
                        kind = ProjKind.Axe, w = w, x = p.x, y = p.y - 10, vx = vx, vy = vy, gravity = 900, r = (big ? 20 : 14) * st.area,
                        dmg = st.damage, pierce = (int)st.pierce, life = 3, maxLife = 3, kb = st.knockback, rot = 0, spin = side * 11,
                        evolved = big, scale = st.area,
                    });
                    s.n++;
                    g.hooks.Sound("axe");
                }
            }
        }

        static void Lightning(Game g, WeaponInst w, WStats st, float dt)
        {
            w.timer -= dt;
            if (w.timer > 0) return;
            var vis = g.VisibleEnemies();
            if (vis.Count == 0) { w.timer = 0.2f; return; }
            w.timer = st.cooldown;
            for (int i = 0; i < (int)st.amount; i++)
            {
                var t = vis[Rng.Int(0, vis.Count - 1)];
                float R = 30 * st.area;
                float tx = t.x, ty = t.y;
                DamageArea(g, w, tx, ty, R, st.damage, st.knockback);
                g.effects.Add(new Effect { kind = FxKind.Strike, x = tx, y = ty, R = R, life = 0.28f, seed = Rng.Value * 1000, evolved = w.def.Evolved });
                if (st.chain > 0)
                {
                    var cur = t;
                    var done = new HashSet<Enemy> { t };
                    for (int c = 0; c < (int)st.chain; c++)
                    {
                        var nx = NearestExcept(g, cur.x, cur.y, 170, done);
                        if (nx == null) break;
                        done.Add(nx);
                        g.effects.Add(new Effect { kind = FxKind.Arc, x = cur.x, y = cur.y, x2 = nx.x, y2 = nx.y, life = 0.22f, seed = Rng.Value * 1000 });
                        DamageArea(g, w, nx.x, nx.y, 18 * st.area, st.damage * 0.7f, 0.2f);
                        cur = nx;
                    }
                }
            }
            g.shake = M.Max(g.shake, 2);
            g.hooks.Sound("zap");
        }

        static void Flask(Game g, WeaponInst w, WStats st, float dt)
        {
            var s = w.state; var p = g.player;
            w.timer -= dt;
            if (w.timer <= 0) { w.timer = st.cooldown; s.queue = (int)st.amount; s.qt = 0; }
            if (s.queue > 0)
            {
                s.qt -= dt;
                if (s.qt <= 0)
                {
                    s.qt = 0.12f;
                    s.queue--;
                    float tx, ty;
                    var cand = NearestEnemies(g, p.x, p.y, 8, 300);
                    if (cand.Count > 0)
                    {
                        var e = Rng.Pick(cand);
                        tx = e.x + Rng.Range(-16, 16); ty = e.y + Rng.Range(-16, 16);
                    }
                    else
                    {
                        float a = Rng.Range(0, M.TAU), r = Rng.Range(60, 200);
                        tx = p.x + M.Cos(a) * r; ty = p.y + M.Sin(a) * r;
                    }
                    g.projectiles.Add(new Projectile
                    {
                        kind = ProjKind.Flask, w = w, x = p.x, y = p.y, sx = p.x, sy = p.y, tx = tx, ty = ty, t = 0, flight = 0.5f, life = 5, maxLife = 5,
                        evolved = w.def.Evolved,
                        pool = new PoolSpec { dmg = st.damage, R = 42 * st.area, dur = 2.4f * st.duration, slow = st.slow > 0, seek = st.seek > 0 },
                    });
                    g.hooks.Sound("throw");
                }
            }
        }
    }
}
