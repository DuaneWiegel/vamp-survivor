'use strict';
// Core simulation: player, monsters, spawning, pickups, levelling and run flow.

const MAX_SLOTS = 6;
const BOSS_TIME = 15 * 60;
const PLAYER_SPEED = 150;
const MAGNET_BASE = 64;
const GEM_CAP = 400;
const ELITE_HP = 22;
let _uid = 1;

function xpNeeded(L) {
  if (L < 20) return 5 + (L - 1) * 10;
  if (L < 40) return 195 + (L - 20) * 13;
  return 455 + (L - 40) * 16;
}

const Input = { x: 0, y: 0 };

class Game {
  constructor() {
    this.state = 'menu';
    this.grid = new SpatialGrid(64);
    this.q = []; this.q2 = []; this.q3 = [];
    this.viewW = 1280; this.viewH = 720;
    this.handlers = {};
    this.menuT = 0;
    this.maxR = 20;
    this.debug = { god: false, autoLevel: false };
    this.player = null;
  }

  on(evt, fn) { (this.handlers[evt] || (this.handlers[evt] = [])).push(fn); }
  emit(evt, data) { const h = this.handlers[evt]; if (h) for (const f of h) f(data); }

  // ------------------------------------------------------------------ run setup
  newRun(charId) {
    const ch = CHAR_BY_ID[charId] || CHARACTERS[0];
    this.char = ch;
    this.time = 0; this.kills = 0; this.gold = 0;
    this.level = 1; this.xp = 0; this.xpNext = xpNeeded(1); this.pendingLevels = 0;
    this.enemies = []; this.projectiles = []; this.enemyShots = []; this.gems = []; this.pickups = [];
    this.effects = []; this.particles = []; this.texts = []; this.pools = []; this.braziers = [];
    this.weapons = []; this.passives = [];
    this.player = {
      x: 0, y: 0, r: 12, hp: 100, maxHp: 100, faceX: 1, dirX: 1, dirY: 0,
      moving: false, flash: 0, anim: 0, invuln: 0, hurtCD: 0, revivals: 0,
    };
    this.spawnAcc = 0; this.minute = -1; this.boss = null; this.bossSpawned = false;
    this.shake = 0; this.flash = 0; this.bigGem = null; this.brazierT = 0;
    this.damageTaken = 0; this.chestsOpened = 0; this.hurtBy = {}; this.lastHitBy = null; this.endT = 0; this.result = null;
    this.recomputeStats();
    this.player.hp = this.player.maxHp = this.stats.maxHp;
    this.player.revivals = this.stats.revival;
    this.rerolls = 1 + this.stats.reroll;
    this.skips = 2;
    this.addWeapon(ch.weapon);
    this.spawnBraziers(true);
    this.state = 'play';
    Save.data.lastChar = ch.id;
    Save.data.runs++;
    Save.save();
  }

  recomputeStats() {
    const s = {
      maxHp: 0, recovery: 0, armor: 0, moveSpeed: 0, might: 0, area: 0, speed: 0, duration: 0,
      amount: 0, cooldown: 0, luck: 0, growth: 0, magnet: 0, greed: 0, revival: 0, reroll: 0,
    };
    const add = (k, v) => { if (k in s) s[k] += v; };
    for (const k in this.char.bonus) add(k, this.char.bonus[k]);
    for (const item of SHOP) { const r = Save.data.shop[item.id] || 0; if (r) add(item.stat, item.per * r); }
    for (const p of this.passives) add(p.def.stat, p.def.per * p.level);
    this.stats = {
      maxHp: Math.round(100 * (1 + s.maxHp)), recovery: s.recovery, armor: s.armor,
      moveSpeed: 1 + s.moveSpeed, might: 1 + s.might, area: 1 + s.area, speed: 1 + s.speed,
      duration: 1 + s.duration, amount: s.amount, cooldown: Math.max(0.4, 1 + s.cooldown),
      luck: 1 + s.luck, growth: 1 + s.growth, magnet: 1 + s.magnet, greed: 1 + s.greed,
      revival: s.revival, reroll: s.reroll,
    };
    for (const w of this.weapons) w.dirty = true;
    const p = this.player;
    if (p) {
      if (this.stats.maxHp > p.maxHp) p.hp += this.stats.maxHp - p.maxHp;
      p.maxHp = this.stats.maxHp;
      p.hp = Math.min(p.hp, p.maxHp);
    }
  }

  addWeapon(id) {
    const def = WEAPONS[id];
    const w = { uid: _uid++, id, def, level: 1, timer: 0.4, dmgDone: 0, kills: 0, state: {}, st: null, dirty: true, since: this.time };
    this.weapons.push(w);
    return w;
  }

  weaponStats(w) {
    if (!w.dirty && w.st) return w.st;
    const s = Object.assign({}, w.def.base);
    if (w.def.levels) {
      for (let i = 0; i < w.level - 1; i++) {
        const L = w.def.levels[i];
        for (const k in L) if (k !== 'text') s[k] = (s[k] || 0) + L[k];
      }
    }
    const P = this.stats;
    w.st = {
      damage: s.damage * P.might,
      cooldown: Math.max(0.05, s.cooldown * P.cooldown),
      amount: (s.amount || 0) + P.amount,
      area: s.area * P.area, speed: s.speed * P.speed, duration: s.duration * P.duration,
      pierce: s.pierce, knockback: s.knockback,
      homing: s.homing, lifesteal: s.lifesteal, slow: s.slow, chain: s.chain, heal: s.heal, seek: s.seek, eternal: s.eternal,
    };
    w.dirty = false;
    return w.st;
  }

