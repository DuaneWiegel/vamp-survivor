// Crimson Vigil 3D: core simulation (player, monsters, spawning, pickups, levelling, run flow).
// A line-for-line port of src/game.js so both versions play and balance the same.
using System;
using System.Collections.Generic;
using System.Linq;

namespace CrimsonVigil
{
    public enum GameState { Menu, Play, LevelUp, Chest, Paused, Dying, Won, Over }

    public sealed class Game
    {
        public const int MAX_SLOTS = 6;
        public const float BOSS_TIME = 15 * 60;
        public const float PLAYER_SPEED = 150;
        public const float MAGNET_BASE = 64;
        public const int GEM_CAP = 400;
        public const float ELITE_HP = 22;
        static int uid = 1;

        public static int XpNeeded(int L)
        {
            if (L < 20) return 5 + (L - 1) * 10;
            if (L < 40) return 195 + (L - 20) * 13;
            return 455 + (L - 40) * 16;
        }

        public GameState state = GameState.Menu;
        public readonly SpatialGrid grid = new SpatialGrid(64);
        internal readonly List<Enemy> q = new List<Enemy>(), q2 = new List<Enemy>(), q3 = new List<Enemy>();
        public float viewW = 1280, viewH = 720;
        public float maxR = 20;
        public bool godMode, autoLevel;
        public IGameHooks hooks = new NullHooks();

        public float inputX, inputY;

        public HunterDef hunter;
        public float time, gold;
        public int kills, level, xpNext, pendingLevels;
        public float xp;
        public readonly List<Enemy> enemies = new List<Enemy>();
        public readonly List<Projectile> projectiles = new List<Projectile>();
        public readonly List<EnemyShot> enemyShots = new List<EnemyShot>();
        public readonly List<Gem> gems = new List<Gem>();
        public readonly List<Pickup> pickups = new List<Pickup>();
        public readonly List<Effect> effects = new List<Effect>();
        public readonly List<Pool> pools = new List<Pool>();
        public readonly List<Brazier> braziers = new List<Brazier>();
        public readonly List<WeaponInst> weapons = new List<WeaponInst>();
        public readonly List<PassiveInst> passives = new List<PassiveInst>();
        public Player player;
        public StatBlock stats;
        public float spawnAcc;
        public int minute;
        public Enemy boss;
        public bool bossSpawned;
        public float shake, flash, brazierT, endT, damageTaken;
        public Gem bigGem;
        public int chestsOpened, rerolls, skips;
        public readonly Dictionary<string, float> hurtBy = new Dictionary<string, float>();
        public string lastHitBy;
        public RunResult result;
        public List<Option> levelOptions = new List<Option>();
        public ChestResult lastChest;

        // ------------------------------------------------------------------ run setup
        public void NewRun(string hunterId)
        {
            hunter = Data.Hunter(hunterId);
            time = 0; kills = 0; gold = 0;
            level = 1; xp = 0; xpNext = XpNeeded(1); pendingLevels = 0;
            enemies.Clear(); projectiles.Clear(); enemyShots.Clear(); gems.Clear(); pickups.Clear();
            effects.Clear(); pools.Clear(); braziers.Clear(); weapons.Clear(); passives.Clear();
            player = new Player();
            spawnAcc = 0; minute = -1; boss = null; bossSpawned = false;
            shake = 0; flash = 0; bigGem = null; brazierT = 0;
            damageTaken = 0; chestsOpened = 0; hurtBy.Clear(); lastHitBy = null; endT = 0; result = null;
            RecomputeStats();
            player.hp = player.maxHp = stats.maxHp;
            player.revivals = stats.revival;
            rerolls = 1 + stats.reroll;
            skips = 2;
            AddWeapon(hunter.Weapon);
            SpawnBraziers(true);
            state = GameState.Play;
            Progress.Data.lastChar = hunter.Id;
            Progress.Data.runs++;
            Progress.Save();
        }

        public void RecomputeStats()
        {
            var s = new Dictionary<Stat, float>();
            foreach (Stat k in Enum.GetValues(typeof(Stat))) s[k] = 0;
            foreach (var (st, v) in hunter.Bonus) s[st] += v;
            foreach (var item in Data.Shop) { int r = Progress.Data.Rank(item.Id); if (r > 0) s[item.Stat] += item.Per * r; }
            foreach (var p in passives) s[p.def.Stat] += p.def.Per * p.level;
            stats = new StatBlock
            {
                maxHp = (int)Math.Round(100 * (1 + s[Stat.MaxHp])), recovery = s[Stat.Recovery], armor = s[Stat.Armor],
                moveSpeed = 1 + s[Stat.MoveSpeed], might = 1 + s[Stat.Might], area = 1 + s[Stat.Area], speed = 1 + s[Stat.Speed],
                duration = 1 + s[Stat.Duration], amount = s[Stat.Amount], cooldown = M.Max(0.4f, 1 + s[Stat.Cooldown]),
                luck = 1 + s[Stat.Luck], growth = 1 + s[Stat.Growth], magnet = 1 + s[Stat.Magnet], greed = 1 + s[Stat.Greed],
                revival = (int)Math.Round(s[Stat.Revival]), reroll = (int)Math.Round(s[Stat.Reroll]),
            };
            foreach (var w in weapons) w.dirty = true;
            var pl = player;
            if (pl != null)
            {
                if (stats.maxHp > pl.maxHp) pl.hp += stats.maxHp - pl.maxHp;
                pl.maxHp = stats.maxHp;
                pl.hp = M.Min(pl.hp, pl.maxHp);
            }
        }

        public WeaponInst AddWeapon(string id)
        {
            var w = new WeaponInst { uid = uid++, id = id, def = Data.Weapons[id], since = time };
            weapons.Add(w);
            return w;
        }

