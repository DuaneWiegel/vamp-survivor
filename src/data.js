'use strict';
// Game content: heroes, weapons, relics, monsters, waves and the armory.

const CHARACTERS = [
  {
    id: 'mara', name: 'Mara', title: 'the Hexblade', weapon: 'hexbolt', cost: 0,
    bonus: { might: 0.1 }, perk: '+10% damage',
    pal: { H: '#3a2350', S: '#f1c9a5', E: '#1a0f1a', C: '#6a2c91', D: '#3f1a5c', W: '#e0b84a', B: '#2b1b24' },
  },
  {
    id: 'corvin', name: 'Corvin', title: 'the Gravedigger', weapon: 'scythe', cost: 0,
    bonus: { maxHp: 0.2, armor: 1 }, perk: '+20% max health, +1 armor',
    pal: { H: '#3c3c3c', S: '#d9b394', E: '#111111', C: '#3d4a3a', D: '#262f25', W: '#a0a0a0', B: '#1e1a16' },
  },
  {
    id: 'ysolde', name: 'Ysolde', title: 'the Lamplighter', weapon: 'candles', cost: 0,
    bonus: { area: 0.1, duration: 0.1 }, perk: '+10% area, +10% duration',
    pal: { H: '#c98a2e', S: '#f4d2b4', E: '#2a1a10', C: '#a4402a', D: '#6e2618', W: '#ffd23f', B: '#3a2016' },
  },
  {
    id: 'wren', name: 'Sister Wren', title: 'of the Thorn', weapon: 'thorns', cost: 350,
    bonus: { recovery: 0.4, maxHp: 0.1 }, perk: '+0.4 HP/s recovery, +10% max health',
    pal: { H: '#e8e4dc', S: '#e9c3a0', E: '#1a2a1a', C: '#2f5a34', D: '#1d3a21', W: '#e8e4dc', B: '#2a2018' },
  },
  {
    id: 'tobiah', name: 'Tobiah', title: 'the Knife Juggler', weapon: 'daggers', cost: 500,
    bonus: { moveSpeed: 0.15, speed: 0.1 }, perk: '+15% move speed, +10% projectile speed',
    pal: { H: '#8a2a2a', S: '#c99a78', E: '#111111', C: '#2a4a7a', D: '#1a2e4e', W: '#d0d8e8', B: '#1a1a22' },
  },
  {
    id: 'brann', name: 'Brann', title: 'the Woodsman', weapon: 'axe', cost: 700,
    bonus: { maxHp: 0.3, might: 0.05 }, perk: '+30% max health, +5% damage',
    pal: { H: '#6a3a1a', S: '#d8a880', E: '#111111', C: '#7a2a22', D: '#4a1a14', W: '#c8a060', B: '#2a1a10' },
  },
  {
    id: 'odile', name: 'Odile', title: 'the Stormcaller', weapon: 'bell', cost: 900,
    bonus: { cooldown: -0.08, luck: 0.1 }, perk: '-8% cooldown, +10% luck',
    pal: { H: '#1e2a4a', S: '#e8d0c0', E: '#40e0ff', C: '#3a5a9a', D: '#22365e', W: '#8fd4ff', B: '#151a2a' },
  },
  {
    id: 'fen', name: 'Fen', title: 'the Alchemist', weapon: 'flask', cost: 900,
    bonus: { duration: 0.2, growth: 0.05 }, perk: '+20% duration, +5% experience',
    pal: { H: '#2e5a52', S: '#e0b896', E: '#111111', C: '#4a3a6a', D: '#2e2446', W: '#7fe0c0', B: '#201a24' },
  },
];
const CHAR_BY_ID = Object.fromEntries(CHARACTERS.map((c) => [c.id, c]));