  // ------------------------------------------------------------------ main update
  update(dt) {
    this.menuT += dt;
    if (this.state === 'play') this.step(dt);
    else if (this.state === 'dying' || this.state === 'won') {
      this.endT -= dt;
      this.updateFx(dt);
      if (this.state === 'won') this.updateGems(dt);
      if (this.endT <= 0) this.finish(this.state === 'won');
    }
  }

  step(dt) {
    this.time += dt;
    const p = this.player;
    let ix = Input.x, iy = Input.y;
    const len = Math.hypot(ix, iy);
    if (len > 1) { ix /= len; iy /= len; }
    const spd = PLAYER_SPEED * this.stats.moveSpeed;
    p.x += ix * spd * dt;
    p.y += iy * spd * dt;
    p.moving = len > 0.1;
    if (p.moving) {
      const nl = Math.hypot(ix, iy) || 1;
      p.dirX = ix / nl; p.dirY = iy / nl;
      if (Math.abs(ix) > 0.15) p.faceX = ix > 0 ? 1 : -1;
      p.anim += dt;
    }
    if (p.flash > 0) p.flash -= dt;
    if (p.invuln > 0) p.invuln -= dt;
    if (p.hurtCD > 0) p.hurtCD -= dt;
    if (this.stats.recovery > 0 && p.hp < p.maxHp) p.hp = Math.min(p.maxHp, p.hp + this.stats.recovery * dt);
    if (this.shake > 0) this.shake = Math.max(0, this.shake - dt * 30);
    if (this.flash > 0) this.flash = Math.max(0, this.flash - dt * 2);

    this.updateSpawns(dt);
    this.buildGrid();
    this.updateEnemies(dt);
    this.buildGrid();
    for (const w of this.weapons) BEHAVIORS[w.def.kind].update(this, w, this.weaponStats(w), dt);
    this.updateProjectiles(dt);
    this.updatePools(dt);
    this.updateEnemyShots(dt);
    compact(this.enemies);
    this.updateGems(dt);
    this.updatePickups(dt);
    this.updateBraziers(dt);
    this.updateFx(dt);

    if (this.state === 'play' && this.pendingLevels > 0) this.openLevelUp();
  }

  buildGrid() {
    this.grid.clear();
    let maxR = 10;
    for (const e of this.enemies) {
      if (e.dead) continue;
      this.grid.insert(e);
      if (e.r > maxR) maxR = e.r;
    }
    this.maxR = maxR;
  }

  // ------------------------------------------------------------------ spawning
  hpScale() {
    const m = this.time / 60;
    return 1 + m * 0.2 + Math.max(0, m - 8) * 0.18;
  }

  edgePos(bias) {
    const p = this.player;
    const hw = this.viewW / 2 + 50, hh = this.viewH / 2 + 50;
    let a;
    if (bias && p.moving && Math.random() < 0.65) a = Math.atan2(p.dirY, p.dirX) + rand(-0.9, 0.9);
    else a = rand(0, TAU);
    const c = Math.cos(a), s = Math.sin(a);
    const t = Math.min(hw / Math.max(1e-4, Math.abs(c)), hh / Math.max(1e-4, Math.abs(s)));
    return { x: p.x + c * t, y: p.y + s * t };
  }

  updateSpawns(dt) {
    const idx = Math.min(WAVES.length - 1, Math.floor(this.time / 60));
    const wave = WAVES[idx];
    if (idx !== this.minute && this.time < BOSS_TIME) {
      this.minute = idx;
      if (wave.elite) this.spawnElite(wave.elite);
      if (wave.event) this.spawnEvent(wave.event);
    }
    if (!this.bossSpawned && this.time >= BOSS_TIME) this.spawnBoss();
    const bossPhase = this.bossSpawned;
    const ramp = 1 + ((this.time % 60) / 60) * 0.35;
    const rate = wave.rate * ramp * (bossPhase ? 0.45 : 1);
    const cap = bossPhase ? Math.floor(wave.cap * 0.6) : wave.cap;
    let alive = 0;
    for (const e of this.enemies) if (!e.dead && e.behavior !== 'straight') alive++;
    if (alive < cap) {
      // fill faster when the field is sparse
      this.spawnAcc += rate * dt * (alive < cap * 0.35 ? 2 : 1);
      while (this.spawnAcc >= 1) {
        this.spawnAcc -= 1;
        const pos = this.edgePos(true);
        this.spawnEnemy(pick(wave.types), pos.x, pos.y);
      }
    } else this.spawnAcc = 0;
  }

