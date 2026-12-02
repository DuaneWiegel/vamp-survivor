'use strict';
// Weapon behaviours. Each kind gets update(game, weapon, stats, dt).

function nearestEnemies(g, x, y, n, maxD) {
  const best = [];
  const md2 = maxD * maxD;
  for (const e of g.enemies) {
    if (e.dead) continue;
    const d2 = dist2(x, y, e.x, e.y);
    if (d2 > md2) continue;
    if (best.length < n) {
      best.push({ e, d2 });
      best.sort((a, b) => a.d2 - b.d2);
    } else if (d2 < best[n - 1].d2) {
      best[n - 1] = { e, d2 };
      best.sort((a, b) => a.d2 - b.d2);
    }
  }
  return best.map((b) => b.e);
}

function nearestExcept(g, x, y, maxD, skip) {
  let best = null, bd = maxD * maxD;
  for (const e of g.enemies) {
    if (e.dead || skip.has(e)) continue;
    const d2 = dist2(x, y, e.x, e.y);
    if (d2 < bd) { bd = d2; best = e; }
  }
  return best;
}

// Damage everything in a circle. Returns number of enemies hit.
function damageArea(g, w, x, y, R, dmg, kb, onHit) {
  const near = g.grid.query(x, y, R + g.maxR, g.q2);
  let n = 0;
  for (let i = 0; i < near.length; i++) {
    const e = near[i];
    if (e.dead) continue;
    const rr = R + e.r;
    const dx = e.x - x, dy = e.y - y;
    if (dx * dx + dy * dy < rr * rr) {
      const d = Math.hypot(dx, dy) || 1;
      if (onHit) onHit(e);
      g.hit(e, dmg, w, dx / d, dy / d, kb);
      n++;
    }
  }
  g.checkBraziers(x, y, R);
  return n;
}

