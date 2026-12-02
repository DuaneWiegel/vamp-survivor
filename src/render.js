'use strict';
// Canvas renderer: world, effects and the in-game HUD.

const Renderer = {
  cv: null, ctx: null, dpr: 1, zoom: 1, cssW: 0, cssH: 0,
  pattern: null, vignette: null, sortBuf: [], joy: null,

  init(cv, game) {
    this.cv = cv;
    this.game = game;
    this.ctx = cv.getContext('2d', { alpha: false });
    this.buildGround();
    window.addEventListener('resize', () => this.resize());
    this.resize();
  },

  resize() {
    const dpr = Math.min(window.devicePixelRatio || 1, 2);
    this.dpr = dpr;
    const w = window.innerWidth, h = window.innerHeight;
    this.cssW = w; this.cssH = h;
    this.cv.width = Math.round(w * dpr);
    this.cv.height = Math.round(h * dpr);
    this.cv.style.width = w + 'px';
    this.cv.style.height = h + 'px';
    // Aim for roughly a 1280x720 world view, snapped so art pixels stay crisp.
    let z = clamp(Math.min(w / 1280, h / 720), 0.55, 2.5);
    const unit = PX * dpr;
    z = Math.max(1, Math.round(z * unit)) / unit;
    this.zoom = z;
    this.game.viewW = w / z;
    this.game.viewH = h / z;
    this.buildVignette();
  },

  buildGround() {
    const S = 384;
    const c = document.createElement('canvas');
    c.width = c.height = S;
    const x = c.getContext('2d');
    x.fillStyle = '#18211b';
    x.fillRect(0, 0, S, S);
    // soft patches (drawn wrapped so the tile repeats seamlessly)
    const patch = (cx, cy, r, col) => {
      for (const ox of [-S, 0, S]) for (const oy of [-S, 0, S]) {
        x.fillStyle = col;
        for (let j = -r; j <= r; j += 3) {
          const half = Math.floor(Math.sqrt(r * r - j * j) / 3) * 3;
          x.fillRect(Math.floor((cx + ox - half) / 3) * 3, Math.floor((cy + oy + j) / 3) * 3, half * 2, 3);
        }
      }
    };
    for (let k = 0; k < 14; k++) {
      patch(hash2(k, 1, 5) * S, hash2(k, 2, 5) * S, 20 + hash2(k, 3, 5) * 40, k % 2 ? 'rgba(40,58,40,0.35)' : 'rgba(10,14,12,0.35)');
    }
    const cols = ['#1d2a20', '#141c16', '#213024', '#111813'];
    for (let j = 0; j < S / 3; j++) {
      for (let i = 0; i < S / 3; i++) {
        const h = hash2(i, j, 7);
        if (h < 0.16) { x.fillStyle = cols[Math.floor(h * 100) % 4]; x.fillRect(i * 3, j * 3, 3, 3); }
      }
    }
    // grass tufts and pebbles
    for (let k = 0; k < 70; k++) {
      const gx = Math.floor(hash2(k, 1, 3) * (S / 3 - 4)) * 3, gy = Math.floor(hash2(k, 2, 3) * (S / 3 - 4)) * 3;
      if (k % 3 === 0) {
        x.fillStyle = '#2c2a2a'; x.fillRect(gx, gy, 6, 3);
        x.fillStyle = '#3a3838'; x.fillRect(gx, gy, 3, 3);
      } else {
        x.fillStyle = k % 2 ? '#2b3f2b' : '#34502f';
        x.fillRect(gx, gy + 3, 3, 6); x.fillRect(gx + 3, gy, 3, 9); x.fillRect(gx + 6, gy + 3, 3, 6);
      }
    }
    this.groundTile = c;
    this.pattern = this.ctx.createPattern(c, 'repeat');
  },

  buildVignette() {
    const w = this.cssW, h = this.cssH;
    const c = document.createElement('canvas');
    c.width = Math.max(1, Math.round(w / 2)); c.height = Math.max(1, Math.round(h / 2));
    const x = c.getContext('2d');
    const g = x.createRadialGradient(c.width / 2, c.height / 2, Math.min(c.width, c.height) * 0.25, c.width / 2, c.height / 2, Math.hypot(c.width, c.height) / 2);
    g.addColorStop(0, 'rgba(0,0,0,0)');
    g.addColorStop(0.6, 'rgba(8,0,12,0.25)');
    g.addColorStop(1, 'rgba(4,0,8,0.8)');
    x.fillStyle = g;
    x.fillRect(0, 0, c.width, c.height);
    this.vignette = c;
  },

  // ------------------------------------------------------------------ frame
  draw(g) {
    const ctx = this.ctx;
    const z = this.zoom * this.dpr;
    ctx.imageSmoothingEnabled = false;
    const inRun = g.player && g.state !== 'menu';
    let camX, camY;
    if (inRun) { camX = g.player.x; camY = g.player.y; }
    else { camX = g.menuT * 26; camY = g.menuT * 10; }
    if (inRun && g.shake > 0) { camX += rand(-g.shake, g.shake); camY += rand(-g.shake, g.shake); }
    const vw = g.viewW, vh = g.viewH;
    const ox = Math.round((vw / 2 - camX) * z) / z;
    const oy = Math.round((vh / 2 - camY) * z) / z;
    ctx.setTransform(z, 0, 0, z, ox * z, oy * z);
    const left = camX - vw / 2, top = camY - vh / 2;

    ctx.fillStyle = this.pattern;
    ctx.fillRect(left - 2, top - 2, vw + 4, vh + 4);
    this.drawDecor(ctx, left, top, vw, vh);

    if (inRun) this.drawWorld(ctx, g, left, top, vw, vh);

    ctx.setTransform(this.dpr, 0, 0, this.dpr, 0, 0);
    ctx.imageSmoothingEnabled = true;
    ctx.drawImage(this.vignette, 0, 0, this.cssW, this.cssH);
    if (inRun) {
      // the night lifts as the boss falls
      if (g.state === 'won') {
        ctx.fillStyle = `rgba(255,200,140,${clamp(1 - g.endT / 3.2, 0, 0.6)})`;
        ctx.fillRect(0, 0, this.cssW, this.cssH);
      }
      if (g.flash > 0) {
        ctx.fillStyle = `rgba(255,255,240,${g.flash * 0.7})`;
        ctx.fillRect(0, 0, this.cssW, this.cssH);
      }
      if (g.player.flash > 0) {
        ctx.fillStyle = 'rgba(200,0,30,0.18)';
        ctx.fillRect(0, 0, this.cssW, this.cssH);
      }
      ctx.imageSmoothingEnabled = false;
      this.drawHUD(ctx, g);
    }
  },

  drawDecor(ctx, left, top, vw, vh) {
    const CH = 280;
    const types = ['grave', 'cross', 'bush', 'bones', 'flowers', 'mushroom', 'stump', 'bush', 'flowers', 'grave'];
    const cx0 = Math.floor(left / CH) - 1, cx1 = Math.floor((left + vw) / CH) + 1;
    const cy0 = Math.floor(top / CH) - 1, cy1 = Math.floor((top + vh) / CH) + 1;
    for (let cx = cx0; cx <= cx1; cx++) {
      for (let cy = cy0; cy <= cy1; cy++) {
        const n = Math.floor(hash2(cx, cy, 11) * 3);
        for (let k = 0; k < n; k++) {
          const t = types[Math.floor(hash2(cx, cy, 20 + k) * types.length)];
          const s = SPR[t];
          const x = Math.round((cx * CH + hash2(cx, cy, 40 + k) * CH) / 3) * 3;
          const y = Math.round((cy * CH + hash2(cx, cy, 60 + k) * CH) / 3) * 3;
          ctx.drawImage(s.frames[0], x - s.w / 2, y - s.h / 2);
        }
      }
    }
  },

  drawWorld(ctx, g, left, top, vw, vh) {
    const p = g.player;
    const T = g.time;
    const inView = (x, y, m) => x > left - m && x < left + vw + m && y > top - m && y < top + vh + m;

    // pools
    for (const pool of g.pools) {
      const a = Math.min(1, pool.life / 0.4) * 0.55;
      ctx.globalAlpha = a;
      ctx.fillStyle = pool.evolved ? '#4a1a9a' : '#1d5fb0';
      ctx.beginPath(); ctx.ellipse(pool.x, pool.y, pool.R, pool.R * 0.62, 0, 0, TAU); ctx.fill();
      ctx.globalAlpha = a * 0.9;
      ctx.fillStyle = pool.evolved ? '#a070ff' : '#6fc0ff';
      ctx.beginPath(); ctx.ellipse(pool.x, pool.y, pool.R * 0.7, pool.R * 0.4, 0, 0, TAU); ctx.fill();
      ctx.fillStyle = '#e0f4ff';
      for (let i = 0; i < 4; i++) {
        const ph = (T * 1.3 + i * 0.25 + pool.seed) % 1;
        const bx = pool.x + Math.cos(i * 2.1 + pool.seed) * pool.R * 0.5;
        const by = pool.y + Math.sin(i * 1.7 + pool.seed) * pool.R * 0.3 - ph * 10;
        ctx.globalAlpha = a * (1 - ph);
        ctx.fillRect(bx, by, 3, 3);
      }
      ctx.globalAlpha = 1;
    }

    // auras
    for (const w of g.weapons) {
      if (w.def.kind !== 'aura' || !w.state.R) continue;
      const s = w.state, evo = w.def.evolved;
      ctx.globalAlpha = 0.16 + s.pulse * 0.18;
      ctx.fillStyle = evo ? '#9a4ae0' : '#3fae4a';
      ctx.beginPath(); ctx.arc(p.x, p.y, s.R, 0, TAU); ctx.fill();
      ctx.globalAlpha = 0.5 + s.pulse * 0.4;
      ctx.strokeStyle = evo ? '#d6a0ff' : '#7fe07a';
      ctx.lineWidth = 2;
      ctx.beginPath(); ctx.arc(p.x, p.y, s.R, 0, TAU); ctx.stroke();
      ctx.fillStyle = evo ? '#f0d0ff' : '#b8ffb0';
      const n = Math.floor(s.R / 6);
      for (let i = 0; i < n; i++) {
        const a = (i / n) * TAU + s.spin;
        ctx.fillRect(p.x + Math.cos(a) * s.R - 2, p.y + Math.sin(a) * s.R - 2, 4, 4);
      }
      ctx.globalAlpha = 1;
    }

    // gems & pickups
    for (const gm of g.gems) {
      if (!inView(gm.x, gm.y, 20)) continue;
      const spr = gm.big ? SPR.gem_big : gm.v >= 10 ? SPR.gem_red : gm.v >= 3 ? SPR.gem_green : SPR.gem_blue;
      ctx.drawImage(spr.frames[0], gm.x - spr.w / 2, gm.y - spr.h / 2);
    }
    for (const k of g.pickups) {
      const name = k.type === 'magnet' ? 'magnet' : k.type;
      const spr = SPR[name];
      const bob = k.type === 'chest' ? 0 : Math.sin(T * 4 + k.x) * 2;
      if (k.type === 'chest' || k.type === 'star') {
        ctx.globalAlpha = 0.35 + Math.sin(T * 5) * 0.15;
        ctx.fillStyle = '#ffd23f';
        ctx.beginPath(); ctx.arc(k.x, k.y, spr.w * 0.7, 0, TAU); ctx.fill();
        ctx.globalAlpha = 1;
      }
      ctx.drawImage(spr.frames[0], k.x - spr.w / 2, k.y - spr.h / 2 + bob);
    }

    // y-sorted actors
    const buf = this.sortBuf;
    buf.length = 0;
    for (const e of g.enemies) if (!e.dead && inView(e.x, e.y, 80)) buf.push(e);
    for (const b of g.braziers) if (!b.dead && inView(b.x, b.y, 40)) buf.push(b);
    if (g.state !== 'dying' && g.state !== 'over') buf.push(p);
    buf.sort((a, b) => a.y - b.y);

    // shadows in one pass
    ctx.fillStyle = 'rgba(0,0,0,0.35)';
    ctx.beginPath();
    for (const a of buf) {
      const r = a === p ? 12 : a.r !== undefined ? a.r * (a.isBoss ? 1.6 : 1) : 9;
      const yy = a.y + (a === p ? 22 : a.r !== undefined ? a.r * (a.isBoss ? 3.2 : 1.25) : 18);
      if (a.behavior === 'flutter' || a.behavior === 'straight') continue;
      ctx.moveTo(a.x + r, yy);
      ctx.ellipse(a.x, yy, r, r * 0.35, 0, 0, TAU);
    }
    ctx.fill();

    for (const a of buf) {
      if (a === p) this.drawPlayer(ctx, g, p);
      else if (a.def) this.drawEnemy(ctx, a);
      else this.drawBrazier(ctx, a);
    }

    // projectiles
    for (const pr of g.projectiles) this.drawProjectile(ctx, pr, T);

    // orbiting candles
    for (const w of g.weapons) {
      if (w.def.kind !== 'orbit' || !w.state.orbs || w.state.fade <= 0) continue;
      const s = w.state, evo = w.def.evolved;
      ctx.globalAlpha = s.fade;
      for (const o of s.orbs) {
        const fl = Math.sin(T * 20 + o.x) * 1.5;
        ctx.fillStyle = evo ? 'rgba(80,200,255,0.25)' : 'rgba(255,160,40,0.25)';
        ctx.beginPath(); ctx.arc(o.x, o.y, s.rr * 1.6, 0, TAU); ctx.fill();
        ctx.fillStyle = evo ? '#44ccff' : '#ff7b1c';
        ctx.beginPath(); ctx.ellipse(o.x, o.y - 2, s.rr * 0.8, s.rr + fl, 0, 0, TAU); ctx.fill();
        ctx.fillStyle = evo ? '#e0ffff' : '#fff3b0';
        ctx.beginPath(); ctx.ellipse(o.x, o.y, s.rr * 0.4, s.rr * 0.6, 0, 0, TAU); ctx.fill();
      }
      ctx.globalAlpha = 1;
    }

    // effects
    for (const fx of g.effects) this.drawEffect(ctx, fx, p);

    // enemy shots
    for (const s of g.enemyShots) {
      ctx.fillStyle = s.big ? 'rgba(255,40,80,0.35)' : 'rgba(255,60,90,0.3)';
      ctx.beginPath(); ctx.arc(s.x, s.y, s.r * 1.8, 0, TAU); ctx.fill();
      ctx.fillStyle = '#ff3355';
      ctx.beginPath(); ctx.arc(s.x, s.y, s.r, 0, TAU); ctx.fill();
      ctx.fillStyle = '#ffd0d8';
      ctx.fillRect(s.x - 2, s.y - 2, 4, 4);
    }

    // particles
    for (const pt of g.particles) {
      ctx.globalAlpha = Math.min(1, pt.life / pt.max * 1.5);
      ctx.fillStyle = pt.color;
      ctx.fillRect(pt.x - pt.size / 2, pt.y - pt.size / 2, pt.size, pt.size);
    }
    ctx.globalAlpha = 1;

    // damage numbers
    ctx.font = 'bold 13px ui-monospace, Menlo, Consolas, monospace';
    ctx.textAlign = 'center';
    ctx.lineWidth = 3;
    ctx.strokeStyle = '#000';
    for (const t of g.texts) {
      ctx.globalAlpha = Math.min(1, t.life / t.max * 2);
      ctx.strokeText(t.text, t.x, t.y);
      ctx.fillStyle = t.color;
      ctx.fillText(t.text, t.x, t.y);
    }
    ctx.globalAlpha = 1;

    // player health bar
    if (g.state === 'play' || g.state === 'levelup' || g.state === 'chest' || g.state === 'paused') {
      const bw = 40, bx = p.x - bw / 2, by = p.y + 28;
      ctx.fillStyle = '#000';
      ctx.fillRect(bx - 1, by - 1, bw + 2, 6);
      ctx.fillStyle = '#4a0a14';
      ctx.fillRect(bx, by, bw, 4);
      ctx.fillStyle = '#e0263c';
      ctx.fillRect(bx, by, bw * clamp(p.hp / p.maxHp, 0, 1), 4);
    }
  },

  drawPlayer(ctx, g, p) {
    const spr = SPR['hero_' + g.char.id];
    const fi = p.moving ? 1 + (Math.floor(p.anim * 8) % 2) : 0;
    const flip = p.faceX < 0;
    if (p.invuln > 0 && Math.floor(g.time * 16) % 2 === 0) ctx.globalAlpha = 0.4;
    const img = p.flash > 0 ? (flip ? spr.whiteFlip[fi] : spr.white[fi]) : (flip ? spr.flip[fi] : spr.frames[fi]);
    ctx.drawImage(img, Math.round(p.x - spr.w / 2), Math.round(p.y - spr.h / 2));
    ctx.globalAlpha = 1;
  },

  drawEnemy(ctx, e) {
    const spr = SPR[e.def.sprite];
    const fi = Math.floor(e.anim * spr.fps) % spr.frames.length;
    const flip = e.face < 0;
    const sc = e.scale;
    const dw = spr.w * sc, dh = spr.h * sc;
    const x = e.x - dw / 2, y = e.y - dh / 2 - (e.isBoss ? 20 : 0);
    if (e.def.alpha) ctx.globalAlpha = e.def.alpha;
    if (e.elite || (e.isBoss && e.bs && e.bs.mode === 'wind')) {
      const gold = goldOf(spr, fi, flip);
      ctx.globalAlpha = e.isBoss ? 0.9 : 0.85;
      const o = e.isBoss ? 4 : 3;
      ctx.drawImage(gold, x - o, y, dw, dh); ctx.drawImage(gold, x + o, y, dw, dh);
      ctx.drawImage(gold, x, y - o, dw, dh); ctx.drawImage(gold, x, y + o, dw, dh);
      ctx.globalAlpha = e.def.alpha || 1;
    }
    ctx.drawImage(flip ? spr.flip[fi] : spr.frames[fi], x, y, dw, dh);
    if (e.flash > 0) {
      // brief translucent white so dense crowds stay readable
      const base = ctx.globalAlpha;
      ctx.globalAlpha = base * Math.min(1, e.flash / 0.1) * (e.isBoss ? 0.5 : 0.75);
      ctx.drawImage(flip ? spr.whiteFlip[fi] : spr.white[fi], x, y, dw, dh);
      ctx.globalAlpha = base;
    }
    if (e.slowT > 0) {
      ctx.globalAlpha = 0.35;
      ctx.fillStyle = '#9a6aff';
      ctx.fillRect(x + dw * 0.2, y + dh * 0.8, dw * 0.6, 3);
    }
    ctx.globalAlpha = 1;
    if (e.elite && e.hp < e.maxHp) {
      const bw = dw * 0.7, bx = e.x - bw / 2, by = y - 6;
      ctx.fillStyle = '#000'; ctx.fillRect(bx - 1, by - 1, bw + 2, 5);
      ctx.fillStyle = '#ffd23f'; ctx.fillRect(bx, by, bw * clamp(e.hp / e.maxHp, 0, 1), 3);
    }
  },

  drawBrazier(ctx, b) {
    const spr = SPR.brazier;
    const fi = Math.floor(b.anim * spr.fps) % 2;
    ctx.globalAlpha = 0.18 + Math.sin(b.anim * 9) * 0.04;
    ctx.fillStyle = '#ff9a2a';
    ctx.beginPath(); ctx.arc(b.x, b.y - 14, 30, 0, TAU); ctx.fill();
    ctx.globalAlpha = 1;
    ctx.drawImage(spr.frames[fi], b.x - spr.w / 2, b.y - spr.h / 2);
  },

  drawProjectile(ctx, pr, T) {
    switch (pr.kind) {
      case 'bolt': {
        const evo = pr.evolved;
        ctx.fillStyle = evo ? 'rgba(255,50,100,0.3)' : 'rgba(150,80,255,0.3)';
        ctx.beginPath(); ctx.arc(pr.x, pr.y, pr.r * 1.9, 0, TAU); ctx.fill();
        ctx.fillStyle = evo ? '#ff3366' : '#9b4dff';
        ctx.beginPath(); ctx.arc(pr.x, pr.y, pr.r, 0, TAU); ctx.fill();
        ctx.fillStyle = '#fff';
        ctx.beginPath(); ctx.arc(pr.x, pr.y, pr.r * 0.45, 0, TAU); ctx.fill();
        break;
      }
      case 'dagger': {
        ctx.save();
        ctx.translate(pr.x, pr.y);
        ctx.rotate(pr.rot);
        const s = pr.r / 6;
        ctx.fillStyle = pr.evolved ? '#6fe3ff' : '#c8d0e0';
        ctx.fillRect(-4 * s, -2 * s, 16 * s, 4 * s);
        ctx.fillStyle = '#fff';
        ctx.fillRect(-2 * s, -1 * s, 14 * s, 2 * s);
        ctx.fillStyle = pr.evolved ? '#ff5ad0' : '#ffd23f';
        ctx.fillRect(-8 * s, -4 * s, 4 * s, 8 * s);
        ctx.fillStyle = '#5a3a20';
        ctx.fillRect(-14 * s, -2 * s, 6 * s, 4 * s);
        ctx.restore();
        break;
      }
      case 'axe': {
        const spr = pr.evolved ? SPR.cleaver_proj : SPR.axe_proj;
        const sc = pr.scale || 1;
        ctx.save();
        ctx.translate(pr.x, pr.y);
        ctx.rotate(pr.rot);
        ctx.drawImage(spr.frames[0], -spr.w * sc / 2, -spr.h * sc / 2, spr.w * sc, spr.h * sc);
        ctx.restore();
        break;
      }
      case 'flask': {
        const spr = pr.evolved ? SPR.font_proj : SPR.flask_proj;
        ctx.save();
        ctx.translate(pr.x, pr.y);
        ctx.rotate(pr.rot);
        ctx.drawImage(spr.frames[0], -spr.w / 2, -spr.h / 2);
        ctx.restore();
        break;
      }
    }
  },

  jag(ctx, x1, y1, x2, y2, seed, segs, amp) {
    ctx.moveTo(x1, y1);
    for (let i = 1; i < segs; i++) {
      const t = i / segs;
      const off = (hash2(i, Math.floor(seed), 3) - 0.5) * amp;
      const nx = -(y2 - y1), ny = x2 - x1, nl = Math.hypot(nx, ny) || 1;
      ctx.lineTo(lerp(x1, x2, t) + (nx / nl) * off, lerp(y1, y2, t) + (ny / nl) * off);
    }
    ctx.lineTo(x2, y2);
  },

  drawEffect(ctx, fx, p) {
    const k = fx.t / fx.life;
    switch (fx.kind) {
      case 'slash': {
        const cx = p.x + fx.ox, cy = p.y + fx.oy;
        const W = fx.W, H = fx.H;
        ctx.globalAlpha = 1 - k;
        ctx.fillStyle = fx.evolved ? '#ff4058' : '#e8eef8';
        ctx.beginPath();
        ctx.ellipse(cx, cy, W, H, 0, 0, TAU);
        ctx.ellipse(cx - fx.dir * W * 0.2, cy - H * 0.35, W * 0.85, H * 0.7, 0, TAU, 0, true);
        ctx.fill();
        ctx.globalAlpha = (1 - k) * 0.6;
        ctx.fillStyle = '#ffffff';
        ctx.beginPath();
        ctx.ellipse(cx + fx.dir * W * 0.1, cy + H * 0.25, W * 0.7, H * 0.3, 0, 0, TAU);
        ctx.fill();
        ctx.globalAlpha = 1;
        break;
      }
      case 'strike': {
        const a = 1 - k;
        ctx.globalAlpha = a;
        ctx.strokeStyle = fx.evolved ? '#c8f0ff' : '#aef4ff';
        ctx.lineWidth = 3;
        ctx.beginPath();
        this.jag(ctx, fx.x + 30, fx.y - 420, fx.x, fx.y, fx.seed, 9, 50);
        ctx.stroke();
        ctx.strokeStyle = '#ffffff';
        ctx.lineWidth = 1.5;
        ctx.stroke();
        ctx.fillStyle = 'rgba(160,240,255,0.5)';
        ctx.beginPath(); ctx.arc(fx.x, fx.y, fx.R * (0.6 + k * 0.6), 0, TAU); ctx.fill();
        ctx.globalAlpha = 1;
        break;
      }
      case 'arc': {
        ctx.globalAlpha = 1 - k;
        ctx.strokeStyle = '#d0f8ff';
        ctx.lineWidth = 2;
        ctx.beginPath();
        this.jag(ctx, fx.x, fx.y, fx.x2, fx.y2, fx.seed, 6, 22);
        ctx.stroke();
        ctx.globalAlpha = 1;
        break;
      }
    }
  },

  // ------------------------------------------------------------------ HUD
  text(ctx, s, x, y, size, color, align = 'left') {
    ctx.font = `bold ${size}px ui-monospace, Menlo, Consolas, monospace`;
    ctx.textAlign = align;
    ctx.textBaseline = 'middle';
    ctx.fillStyle = '#000';
    ctx.fillText(s, x + 2, y + 2);
    ctx.fillStyle = color;
    ctx.fillText(s, x, y);
  },

  drawHUD(ctx, g) {
    const W = this.cssW, H = this.cssH;
    const compact = W < 640;
    // XP bar
    ctx.fillStyle = '#0a0610';
    ctx.fillRect(0, 0, W, 18);
    const f = clamp(g.xp / g.xpNext, 0, 1);
    const grad = ctx.createLinearGradient(0, 0, 0, 18);
    grad.addColorStop(0, '#6fc8ff'); grad.addColorStop(1, '#2a5cd8');
    ctx.fillStyle = grad;
    ctx.fillRect(2, 2, (W - 4) * f, 14);
    ctx.fillStyle = '#3a1a2a';
    ctx.fillRect(0, 18, W, 2);
    this.text(ctx, 'LV ' + g.level, W - 8, 10, 13, '#ffffff', 'right');

    // timer
    const remaining = g.bossSpawned ? null : BOSS_TIME - g.time;
    this.text(ctx, fmtTime(g.time), W / 2, 44, compact ? 22 : 28, g.bossSpawned ? '#ff5060' : '#ffffff', 'center');
    if (remaining !== null && remaining < 60) this.text(ctx, 'Something stirs...', W / 2, 70, 13, '#ff8090', 'center');

    // kills & gold
    const rx = W - 52;
    this.text(ctx, '☠ ' + fmtNum(g.kills), rx, 36, 15, '#e8e2d0', 'right');
    this.text(ctx, '● ' + Math.floor(g.gold), rx, 56, 15, '#ffd23f', 'right');

    // weapon & relic slots
    const sz = compact ? 22 : 26, pad = 3, x0 = 8, y0 = 26;
    for (let i = 0; i < MAX_SLOTS; i++) {
      const w = g.weapons[i];
      this.slot(ctx, x0 + i * (sz + pad), y0, sz, w ? w.def.icon : null, w ? (w.def.evolved ? 'MAX' : w.level) : null, w && w.def.evolved);
    }
    for (let i = 0; i < MAX_SLOTS; i++) {
      const p = g.passives[i];
      this.slot(ctx, x0 + i * (sz + pad), y0 + sz + pad + 2, sz, p ? p.def.icon : null, p ? p.level : null, false);
    }

    // boss bar
    if (g.boss && !g.boss.dead) {
      const bw = Math.min(560, W * 0.8), bx = (W - bw) / 2, by = H - 44;
      ctx.fillStyle = '#000'; ctx.fillRect(bx - 3, by - 3, bw + 6, 20);
      ctx.fillStyle = '#3a0a14'; ctx.fillRect(bx, by, bw, 14);
      ctx.fillStyle = '#c0283c'; ctx.fillRect(bx, by, bw * clamp(g.boss.hp / g.boss.maxHp, 0, 1), 14);
      ctx.fillStyle = '#ff6070'; ctx.fillRect(bx, by, bw * clamp(g.boss.hp / g.boss.maxHp, 0, 1), 4);
      this.text(ctx, 'THE DUSK SOVEREIGN', W / 2, by - 14, 14, '#ffd23f', 'center');
    }

    // off-screen chest arrows
    const p = g.player;
    for (const k of g.pickups) {
      if (k.type !== 'chest') continue;
      const dx = (k.x - p.x) * this.zoom, dy = (k.y - p.y) * this.zoom;
      if (Math.abs(dx) < W / 2 - 10 && Math.abs(dy) < H / 2 - 10) continue;
      const a = Math.atan2(dy, dx);
      const m = 34;
      const t = Math.min((W / 2 - m) / Math.max(1e-4, Math.abs(Math.cos(a))), (H / 2 - m) / Math.max(1e-4, Math.abs(Math.sin(a))));
      const ax = W / 2 + Math.cos(a) * t, ay = H / 2 + Math.sin(a) * t;
      ctx.save();
      ctx.translate(ax, ay);
      ctx.rotate(a);
      ctx.fillStyle = '#ffd23f';
      ctx.beginPath(); ctx.moveTo(18, 0); ctx.lineTo(6, -8); ctx.lineTo(6, 8); ctx.fill();
      ctx.restore();
      const cs = SPR.chest;
      ctx.drawImage(cs.frames[0], ax - cs.w / 3, ay - cs.h / 3, cs.w / 1.5, cs.h / 1.5);
    }

    // touch joystick
    if (this.joy) {
      const j = this.joy;
      ctx.globalAlpha = 0.35;
      ctx.strokeStyle = '#fff'; ctx.lineWidth = 2;
      ctx.beginPath(); ctx.arc(j.ox, j.oy, 46, 0, TAU); ctx.stroke();
      ctx.fillStyle = '#fff';
      ctx.beginPath(); ctx.arc(j.ox + j.dx * 46, j.oy + j.dy * 46, 20, 0, TAU); ctx.fill();
      ctx.globalAlpha = 1;
    }
  },

  slot(ctx, x, y, sz, icon, lvl, gold) {
    ctx.fillStyle = 'rgba(10,4,12,0.75)';
    ctx.fillRect(x, y, sz, sz);
    ctx.strokeStyle = gold ? '#ffd23f' : '#4a2030';
    ctx.lineWidth = 1;
    ctx.strokeRect(x + 0.5, y + 0.5, sz - 1, sz - 1);
    if (!icon) return;
    ctx.drawImage(ICON[icon], x + 2, y + 2, sz - 4, sz - 4);
    if (lvl !== null) {
      ctx.font = 'bold 9px ui-monospace, Menlo, Consolas, monospace';
      ctx.textAlign = 'right';
      ctx.textBaseline = 'alphabetic';
      ctx.fillStyle = '#000';
      ctx.fillText(String(lvl), x + sz, y + sz + 1);
      ctx.fillStyle = gold ? '#ffd23f' : '#fff';
      ctx.fillText(String(lvl), x + sz - 1, y + sz);
    }
  },
};