  spawnEnemy(type, x, y, opts = {}) {
    const d = ENEMIES[type];
    const elite = !!opts.elite;
    const hp = d.hp * (d.behavior === 'boss' ? 1 : this.hpScale()) * (elite ? ELITE_HP : 1);
    const e = {
      id: _uid++, type, def: d, x, y, hp, maxHp: hp,
      r: d.r * (elite ? 1.5 : 1), speed: d.speed * (elite ? 1.08 : rand(0.9, 1.1)),
      dmg: d.dmg * (1 + this.time / 60 * 0.045) * (elite ? 1.5 : 1),
      xp: d.xp, kvx: 0, kvy: 0, kbT: 0, flash: 0, atkCD: 0, slowT: 0,
      elite, anim: rand(0, 10), face: 1, hc: {}, phase: rand(0, TAU),
      behavior: opts.behavior || d.behavior || 'chase', shotT: rand(1, 3), scale: elite ? 1.5 : 1,
      isBoss: d.behavior === 'boss', dead: false,
    };
    if (opts.vx !== undefined) { e.vx = opts.vx; e.vy = opts.vy; e.life = opts.life || 12; }
    if (opts.noDrop) e.noDrop = true;
    this.enemies.push(e);
    return e;
  }

  spawnElite(type) {
    const pos = this.edgePos(false);
    this.spawnEnemy(type, pos.x, pos.y, { elite: true });
  }

  spawnEvent(kind) {
    const p = this.player;
    if (kind === 'swarm') {
      const a = rand(0, TAU), c = Math.cos(a), s = Math.sin(a);
      const dist = Math.max(this.viewW, this.viewH) * 0.6 + 80;
      for (let i = 0; i < 32; i++) {
        const off = rand(-260, 260), back = rand(0, 160);
        const x = p.x - c * (dist + back) - s * off, y = p.y - s * (dist + back) + c * off;
        this.spawnEnemy('bat', x, y, { behavior: 'straight', vx: c * 210, vy: s * 210, life: 9 });
      }
      this.banner('A swarm approaches!');
    } else if (kind === 'ring') {
      const type = this.time < 8 * 60 ? 'ghoul' : this.time < 12 * 60 ? 'skeleton' : 'werewolf';
      const R = Math.max(this.viewW, this.viewH) * 0.55 + 40;
      const n = 40;
      for (let i = 0; i < n; i++) {
        const a = (i / n) * TAU;
        this.spawnEnemy(type, p.x + Math.cos(a) * R, p.y + Math.sin(a) * R);
      }
      this.banner('You are surrounded!');
    }
  }

  spawnBoss() {
    this.bossSpawned = true;
    const pos = this.edgePos(false);
    const b = this.spawnEnemy('boss', pos.x, pos.y);
    b.bs = { mode: 'chase', t: 3, nova: 3, sum1: false, sum2: false, dx: 0, dy: 0 };
    this.boss = b;
    this.banner('The Dusk Sovereign rises', true);
    this.emit('boss', b);
    Sound.play('boss');
  }

  banner(text, big) { this.emit('banner', { text, big }); }

  // ------------------------------------------------------------------ monsters
  updateEnemies(dt) {
    const p = this.player;
    const hw = this.viewW / 2, hh = this.viewH / 2;
    for (const e of this.enemies) {
      if (e.dead) continue;
      e.anim += dt;
      if (e.flash > 0) e.flash -= dt;
      if (e.atkCD > 0) e.atkCD -= dt;
      if (e.slowT > 0) e.slowT -= dt;
      const dx = p.x - e.x, dy = p.y - e.y;
      const d = Math.hypot(dx, dy) || 1;
      const nx = dx / d, ny = dy / d;
      const spd = e.speed * (e.slowT > 0 ? 0.5 : 1);
      if (e.kbT > 0) {
        e.kbT -= dt;
        e.x += e.kvx * dt; e.y += e.kvy * dt;
      } else {
        switch (e.behavior) {
          case 'straight':
            e.x += e.vx * dt; e.y += e.vy * dt;
            e.life -= dt;
            if (e.life <= 0) e.dead = true;
            break;
          case 'flutter': {
            const wob = Math.sin(e.anim * 5 + e.phase) * 0.7;
            e.x += (nx - ny * wob) * spd * dt;
            e.y += (ny + nx * wob) * spd * dt;
            break;
          }
          case 'shooter': {
            let m = 1;
            if (d < 170) m = -0.6; else if (d < 250) m = 0.15;
            e.x += nx * spd * m * dt; e.y += ny * spd * m * dt;
            e.shotT -= dt;
            if (e.shotT <= 0 && Math.abs(dx) < hw && Math.abs(dy) < hh) {
              e.shotT = rand(2.4, 3.4);
              const n = e.elite ? 3 : 1;
              for (let i = 0; i < n; i++) {
                const a = Math.atan2(ny, nx) + (i - (n - 1) / 2) * 0.3;
                this.enemyShot(e.x, e.y - 8, Math.cos(a), Math.sin(a), 150, e.dmg * 0.8, false, e.def.name);
              }
            }
            break;
          }
          case 'boss': this.updateBoss(e, dt, nx, ny, d); break;
          default:
            e.x += nx * spd * dt; e.y += ny * spd * dt;
        }
      }
      e.face = e.behavior === 'straight' ? (e.vx >= 0 ? 1 : -1) : (dx >= 0 ? 1 : -1);

      // keep the horde from stacking into a single blob
      if (e.behavior !== 'wraith' && e.behavior !== 'straight' && !e.isBoss) {
        const near = this.grid.query(e.x, e.y, e.r + 20, this.q);
        let sx = 0, sy = 0, c = 0;
        for (let i = 0; i < near.length; i++) {
          const o = near[i];
          if (o === e || o.dead || o.behavior === 'straight') continue;
          const ox = e.x - o.x, oy = e.y - o.y;
          const rr = (e.r + o.r) * 0.85;
          const dd = ox * ox + oy * oy;
          if (dd < rr * rr && dd > 1e-4) {
            const dl = Math.sqrt(dd);
            const push = (rr - dl) / dl;
            sx += ox * push; sy += oy * push;
            if (++c >= 6) break;
          }
        }
        const lim = 3;
        e.x += clamp(sx * 0.3, -lim, lim);
        e.y += clamp(sy * 0.3, -lim, lim);
      }

      if (d < e.r + p.r - 3 && e.atkCD <= 0) {
        e.atkCD = 0.55;
        this.hurtPlayer(e.dmg, e);
      }

      // recycle stragglers in front of the player
      if (!e.isBoss && e.behavior !== 'straight' && (Math.abs(dx) > hw + 320 || Math.abs(dy) > hh + 320)) {
        const pos = this.edgePos(true);
        e.x = pos.x; e.y = pos.y;
      }
    }
  }