        public WStats WeaponStats(WeaponInst w)
        {
            if (!w.dirty) return w.st;
            var s = w.def.Base;
            for (int i = 0; i < w.level - 1 && i < w.def.Levels.Length; i++)
                foreach (var (k, v) in w.def.Levels[i].Changes) s.Add(k, v);
            var P = stats;
            w.st = s;
            w.st.damage = s.damage * P.might;
            w.st.cooldown = M.Max(0.05f, s.cooldown * P.cooldown);
            w.st.amount = s.amount + P.amount;
            w.st.area = s.area * P.area;
            w.st.speed = s.speed * P.speed;
            w.st.duration = s.duration * P.duration;
            w.dirty = false;
            return w.st;
        }

        // ------------------------------------------------------------------ main update
        public void Update(float dt)
        {
            if (state == GameState.Play) Step(dt);
            else if (state == GameState.Dying || state == GameState.Won)
            {
                endT -= dt;
                if (state == GameState.Won) UpdateGems(dt);
                if (endT <= 0) Finish(state == GameState.Won);
            }
        }

        void Step(float dt)
        {
            time += dt;
            var p = player;
            float ix = inputX, iy = inputY;
            float len = M.Hypot(ix, iy);
            if (len > 1) { ix /= len; iy /= len; }
            float spd = PLAYER_SPEED * stats.moveSpeed;
            p.x += ix * spd * dt;
            p.y += iy * spd * dt;
            p.moving = len > 0.1f;
            if (p.moving)
            {
                float nl = M.Hypot(ix, iy); if (nl == 0) nl = 1;
                p.dirX = ix / nl; p.dirY = iy / nl;
                if (M.Abs(ix) > 0.15f) p.faceX = ix > 0 ? 1 : -1;
                p.anim += dt;
            }
            if (p.flash > 0) p.flash -= dt;
            if (p.invuln > 0) p.invuln -= dt;
            if (p.hurtCD > 0) p.hurtCD -= dt;
            if (stats.recovery > 0 && p.hp < p.maxHp) p.hp = M.Min(p.maxHp, p.hp + stats.recovery * dt);
            if (shake > 0) shake = M.Max(0, shake - dt * 30);
            if (flash > 0) flash = M.Max(0, flash - dt * 2);

            UpdateSpawns(dt);
            BuildGrid();
            UpdateEnemies(dt);
            BuildGrid();
            for (int i = 0; i < weapons.Count; i++) Weapons.Update(this, weapons[i], WeaponStats(weapons[i]), dt);
            UpdateProjectiles(dt);
            UpdatePools(dt);
            UpdateEnemyShots(dt);
            M.Compact(enemies);
            UpdateGems(dt);
            UpdatePickups(dt);
            UpdateBraziers(dt);
            UpdateFx(dt);

            if (state == GameState.Play && pendingLevels > 0) OpenLevelUp();
        }

        void BuildGrid()
        {
            grid.Clear();
            float mr = 10;
            foreach (var e in enemies)
            {
                if (e.dead) continue;
                grid.Insert(e);
                if (e.r > mr) mr = e.r;
            }
            maxR = mr;
        }

        // ------------------------------------------------------------------ spawning
        public float HpScale()
        {
            float m = time / 60;
            return 1 + m * 0.2f + M.Max(0, m - 8) * 0.18f;
        }

        void EdgePos(bool bias, out float x, out float y)
        {
            var p = player;
            float hw = viewW / 2 + 50, hh = viewH / 2 + 50;
            float a;
            if (bias && p.moving && Rng.Value < 0.65f) a = M.Atan2(p.dirY, p.dirX) + Rng.Range(-0.9f, 0.9f);
            else a = Rng.Range(0, M.TAU);
            float c = M.Cos(a), s = M.Sin(a);
            float t = M.Min(hw / M.Max(1e-4f, M.Abs(c)), hh / M.Max(1e-4f, M.Abs(s)));
            x = p.x + c * t; y = p.y + s * t;
        }

        void UpdateSpawns(float dt)
        {
            int idx = Math.Min(Data.Waves.Length - 1, (int)Math.Floor(time / 60));
            var wave = Data.Waves[idx];
            if (idx != minute && time < BOSS_TIME)
            {
                minute = idx;
                if (wave.Elite != null) SpawnElite(wave.Elite);
                if (wave.Event != null) SpawnEvent(wave.Event);
            }
            if (!bossSpawned && time >= BOSS_TIME) SpawnBoss();
            bool bossPhase = bossSpawned;
            float ramp = 1 + ((time % 60) / 60) * 0.35f;
            float rate = wave.Rate * ramp * (bossPhase ? 0.45f : 1);
            int cap = bossPhase ? (int)Math.Floor(wave.Cap * 0.6) : wave.Cap;
            int alive = 0;
            foreach (var e in enemies) if (!e.dead && e.behavior != Behavior.Straight) alive++;
            if (alive < cap)
            {
                spawnAcc += rate * dt * (alive < cap * 0.35f ? 2 : 1);
                while (spawnAcc >= 1)
                {
                    spawnAcc -= 1;
                    EdgePos(true, out float x, out float y);
                    SpawnEnemy(Rng.Pick(wave.Types), x, y);
                }
            }
            else spawnAcc = 0;
        }