const BEHAVIORS = {
  bolt: {
    update(g, w, st, dt) {
      const s = w.state, p = g.player;
      w.timer -= dt;
      if (w.timer <= 0) {
        const targets = nearestEnemies(g, p.x, p.y, st.amount, 650);
        if (!targets.length) { w.timer = 0.15; }
        else { w.timer = st.cooldown; s.targets = targets; s.queue = st.amount; s.qt = 0; s.i = 0; }
      }
      if (s.queue > 0) {
        s.qt -= dt;
        if (s.qt <= 0) {
          s.qt = 0.07;
          s.queue--;
          let t = s.targets[s.i++ % s.targets.length];
          if (!t || t.dead) t = nearestEnemies(g, p.x, p.y, 1, 650)[0];
          if (t) {
            const a = Math.atan2(t.y - p.y, t.x - p.x);
            const sp = 380 * st.speed;
            g.projectiles.push({
              kind: 'bolt', w, x: p.x, y: p.y - 6, vx: Math.cos(a) * sp, vy: Math.sin(a) * sp, sp,
              r: 7 * st.area, dmg: st.damage, pierce: st.pierce, life: 2.2, hits: [], kb: st.knockback,
              homing: st.homing || 0, evolved: !!w.def.evolved, rot: a,
            });
            Sound.play('bolt');
          }
        }
      }
    },
  },

  slash: {
    update(g, w, st, dt) {
      const s = w.state;
      w.timer -= dt;
      if (w.timer <= 0) { w.timer = st.cooldown; s.queue = st.amount; s.qt = 0; s.n = 0; s.side = g.player.faceX; }
      if (s.queue > 0) {
        s.qt -= dt;
        if (s.qt <= 0) {
          s.qt = 0.14;
          s.queue--;
          const dir = s.n % 2 === 0 ? s.side : -s.side;
          const row = Math.floor(s.n / 2);
          doSlash(g, w, st, dir, row);
          s.n++;
        }
      }
    },
  },

  dagger: {
    update(g, w, st, dt) {
      const s = w.state, p = g.player;
      w.timer -= dt;
      if (w.timer <= 0) { w.timer = st.cooldown; s.queue = st.amount; s.qt = 0; s.n = 0; }
      if (!s.queue) return;
      const base = Math.atan2(p.dirY, p.dirX);
      if (w.def.evolved) {
        const n = s.queue;
        s.queue = 0;
        for (let i = 0; i < n; i++) spawnDagger(g, w, st, base + (i - (n - 1) / 2) * 0.14, 0);
        Sound.play('dagger');
        return;
      }
      s.qt -= dt;
      if (s.qt <= 0) {
        s.qt = 0.06;
        s.queue--;
        const off = (s.n % 2 ? 1 : -1) * Math.ceil(s.n / 2) * 7;
        spawnDagger(g, w, st, base + rand(-0.04, 0.04), off);
        s.n++;
        Sound.play('dagger');
      }
    },
  },

  orbit: {
    update(g, w, st, dt) {
      const s = w.state, p = g.player;
      if (!s.orbs) { s.orbs = []; s.fade = 0; s.ang = 0; }
      if (!s.active) {
        w.timer -= dt;
        s.fade = Math.max(0, s.fade - dt * 4);
        if (w.timer <= 0) { s.active = true; s.left = 3 * st.duration; }
      } else {
        s.left -= dt;
        s.fade = Math.min(1, s.fade + dt * 4);
        if (s.left <= 0 && !st.eternal) { s.active = false; w.timer = st.cooldown; }
      }
      const n = Math.max(1, st.amount), R = 74 * st.area, rr = 12 * st.area;
      s.ang += dt * 2.7 * st.speed;
      s.R = R; s.rr = rr;
      while (s.orbs.length < n) s.orbs.push({ x: 0, y: 0 });
      s.orbs.length = n;
      for (let i = 0; i < n; i++) {
        const a = s.ang + (i * TAU) / n;
        const o = s.orbs[i];
        o.x = p.x + Math.cos(a) * R;
        o.y = p.y + Math.sin(a) * R;
        if (!s.active) continue;
        const near = g.grid.query(o.x, o.y, rr + g.maxR, g.q2);
        for (let k = 0; k < near.length; k++) {
          const e = near[k];
          if (e.dead) continue;
          const r2 = rr + e.r;
          if (dist2(o.x, o.y, e.x, e.y) < r2 * r2 && g.canHit(e, w.uid, 0.5)) {
            const dx = e.x - p.x, dy = e.y - p.y, d = Math.hypot(dx, dy) || 1;
            g.hit(e, st.damage, w, dx / d, dy / d, st.knockback);
          }
        }
        g.checkBraziers(o.x, o.y, rr);
      }
    },
  },

  aura: {
    update(g, w, st, dt) {
      const s = w.state, p = g.player;
      s.R = 58 * st.area;
      s.pulse = Math.max(0, (s.pulse || 0) - dt * 3);
      s.spin = (s.spin || 0) + dt * 0.6;
      w.timer -= dt;
      if (w.timer <= 0) {
        w.timer = st.cooldown;
        s.pulse = 1;
        const n = damageArea(g, w, p.x, p.y, s.R, st.damage, st.knockback, st.slow ? (e) => { e.slowT = 0.8; } : null);
        if (st.heal && n > 0) g.heal(0.6);
      }
    },
  },

  axe: {
    update(g, w, st, dt) {
      const s = w.state, p = g.player;
      w.timer -= dt;
      if (w.timer <= 0) { w.timer = st.cooldown; s.queue = st.amount; s.qt = 0; s.n = 0; }
      if (s.queue > 0) {
        s.qt -= dt;
        if (s.qt <= 0) {
          s.qt = 0.11;
          s.queue--;
          const side = (s.n % 2 === 0 ? 1 : -1) * p.faceX;
          const vx = side * (50 + s.n * 45 + rand(0, 40));
          const vy = -rand(440, 520) * Math.sqrt(st.speed);
          const big = !!w.def.evolved;
          g.projectiles.push({
            kind: 'axe', w, x: p.x, y: p.y - 10, vx, vy, gravity: 900, r: (big ? 20 : 14) * st.area,
            dmg: st.damage, pierce: st.pierce, life: 3, hits: [], kb: st.knockback, rot: 0, spin: side * 11,
            evolved: big, scale: st.area,
          });
          s.n++;
          Sound.play('axe');
        }
      }
    },
  },

  lightning: {
    update(g, w, st, dt) {
      w.timer -= dt;
      if (w.timer > 0) return;
      const vis = g.visibleEnemies();
      if (!vis.length) { w.timer = 0.2; return; }
      w.timer = st.cooldown;
      for (let i = 0; i < st.amount; i++) {
        const t = vis[Math.floor(Math.random() * vis.length)];
        const R = 30 * st.area;
        damageArea(g, w, t.x, t.y, R, st.damage, st.knockback);
        g.effects.push({ kind: 'strike', x: t.x, y: t.y, R, t: 0, life: 0.28, seed: Math.random() * 1000, evolved: !!w.def.evolved });
        if (st.chain) {
          let cur = t;
          const done = new Set([t]);
          for (let c = 0; c < st.chain; c++) {
            const nx = nearestExcept(g, cur.x, cur.y, 170, done);
            if (!nx) break;
            done.add(nx);
            g.effects.push({ kind: 'arc', x: cur.x, y: cur.y, x2: nx.x, y2: nx.y, t: 0, life: 0.22, seed: Math.random() * 1000 });
            damageArea(g, w, nx.x, nx.y, 18 * st.area, st.damage * 0.7, 0.2);
            cur = nx;
          }
        }
      }
      g.shake = Math.max(g.shake, 2);
      Sound.play('zap');
    },
  },

  flask: {
    update(g, w, st, dt) {
      const s = w.state, p = g.player;
      w.timer -= dt;
      if (w.timer <= 0) { w.timer = st.cooldown; s.queue = st.amount; s.qt = 0; }
      if (s.queue > 0) {
        s.qt -= dt;
        if (s.qt <= 0) {
          s.qt = 0.12;
          s.queue--;
          let tx, ty;
          const cand = nearestEnemies(g, p.x, p.y, 8, 300);
          if (cand.length) {
            const e = pick(cand);
            tx = e.x + rand(-16, 16); ty = e.y + rand(-16, 16);
          } else {
            const a = rand(0, TAU), r = rand(60, 200);
            tx = p.x + Math.cos(a) * r; ty = p.y + Math.sin(a) * r;
          }
          g.projectiles.push({
            kind: 'flask', w, x: p.x, y: p.y, sx: p.x, sy: p.y, tx, ty, t: 0, flight: 0.5, life: 5,
            r: 0, dmg: 0, pierce: 0, hits: [], evolved: !!w.def.evolved,
            pool: { dmg: st.damage, R: 42 * st.area, dur: 2.4 * st.duration, slow: st.slow, seek: st.seek },
          });
          Sound.play('throw');
        }
      }
    },
  },
};