  updateBoss(e, dt, nx, ny, d) {
    const s = e.bs;
    const enr = e.hp < e.maxHp * 0.4 ? 1.35 : 1;
    s.t -= dt;
    if (s.mode === 'chase') {
      e.x += nx * e.speed * enr * dt; e.y += ny * e.speed * enr * dt;
      s.nova -= dt;
      if (s.nova <= 0) {
        s.nova = 4.2 / enr;
        const n = 16, off = rand(0, TAU);
        for (let i = 0; i < n; i++) {
          const a = off + (i / n) * TAU;
          this.enemyShot(e.x, e.y, Math.cos(a), Math.sin(a), 135, 18, true, e.def.name);
        }
      }
      if (s.t <= 0) { s.mode = 'wind'; s.t = 0.75; }
    } else if (s.mode === 'wind') {
      if (s.t > 0.2) { s.dx = nx; s.dy = ny; }
      if (s.t <= 0) { s.mode = 'dash'; s.t = 0.85; }
    } else if (s.mode === 'dash') {
      e.x += s.dx * 430 * enr * dt; e.y += s.dy * 430 * enr * dt;
      if (Math.random() < 0.6) this.particle(e.x + rand(-20, 20), e.y + rand(-30, 30), 0, 0, '#c0283c', 0.5, 4);
      if (s.t <= 0) { s.mode = 'chase'; s.t = rand(3, 4.5); }
    }
    const summon = () => {
      for (let i = 0; i < 18; i++) {
        const a = (i / 18) * TAU;
        this.spawnEnemy('bat', e.x + Math.cos(a) * 60, e.y + Math.sin(a) * 60);
      }
      this.banner('The Sovereign calls its brood');
    };
    if (!s.sum1 && e.hp < e.maxHp * 0.66) { s.sum1 = true; summon(); }
    if (!s.sum2 && e.hp < e.maxHp * 0.33) { s.sum2 = true; summon(); }
    if (d > 1000) { const pos = this.edgePos(false); e.x = pos.x; e.y = pos.y; }
  }

  enemyShot(x, y, dx, dy, speed, dmg, big, src) {
    this.enemyShots.push({ x, y, vx: dx * speed, vy: dy * speed, r: big ? 8 : 6, dmg, life: 6, big: !!big, src });
  }

  updateEnemyShots(dt) {
    const p = this.player;
    for (const s of this.enemyShots) {
      s.x += s.vx * dt; s.y += s.vy * dt;
      s.life -= dt;
      if (s.life <= 0) { s.dead = true; continue; }
      const rr = s.r + p.r - 2;
      if (dist2(s.x, s.y, p.x, p.y) < rr * rr) { s.dead = true; this.hurtPlayer(s.dmg, s.src); }
    }
    compact(this.enemyShots);
  }

  canHit(e, uid, cd) {
    const t = e.hc[uid];
    if (t !== undefined && t > this.time) return false;
    e.hc[uid] = this.time + cd;
    return true;
  }

  hit(e, dmg, w, kx, ky, kb) {
    if (e.dead) return;
    e.hp -= dmg;
    e.flash = 0.1;
    if (w) w.dmgDone += dmg + Math.min(0, e.hp);
    if (kb > 0 && e.def.kb > 0 && !e.isBoss && e.behavior !== 'straight') {
      const f = kb * e.def.kb * (e.elite ? 0.2 : 1);
      e.kvx = kx * 140 * f; e.kvy = ky * 140 * f; e.kbT = 0.1;
    }
    if (Save.data.dmgNums) this.addText(e.x + rand(-6, 6), e.y - e.r - 4, Math.round(dmg), dmg >= 100 ? '#ffd23f' : '#ffffff', e.isBoss || e.elite);
    Sound.play('hit');
    if (e.hp <= 0) this.killEnemy(e, w);
  }