// Weapon base stats. area/speed/duration are multipliers (1 = 100%).
const WEAPONS = {
  hexbolt: {
    name: 'Hex Bolt', kind: 'bolt', unit: 'hex', desc: 'Fires a hex at the nearest enemy.',
    base: { damage: 10, cooldown: 1.1, amount: 1, area: 1, speed: 1, duration: 1, pierce: 1, knockback: 1 },
    levels: [{ amount: 1 }, { cooldown: -0.2 }, { amount: 1 }, { damage: 10 }, { amount: 1 }, { pierce: 1 }, { damage: 10 }],
    evolve: { passive: 'grimoire', into: 'hexstorm' },
  },
  hexstorm: {
    name: 'Hex Storm', kind: 'bolt', evolved: true, desc: 'Ceaseless homing hexes that tear through crowds.',
    base: { damage: 28, cooldown: 0.4, amount: 4, area: 1.3, speed: 1.25, duration: 1, pierce: 3, knockback: 1, homing: 1 },
  },
  scythe: {
    name: 'Grave Scythe', kind: 'slash', unit: 'swing', desc: 'Reaps the ground in front of you.',
    base: { damage: 14, cooldown: 1.3, amount: 1, area: 1, speed: 1, duration: 1, pierce: 999, knockback: 1.3 },
    levels: [{ amount: 1, text: 'Also reaps behind you.' }, { damage: 5 }, { damage: 5, area: 0.1 }, { damage: 5 }, { damage: 5, area: 0.1 }, { damage: 5 }, { damage: 5 }],
    evolve: { passive: 'chalice', into: 'reaper' },
  },
  reaper: {
    name: "Reaper's Crescent", kind: 'slash', evolved: true, desc: 'Vast crescents that drain life from the fallen.',
    base: { damage: 42, cooldown: 1.0, amount: 2, area: 1.5, speed: 1, duration: 1, pierce: 999, knockback: 1.5, lifesteal: 1 },
  },
  daggers: {
    name: 'Silver Daggers', kind: 'dagger', unit: 'dagger', desc: 'Hurls daggers in the direction you move.',
    base: { damage: 10, cooldown: 0.75, amount: 1, area: 1, speed: 1, duration: 1, pierce: 1, knockback: 0.6 },
    levels: [{ amount: 1 }, { amount: 1, damage: 3 }, { amount: 1 }, { pierce: 1 }, { amount: 1 }, { amount: 1, damage: 3 }, { pierce: 1 }],
    evolve: { passive: 'boots', into: 'quicksilver' },
  },
  quicksilver: {
    name: 'Quicksilver Fan', kind: 'dagger', evolved: true, desc: 'An unending fan of piercing blades.',
    base: { damage: 15, cooldown: 0.32, amount: 6, area: 1.2, speed: 1.3, duration: 1, pierce: 3, knockback: 0.6 },
  },
  candles: {
    name: 'Warding Candles', kind: 'orbit', unit: 'candle', desc: 'Holy flames circle around you.',
    base: { damage: 10, cooldown: 3, amount: 1, area: 1, speed: 1, duration: 1, pierce: 999, knockback: 1 },
    levels: [{ amount: 1 }, { speed: 0.3, area: 0.25 }, { duration: 0.5, damage: 10 }, { amount: 1 }, { speed: 0.3, area: 0.25 }, { duration: 0.5, damage: 10 }, { amount: 1 }],
    evolve: { passive: 'hourglass', into: 'vigil' },
  },
  vigil: {
    name: 'Eternal Vigil', kind: 'orbit', evolved: true, desc: 'Blue flames that never go out.',
    base: { damage: 22, cooldown: 1, amount: 5, area: 1.5, speed: 1.6, duration: 1, pierce: 999, knockback: 1.2, eternal: 1 },
  },
  thorns: {
    name: 'Thorn Aura', kind: 'aura', desc: 'A ring of briars wounds anything nearby.',
    base: { damage: 7, cooldown: 0.9, amount: 0, area: 1.15, speed: 1, duration: 1, pierce: 999, knockback: 0.6 },
    levels: [{ area: 0.4, damage: 2 }, { cooldown: -0.1, damage: 1 }, { area: 0.2, damage: 1 }, { cooldown: -0.1, damage: 2 }, { area: 0.2, damage: 1 }, { cooldown: -0.1, damage: 1 }, { area: 0.2, damage: 1 }],
    evolve: { passive: 'ironheart', into: 'bramble' },
  },
  bramble: {
    name: 'Bramble Sanctum', kind: 'aura', evolved: true, desc: 'A great thicket that slows foes and mends you.',
    base: { damage: 14, cooldown: 0.5, amount: 0, area: 2.6, speed: 1, duration: 1, pierce: 999, knockback: 0.4, slow: 1, heal: 1 },
  },
  axe: {
    name: 'Bone Axe', kind: 'axe', unit: 'axe', desc: 'A heavy axe thrown in a high arc. Pierces.',
    base: { damage: 20, cooldown: 2.6, amount: 1, area: 1, speed: 1, duration: 1, pierce: 3, knockback: 1 },
    levels: [{ amount: 1 }, { damage: 20 }, { pierce: 2 }, { amount: 1 }, { damage: 20 }, { pierce: 2 }, { damage: 20 }],
    evolve: { passive: 'ring', into: 'cleaver' },
  },
  cleaver: {
    name: 'Ancient Cleaver', kind: 'axe', evolved: true, desc: 'Colossal golden blades that pierce everything.',
    base: { damage: 55, cooldown: 1.6, amount: 4, area: 1.6, speed: 1.1, duration: 1, pierce: 999, knockback: 1.2 },
  },
  bell: {
    name: 'Storm Bell', kind: 'lightning', unit: 'strike', desc: 'Calls lightning down on random enemies.',
    base: { damage: 15, cooldown: 3.4, amount: 2, area: 1, speed: 1, duration: 1, pierce: 999, knockback: 0.3 },
    levels: [{ amount: 1 }, { area: 0.4, damage: 10 }, { amount: 1 }, { area: 0.4, damage: 15 }, { amount: 1 }, { area: 0.4, damage: 15 }, { amount: 1 }],
    evolve: { passive: 'coin', into: 'choir' },
  },
  choir: {
    name: 'Thunder Choir', kind: 'lightning', evolved: true, desc: 'Chain lightning leaps from foe to foe.',
    base: { damage: 42, cooldown: 2.2, amount: 6, area: 1.8, speed: 1, duration: 1, pierce: 999, knockback: 0.3, chain: 3 },
  },
  flask: {
    name: 'Moonwell Flask', kind: 'flask', unit: 'flask', desc: 'Shatters into a pool of burning moonwater.',
    base: { damage: 8, cooldown: 3.4, amount: 1, area: 1, speed: 1, duration: 1, pierce: 999, knockback: 0 },
    levels: [{ amount: 1, area: 0.2 }, { damage: 6, duration: 0.3 }, { amount: 1, area: 0.2 }, { damage: 6, duration: 0.3 }, { amount: 1, area: 0.2 }, { damage: 6, duration: 0.3 }, { damage: 6, area: 0.2 }],
    evolve: { passive: 'mirror', into: 'font' },
  },
  font: {
    name: 'Abyssal Font', kind: 'flask', evolved: true, desc: 'Pools of the abyss that hunt and slow.',
    base: { damage: 20, cooldown: 3, amount: 4, area: 1.8, speed: 1, duration: 1.8, pierce: 999, knockback: 0, slow: 1, seek: 1 },
  },
};
for (const id in WEAPONS) { WEAPONS[id].id = id; WEAPONS[id].icon = id; }
const BASE_WEAPONS = Object.keys(WEAPONS).filter((k) => !WEAPONS[k].evolved);
const EVOLVED_FROM = {};
for (const id of BASE_WEAPONS) if (WEAPONS[id].evolve) EVOLVED_FROM[WEAPONS[id].evolve.into] = id;

