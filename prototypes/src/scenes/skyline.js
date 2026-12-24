// A thousand windows. They light up as you scroll, and some of them turn out to have names
export function skyline(canvas, names) {
  const g = canvas.getContext("2d"), TAU = Math.PI * 2;
  const small = document.createElement("canvas"), s2 = small.getContext("2d");
  let W, H, G, D, cw, ch, towers, windows, signs, back;
  const random = (seed) => () => (seed = (seed * 16807) % 2147483647) / 2147483647;
  const build = () => {
    // The largest windows that still leave room for a thousand
    for (cw = 40; cw > 6; cw -= 0.5) {
      const r = random(77); ch = cw * 1.24; towers = []; windows = [];
      for (let x = -cw * 2, i = 0; x < W + cw; i++) {
        const cols = 5 + Math.floor(r() * 4), mid = 1 - Math.abs((x + cols * cw / 2) / W - 0.5) * 0.5, rows = Math.max(5, Math.floor(G * (0.24 + 0.27 * r() * mid + (i % 3 === 1 ? 0.13 : 0)) / ch));
        const t = { x, cols, rows, y: G - rows * ch - ch * 0.4, shade: r(), mast: r() }; towers.push(t);
        for (let a = 0; a < rows; a++) for (let b = 0; b < cols; b++) { const q = r(); windows.push({ t, a, b, at: r() * 0.8, tint: r(), dim: 0.45 + 0.55 * r(), x: x + b * cw, y: t.y + (a + 0.45) * ch, seen: q }); }
        x += cols * cw + cw * (0.3 + r() * 0.5);
      }
      if (windows.length >= 1000) break;
    }
    const r = random(5), size = Math.max(12, Math.min(22, cw * 0.62)); signs = []; g.font = size + "px Outfit, sans-serif";
    let n = 0;
    for (const t of towers) for (let a = 1; a < t.rows - 1; a += 2 + Math.floor(r() * 3)) {
      const name = names[(n * 7) % names.length], long = Math.ceil((g.measureText(name).width + size * 0.9) / cw), tall = Math.max(1, Math.ceil((size * 1.35) / ch));
      n++;
      if (long > t.cols || a + tall >= t.rows) continue;
      const b = Math.floor(r() * (t.cols - long + 1)), x = t.x + b * cw, y = t.y + (a + 0.45) * ch;
      if (x < 6 || x + long * cw > W - 6) continue;
      signs.push({ t, a, b, long, tall, name, x, y, at: 0.12 + r() * 0.66 });
      for (const w of windows) if (w.t === t && w.a >= a && w.a < a + tall && w.b >= b && w.b < b + long) w.gone = true;
      a += tall;
    }
    windows = windows.filter((w) => !w.gone);
    const q = random(9); back = []; for (let x = -20; x < W;) { const w = 40 + q() * 90, h = H * (0.3 + q() * 0.4); back.push([x, G - h, w, h]); x += w + q() * 14; }
    build.size = size;
  };
  return {
    size(w, h, scale = 1) { W = w; H = h; G = Math.round(h * 0.86); D = Math.min(2, devicePixelRatio || 1) * scale; canvas.width = W * D; canvas.height = H * D; small.width = Math.ceil(W / 5); small.height = Math.ceil(H / 5); build(); },
    draw(p, time) {
      g.setTransform(D, 0, 0, D, 0, 0);
      const sky = g.createLinearGradient(0, 0, 0, H); sky.addColorStop(0, "#04090E"); sky.addColorStop(0.55, "#0A1D2A"); sky.addColorStop(0.86, "#2C4A52"); sky.addColorStop(1, "#04090E"); g.fillStyle = sky; g.fillRect(0, 0, W, H);
      g.fillStyle = "#0B1A25"; back.forEach(([x, y, w, h]) => g.fillRect(x, y + (1 - p) * 14, w, h));
      for (const t of towers) {
        g.fillStyle = "rgb(" + [5 + t.shade * 5, 11 + t.shade * 7, 17 + t.shade * 9].map(Math.round) + ")"; g.fillRect(t.x - cw * 0.18, t.y, t.cols * cw + cw * 0.36, G - t.y);
        if (t.mast > 0.55) { const x = t.x + t.cols * cw * 0.5; g.fillRect(x - 1, t.y - ch * 2.2, 2, ch * 2.2); g.fillStyle = "rgba(255,75,43," + (0.5 + 0.5 * Math.sin(time * 2 + t.mast * 40)) + ")"; g.beginPath(); g.arc(x, t.y - ch * 2.2, 2.4, 0, TAU); g.fill(); }
      }
      // The nearer edge of each tower catches a little light, and haze settles near the street
      for (const t of towers) { const x = t.x - cw * 0.18, e = g.createLinearGradient(x, 0, x + cw * 0.5, 0); e.addColorStop(0, "rgba(150,190,205,.2)"); e.addColorStop(1, "rgba(150,190,205,0)"); g.fillStyle = e; g.fillRect(x, t.y, cw * 0.5, G - t.y); g.fillStyle = "rgba(150,190,205,.22)"; g.fillRect(x, t.y, t.cols * cw + cw * 0.36, 1.5); }
      const pad = cw * 0.17, inH = ch * 0.62;
      for (const w of windows) {
        const on = Math.min(1, Math.max(0, (p - w.at) * 14)), flick = on > 0 && on < 1 ? 0.6 + 0.4 * Math.sin(time * 40 + w.at * 99) : 1;
        g.globalAlpha = 1; g.fillStyle = "#101E29"; g.fillRect(w.x + pad, w.y, cw - pad * 2, inH);
        if (on) { g.globalAlpha = on * flick * w.dim; g.fillStyle = w.tint > 0.86 ? "#A9D3E6" : w.tint > 0.5 ? "#FFB66C" : "#FFCF96"; g.fillRect(w.x + pad, w.y, cw - pad * 2, inH); }
      }
      g.globalAlpha = 1;
      // Light spills out of the windows, and the wet street throws it back
      s2.globalCompositeOperation = "copy"; s2.filter = "blur(3px)"; s2.drawImage(canvas, 0, 0, small.width, small.height); s2.filter = "none";
      g.globalCompositeOperation = "lighter"; g.globalAlpha = 0.42; g.drawImage(small, 0, 0, W, H); g.globalCompositeOperation = "source-over"; g.globalAlpha = 1;
      g.font = build.size + "px Outfit, sans-serif"; g.textBaseline = "middle";
      for (const s of signs) {
        const on = Math.min(1, Math.max(0, (p - s.at) * 10)), w = s.long * cw - pad * 2, h = (s.tall - 1) * ch + inH;
        g.globalAlpha = 1; g.fillStyle = "#101E29"; g.fillRect(s.x + pad, s.y, w, h);
        if (!on) continue;
        g.globalAlpha = on; g.fillStyle = "#FFC583"; g.fillRect(s.x + pad, s.y, w, h);
        g.fillStyle = "#1A0B02"; g.textAlign = "center"; g.fillText(s.name, s.x + pad + w / 2, s.y + h / 2 + build.size * 0.05);
      }
      g.globalAlpha = 1;
      const deep = H - G; g.fillStyle = "#060D13"; g.fillRect(0, G, W, deep);
      for (let y = 0; y < deep; y += 2) { const near = y / deep, from = G - 3 - near * deep * 1.9, sway = Math.sin(y * 0.55 + time * 1.7) * (1 + near * 5); g.globalAlpha = 0.95 * (1 - near) ** 1.1; g.drawImage(small, 0, from / 5, W / 5, 0.8, sway, G + y, W, 2); }
      g.globalAlpha = 1; g.fillStyle = "#1B2D39"; g.fillRect(0, G - 1, W, 2);
    },
    dispose() { canvas.width = canvas.height = 0; },
  };
}