  killEnemy(e, w) {
    e.dead = true;
    this.kills++;
    if (w) w.kills++;
    this.burst(e.x, e.y, e.def.blood, e.isBoss ? 80 : e.elite ? 24 : 6);
    if (e.isBoss) { this.onBossDeath(e); return; }
    if (e.noDrop || e.behavior === 'straight') {
      if (chance(0.3)) this.dropGem(e.x, e.y, 1);
      return;
    }
    if (e.elite) this.pickups.push({ type: 'chest', x: e.x, y: e.y, t: 0 });
    this.dropGem(e.x, e.y, e.elite ? e.xp * 10 : e.xp);
    const L = this.stats.luck;
    if (chance(0.02 * L)) this.pickups.push({ type: 'coin', x: e.x + 6, y: e.y, t: 0 });
    else if (chance(0.0012 * L)) this.pickups.push({ type: 'heart', x: e.x, y: e.y, t: 0 });
  }

  onBossDeath(e) {
    this.boss = null;
    this.state = 'won';
    this.endT = 3.2;
    this.flash = 1;
    this.shake = 14;
    for (const o of this.enemies) if (!o.dead) { o.dead = true; this.burst(o.x, o.y, o.def.blood, 4); }
    for (const g of this.gems) g.mag = true;
    this.enemyShots.length = 0;
    this.banner('Dawn breaks!', true);
    Sound.play('boom');
    Sound.play('win');
  }

  // ------------------------------------------------------------------ player
  hurtPlayer(dmg, src) {
    const p = this.player;
    if (this.debug.god || p.invuln > 0 || this.state !== 'play') return;
    if (p.hurtCD > 0) return;
    const d = Math.max(1, dmg - this.stats.armor);
    p.hp -= d;
    p.flash = 0.15;
    p.hurtCD = 0.22; // brief grace so a crowd can't delete you in a single frame
    this.damageTaken += d;
    const name = typeof src === 'string' ? src : src ? (src.elite ? 'Elite ' : '') + src.def.name : 'the dark';
    this.hurtBy[name] = (this.hurtBy[name] || 0) + d;
    this.lastHitBy = name;
    this.shake = Math.min(8, this.shake + 3);
    Sound.play('hurt');
    if (p.hp <= 0) {
      if (p.revivals > 0) {
        p.revivals--;
        p.hp = p.maxHp * 0.5;
        p.invuln = 2.5;
        this.repel(320);
        this.flash = 0.8;
        this.banner('Revived!');
        Sound.play('heal');
      } else {
        p.hp = 0;
        this.state = 'dying';
        this.endT = 1.8;
        this.burst(p.x, p.y, '#c0283c', 40);
        Sound.play('death');
      }
    }
  }

  heal(v) {
    const p = this.player;
    p.hp = Math.min(p.maxHp, p.hp + v);
  }

  repel(R) {
    const p = this.player;
    for (const e of this.enemies) {
      if (e.dead || e.isBoss) continue;
      const dx = e.x - p.x, dy = e.y - p.y, d = Math.hypot(dx, dy) || 1;
      if (d < R) this.hit(e, 9999, null, dx / d, dy / d, 3);
    }
  }

  // ------------------------------------------------------------------ projectiles & pools
  updateProjectiles(dt) {
    const p = this.player;
    for (const pr of this.projectiles) {
      if (pr.dead) continue;
      pr.life -= dt;
      if (pr.life <= 0) { pr.dead = true; continue; }
      if (pr.kind === 'flask') {
        pr.t += dt;
        const k = Math.min(1, pr.t / pr.flight);
        pr.x = lerp(pr.sx, pr.tx, k);
        pr.y = lerp(pr.sy, pr.ty, k) - Math.sin(k * Math.PI) * 60;
        pr.rot = k * 12;
        if (k >= 1) {
          pr.dead = true;
          const pd = pr.pool;
          this.pools.push({ x: pr.tx, y: pr.ty, R: pd.R, life: pd.dur, max: pd.dur, tick: 0, dmg: pd.dmg, w: pr.w, slow: pd.slow, seek: pd.seek, evolved: pr.evolved, seed: Math.random() * 100 });
          this.burst(pr.tx, pr.ty, pr.evolved ? '#9a5aff' : '#6fc0ff', 8);
        }
        continue;
      }
      if (pr.gravity) pr.vy += pr.gravity * dt;
      if (pr.homing) {
        pr.ht = (pr.ht || 0) - dt;
        if (pr.ht <= 0 || !pr.target || pr.target.dead) {
          pr.ht = 0.15;
          pr.target = nearestEnemies(this, pr.x, pr.y, 1, 300)[0] || null;
        }
        if (pr.target) {
          const want = Math.atan2(pr.target.y - pr.y, pr.target.x - pr.x);
          let cur = Math.atan2(pr.vy, pr.vx);
          let diff = want - cur;
          while (diff > Math.PI) diff -= TAU;
          while (diff < -Math.PI) diff += TAU;
          cur += clamp(diff, -7 * dt, 7 * dt);
          pr.vx = Math.cos(cur) * pr.sp; pr.vy = Math.sin(cur) * pr.sp;
          pr.rot = cur;
        }
      }
      pr.x += pr.vx * dt; pr.y += pr.vy * dt;
      if (pr.spin) pr.rot += pr.spin * dt;
      if (pr.kind === 'bolt' && chance(0.5)) this.particle(pr.x, pr.y, 0, 0, pr.evolved ? '#ff5080' : '#b070ff', 0.25, 3);

      const near = this.grid.query(pr.x, pr.y, pr.r + this.maxR, this.q3);
      for (let i = 0; i < near.length; i++) {
        const e = near[i];
        if (e.dead) continue;
        const rr = pr.r + e.r;
        if (dist2(pr.x, pr.y, e.x, e.y) >= rr * rr) continue;
        if (pr.hits.indexOf(e.id) !== -1) continue;
        pr.hits.push(e.id);
        const sp = Math.hypot(pr.vx, pr.vy) || 1;
        this.hit(e, pr.dmg, pr.w, pr.vx / sp, pr.vy / sp, pr.kb);
        if (--pr.pierce <= 0) { pr.dead = true; break; }
      }
      this.checkBraziers(pr.x, pr.y, pr.r);
      if (Math.abs(pr.x - p.x) > this.viewW || Math.abs(pr.y - p.y) > this.viewH) pr.dead = true;
    }
    compact(this.projectiles);
  }