        public Enemy SpawnEnemy(string type, float x, float y, bool elite = false, Behavior? behavior = null,
            float vx = 0, float vy = 0, float life = 0, bool noDrop = false)
        {
            var d = Data.Enemies[type];
            float hp = d.Hp * (d.Behavior == Behavior.Boss ? 1 : HpScale()) * (elite ? ELITE_HP : 1);
            var e = new Enemy
            {
                id = uid++, type = type, def = d, x = x, y = y, hp = hp, maxHp = hp,
                r = d.R * (elite ? 1.5f : 1), speed = d.Speed * (elite ? 1.08f : Rng.Range(0.9f, 1.1f)),
                dmg = d.Dmg * (1 + time / 60 * 0.045f) * (elite ? 1.5f : 1),
                xp = d.Xp, elite = elite, anim = Rng.Range(0, 10), phase = Rng.Range(0, M.TAU),
                behavior = behavior ?? d.Behavior, shotT = Rng.Range(1, 3), scale = elite ? 1.5f : 1,
                isBoss = d.Behavior == Behavior.Boss, noDrop = noDrop,
            };
            if (e.behavior == Behavior.Straight) { e.vx = vx; e.vy = vy; e.life = life > 0 ? life : 12; }
            enemies.Add(e);
            return e;
        }

        void SpawnElite(string type)
        {
            EdgePos(false, out float x, out float y);
            SpawnEnemy(type, x, y, elite: true);
        }

        void SpawnEvent(string kind)
        {
            var p = player;
            if (kind == "swarm")
            {
                float a = Rng.Range(0, M.TAU), c = M.Cos(a), s = M.Sin(a);
                float dist = M.Max(viewW, viewH) * 0.6f + 80;
                for (int i = 0; i < 32; i++)
                {
                    float off = Rng.Range(-260, 260), back = Rng.Range(0, 160);
                    float x = p.x - c * (dist + back) - s * off, y = p.y - s * (dist + back) + c * off;
                    SpawnEnemy("bat", x, y, behavior: Behavior.Straight, vx: c * 210, vy: s * 210, life: 9);
                }
                Banner("A swarm approaches!");
            }
            else if (kind == "ring")
            {
                string type = time < 8 * 60 ? "ghoul" : time < 12 * 60 ? "skeleton" : "werewolf";
                float R = M.Max(viewW, viewH) * 0.55f + 40;
                const int n = 40;
                for (int i = 0; i < n; i++)
                {
                    float a = (float)i / n * M.TAU;
                    SpawnEnemy(type, p.x + M.Cos(a) * R, p.y + M.Sin(a) * R);
                }
                Banner("You are surrounded!");
            }
        }

        void SpawnBoss()
        {
            bossSpawned = true;
            EdgePos(false, out float x, out float y);
            var b = SpawnEnemy("boss", x, y);
            b.bs = new BossState();
            boss = b;
            Banner("The Dusk Sovereign rises", true);
            hooks.BossSpawned(b);
            hooks.Sound("boss");
        }

        void Banner(string text, bool big = false) => hooks.Banner(text, big);

        // ------------------------------------------------------------------ monsters
        void UpdateEnemies(float dt)
        {
            var p = player;
            float hw = viewW / 2, hh = viewH / 2;
            for (int idx = 0; idx < enemies.Count; idx++)
            {
                var e = enemies[idx];
                if (e.dead) continue;
                e.anim += dt;
                if (e.flash > 0) e.flash -= dt;
                if (e.atkCD > 0) e.atkCD -= dt;
                if (e.slowT > 0) e.slowT -= dt;
                float dx = p.x - e.x, dy = p.y - e.y;
                float d = M.Hypot(dx, dy); if (d == 0) d = 1;
                float nx = dx / d, ny = dy / d;
                float spd = e.speed * (e.slowT > 0 ? 0.5f : 1);
                if (e.kbT > 0)
                {
                    e.kbT -= dt;
                    e.x += e.kvx * dt; e.y += e.kvy * dt;
                }
                else
                {
                    switch (e.behavior)
                    {
                        case Behavior.Straight:
                            e.x += e.vx * dt; e.y += e.vy * dt;
                            e.life -= dt;
                            if (e.life <= 0) e.dead = true;
                            break;
                        case Behavior.Flutter:
                        {
                            float wob = M.Sin(e.anim * 5 + e.phase) * 0.7f;
                            e.x += (nx - ny * wob) * spd * dt;
                            e.y += (ny + nx * wob) * spd * dt;
                            break;
                        }
                        case Behavior.Shooter:
                        {
                            float m = 1;
                            if (d < 170) m = -0.6f; else if (d < 250) m = 0.15f;
                            e.x += nx * spd * m * dt; e.y += ny * spd * m * dt;
                            e.shotT -= dt;
                            if (e.shotT <= 0 && M.Abs(dx) < hw && M.Abs(dy) < hh)
                            {
                                e.shotT = Rng.Range(2.4f, 3.4f);
                                int n = e.elite ? 3 : 1;
                                for (int i = 0; i < n; i++)
                                {
                                    float a = M.Atan2(ny, nx) + (i - (n - 1) / 2f) * 0.3f;
                                    EnemyShotAt(e.x, e.y - 8, M.Cos(a), M.Sin(a), 150, e.dmg * 0.8f, false, e.def.Name);
                                }
                            }
                            break;
                        }
                        case Behavior.Boss: UpdateBoss(e, dt, nx, ny, d); break;
                        default:
                            e.x += nx * spd * dt; e.y += ny * spd * dt;
                            break;
                    }
                }
                e.face = e.behavior == Behavior.Straight ? (e.vx >= 0 ? 1 : -1) : (dx >= 0 ? 1 : -1);

                // keep the horde from stacking into a single blob
                if (e.behavior != Behavior.Wraith && e.behavior != Behavior.Straight && !e.isBoss)
                {
                    var near = grid.Query(e.x, e.y, e.r + 20, q);
                    float sx = 0, sy = 0; int c = 0;
                    for (int i = 0; i < near.Count; i++)
                    {
                        var o = near[i];
                        if (o == e || o.dead || o.behavior == Behavior.Straight) continue;
                        float ox = e.x - o.x, oy = e.y - o.y;
                        float rr = (e.r + o.r) * 0.85f;
                        float dd = ox * ox + oy * oy;
                        if (dd < rr * rr && dd > 1e-4f)
                        {
                            float dl = M.Sqrt(dd);
                            float push = (rr - dl) / dl;
                            sx += ox * push; sy += oy * push;
                            if (++c >= 6) break;
                        }
                    }
                    const float lim = 3;
                    e.x += M.Clamp(sx * 0.3f, -lim, lim);
                    e.y += M.Clamp(sy * 0.3f, -lim, lim);
                }

                if (d < e.r + p.r - 3 && e.atkCD <= 0)
                {
                    e.atkCD = 0.55f;
                    HurtPlayer(e.dmg, e, null);
                }

                // recycle stragglers in front of the player
                if (!e.isBoss && e.behavior != Behavior.Straight && (M.Abs(dx) > hw + 320 || M.Abs(dy) > hh + 320))
                {
                    EdgePos(true, out e.x, out e.y);
                }
            }
        }

