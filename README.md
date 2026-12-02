# Crimson Vigil

A gothic survivors-style action game for the browser. Pick a hunter, walk through an endless graveyard
while your weapons fire on their own, collect soul gems to level up, and hold out for 15 minutes until the
Dusk Sovereign rises. Kill it and dawn breaks.

Pure code: plain HTML, CSS and JavaScript. No dependencies, no build step, no image or audio files.
Every sprite is a text pixel map rasterised at startup, and every sound and the music are synthesised with WebAudio.

## Play

Open `index.html` in a browser. That's it.

Or serve the folder if you prefer:

```bash
python3 -m http.server 8000
```

## 3D version

There is also a 3D version of the game, built with **Blender** (models) and **Unity** (engine), in [`3d/`](3d/README.md).
Same hunters, weapons, evolutions and balance. Open `3d/unity` in Unity 6 and press Play.

## Controls

| Action | Keys |
| --- | --- |
| Move | WASD, arrow keys, or drag anywhere on touch screens |
| Choose an upgrade | 1 – 4 (or click) · R to reroll |
| Pause | Esc or P |
| Confirm | Enter |

## How it plays

- **Weapons fire automatically.** You only move. Hold up to 6 weapons and 6 relics.
- **Level up** by collecting gems from fallen monsters, then choose 1 of 3 upgrades (luck can offer 4).
- **Elites** glow gold and drop a chest. Chests upgrade your gear.
- **Evolutions:** take a weapon to max level, own its paired relic, then open a chest.
  The pause screen lists every recipe.
- **Braziers** scattered over the map break to reveal hearts, gold, a magnet or a screen-clearing star.
- **Gold** carries over between runs. Spend it in the Armory on permanent upgrades, or to unlock hunters.

### Hunters

| Hunter | Starting weapon | Bonus |
| --- | --- | --- |
| Mara the Hexblade | Hex Bolt | +10% damage |
| Corvin the Gravedigger | Grave Scythe | +20% health, +1 armor |
| Ysolde the Lamplighter | Warding Candles | +10% area and duration |
| Sister Wren of the Thorn | Thorn Aura | Recovery, +10% health |
| Tobiah the Knife Juggler | Silver Daggers | Move and projectile speed |
| Brann the Woodsman | Bone Axe | +30% health, +5% damage |
| Odile the Stormcaller | Storm Bell | Cooldown, luck |
| Fen the Alchemist | Moonwell Flask | Duration, experience |

### Evolutions

| Weapon | + Relic | = Evolution |
| --- | --- | --- |
| Hex Bolt | Grimoire of Haste | Hex Storm |
| Grave Scythe | Blood Chalice | Reaper's Crescent |
| Silver Daggers | Swift Boots | Quicksilver Fan |
| Warding Candles | Hourglass | Eternal Vigil |
| Thorn Aura | Iron Heart | Bramble Sanctum |
| Bone Axe | Giant's Ring | Ancient Cleaver |
| Storm Bell | Lucky Coin | Thunder Choir |
| Moonwell Flask | Twin Mirror | Abyssal Font |

## Code layout

| File | Purpose |
| --- | --- |
| `src/util.js` | Math helpers, hashing, spatial grid |
| `src/save.js` | localStorage persistence |
| `src/data.js` | Hunters, weapons, relics, monsters, waves, armory |
| `src/sprites.js` | Pixel-art definitions and rasteriser |
| `src/audio.js` | Synthesised sound effects and music |
| `src/weapons.js` | Weapon behaviours |
| `src/game.js` | Simulation: spawning, combat, pickups, levelling |
| `src/render.js` | Canvas renderer and HUD |
| `src/ui.js` | Menus and overlays |
| `src/main.js` | Boot, input and the fixed-step loop |

`window.GAME` is exposed for tinkering in the console. For example, `GAME.debug.god = true` or `GAME.simulate(60)`
to fast-forward a minute.
