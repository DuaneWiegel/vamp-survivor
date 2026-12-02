'use strict';
// Small math / helper toolkit shared by every module.

const TAU = Math.PI * 2;
const clamp = (v, a, b) => (v < a ? a : v > b ? b : v);
const lerp = (a, b, t) => a + (b - a) * t;
const rand = (a, b) => (b === undefined ? Math.random() * a : a + Math.random() * (b - a));
const randInt = (a, b) => Math.floor(a + Math.random() * (b - a + 1));
const pick = (arr) => arr[Math.floor(Math.random() * arr.length)];
const chance = (p) => Math.random() < p;

function dist2(ax, ay, bx, by) {
  const dx = ax - bx, dy = ay - by;
  return dx * dx + dy * dy;
}

// Deterministic hash -> [0,1) used for procedural ground decoration.
function hash2(x, y, s) {
  let h = Math.imul(x | 0, 374761393) ^ Math.imul(y | 0, 668265263) ^ Math.imul((s | 0) + 1, 2246822519);
  h = Math.imul(h ^ (h >>> 13), 1274126177);
  h ^= h >>> 16;
  return (h >>> 0) / 4294967296;
}

function fmtTime(t) {
  t = Math.max(0, Math.floor(t));
  const m = Math.floor(t / 60), s = t % 60;
  return String(m).padStart(2, '0') + ':' + String(s).padStart(2, '0');
}

function fmtNum(n) {
  n = Math.round(n);
  if (n >= 1e6) return (n / 1e6).toFixed(1) + 'M';
  if (n >= 1e4) return (n / 1e3).toFixed(1) + 'k';
  return String(n);
}

// Weighted sampling without replacement.
function weightedSample(items, weights, n) {
  const it = items.slice(), w = weights.slice(), out = [];
  while (out.length < n && it.length) {
    let tot = 0;
    for (const x of w) tot += x;
    let r = Math.random() * tot, i = 0;
    for (; i < w.length - 1; i++) { r -= w[i]; if (r <= 0) break; }
    out.push(it[i]);
    it.splice(i, 1);
    w.splice(i, 1);
  }
  return out;
}

// Uniform grid for broad-phase collision queries.
class SpatialGrid {
  constructor(cell) {
    this.cell = cell;
    this.inv = 1 / cell;
    this.cells = new Map();
    this.used = [];
  }
  clear() {
    for (const a of this.used) a.length = 0;
    this.used.length = 0;
    if (this.cells.size > 6000) this.cells.clear();
  }
  key(cx, cy) { return (cx + 50000) * 100000 + (cy + 50000); }
  insert(e) {
    const k = this.key(Math.floor(e.x * this.inv), Math.floor(e.y * this.inv));
    let a = this.cells.get(k);
    if (!a) { a = []; this.cells.set(k, a); }
    if (a.length === 0) this.used.push(a);
    a.push(e);
  }
  query(x, y, r, out) {
    out.length = 0;
    const x0 = Math.floor((x - r) * this.inv), x1 = Math.floor((x + r) * this.inv);
    const y0 = Math.floor((y - r) * this.inv), y1 = Math.floor((y + r) * this.inv);
    for (let cx = x0; cx <= x1; cx++) {
      for (let cy = y0; cy <= y1; cy++) {
        const a = this.cells.get(this.key(cx, cy));
        if (a) for (let i = 0; i < a.length; i++) out.push(a[i]);
      }
    }
    return out;
  }
}

// Remove items flagged dead, preserving order, without allocating.
function compact(arr) {
  let j = 0;
  for (let i = 0; i < arr.length; i++) {
    const v = arr[i];
    if (!v.dead) arr[j++] = v;
  }
  arr.length = j;
}