        void UpdateBoss(Enemy e, float dt, float nx, float ny, float d)
        {
            var s = e.bs;
            float enr = e.hp < e.maxHp * 0.4f ? 1.35f : 1;
            s.t -= dt;
            if (s.mode == "chase")
            {
                e.x += nx * e.speed * enr * dt; e.y += ny * e.speed * enr * dt;
                s.nova -= dt;
                if (s.nova <= 0)
                {
                    s.nova = 4.2f / enr;
                    const int n = 16;
                    float off = Rng.Range(0, M.TAU);
                    for (int i = 0; i < n; i++)
                    {
                        float a = off + (float)i / n * M.TAU;
                        EnemyShotAt(e.x, e.y, M.Cos(a), M.Sin(a), 135, 18, true, e.def.Name);
                    }
                }
                if (s.t <= 0) { s.mode = "wind"; s.t = 0.75f; }
            }
            else if (s.mode == "wind")
            {
                if (s.t > 0.2f) { s.dx = nx; s.dy = ny; }
                if (s.t <= 0) { s.mode = "dash"; s.t = 0.85f; }
            }
            else if (s.mode == "dash")
            {
                e.x += s.dx * 430 * enr * dt; e.y += s.dy * 430 * enr * dt;
                if (Rng.Value < 0.6f) hooks.Particle(e.x + Rng.Range(-20, 20), e.y + Rng.Range(-30, 30), "#c0283c", 0.5f, 4);
                if (s.t <= 0) { s.mode = "chase"; s.t = Rng.Range(3, 4.5f); }
            }
            if (!s.sum1 && e.hp < e.maxHp * 0.66f) { s.sum1 = true; Summon(e); }
            if (!s.sum2 && e.hp < e.maxHp * 0.33f) { s.sum2 = true; Summon(e); }
            if (d > 1000) EdgePos(false, out e.x, out e.y);
        }

        void Summon(Enemy e)
        {
            for (int i = 0; i < 18; i++)
            {
                float a = i / 18f * M.TAU;
                SpawnEnemy("bat", e.x + M.Cos(a) * 60, e.y + M.Sin(a) * 60);
            }
            Banner("The Sovereign calls its brood");
        }

        void EnemyShotAt(float x, float y, float dx, float dy, float speed, float dmg, bool big, string src)
        {
            enemyShots.Add(new EnemyShot { x = x, y = y, vx = dx * speed, vy = dy * speed, r = big ? 8 : 6, dmg = dmg, life = 6, big = big, src = src });
        }

        void UpdateEnemyShots(float dt)
        {
            var p = player;
            foreach (var s in enemyShots)
            {
                s.x += s.vx * dt; s.y += s.vy * dt;
                s.life -= dt;
                if (s.life <= 0) { s.dead = true; continue; }
                float rr = s.r + p.r - 2;
                if (M.Dist2(s.x, s.y, p.x, p.y) < rr * rr) { s.dead = true; HurtPlayer(s.dmg, null, s.src); }
            }
            M.Compact(enemyShots);
        }

        public bool CanHit(Enemy e, int wuid, float cd)
        {
            if (e.hc.TryGetValue(wuid, out float t) && t > time) return false;
            e.hc[wuid] = time + cd;
            return true;
        }

        public void Hit(Enemy e, float dmg, WeaponInst w, float kx, float ky, float kb)
        {
            if (e.dead) return;
            e.hp -= dmg;
            e.flash = 0.1f;
            if (w != null) w.dmgDone += dmg + M.Min(0, e.hp);
            if (kb > 0 && e.def.Kb > 0 && !e.isBoss && e.behavior != Behavior.Straight)
            {
                float f = kb * e.def.Kb * (e.elite ? 0.2f : 1);
                e.kvx = kx * 140 * f; e.kvy = ky * 140 * f; e.kbT = 0.1f;
            }
            if (Progress.Data.dmgNums)
                hooks.Text(e.x + Rng.Range(-6, 6), e.y - e.r - 4, ((int)Math.Round(dmg)).ToString(), dmg >= 100 ? "#ffd23f" : "#ffffff", e.isBoss || e.elite);
            hooks.Sound("hit");
            if (e.hp <= 0) KillEnemy(e, w);
        }