  updatePools(dt) {
    for (const pool of this.pools) {
      pool.life -= dt;
      if (pool.life <= 0) { pool.dead = true; continue; }
      if (pool.seek) {
        const t = nearestEnemies(this, pool.x, pool.y, 1, 260)[0];
        if (t) {
          const dx = t.x - pool.x, dy = t.y - pool.y, d = Math.hypot(dx, dy) || 1;
          pool.x += (dx / d) * 45 * dt; pool.y += (dy / d) * 45 * dt;
        }
      }
      pool.tick -= dt;
      if (pool.tick <= 0) {
        pool.tick = 0.4;
        damageArea(this, pool.w, pool.x, pool.y, pool.R, pool.dmg, 0, pool.slow ? (e) => { e.slowT = 0.6; } : null);
      }
    }
    compact(this.pools);
  }

  visibleEnemies() {
    const p = this.player, hw = this.viewW / 2, hh = this.viewH / 2;
    const out = [];
    for (const e of this.enemies) if (!e.dead && Math.abs(e.x - p.x) < hw && Math.abs(e.y - p.y) < hh) out.push(e);
    return out;
  }

  // ------------------------------------------------------------------ gems & pickups
  dropGem(x, y, v) {
    if (this.gems.length >= GEM_CAP) {
      if (!this.bigGem || this.bigGem.dead) {
        this.bigGem = { x, y, v: 0, big: true, mag: false, t: 0 };
        this.gems.push(this.bigGem);
      }
      this.bigGem.v += v;
      return;
    }
    this.gems.push({ x, y, v, big: false, mag: false, t: 0 });
  }

  attract(o, dt) {
    const p = this.player;
    o.t += dt;
    const dx = p.x - o.x, dy = p.y - o.y, d = Math.hypot(dx, dy) || 1;
    const sp = Math.min(1100, -120 + 1500 * o.t);
    const mv = Math.min(d, sp * dt);
    o.x += (dx / d) * mv; o.y += (dy / d) * mv;
  }

  updateGems(dt) {
    const p = this.player;
    const mr = MAGNET_BASE * this.stats.magnet, mr2 = mr * mr;
    const cr = p.r + 10, cr2 = cr * cr;
    for (const g of this.gems) {
      if (g.dead) continue;
      const d2 = dist2(g.x, g.y, p.x, p.y);
      if (!g.mag && d2 < mr2) { g.mag = true; g.t = 0; }
      if (g.mag) this.attract(g, dt);
      if (dist2(g.x, g.y, p.x, p.y) < cr2) {
        g.dead = true;
        this.gainXp(g.v);
        Sound.play('gem');
      }
    }
    compact(this.gems);
  }

  gainXp(v) {
    this.xp += v * this.stats.growth;
    while (this.xp >= this.xpNext) {
      this.xp -= this.xpNext;
      this.level++;
      this.xpNext = xpNeeded(this.level);
      this.pendingLevels++;
    }
  }

  updatePickups(dt) {
    const p = this.player;
    const mr = MAGNET_BASE * this.stats.magnet, mr2 = mr * mr;
    for (const k of this.pickups) {
      if (k.dead) continue;
      const d2 = dist2(k.x, k.y, p.x, p.y);
      if (k.type !== 'chest') {
        if (!k.mag && d2 < mr2) { k.mag = true; k.t = 0; }
        if (k.mag) this.attract(k, dt);
      } else k.t += dt;
      const cr = p.r + (k.type === 'chest' ? 20 : 12);
      if (dist2(k.x, k.y, p.x, p.y) < cr * cr) {
        k.dead = true;
        this.collect(k);
        if (this.state !== 'play') break;
      }
    }
    compact(this.pickups);
  }

  collect(k) {
    const p = this.player;
    switch (k.type) {
      case 'heart':
        this.heal(30);
        this.addText(p.x, p.y - 30, '+30', '#5dff7a', true);
        Sound.play('heal');
        break;
      case 'coin':
        this.gold += 1 * this.stats.greed;
        Sound.play('coin');
        break;
      case 'bag': {
        const g = 10 * this.stats.greed;
        this.gold += g;
        this.addText(p.x, p.y - 30, '+' + Math.round(g) + ' gold', '#ffd23f', true);
        Sound.play('coin');
        break;
      }
      case 'magnet':
        for (const g of this.gems) { if (!g.mag) { g.mag = true; g.t = 0; } }
        Sound.play('select');
        break;
      case 'star': {
        this.flash = 1;
        this.shake = 10;
        const hw = this.viewW / 2, hh = this.viewH / 2;
        for (const e of this.enemies) {
          if (e.dead || Math.abs(e.x - p.x) > hw + 40 || Math.abs(e.y - p.y) > hh + 40) continue;
          this.hit(e, e.isBoss ? e.maxHp * 0.04 : 99999, null, 0, 0, 0);
        }
        Sound.play('boom');
        break;
      }
      case 'chest':
        this.openChest();
        break;
    }
  }

