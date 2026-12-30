// Transparent sprites rendered with the Windows character rig at 2x and resolved to 384 px.
// Load this file with a classic <script src=".../motion.js"> beside the *.webp sheets.
(function () {
  "use strict";
  const base = new URL(".", document.currentScript.src);
  const frames = Object.freeze({ idle: 145, walk: 49, run: 29, drag: 44,
    wave: 39, roll: 42, sad: 236, laugh: 554 });
  const fps = 30, cell = 384, cols = 6, pageSize = 30;
  const duration = Object.freeze(Object.fromEntries(
    Object.entries(frames).map(([k, n]) => [k, n / fps])));
  // Keep four decoded one-second pages. Pages not currently being rendered
  // can be dropped; the browser can retrieve them from its normal URL cache.
  const cache = new Map();
  const limit = 4;
  function index(action, seconds) {
    const n = frames[action];
    if (!Number.isFinite(n)) throw new RangeError("Unknown motion: " + action);
    return Math.floor(Math.max(0, seconds || 0) * fps + 1e-6) % n;
  }
  function get(action, page) {
    const id = action + "-" + page;
    let item = cache.get(id);
    if (item) {
      cache.delete(id);
      cache.set(id, item);
      return item;
    }
    const image = new Image();
    image.decoding = "async";
    item = { image, loaded: false };
    item.promise = new Promise((resolve, reject) => {
      image.onload = () => {
        const ready = () => {
          item.loaded = true;
          resolve(image);
        };
        if (image.decode) image.decode().then(ready, ready);
        else ready();
      };
      image.onerror = () => {
        if (cache.get(id) === item) cache.delete(id);
        reject(new Error("Cannot load " + id + ".webp"));
      };
      image.src = new URL(id + ".webp?v=1.0.11", base).href;
    });
    cache.set(id, item);
    if (cache.size > limit) cache.delete(cache.keys().next().value);
    return item;
  }
  function ready(action, seconds = 0) {
    const i = index(action, seconds);
    return get(action, Math.floor(i / pageSize)).promise;
  }
  // Return false while a new page is in flight. Keep the last canvas visible
  // until this returns true, or await ready(action, seconds) before drawing.
  function draw(ctx, action, seconds, cx, cy, side, mirror = false) {
    const i = index(action, seconds);
    const page = Math.floor(i / pageSize);
    const item = get(action, page);
    if (!item.loaded) {
      item.promise.catch(() => {});
      return false;
    }
    const local = i % pageSize;
    if (local >= 12 || frames[action] - i <= 12) {
      const next = (page + 1) % Math.ceil(frames[action] / pageSize);
      if (next !== page) get(action, next).promise.catch(() => {});
    }
    ctx.save();
    ctx.translate(cx, cy);
    if (mirror) ctx.scale(-1, 1);
    ctx.drawImage(item.image, (local % cols) * cell, Math.floor(local / cols) * cell,
      cell, cell, -side / 2, -side / 2, side, side);
    ctx.restore();
    return true;
  }
  window.NaiwaMotion = Object.freeze({ draw, ready, frames, duration, fps, cell });
})();