        void KillEnemy(Enemy e, WeaponInst w)
        {
            e.dead = true;
            kills++;
            if (w != null) w.kills++;
            hooks.Burst(e.x, e.y, e.def.Blood, e.isBoss ? 80 : e.elite ? 24 : 6);
            if (e.isBoss) { OnBossDeath(); return; }
            if (e.noDrop || e.behavior == Behavior.Straight)
            {
                if (Rng.Chance(0.3f)) DropGem(e.x, e.y, 1);
                return;
            }
            if (e.elite) pickups.Add(new Pickup { type = PickupType.Chest, x = e.x, y = e.y });
            DropGem(e.x, e.y, e.elite ? e.xp * 10 : e.xp);
            float L = stats.luck;
            if (Rng.Chance(0.02f * L)) pickups.Add(new Pickup { type = PickupType.Coin, x = e.x + 6, y = e.y });
            else if (Rng.Chance(0.0012f * L)) pickups.Add(new Pickup { type = PickupType.Heart, x = e.x, y = e.y });
        }

        void OnBossDeath()
        {
            boss = null;
            state = GameState.Won;
            endT = 3.2f;
            flash = 1;
            shake = 14;
            foreach (var o in enemies) if (!o.dead) { o.dead = true; hooks.Burst(o.x, o.y, o.def.Blood, 4); }
            foreach (var g in gems) g.mag = true;
            enemyShots.Clear();
            Banner("Dawn breaks!", true);
            hooks.Sound("boom");
            hooks.Sound("win");
        }

        // ------------------------------------------------------------------ player
        public void HurtPlayer(float dmg, Enemy srcEnemy, string srcName)
        {
            var p = player;
            if (godMode || p.invuln > 0 || state != GameState.Play) return;
            if (p.hurtCD > 0) return;
            float d = M.Max(1, dmg - stats.armor);
            p.hp -= d;
            p.flash = 0.15f;
            p.hurtCD = 0.22f; // brief grace so a crowd can't delete you in a single frame
            damageTaken += d;
            string name = srcName ?? (srcEnemy != null ? (srcEnemy.elite ? "Elite " : "") + srcEnemy.def.Name : "the dark");
            hurtBy.TryGetValue(name, out float prev);
            hurtBy[name] = prev + d;
            lastHitBy = name;
            shake = M.Min(8, shake + 3);
            hooks.Sound("hurt");
            if (p.hp <= 0)
            {
                if (p.revivals > 0)
                {
                    p.revivals--;
                    p.hp = p.maxHp * 0.5f;
                    p.invuln = 2.5f;
                    Repel(320);
                    flash = 0.8f;
                    Banner("Revived!");
                    hooks.Sound("heal");
                }
                else
                {
                    p.hp = 0;
                    state = GameState.Dying;
                    endT = 1.8f;
                    hooks.Burst(p.x, p.y, "#c0283c", 40);
                    hooks.Sound("death");
                }
            }
        }

        public void Heal(float v)
        {
            player.hp = M.Min(player.maxHp, player.hp + v);
        }

        void Repel(float R)
        {
            var p = player;
            for (int i = 0; i < enemies.Count; i++)
            {
                var e = enemies[i];
                if (e.dead || e.isBoss) continue;
                float dx = e.x - p.x, dy = e.y - p.y, d = M.Hypot(dx, dy); if (d == 0) d = 1;
                if (d < R) Hit(e, 9999, null, dx / d, dy / d, 3);
            }
        }

        // ------------------------------------------------------------------ projectiles & pools
        void UpdateProjectiles(float dt)
        {
            var p = player;
            for (int pi = 0; pi < projectiles.Count; pi++)
            {
                var pr = projectiles[pi];
                if (pr.dead) continue;
                pr.life -= dt;
                if (pr.life <= 0) { pr.dead = true; continue; }
                if (pr.kind == ProjKind.Flask)
                {
                    pr.t += dt;
                    float k = M.Min(1, pr.t / pr.flight);
                    pr.x = M.Lerp(pr.sx, pr.tx, k);
                    pr.y = M.Lerp(pr.sy, pr.ty, k);
                    pr.arc = M.Sin(k * M.PI);
                    pr.rot = k * 12;
                    if (k >= 1)
                    {
                        pr.dead = true;
                        var pd = pr.pool;
                        pools.Add(new Pool { x = pr.tx, y = pr.ty, R = pd.R, life = pd.dur, max = pd.dur, dmg = pd.dmg, w = pr.w, slow = pd.slow, seek = pd.seek, evolved = pr.evolved, seed = Rng.Value * 100 });
                        hooks.Burst(pr.tx, pr.ty, pr.evolved ? "#9a5aff" : "#6fc0ff", 8);
                        hooks.Sound("splash");
                    }
                    continue;
                }
                if (pr.gravity != 0) pr.vy += pr.gravity * dt;
                if (pr.homing > 0)
                {
                    pr.ht -= dt;
                    if (pr.ht <= 0 || pr.target == null || pr.target.dead)
                    {
                        pr.ht = 0.15f;
                        var n = Weapons.NearestEnemies(this, pr.x, pr.y, 1, 300);
                        pr.target = n.Count > 0 ? n[0] : null;
                    }
                    if (pr.target != null)
                    {
                        float want = M.Atan2(pr.target.y - pr.y, pr.target.x - pr.x);
                        float cur = M.Atan2(pr.vy, pr.vx);
                        float diff = want - cur;
                        while (diff > M.PI) diff -= M.TAU;
                        while (diff < -M.PI) diff += M.TAU;
                        cur += M.Clamp(diff, -7 * dt, 7 * dt);
                        pr.vx = M.Cos(cur) * pr.sp; pr.vy = M.Sin(cur) * pr.sp;
                        pr.rot = cur;
                    }
                }
                pr.x += pr.vx * dt; pr.y += pr.vy * dt;
                if (pr.spin != 0) pr.rot += pr.spin * dt;

                var near = grid.Query(pr.x, pr.y, pr.r + maxR, q3);
                for (int i = 0; i < near.Count; i++)
                {
                    var e = near[i];
                    if (e.dead) continue;
                    float rr = pr.r + e.r;
                    if (M.Dist2(pr.x, pr.y, e.x, e.y) >= rr * rr) continue;
                    if (pr.hits.Contains(e.id)) continue;
                    pr.hits.Add(e.id);
                    float sp = M.Hypot(pr.vx, pr.vy); if (sp == 0) sp = 1;
                    Hit(e, pr.dmg, pr.w, pr.vx / sp, pr.vy / sp, pr.kb);
                    if (--pr.pierce <= 0) { pr.dead = true; break; }
                }
                CheckBraziers(pr.x, pr.y, pr.r);
                if (M.Abs(pr.x - p.x) > viewW || M.Abs(pr.y - p.y) > viewH) pr.dead = true;
            }
            M.Compact(projectiles);
        }