  // ------------------------------------------------------------------ braziers
  spawnBraziers(initial) {
    const p = this.player;
    for (const b of this.braziers) if (dist2(b.x, b.y, p.x, p.y) > 1700 * 1700) b.dead = true;
    compact(this.braziers);
    let guard = 0;
    while (this.braziers.length < 9 && guard++ < 30) {
      const a = rand(0, TAU), d = initial ? rand(260, 1100) : rand(800, 1300);
      this.braziers.push({ x: p.x + Math.cos(a) * d, y: p.y + Math.sin(a) * d, anim: rand(0, 5) });
    }
  }

  updateBraziers(dt) {
    this.brazierT -= dt;
    if (this.brazierT <= 0) { this.brazierT = 2; this.spawnBraziers(false); }
    for (const b of this.braziers) b.anim += dt;
  }

  checkBraziers(x, y, r) {
    for (const b of this.braziers) {
      if (b.dead) continue;
      const rr = r + 12;
      if (dist2(x, y, b.x, b.y) < rr * rr) this.breakBrazier(b);
    }
  }

  breakBrazier(b) {
    b.dead = true;
    this.burst(b.x, b.y - 10, '#ff9a2a', 14);
    const L = this.stats.luck;
    const types = ['heart', 'coin', 'bag', 'magnet', 'star'];
    const weights = [30, 30, 14 * L, 12, 5 * L];
    const t = weightedSample(types, weights, 1)[0];
    this.pickups.push({ type: t, x: b.x, y: b.y, t: 0 });
  }

  // ------------------------------------------------------------------ fx
  particle(x, y, vx, vy, color, life, size) {
    if (this.particles.length > 450) return;
    this.particles.push({ x, y, vx, vy, color, life, max: life, size });
  }

  burst(x, y, color, n) {
    for (let i = 0; i < n; i++) {
      const a = rand(0, TAU), s = rand(40, 180);
      this.particle(x, y, Math.cos(a) * s, Math.sin(a) * s - 40, color, rand(0.3, 0.7), rand(2, 5));
    }
  }

  addText(x, y, text, color, important) {
    // keep big fights readable: drop small numbers once the screen is busy
    if (!important && this.texts.length > 40) return;
    if (this.texts.length > 70) this.texts.shift();
    this.texts.push({ x, y, text: String(text), color, life: 0.7, max: 0.7 });
  }

  updateFx(dt) {
    for (const pt of this.particles) {
      pt.life -= dt;
      if (pt.life <= 0) { pt.dead = true; continue; }
      pt.x += pt.vx * dt; pt.y += pt.vy * dt;
      pt.vx *= 0.92; pt.vy = pt.vy * 0.92 + 200 * dt;
    }
    compact(this.particles);
    for (const t of this.texts) {
      t.life -= dt;
      t.y -= 30 * dt;
      if (t.life <= 0) t.dead = true;
    }
    compact(this.texts);
    for (const fx of this.effects) {
      fx.t += dt;
      if (fx.t >= fx.life) fx.dead = true;
    }
    compact(this.effects);
  }

  // ------------------------------------------------------------------ level ups
  ownedWeapon(id) { return this.weapons.find((w) => w.id === id); }
  ownedPassive(id) { return this.passives.find((p) => p.id === id); }

  upgradeCandidates(includeNew) {
    const list = [];
    for (const w of this.weapons) {
      if (w.level < maxLevel(w.def)) list.push({ kind: 'weapon', id: w.id, isNew: false, level: w.level + 1, weight: 1.2 });
    }
    for (const p of this.passives) {
      if (p.level < p.def.max) list.push({ kind: 'passive', id: p.id, isNew: false, level: p.level + 1, weight: 1 });
    }
    if (includeNew) {
      if (this.weapons.length < MAX_SLOTS) {
        for (const id of BASE_WEAPONS) {
          if (this.ownedWeapon(id)) continue;
          const evo = WEAPONS[id].evolve;
          if (evo && this.ownedWeapon(evo.into)) continue;
          list.push({ kind: 'weapon', id, isNew: true, level: 1, weight: 0.9 });
        }
      }
      if (this.passives.length < MAX_SLOTS) {
        for (const id in PASSIVES) {
          if (this.ownedPassive(id)) continue;
          list.push({ kind: 'passive', id, isNew: true, level: 1, weight: 0.8 });
        }
      }
    }
    return list;
  }

  describeOption(o) {
    if (o.kind === 'weapon') {
      const def = WEAPONS[o.id];
      o.name = def.name; o.icon = def.icon;
      o.desc = o.isNew ? def.desc : describeLevel(def, o.level);
      if (def.evolve) o.hint = 'Evolves with ' + PASSIVES[def.evolve.passive].name;
    } else if (o.kind === 'passive') {
      const def = PASSIVES[o.id];
      o.name = def.name; o.icon = def.icon; o.desc = def.desc;
      const evoOf = BASE_WEAPONS.find((w) => WEAPONS[w].evolve && WEAPONS[w].evolve.passive === o.id);
      if (evoOf) o.hint = 'Evolves ' + WEAPONS[evoOf].name;
    } else if (o.kind === 'gold') {
      o.name = 'Pouch of Gold'; o.icon = 'goldbag'; o.desc = 'Gain 25 gold.';
    } else if (o.kind === 'heal') {
      o.name = 'Healing Draught'; o.icon = 'heartup'; o.desc = 'Recover 30 health.';
    }
    return o;
  }

