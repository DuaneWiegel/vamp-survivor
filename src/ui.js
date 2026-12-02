'use strict';
// DOM menus: title, hunter select, armory, options, level-up, chests, pause and results.

const UI = {
  game: null, current: null, optionsFrom: 's-title', selected: null,
  confirmCb: null, confirmFrom: null, guardUntil: 0, bannerTimer: null,

  $(id) { return document.getElementById(id); },

  init(game) {
    this.game = game;
    this.selected = Save.data.lastChar;
    this.$('ui').addEventListener('click', (e) => {
      const b = e.target.closest('[data-act]');
      if (b && !b.disabled) { Sound.init(); this.act(b.dataset.act, b); }
    });
    this.$('pause-btn').addEventListener('click', () => this.pause());
    const bindToggle = (id, key, after) => {
      const el = this.$(id);
      el.checked = !!Save.data[key];
      el.addEventListener('change', () => { Save.data[key] = el.checked; Save.save(); if (after) after(); });
    };
    bindToggle('opt-sound', 'sound', () => Sound.applySettings());
    bindToggle('opt-music', 'music', () => Sound.applySettings());
    bindToggle('opt-dmg', 'dmgNums');

    game.on('levelup', (o) => this.showLevelUp(o));
    game.on('chest', (d) => this.showChest(d));
    game.on('end', (r) => this.showEnd(r));
    game.on('banner', (b) => this.banner(b.text, b.big));
    this.showTitle();
  },

  show(id) {
    for (const s of document.querySelectorAll('.screen')) s.classList.toggle('show', s.id === id);
    this.current = id || null;
    if (id) this.$('banner').classList.remove('show');
    const g = this.game;
    this.$('pause-btn').classList.toggle('show', !id && g.state === 'play');
    if (id && id !== 's-levelup') {
      const prim = this.$(id).querySelector('[data-primary]');
      if (prim && window.matchMedia('(hover: hover)').matches) prim.focus({ preventScroll: true });
    }
  },

  act(a, el) {
    const g = this.game;
    switch (a) {
      case 'play': this.showSelect(); break;
      case 'shop': this.showShop(); break;
      case 'options': this.optionsFrom = 's-title'; this.show('s-options'); break;
      case 'pause-options': this.optionsFrom = 's-pause'; this.show('s-options'); break;
      case 'back': this.back(); break;
      case 'start': this.startOrUnlock(); break;
      case 'refund':
        this.confirm('Refund every armory upgrade?', () => {
          Save.data.gold += Save.data.spent;
          Save.data.spent = 0;
          Save.data.shop = {};
          Save.save();
          this.showShop();
        }, 's-shop');
        break;
      case 'reset':
        this.confirm('Erase all progress and gold?', () => {
          Save.reset();
          this.selected = Save.data.lastChar;
          this.$('opt-sound').checked = Save.data.sound;
          this.$('opt-music').checked = Save.data.music;
          this.$('opt-dmg').checked = Save.data.dmgNums;
          Sound.applySettings();
          this.showTitle();
        }, 's-options');
        break;
      case 'confirm-yes': { const cb = this.confirmCb; this.confirmCb = null; if (cb) cb(); break; }
      case 'confirm-no': this.show(this.confirmFrom); break;
      case 'reroll': g.reroll(); break;
      case 'skip': g.skip(); if (g.state === 'play') this.show(null); break;
      case 'chest-ok': g.closeChest(); if (g.state === 'play') this.show(null); break;
      case 'resume': this.resume(); break;
      case 'quit': this.confirm('Abandon this run? You keep the gold you found.', () => { g.state = 'play'; g.finish(false); }, 's-pause'); break;
      case 'menu': g.quit(); Sound.stopMusic(); this.showTitle(); break;
      case 'again': this.startRun(g.char.id); break;
    }
  },

  back() {
    if (this.current === 's-options') { this.show(this.optionsFrom); if (this.optionsFrom === 's-pause') this.fillPause(); }
    else this.showTitle();
  },

  confirm(text, cb, from) {
    this.confirmCb = cb;
    this.confirmFrom = from;
    this.$('confirm-text').textContent = text;
    this.show('s-confirm');
  },

  key(e) {
    const k = e.key;
    const g = this.game;
    if (this.current === 's-levelup') {
      if (/^[1-4]$/.test(k)) {
        const b = this.$('level-opts').children[Number(k) - 1];
        if (b) b.click();
        return true;
      }
      if (k === 'r' || k === 'R') { g.reroll(); return true; }
      return false;
    }
    if (k === 'Escape' || k === 'p' || k === 'P') {
      if (!this.current && g.state === 'play') { this.pause(); return true; }
      if (this.current === 's-pause') { this.resume(); return true; }
      if (k !== 'Escape') return false;
      if (this.current === 's-select' || this.current === 's-shop' || this.current === 's-options') { this.back(); return true; }
      if (this.current === 's-confirm') { this.show(this.confirmFrom); return true; }
    }
    if (k === 'Enter' && this.current) {
      const active = document.activeElement;
      if (active && active.tagName === 'BUTTON' && active.offsetParent !== null) return false; // native click
      const prim = this.$(this.current).querySelector('[data-primary]');
      if (prim && !prim.disabled) { prim.click(); return true; }
    }
    return false;
  },

  // ------------------------------------------------------------------ title
  showTitle() {
    this.$('title-gold').textContent = '● ' + Math.floor(Save.data.gold) + ' gold';
    const b = Save.data.best;
    this.$('title-best').textContent = Save.data.runs
      ? `Best: ${fmtTime(b.time)} · ${b.kills} kills · level ${b.level}${Save.data.wins ? ' · dawns seen: ' + Save.data.wins : ''}`
      : '';
    this.show('s-title');
  },

  // ------------------------------------------------------------------ hunter select
  showSelect() {
    const grid = this.$('char-grid');
    grid.innerHTML = '';
    if (!CHAR_BY_ID[this.selected]) this.selected = 'mara';
    for (const ch of CHARACTERS) {
      const owned = Save.data.unlocked.includes(ch.id);
      const w = WEAPONS[ch.weapon];
      const b = document.createElement('button');
      b.className = 'char' + (owned ? '' : ' locked') + (this.selected === ch.id ? ' sel' : '');
      b.innerHTML = `
        <img class="portrait" src="${heroPortrait(ch.id, 4)}" alt="">
        <div>
          <div class="nm">${ch.name}</div>
          <div class="tt">${ch.title}</div>
          <div class="wp"><img src="${ICON_URL[w.icon]}" alt="">${w.name}</div>
          <div class="pk">${ch.perk}</div>
          ${owned ? '' : `<div class="cost">Locked · ● ${ch.cost}</div>`}
        </div>`;
      b.addEventListener('click', () => {
        Sound.play('click');
        if (this.selected === ch.id && owned) { this.startRun(ch.id); return; }
        this.selected = ch.id;
        this.showSelect();
      });
      b.addEventListener('dblclick', () => { if (owned) this.startRun(ch.id); });
      grid.appendChild(b);
    }
    this.$('sel-gold').textContent = '● ' + Math.floor(Save.data.gold);
    const sel = CHAR_BY_ID[this.selected];
    const owned = Save.data.unlocked.includes(sel.id);
    const btn = this.$('start-btn');
    btn.textContent = owned ? `Start as ${sel.name}` : `Unlock for ● ${sel.cost}`;
    btn.disabled = !owned && Save.data.gold < sel.cost;
    this.show('s-select');
  },

  startOrUnlock() {
    const ch = CHAR_BY_ID[this.selected];
    if (Save.data.unlocked.includes(ch.id)) { this.startRun(ch.id); return; }
    if (Save.data.gold < ch.cost) return;
    Save.data.gold -= ch.cost;
    Save.data.unlocked.push(ch.id);
    Save.save();
    Sound.play('chest');
    this.showSelect();
  },

  startRun(id) {
    Sound.init();
    Sound.startMusic();
    this.game.newRun(id);
    this.show(null);
    this.banner('Survive until dawn', false);
  },

  // ------------------------------------------------------------------ armory
  showShop() {
    const grid = this.$('shop-grid');
    grid.innerHTML = '';
    for (const it of SHOP) {
      const rank = Save.data.shop[it.id] || 0;
      const maxed = rank >= it.max;
      const price = shopPrice(it, rank);
      const afford = Save.data.gold >= price;
      const b = document.createElement('button');
      b.className = 'shop-item' + (maxed ? ' maxed' : '');
      b.disabled = maxed || !afford;
      let pips = '';
      for (let i = 0; i < it.max; i++) pips += `<span class="pip${i < rank ? ' on' : ''}"></span>`;
      b.innerHTML = `
        <img src="${ICON_URL[it.icon]}" alt="">
        <div>
          <div class="nm">${it.name}</div>
          <div class="ds">${it.desc}</div>
          <div class="pips">${pips}</div>
        </div>
        <div class="cost${afford || maxed ? '' : ' no'}">${maxed ? 'MAX' : '● ' + price}</div>`;
      b.addEventListener('click', () => {
        const r = Save.data.shop[it.id] || 0;
        const p = shopPrice(it, r);
        if (r >= it.max || Save.data.gold < p) return;
        Save.data.gold -= p;
        Save.data.spent += p;
        Save.data.shop[it.id] = r + 1;
        Save.save();
        Sound.play('coin');
        this.showShop();
      });
      grid.appendChild(b);
    }
    this.$('shop-gold').textContent = '● ' + Math.floor(Save.data.gold);
    this.show('s-shop');
  },

  // ------------------------------------------------------------------ in-run modals
  optionHTML(o, i) {
    let tag = '';
    if (o.kind === 'weapon' || o.kind === 'passive') {
      tag = o.isNew ? '<span class="tag">NEW</span>' : `<span class="tag lv">LV ${o.level}</span>`;
    }
    return `${i !== null ? `<span class="key">${i + 1}</span>` : ''}
      <img src="${ICON_URL[o.icon]}" alt="">
      <div>
        <div class="nm">${o.name}${tag}</div>
        <div class="ds">${o.desc}</div>
        ${o.hint ? `<div class="hint">${o.hint}</div>` : ''}
      </div>`;
  },

  showLevelUp(opts) {
    const box = this.$('level-opts');
    box.innerHTML = '';
    this.guardUntil = performance.now() + 300;
    opts.forEach((o, i) => {
      const b = document.createElement('button');
      b.className = 'opt';
      b.innerHTML = this.optionHTML(o, i);
      b.addEventListener('click', () => {
        if (performance.now() < this.guardUntil || this.game.state !== 'levelup') return;
        Sound.play('select');
        this.game.applyOption(o);
        if (this.game.state === 'play') this.show(null);
      });
      box.appendChild(b);
    });
    const g = this.game;
    const rr = this.$('reroll-btn'), sk = this.$('skip-btn');
    rr.textContent = `Reroll (${g.rerolls})`;
    rr.disabled = g.rerolls <= 0;
    sk.textContent = `Skip (${g.skips})`;
    sk.disabled = g.skips <= 0;
    this.show('s-levelup');
  },

  showChest(d) {
    const box = this.$('chest-items');
    box.innerHTML = '';
    const evo = d.rewards.find((r) => r.kind === 'evolve');
    this.$('chest-title').textContent = evo ? 'Evolution!' : 'Treasure!';
    if (!d.rewards.length) box.innerHTML = '<p class="center muted">The chest holds only gold.</p>';
    for (const r of d.rewards) {
      const el = document.createElement('div');
      el.className = 'opt static' + (r.kind === 'evolve' ? ' evo' : '');
      const o = r.kind === 'evolve'
        ? { name: r.name, icon: r.icon, desc: r.desc, hint: r.from + ' has evolved', kind: 'evolve' }
        : r;
      el.innerHTML = this.optionHTML(o, null);
      box.appendChild(el);
    }
    this.$('chest-gold').textContent = '+ ' + d.gold + ' gold';
    this.show('s-chest');
  },

  pause() {
    const g = this.game;
    if (g.state !== 'play') return;
    g.state = 'paused';
    this.fillPause();
    this.show('s-pause');
  },

  resume() {
    const g = this.game;
    if (g.state !== 'paused') return;
    g.state = 'play';
    this.show(null);
  },

  fillPause() {
    const g = this.game;
    const build = this.$('pause-build');
    let h = '';
    for (const w of g.weapons) h += `<div class="build-row"><img src="${ICON_URL[w.def.icon]}" alt="">${w.def.name}<span class="lv">${w.def.evolved ? 'EVOLVED' : 'LV ' + w.level + '/' + maxLevel(w.def)}</span></div>`;
    for (const p of g.passives) h += `<div class="build-row"><img src="${ICON_URL[p.def.icon]}" alt="">${p.def.name}<span class="lv">LV ${p.level}/${p.def.max}</span></div>`;
    build.innerHTML = h;

    const s = g.stats;
    const pct = (v) => (v >= 1 ? '+' : '') + Math.round((v - 1) * 100) + '%';
    const rows = [
      ['Health', `${Math.ceil(g.player.hp)} / ${g.player.maxHp}`], ['Recovery', s.recovery.toFixed(1) + '/s'],
      ['Armor', s.armor], ['Move speed', pct(s.moveSpeed)], ['Might', pct(s.might)], ['Area', pct(s.area)],
      ['Speed', pct(s.speed)], ['Duration', pct(s.duration)], ['Amount', '+' + s.amount],
      ['Cooldown', pct(s.cooldown)], ['Luck', pct(s.luck)], ['Growth', pct(s.growth)], ['Magnet', pct(s.magnet)],
      ['Revivals', g.player.revivals],
    ];
    this.$('pause-stats').innerHTML = rows.map(([a, b]) => `<span>${a}</span><span>${b}</span>`).join('');

    let e = '';
    for (const id of BASE_WEAPONS) {
      const def = WEAPONS[id];
      if (!def.evolve) continue;
      const into = WEAPONS[def.evolve.into], pas = PASSIVES[def.evolve.passive];
      const w = g.ownedWeapon(id);
      const ready = w && w.level >= maxLevel(def) && g.ownedPassive(pas.id);
      const done = g.ownedWeapon(into.id);
      e += `<div class="evo-row${ready || done ? ' ready' : ''}"><img src="${ICON_URL[def.icon]}" alt="">+<img src="${ICON_URL[pas.icon]}" alt=""><span class="arrow">→</span><img src="${ICON_URL[into.icon]}" alt="">${into.name}${done ? ' ✓' : ''}</div>`;
    }
    this.$('pause-evos').innerHTML = e + '<p class="muted small">Max a weapon, own its relic, then open a chest.</p>';
  },

  showEnd(r) {
    Sound.stopMusic();
    this.$('end-title').textContent = r.victory ? 'Dawn breaks. You survived.' : 'The night claims you';
    this.$('end-title').style.color = r.victory ? '#ffd23f' : '#c0283c';
    this.$('end-sub').textContent = `${r.char.name} ${r.char.title}` + (!r.victory && r.slainBy && r.time > 0 && this.game.player.hp <= 0 ? ` · slain by ${/^The /.test(r.slainBy) ? '' : /^[AEIOU]/.test(r.slainBy) ? 'an ' : 'a '}${r.slainBy}` : '');
    const stat = (v, l) => `<div class="end-stat"><b>${v}</b><span>${l}</span></div>`;
    this.$('end-stats').innerHTML =
      stat(fmtTime(r.time), 'Survived') + stat(r.level, 'Level') + stat(fmtNum(r.kills), 'Kills') +
      stat('<span class="gold-text">● ' + r.gold + '</span>', r.bonus ? 'Gold (+' + r.bonus + ' dawn bonus)' : 'Gold earned');
    let t = '<tr><th>Weapon</th><th class="n">Lv</th><th class="n">Damage</th><th class="n">DPS</th><th class="n">Kills</th></tr>';
    for (const w of r.weapons) {
      t += `<tr><td><img src="${ICON_URL[w.icon]}" alt="">${w.name}</td><td class="n">${w.evolved ? '★' : w.level}</td><td class="n">${fmtNum(w.dmg)}</td><td class="n">${fmtNum(w.dps)}</td><td class="n">${fmtNum(w.kills)}</td></tr>`;
    }
    this.$('end-table').innerHTML = t;
    this.show('s-end');
  },

  banner(text, big) {
    const el = this.$('banner');
    el.textContent = text;
    el.classList.toggle('big', !!big);
    el.classList.add('show');
    clearTimeout(this.bannerTimer);
    this.bannerTimer = setTimeout(() => el.classList.remove('show'), big ? 3200 : 2200);
  },
};