function doSlash(g, w, st, dir, row) {
  const p = g.player;
  const evo = !!w.def.evolved;
  const W = 76 * st.area, H = (evo ? 32 : 26) * st.area;
  const ox = dir * W * 0.85;
  const oy = -6 + (row % 2 === 0 ? -1 : 1) * Math.ceil(row / 2) * H * 1.6;
  const cx = p.x + ox, cy = p.y + oy;
  const near = g.grid.query(cx, cy, W + g.maxR, g.q2);
  let healed = 0;
  for (let i = 0; i < near.length; i++) {
    const e = near[i];
    if (e.dead) continue;
    if (Math.abs(e.x - cx) < W + e.r && Math.abs(e.y - cy) < H + e.r) {
      g.hit(e, st.damage, w, dir, 0, st.knockback);
      if (st.lifesteal && healed < 4) { g.heal(0.5); healed += 0.5; }
    }
  }
  g.checkBraziers(cx, cy, W);
  g.effects.push({ kind: 'slash', ox, oy, dir, W, H, t: 0, life: 0.22, evolved: evo });
  Sound.play('slash');
}

function spawnDagger(g, w, st, a, off) {
  const p = g.player;
  const sp = 540 * st.speed;
  const c = Math.cos(a), s = Math.sin(a);
  g.projectiles.push({
    kind: 'dagger', w, x: p.x - s * off, y: p.y - 4 + c * off, vx: c * sp, vy: s * sp,
    r: 6 * st.area, dmg: st.damage, pierce: st.pierce, life: 1.1, hits: [], kb: st.knockback, rot: a, evolved: !!w.def.evolved,
  });
}