function maxLevel(def) { return def.levels ? def.levels.length + 1 : 1; }

function describeLevel(def, lvl) {
  const L = def.levels[lvl - 2];
  if (L.text) return L.text;
  const parts = [];
  for (const k in L) {
    const v = L[k];
    if (k === 'damage') parts.push(`Base damage +${v}`);
    else if (k === 'cooldown') parts.push(`Cooldown ${v}s`);
    else if (k === 'amount') parts.push(`+${v} ${def.unit || 'projectile'}`);
    else if (k === 'area') parts.push(`Area +${Math.round(v * 100)}%`);
    else if (k === 'speed') parts.push(`Speed +${Math.round(v * 100)}%`);
    else if (k === 'duration') parts.push(`Duration +${Math.round(v * 100)}%`);
    else if (k === 'pierce') parts.push(`Pierces ${v} more`);
  }
  return parts.join('. ') + '.';
}

const PASSIVES = {
  whetstone: { name: 'Whetstone', stat: 'might', per: 0.1, max: 5, desc: 'Damage +10%.' },
  grimoire: { name: 'Grimoire of Haste', stat: 'cooldown', per: -0.08, max: 5, desc: 'Weapon cooldowns -8%.' },
  chalice: { name: 'Blood Chalice', stat: 'recovery', per: 0.2, max: 5, desc: 'Recover 0.2 HP per second.' },
  boots: { name: 'Swift Boots', stat: 'moveSpeed', per: 0.1, max: 5, desc: 'Move speed +10%.' },
  hourglass: { name: 'Hourglass', stat: 'duration', per: 0.1, max: 5, desc: 'Effect duration +10%.' },
  ironheart: { name: 'Iron Heart', stat: 'maxHp', per: 0.2, max: 5, desc: 'Max health +20%.' },
  ring: { name: "Giant's Ring", stat: 'area', per: 0.1, max: 5, desc: 'Area of attacks +10%.' },
  coin: { name: 'Lucky Coin', stat: 'luck', per: 0.1, max: 5, desc: 'Luck +10%. Better drops and choices.' },
  mirror: { name: 'Twin Mirror', stat: 'amount', per: 1, max: 2, desc: 'Weapons fire 1 extra projectile.' },
  feather: { name: 'Swallow Feather', stat: 'speed', per: 0.1, max: 5, desc: 'Projectile speed +10%.' },
  lodestone: { name: 'Lodestone', stat: 'magnet', per: 0.3, max: 5, desc: 'Pickup range +30%.' },
  shroud: { name: 'Iron Shroud', stat: 'armor', per: 1, max: 5, desc: 'Armor +1. Reduces damage taken.' },
  eye: { name: "Sage's Eye", stat: 'growth', per: 0.08, max: 5, desc: 'Experience gained +8%.' },
};
for (const id in PASSIVES) { PASSIVES[id].id = id; PASSIVES[id].icon = id; }