        void UpdatePools(float dt)
        {
            for (int i = 0; i < pools.Count; i++)
            {
                var pool = pools[i];
                pool.life -= dt;
                if (pool.life <= 0) { pool.dead = true; continue; }
                if (pool.seek)
                {
                    var n = Weapons.NearestEnemies(this, pool.x, pool.y, 1, 260);
                    if (n.Count > 0)
                    {
                        var t = n[0];
                        float dx = t.x - pool.x, dy = t.y - pool.y, d = M.Hypot(dx, dy); if (d == 0) d = 1;
                        pool.x += dx / d * 45 * dt; pool.y += dy / d * 45 * dt;
                    }
                }
                pool.tick -= dt;
                if (pool.tick <= 0)
                {
                    pool.tick = 0.4f;
                    Weapons.DamageArea(this, pool.w, pool.x, pool.y, pool.R, pool.dmg, 0, pool.slow ? 0.6f : 0);
                }
            }
            M.Compact(pools);
        }

        public List<Enemy> VisibleEnemies()
        {
            var p = player;
            float hw = viewW / 2, hh = viewH / 2;
            var outList = new List<Enemy>();
            foreach (var e in enemies) if (!e.dead && M.Abs(e.x - p.x) < hw && M.Abs(e.y - p.y) < hh) outList.Add(e);
            return outList;
        }

        // ------------------------------------------------------------------ gems & pickups
        void DropGem(float x, float y, float v)
        {
            if (gems.Count >= GEM_CAP)
            {
                if (bigGem == null || bigGem.dead)
                {
                    bigGem = new Gem { x = x, y = y, v = 0, big = true };
                    gems.Add(bigGem);
                }
                bigGem.v += v;
                return;
            }
            gems.Add(new Gem { x = x, y = y, v = v });
        }

        void Attract(ref float ox, ref float oy, ref float ot, float dt)
        {
            var p = player;
            ot += dt;
            float dx = p.x - ox, dy = p.y - oy, d = M.Hypot(dx, dy); if (d == 0) d = 1;
            float sp = M.Min(1100, -120 + 1500 * ot);
            float mv = M.Min(d, sp * dt);
            ox += dx / d * mv; oy += dy / d * mv;
        }

        void UpdateGems(float dt)
        {
            var p = player;
            float mr = MAGNET_BASE * stats.magnet, mr2 = mr * mr;
            float cr = p.r + 10, cr2 = cr * cr;
            for (int i = 0; i < gems.Count; i++)
            {
                var g = gems[i];
                if (g.dead) continue;
                float d2 = M.Dist2(g.x, g.y, p.x, p.y);
                if (!g.mag && d2 < mr2) { g.mag = true; g.t = 0; }
                if (g.mag) Attract(ref g.x, ref g.y, ref g.t, dt);
                if (M.Dist2(g.x, g.y, p.x, p.y) < cr2)
                {
                    g.dead = true;
                    GainXp(g.v);
                    hooks.Sound("gem");
                }
            }
            M.Compact(gems);
        }

        public void GainXp(float v)
        {
            xp += v * stats.growth;
            while (xp >= xpNext)
            {
                xp -= xpNext;
                level++;
                xpNext = XpNeeded(level);
                pendingLevels++;
            }
        }

        void UpdatePickups(float dt)
        {
            var p = player;
            float mr = MAGNET_BASE * stats.magnet, mr2 = mr * mr;
            for (int i = 0; i < pickups.Count; i++)
            {
                var k = pickups[i];
                if (k.dead) continue;
                float d2 = M.Dist2(k.x, k.y, p.x, p.y);
                if (k.type != PickupType.Chest)
                {
                    if (!k.mag && d2 < mr2) { k.mag = true; k.t = 0; }
                    if (k.mag) Attract(ref k.x, ref k.y, ref k.t, dt);
                }
                else k.t += dt;
                float cr = p.r + (k.type == PickupType.Chest ? 20 : 12);
                if (M.Dist2(k.x, k.y, p.x, p.y) < cr * cr)
                {
                    k.dead = true;
                    Collect(k);
                    if (state != GameState.Play) break;
                }
            }
            M.Compact(pickups);
        }

