'use strict';
// Persistent progress in localStorage. Everything still works if storage is unavailable.

const Save = {
  key: 'crimson-vigil-save-v1',
  data: null,
  defaults() {
    return {
      gold: 0, shop: {}, unlocked: ['mara', 'corvin', 'ysolde'], lastChar: 'mara',
      best: { time: 0, kills: 0, level: 0 }, wins: 0, runs: 0, spent: 0,
      sound: true, music: true, dmgNums: true,
    };
  },
  load() {
    let d = null;
    try { d = JSON.parse(localStorage.getItem(this.key)); } catch (e) { d = null; }
    this.data = Object.assign(this.defaults(), d || {});
    this.data.best = Object.assign({ time: 0, kills: 0, level: 0 }, this.data.best);
  },
  save() {
    try { localStorage.setItem(this.key, JSON.stringify(this.data)); } catch (e) { /* storage unavailable */ }
  },
  reset() {
    this.data = this.defaults();
    this.save();
  },
};