  rollOptions() {
    const list = this.upgradeCandidates(true);
    let n = 3;
    if (chance(clamp((this.stats.luck - 1) * 1.5, 0, 0.6))) n = 4;
    let opts = weightedSample(list, list.map((o) => o.weight), n);
    if (!opts.length) opts = [{ kind: 'gold' }, { kind: 'heal' }];
    return opts.map((o) => this.describeOption(o));
  }

  openLevelUp() {
    this.state = 'levelup';
    this.levelOptions = this.rollOptions();
    Sound.play('levelup');
    if (this.debug.autoLevel) { this.applyOption(this.levelOptions[0]); return; }
    this.emit('levelup', this.levelOptions);
  }

  applyOption(o) {
    if (o.kind === 'weapon') {
      if (o.isNew) this.addWeapon(o.id);
      else { const w = this.ownedWeapon(o.id); w.level++; w.dirty = true; }
    } else if (o.kind === 'passive') {
      if (o.isNew) this.passives.push({ id: o.id, def: PASSIVES[o.id], level: 1 });
      else this.ownedPassive(o.id).level++;
      this.recomputeStats();
    } else if (o.kind === 'gold') {
      this.gold += 25 * this.stats.greed;
    } else if (o.kind === 'heal') {
      this.heal(30);
    }
    this.pendingLevels--;
    this.resumeAfterMenu();
  }

  reroll() {
    if (this.rerolls <= 0 || this.state !== 'levelup') return;
    this.rerolls--;
    this.levelOptions = this.rollOptions();
    this.emit('levelup', this.levelOptions);
  }

  skip() {
    if (this.skips <= 0 || this.state !== 'levelup') return;
    this.skips--;
    this.pendingLevels--;
    this.heal(10);
    this.resumeAfterMenu();
  }

  resumeAfterMenu() {
    if (this.pendingLevels > 0) this.openLevelUp();
    else this.state = 'play';
  }

  findEvolution() {
    for (const w of this.weapons) {
      const evo = w.def.evolve;
      if (!evo || w.level < maxLevel(w.def)) continue;
      if (this.ownedPassive(evo.passive)) return w;
    }
    return null;
  }

  openChest() {
    this.state = 'chest';
    this.chestsOpened++;
    const rewards = [];
    const evoW = this.findEvolution();
    if (evoW) {
      const from = evoW.def;
      const into = WEAPONS[from.evolve.into];
      evoW.id = into.id; evoW.def = into; evoW.level = 1; evoW.state = {}; evoW.timer = 0.2; evoW.dirty = true;
      rewards.push({ kind: 'evolve', id: into.id, name: into.name, icon: into.icon, desc: into.desc, from: from.name });
      Sound.play('evolve');
    } else {
      const L = this.stats.luck;
      const r = Math.random();
      const n = r < 0.05 * L ? 5 : r < 0.25 * L ? 3 : 1;
      for (let i = 0; i < n; i++) {
        const c = this.upgradeCandidates(false);
        if (!c.length) break;
        const o = this.describeOption(pick(c));
        if (o.kind === 'weapon') { const w = this.ownedWeapon(o.id); w.level++; w.dirty = true; }
        else { this.ownedPassive(o.id).level++; this.recomputeStats(); }
        rewards.push(o);
      }
      Sound.play('chest');
    }
    const gold = Math.round(rand(20, 50) * this.stats.greed);
    this.gold += gold;
    if (this.debug.autoLevel) { this.state = 'play'; return; }
    this.emit('chest', { rewards, gold });
  }

  closeChest() {
    if (this.state !== 'chest') return;
    this.resumeAfterMenu();
  }

  // ------------------------------------------------------------------ end of run
  finish(victory) {
    if (this.state === 'over') return;
    this.state = 'over';
    const bonus = victory ? 150 : 0;
    const earned = Math.round(this.gold) + bonus;
    const sd = Save.data;
    sd.gold += earned;
    if (victory) sd.wins++;
    sd.best.time = Math.max(sd.best.time, this.time);
    sd.best.kills = Math.max(sd.best.kills, this.kills);
    sd.best.level = Math.max(sd.best.level, this.level);
    Save.save();
    this.result = {
      victory, time: this.time, kills: this.kills, slainBy: this.lastHitBy, level: this.level, gold: earned, bonus,
      weapons: this.weapons.map((w) => ({
        name: w.def.name, icon: w.def.icon, level: w.level, max: maxLevel(w.def), evolved: !!w.def.evolved,
        dmg: w.dmgDone, kills: w.kills, dps: w.dmgDone / Math.max(1, this.time - w.since),
      })),
      passives: this.passives.map((p) => ({ name: p.def.name, icon: p.def.icon, level: p.level })),
      char: this.char,
    };
    this.emit('end', this.result);
  }

  quit() {
    this.state = 'menu';
    this.player = null;
  }
}