        void Collect(Pickup k)
        {
            var p = player;
            switch (k.type)
            {
                case PickupType.Heart:
                    Heal(30);
                    hooks.Text(p.x, p.y - 30, "+30", "#5dff7a", true);
                    hooks.Sound("heal");
                    break;
                case PickupType.Coin:
                    gold += 1 * stats.greed;
                    hooks.Sound("coin");
                    break;
                case PickupType.Bag:
                {
                    float g = 10 * stats.greed;
                    gold += g;
                    hooks.Text(p.x, p.y - 30, "+" + Math.Round(g) + " gold", "#ffd23f", true);
                    hooks.Sound("coin");
                    break;
                }
                case PickupType.Magnet:
                    foreach (var g in gems) if (!g.mag) { g.mag = true; g.t = 0; }
                    hooks.Sound("select");
                    break;
                case PickupType.Star:
                {
                    flash = 1;
                    shake = 10;
                    float hw = viewW / 2, hh = viewH / 2;
                    for (int i = 0; i < enemies.Count; i++)
                    {
                        var e = enemies[i];
                        if (e.dead || M.Abs(e.x - p.x) > hw + 40 || M.Abs(e.y - p.y) > hh + 40) continue;
                        Hit(e, e.isBoss ? e.maxHp * 0.04f : 99999, null, 0, 0, 0);
                    }
                    hooks.Sound("boom");
                    break;
                }
                case PickupType.Chest:
                    OpenChest();
                    break;
            }
        }

        // ------------------------------------------------------------------ braziers
        void SpawnBraziers(bool initial)
        {
            var p = player;
            foreach (var b in braziers) if (M.Dist2(b.x, b.y, p.x, p.y) > 1700 * 1700) b.dead = true;
            M.Compact(braziers);
            int guard = 0;
            while (braziers.Count < 9 && guard++ < 30)
            {
                float a = Rng.Range(0, M.TAU), d = initial ? Rng.Range(260, 1100) : Rng.Range(800, 1300);
                braziers.Add(new Brazier { x = p.x + M.Cos(a) * d, y = p.y + M.Sin(a) * d, anim = Rng.Range(0, 5) });
            }
        }

        void UpdateBraziers(float dt)
        {
            brazierT -= dt;
            if (brazierT <= 0) { brazierT = 2; SpawnBraziers(false); }
            foreach (var b in braziers) b.anim += dt;
        }

        public void CheckBraziers(float x, float y, float r)
        {
            for (int i = 0; i < braziers.Count; i++)
            {
                var b = braziers[i];
                if (b.dead) continue;
                float rr = r + 12;
                if (M.Dist2(x, y, b.x, b.y) < rr * rr) BreakBrazier(b);
            }
        }

        void BreakBrazier(Brazier b)
        {
            b.dead = true;
            hooks.Burst(b.x, b.y - 10, "#ff9a2a", 14);
            hooks.Sound("break");
            float L = stats.luck;
            var types = new[] { PickupType.Heart, PickupType.Coin, PickupType.Bag, PickupType.Magnet, PickupType.Star };
            var weights = new[] { 30f, 30f, 14 * L, 12f, 5 * L };
            var t = Rng.WeightedSample(types, weights, 1)[0];
            pickups.Add(new Pickup { type = t, x = b.x, y = b.y });
        }

        // ------------------------------------------------------------------ fx
        void UpdateFx(float dt)
        {
            foreach (var fx in effects)
            {
                fx.t += dt;
                if (fx.t >= fx.life) fx.dead = true;
            }
            M.Compact(effects);
        }

        // ------------------------------------------------------------------ level ups
        public WeaponInst OwnedWeapon(string id) => weapons.FirstOrDefault(w => w.id == id);
        public PassiveInst OwnedPassive(string id) => passives.FirstOrDefault(p => p.id == id);

        List<Option> UpgradeCandidates(bool includeNew)
        {
            var list = new List<Option>();
            foreach (var w in weapons)
                if (w.level < w.def.MaxLevel) list.Add(new Option { kind = "weapon", id = w.id, level = w.level + 1, weight = 1.2f });
            foreach (var p in passives)
                if (p.level < p.def.Max) list.Add(new Option { kind = "passive", id = p.id, level = p.level + 1, weight = 1 });
            if (includeNew)
            {
                if (weapons.Count < MAX_SLOTS)
                {
                    foreach (var id in Data.BaseWeapons)
                    {
                        if (OwnedWeapon(id) != null) continue;
                        var into = Data.Weapons[id].EvolveInto;
                        if (into != null && OwnedWeapon(into) != null) continue;
                        list.Add(new Option { kind = "weapon", id = id, isNew = true, level = 1, weight = 0.9f });
                    }
                }
                if (passives.Count < MAX_SLOTS)
                {
                    foreach (var id in Data.PassiveOrder)
                    {
                        if (OwnedPassive(id) != null) continue;
                        list.Add(new Option { kind = "passive", id = id, isNew = true, level = 1, weight = 0.8f });
                    }
                }
            }
            return list;
        }

        public static Option Describe(Option o)
        {
            if (o.kind == "weapon")
            {
                var def = Data.Weapons[o.id];
                o.name = def.Name; o.icon = def.Icon;
                o.desc = o.isNew ? def.Desc : Data.DescribeLevel(def, o.level);
                if (def.EvolvePassive != null) o.hint = "Evolves with " + Data.Passives[def.EvolvePassive].Name;
            }
            else if (o.kind == "passive")
            {
                var def = Data.Passives[o.id];
                o.name = def.Name; o.icon = def.Icon; o.desc = def.Desc;
                var evoOf = Data.BaseWeapons.FirstOrDefault(w => Data.Weapons[w].EvolvePassive == o.id);
                if (evoOf != null) o.hint = "Evolves " + Data.Weapons[evoOf].Name;
            }
            else if (o.kind == "gold") { o.name = "Pouch of Gold"; o.icon = "goldbag"; o.desc = "Gain 25 gold."; }
            else if (o.kind == "heal") { o.name = "Healing Draught"; o.icon = "heartup"; o.desc = "Recover 30 health."; }
            return o;
        }

