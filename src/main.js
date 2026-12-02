'use strict';
// Boot, input and the fixed-step game loop.

(function boot() {
  Save.load();
  buildAllSprites();

  const game = new Game();
  window.GAME = game; // handy for debugging in the console

  // Run the simulation instantly (used for testing balance from the console).
  game.simulate = (seconds) => {
    const n = Math.round(seconds * 60);
    for (let i = 0; i < n; i++) {
      game.update(1 / 60);
      if (game.state === 'over') break;
    }
  };

  const cv = document.getElementById('game');
  Renderer.init(cv, game);
  UI.init(game);

  // ---------------------------------------------------------------- keyboard
  const held = new Set();
  const DIRS = {
    ArrowUp: [0, -1], KeyW: [0, -1], ArrowDown: [0, 1], KeyS: [0, 1],
    ArrowLeft: [-1, 0], KeyA: [-1, 0], ArrowRight: [1, 0], KeyD: [1, 0],
    KeyZ: [0, -1], KeyQ: [-1, 0], // AZERTY friendly
  };
  function syncKeys() {
    if (Renderer.joy) return;
    let x = 0, y = 0;
    for (const c of held) { const d = DIRS[c]; if (d) { x += d[0]; y += d[1]; } }
    Input.x = clamp(x, -1, 1);
    Input.y = clamp(y, -1, 1);
  }
  window.addEventListener('keydown', (e) => {
    Sound.init();
    if (DIRS[e.code]) {
      held.add(e.code);
      syncKeys();
      if (!UI.current) e.preventDefault();
    }
    if (UI.key(e)) e.preventDefault();
  });
  window.addEventListener('keyup', (e) => { held.delete(e.code); syncKeys(); });
  window.addEventListener('blur', () => {
    held.clear(); syncKeys();
    if (game.state === 'play') UI.pause();
  });
  document.addEventListener('visibilitychange', () => {
    if (document.hidden && game.state === 'play') UI.pause();
  });

  // ---------------------------------------------------------------- touch / drag joystick
  const JOY_R = 46;
  cv.addEventListener('pointerdown', (e) => {
    if (game.state !== 'play' || Renderer.joy) return;
    Sound.init();
    Renderer.joy = { id: e.pointerId, ox: e.clientX, oy: e.clientY, dx: 0, dy: 0 };
    try { cv.setPointerCapture(e.pointerId); } catch (err) { /* ignore */ }
  });
  cv.addEventListener('pointermove', (e) => {
    const j = Renderer.joy;
    if (!j || j.id !== e.pointerId) return;
    let dx = (e.clientX - j.ox) / JOY_R, dy = (e.clientY - j.oy) / JOY_R;
    const l = Math.hypot(dx, dy);
    if (l > 1) { dx /= l; dy /= l; }
    j.dx = dx; j.dy = dy;
    Input.x = Math.abs(dx) < 0.15 ? 0 : dx;
    Input.y = Math.abs(dy) < 0.15 ? 0 : dy;
  });
  const endJoy = (e) => {
    const j = Renderer.joy;
    if (j && j.id === e.pointerId) {
      Renderer.joy = null;
      Input.x = 0; Input.y = 0;
      syncKeys();
    }
  };
  cv.addEventListener('pointerup', endJoy);
  cv.addEventListener('pointercancel', endJoy);
  cv.addEventListener('contextmenu', (e) => e.preventDefault());

  // ---------------------------------------------------------------- loop
  const STEP = 1 / 60;
  let last = performance.now(), acc = 0;
  function frame(now) {
    let dt = (now - last) / 1000;
    last = now;
    if (dt > 0.1) dt = 0.1;
    acc += dt;
    let n = 0;
    while (acc >= STEP && n < 6) {
      game.update(STEP);
      acc -= STEP;
      n++;
    }
    if (n >= 6) acc = 0;
    if (game.state !== 'play' && Renderer.joy) { Renderer.joy = null; Input.x = 0; Input.y = 0; syncKeys(); }
    Renderer.draw(game);
    requestAnimationFrame(frame);
  }
  requestAnimationFrame(frame);
})();
