'use strict';
// Synthesised sound effects and a small procedural music loop (WebAudio, no files).

const Sound = {
  ctx: null, master: null, sfx: null, mus: null, noise: null,
  last: {}, musicTimer: null, step: 0, nextTime: 0,

  init() {
    if (this.ctx) { if (this.ctx.state === 'suspended') this.ctx.resume(); return; }
    const AC = window.AudioContext || window.webkitAudioContext;
    if (!AC) return;
    this.ctx = new AC();
    this.master = this.ctx.createGain();
    this.master.gain.value = 0.9;
    this.master.connect(this.ctx.destination);
    this.sfx = this.ctx.createGain();
    this.sfx.connect(this.master);
    this.mus = this.ctx.createGain();
    this.mus.connect(this.master);
    const len = this.ctx.sampleRate * 0.5;
    this.noise = this.ctx.createBuffer(1, len, this.ctx.sampleRate);
    const d = this.noise.getChannelData(0);
    for (let i = 0; i < len; i++) d[i] = Math.random() * 2 - 1;
    this.applySettings();
  },

  applySettings() {
    if (!this.ctx) return;
    this.sfx.gain.value = Save.data.sound ? 0.5 : 0;
    this.mus.gain.value = Save.data.music ? 0.22 : 0;
  },

  tone(type, f0, f1, dur, vol, when = 0, dest) {
    const c = this.ctx, t = c.currentTime + when;
    const o = c.createOscillator(), g = c.createGain();
    o.type = type;
    o.frequency.setValueAtTime(f0, t);
    if (f1 !== f0) o.frequency.exponentialRampToValueAtTime(Math.max(20, f1), t + dur);
    g.gain.setValueAtTime(0.0001, t);
    g.gain.exponentialRampToValueAtTime(vol, t + 0.008);
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    o.connect(g); g.connect(dest || this.sfx);
    o.start(t); o.stop(t + dur + 0.02);
  },

  burst(dur, vol, freq, when = 0) {
    const c = this.ctx, t = c.currentTime + when;
    const s = c.createBufferSource(); s.buffer = this.noise;
    const f = c.createBiquadFilter(); f.type = 'lowpass'; f.frequency.value = freq;
    const g = c.createGain();
    g.gain.setValueAtTime(vol, t);
    g.gain.exponentialRampToValueAtTime(0.0001, t + dur);
    s.connect(f); f.connect(g); g.connect(this.sfx);
    s.start(t); s.stop(t + dur + 0.02);
  },

  play(name) {
    if (!this.ctx || !Save.data.sound) return;
    const now = performance.now();
    const gap = { hit: 45, gem: 35, bolt: 70, slash: 80, dagger: 60, zap: 90, throw: 90, hurt: 120, axe: 90 }[name] || 0;
    if (gap && this.last[name] && now - this.last[name] < gap) return;
    this.last[name] = now;
    switch (name) {
      case 'hit': this.tone('square', 260, 90, 0.05, 0.04); break;
      case 'gem': this.tone('sine', 900 + Math.random() * 300, 1500, 0.06, 0.05); break;
      case 'bolt': this.tone('triangle', 700, 300, 0.08, 0.05); break;
      case 'slash': this.burst(0.09, 0.12, 2600); break;
      case 'dagger': this.tone('square', 1200, 700, 0.04, 0.025); break;
      case 'axe': this.tone('sawtooth', 220, 140, 0.1, 0.04); break;
      case 'zap': this.burst(0.16, 0.2, 5000); this.tone('square', 1400, 200, 0.12, 0.05); break;
      case 'throw': this.tone('sine', 500, 900, 0.08, 0.05); break;
      case 'hurt': this.tone('sawtooth', 220, 70, 0.16, 0.09); break;
      case 'levelup': [523, 659, 784, 1047].forEach((f, i) => this.tone('triangle', f, f, 0.18, 0.09, i * 0.07)); break;
      case 'select': this.tone('triangle', 660, 990, 0.09, 0.08); break;
      case 'chest': [392, 523, 659, 784, 1047, 1319].forEach((f, i) => this.tone('triangle', f, f, 0.22, 0.08, i * 0.09)); break;
      case 'heal': this.tone('sine', 520, 880, 0.18, 0.08); break;
      case 'coin': this.tone('square', 1320, 1320, 0.05, 0.035); this.tone('square', 1760, 1760, 0.08, 0.035, 0.05); break;
      case 'boom': this.burst(0.6, 0.5, 900); this.tone('sine', 120, 40, 0.5, 0.2); break;
      case 'death': [392, 330, 262, 196].forEach((f, i) => this.tone('sawtooth', f, f * 0.98, 0.3, 0.07, i * 0.18)); break;
      case 'boss': this.tone('sawtooth', 80, 60, 1.4, 0.15); this.tone('sawtooth', 120, 90, 1.4, 0.1); break;
      case 'win': [523, 659, 784, 1047, 784, 1047, 1319].forEach((f, i) => this.tone('triangle', f, f, 0.3, 0.09, i * 0.13)); break;
      case 'evolve': [262, 330, 392, 523, 659, 784, 1047].forEach((f, i) => this.tone('square', f, f, 0.15, 0.05, i * 0.06)); break;
      case 'click': this.tone('square', 880, 880, 0.03, 0.03); break;
    }
  },

  // ----- music: a dark minor arpeggio over a slow bass line
  startMusic() {
    if (!this.ctx || this.musicTimer) return;
    this.step = 0;
    this.nextTime = this.ctx.currentTime + 0.1;
    this.musicTimer = setInterval(() => this.schedule(), 50);
  },
  stopMusic() {
    clearInterval(this.musicTimer);
    this.musicTimer = null;
  },
  schedule() {
    const c = this.ctx;
    const spb = 60 / 112 / 4; // sixteenth notes at 112 bpm
    const prog = [[50, 53, 57, 62], [46, 50, 53, 58], [48, 52, 55, 60], [45, 49, 52, 57]];
    const mtof = (m) => 440 * Math.pow(2, (m - 69) / 12);
    while (this.nextTime < c.currentTime + 0.2) {
      const bar = Math.floor(this.step / 16) % prog.length;
      const s = this.step % 16;
      const chord = prog[bar];
      const when = this.nextTime - c.currentTime;
      const arp = [0, 1, 2, 3, 2, 1, 2, 3];
      if (s % 2 === 0) this.tone('triangle', mtof(chord[arp[(s / 2) % 8]] + 12), mtof(chord[arp[(s / 2) % 8]] + 12), spb * 1.8, 0.05, when, this.mus);
      if (s === 0 || s === 8) this.tone('sawtooth', mtof(chord[0] - 12), mtof(chord[0] - 12), spb * 7, 0.06, when, this.mus);
      if (s === 4 || s === 12) this.tone('sine', 70, 40, 0.12, 0.08, when, this.mus);
      this.nextTime += spb;
      this.step++;
    }
  },
};