        List<Option> RollOptions()
        {
            var list = UpgradeCandidates(true);
            int n = 3;
            if (Rng.Chance(M.Clamp((stats.luck - 1) * 1.5f, 0, 0.6f))) n = 4;
            var opts = Rng.WeightedSample(list, list.Select(o => o.weight).ToList(), n);
            if (opts.Count == 0) opts = new List<Option> { new Option { kind = "gold" }, new Option { kind = "heal" } };
            foreach (var o in opts) Describe(o);
            return opts;
        }

        void OpenLevelUp()
        {
            state = GameState.LevelUp;
            levelOptions = RollOptions();
            hooks.Sound("levelup");
            if (autoLevel) { ApplyOption(levelOptions[0]); return; }
            hooks.LevelUp(levelOptions);
        }

        public void ApplyOption(Option o)
        {
            if (state != GameState.LevelUp) return;
            if (o.kind == "weapon")
            {
                if (o.isNew) AddWeapon(o.id);
                else { var w = OwnedWeapon(o.id); w.level++; w.dirty = true; }
            }
            else if (o.kind == "passive")
            {
                if (o.isNew) passives.Add(new PassiveInst { id = o.id, def = Data.Passives[o.id] });
                else OwnedPassive(o.id).level++;
                RecomputeStats();
            }
            else if (o.kind == "gold") gold += 25 * stats.greed;
            else if (o.kind == "heal") Heal(30);
            pendingLevels--;
            ResumeAfterMenu();
        }

        public void Reroll()
        {
            if (rerolls <= 0 || state != GameState.LevelUp) return;
            rerolls--;
            levelOptions = RollOptions();
            hooks.LevelUp(levelOptions);
        }

        public void Skip()
        {
            if (skips <= 0 || state != GameState.LevelUp) return;
            skips--;
            pendingLevels--;
            Heal(10);
            ResumeAfterMenu();
        }

        void ResumeAfterMenu()
        {
            if (pendingLevels > 0) OpenLevelUp();
            else state = GameState.Play;
        }

        WeaponInst FindEvolution()
        {
            foreach (var w in weapons)
            {
                if (w.def.EvolvePassive == null || w.level < w.def.MaxLevel) continue;
                if (OwnedPassive(w.def.EvolvePassive) != null) return w;
            }
            return null;
        }

        void OpenChest()
        {
            state = GameState.Chest;
            chestsOpened++;
            var res = new ChestResult();
            var evoW = FindEvolution();
            if (evoW != null)
            {
                var from = evoW.def;
                var into = Data.Weapons[from.EvolveInto];
                evoW.id = into.Id; evoW.def = into; evoW.level = 1; evoW.state = new WeaponState(); evoW.timer = 0.2f; evoW.dirty = true;
                res.rewards.Add(new Option { kind = "evolve", id = into.Id, name = into.Name, icon = into.Icon, desc = into.Desc, from = from.Name });
                hooks.Sound("evolve");
            }
            else
            {
                float L = stats.luck;
                float r = Rng.Value;
                int n = r < 0.05f * L ? 5 : r < 0.25f * L ? 3 : 1;
                for (int i = 0; i < n; i++)
                {
                    var c = UpgradeCandidates(false);
                    if (c.Count == 0) break;
                    var o = Describe(Rng.Pick(c));
                    if (o.kind == "weapon") { var w = OwnedWeapon(o.id); w.level++; w.dirty = true; }
                    else { OwnedPassive(o.id).level++; RecomputeStats(); }
                    res.rewards.Add(o);
                }
                hooks.Sound("chest");
            }
            res.gold = (int)Math.Round(Rng.Range(20, 50) * stats.greed);
            gold += res.gold;
            lastChest = res;
            if (autoLevel) { state = GameState.Play; return; }
            hooks.Chest(res);
        }

        public void CloseChest()
        {
            if (state != GameState.Chest) return;
            ResumeAfterMenu();
        }

        // ------------------------------------------------------------------ end of run
        void Finish(bool victory)
        {
            if (state == GameState.Over) return;
            state = GameState.Over;
            int bonus = victory ? 150 : 0;
            int earned = (int)Math.Round(gold) + bonus;
            var sd = Progress.Data;
            sd.gold += earned;
            if (victory) sd.wins++;
            sd.bestTime = M.Max(sd.bestTime, time);
            sd.bestKills = Math.Max(sd.bestKills, kills);
            sd.bestLevel = Math.Max(sd.bestLevel, level);
            Progress.Save();
            result = new RunResult
            {
                victory = victory, time = time, kills = kills, slainBy = lastHitBy, level = level, gold = earned, bonus = bonus,
                passives = passives.ToList(), hunter = hunter,
            };
            foreach (var w in weapons)
            {
                result.weapons.Add(new WeaponSummary
                {
                    name = w.def.Name, icon = w.def.Icon, level = w.level, max = w.def.MaxLevel, evolved = w.def.Evolved,
                    dmg = w.dmgDone, kills = w.kills, dps = w.dmgDone / M.Max(1, time - w.since),
                });
            }
            hooks.End(result);
        }

        // Give up the current run from the pause menu: it ends as a defeat, but the gold found is kept.
        public void Abandon()
        {
            if (state == GameState.Over || state == GameState.Menu || player == null) return;
            state = GameState.Play;
            Finish(false);
        }

        public void Quit()
        {
            state = GameState.Menu;
            player = null;
        }

        // Fast-forward with fixed steps (handy for testing).
        public void Simulate(float seconds)
        {
            int steps = (int)(seconds * 60);
            for (int i = 0; i < steps && state != GameState.Over; i++)
            {
                Update(1 / 60f);
                if (state == GameState.LevelUp && autoLevel) ApplyOption(levelOptions[0]);
                if (state == GameState.Chest && autoLevel) CloseChest();
            }
        }
    }
}