// Monsters. hp/dmg scale with time; elites are tougher versions that drop chests.
const ENEMIES = {
  bat: { sprite: 'bat', name: 'Bat', hp: 6, speed: 92, dmg: 4, xp: 1, r: 10, kb: 1.2, behavior: 'flutter', blood: '#6a2a7e' },
  ghoul: { sprite: 'ghoul', name: 'Ghoul', hp: 16, speed: 52, dmg: 6, xp: 1, r: 13, kb: 1, blood: '#4e6a3a' },
  skeleton: { sprite: 'skeleton', name: 'Skeleton', hp: 34, speed: 62, dmg: 8, xp: 2, r: 13, kb: 0.9, blood: '#d8d2c0' },
  wraith: { sprite: 'wraith', name: 'Wraith', hp: 28, speed: 78, dmg: 8, xp: 2, r: 13, kb: 0.6, behavior: 'wraith', alpha: 0.78, blood: '#9fc4f0' },
  cultist: { sprite: 'cultist', name: 'Cultist', hp: 45, speed: 50, dmg: 8, xp: 3, r: 13, kb: 0.8, behavior: 'shooter', blood: '#8a1424' },
  werewolf: { sprite: 'werewolf', name: 'Werewolf', hp: 110, speed: 94, dmg: 11, xp: 5, r: 16, kb: 0.6, blood: '#8a1020' },
  golem: { sprite: 'golem', name: 'Moss Golem', hp: 320, speed: 38, dmg: 15, xp: 10, r: 19, kb: 0.2, blood: '#7d7f8a' },
  boss: { sprite: 'boss', name: 'The Dusk Sovereign', hp: 26000, speed: 74, dmg: 26, xp: 0, r: 36, kb: 0, behavior: 'boss', blood: '#c0283c' },
};

// One entry per minute. rate = spawns per second, cap = max alive.
const WAVES = [
  { types: ['bat', 'ghoul'], rate: 1.4, cap: 30 },
  { types: ['bat', 'ghoul', 'ghoul'], rate: 2.4, cap: 60 },
  { types: ['ghoul', 'skeleton'], rate: 2.8, cap: 70, elite: 'ghoul' },
  { types: ['bat', 'skeleton', 'skeleton'], rate: 3.4, cap: 90, event: 'swarm' },
  { types: ['skeleton', 'wraith'], rate: 3.8, cap: 110 },
  { types: ['wraith', 'cultist', 'skeleton'], rate: 4.2, cap: 125, elite: 'skeleton' },
  { types: ['ghoul', 'cultist', 'bat', 'skeleton'], rate: 5.8, cap: 170, event: 'ring' },
  { types: ['werewolf', 'skeleton', 'skeleton', 'bat'], rate: 5.6, cap: 175, elite: 'cultist' },
  { types: ['werewolf', 'wraith', 'cultist', 'bat'], rate: 6.2, cap: 195, elite: 'werewolf', event: 'swarm' },
  { types: ['golem', 'bat', 'ghoul', 'werewolf'], rate: 7.0, cap: 225 },
  { types: ['golem', 'werewolf', 'wraith', 'skeleton'], rate: 7.4, cap: 240, elite: 'golem', event: 'ring' },
  { types: ['wraith', 'cultist', 'werewolf', 'bat'], rate: 8.4, cap: 270, elite: 'wraith', event: 'swarm' },
  { types: ['golem', 'werewolf', 'skeleton', 'wraith'], rate: 8.8, cap: 290, elite: 'werewolf' },
  { types: ['werewolf', 'wraith', 'golem', 'cultist'], rate: 9.6, cap: 320, elite: 'golem', event: 'ring' },
  { types: ['golem', 'werewolf', 'cultist', 'wraith', 'bat'], rate: 10.5, cap: 350, elite: 'werewolf', event: 'swarm' },
];

// Permanent upgrades bought with gold between runs.
const SHOP = [
  { id: 'might', name: 'Might', stat: 'might', per: 0.05, max: 5, cost: 200, icon: 'whetstone', desc: '+5% damage per rank.' },
  { id: 'armor', name: 'Armor', stat: 'armor', per: 1, max: 3, cost: 600, icon: 'shroud', desc: '+1 armor per rank.' },
  { id: 'maxhp', name: 'Max Health', stat: 'maxHp', per: 0.1, max: 3, cost: 200, icon: 'ironheart', desc: '+10% max health per rank.' },
  { id: 'recovery', name: 'Recovery', stat: 'recovery', per: 0.1, max: 5, cost: 200, icon: 'chalice', desc: '+0.1 HP/s per rank.' },
  { id: 'cooldown', name: 'Cooldown', stat: 'cooldown', per: -0.025, max: 2, cost: 900, icon: 'grimoire', desc: '-2.5% cooldown per rank.' },
  { id: 'area', name: 'Area', stat: 'area', per: 0.05, max: 2, cost: 300, icon: 'ring', desc: '+5% area per rank.' },
  { id: 'speed', name: 'Speed', stat: 'speed', per: 0.1, max: 2, cost: 300, icon: 'feather', desc: '+10% projectile speed per rank.' },
  { id: 'duration', name: 'Duration', stat: 'duration', per: 0.15, max: 2, cost: 300, icon: 'hourglass', desc: '+15% duration per rank.' },
  { id: 'amount', name: 'Amount', stat: 'amount', per: 1, max: 1, cost: 2500, icon: 'mirror', desc: '+1 projectile.' },
  { id: 'move', name: 'Move Speed', stat: 'moveSpeed', per: 0.05, max: 2, cost: 300, icon: 'boots', desc: '+5% move speed per rank.' },
  { id: 'magnet', name: 'Magnet', stat: 'magnet', per: 0.25, max: 2, cost: 300, icon: 'lodestone', desc: '+25% pickup range per rank.' },
  { id: 'luck', name: 'Luck', stat: 'luck', per: 0.1, max: 3, cost: 600, icon: 'coin', desc: '+10% luck per rank.' },
  { id: 'growth', name: 'Growth', stat: 'growth', per: 0.03, max: 5, cost: 900, icon: 'eye', desc: '+3% experience per rank.' },
  { id: 'greed', name: 'Greed', stat: 'greed', per: 0.1, max: 5, cost: 200, icon: 'goldbag', desc: '+10% gold per rank.' },
  { id: 'revival', name: 'Revival', stat: 'revival', per: 1, max: 1, cost: 1500, icon: 'revival', desc: 'Rise once at half health.' },
  { id: 'reroll', name: 'Reroll', stat: 'reroll', per: 1, max: 3, cost: 500, icon: 'dice', desc: '+1 level-up reroll per run.' },
];

function shopPrice(item, rank) {
  return Math.round(item.cost * (rank + 1));
}
