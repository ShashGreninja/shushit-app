import * as T from "three";
// Rings of a lens barrel, engraved with app names, that turn as you scroll
export function barrel(canvas, names) {
  const renderer = new T.WebGLRenderer({ canvas, antialias: true, alpha: true, powerPreference: "high-performance" });
  renderer.toneMapping = T.ACESFilmicToneMapping; renderer.toneMappingExposure = 1.05;
  const scene = new T.Scene(), camera = new T.PerspectiveCamera(30, 1, 0.1, 80), turn = new T.Group();
  scene.add(turn);
  // A dark studio with a few long lights, seen only as reflections
  const studio = new T.Scene(), lamp = (w, h, x, y, z, color, power) => { const m = new T.Mesh(new T.PlaneGeometry(w, h), new T.MeshBasicMaterial({ color: new T.Color(color).multiplyScalar(power), side: T.DoubleSide })); m.position.set(x, y, z); m.lookAt(0, 0, 0); studio.add(m); };
  studio.background = new T.Color("#07090a");
  lamp(34, 2.4, 0, 9, 4, "#dcefff", 7); lamp(34, 0.5, 0, 4.4, 10, "#ffffff", 3.4); lamp(34, 0.8, 0, -8, 5, "#ff9a5c", 3.2); lamp(2, 14, -14, 0, 3, "#9fd0e6", 3); lamp(2, 14, 14, 0, 3, "#ffb37a", 2.4);
  const maker = new T.PMREMGenerator(renderer); scene.environment = maker.fromScene(studio, 0.025).texture; maker.dispose();
  const key = new T.DirectionalLight("#dfeefa", 1.1); key.position.set(-2, 5, 6); scene.add(key);

  const TAU = Math.PI * 2, R = 3.1, most = renderer.capabilities.getMaxAnisotropy();
  const paint = (w, h, draw) => { const c = document.createElement("canvas"); c.width = w; c.height = h; const g = c.getContext("2d"); draw(g, w, h); const t = new T.CanvasTexture(c); t.wrapS = T.RepeatWrapping; t.anisotropy = most; return t; };
  const metal = (o) => new T.MeshStandardMaterial({ metalness: 0.94, roughness: 0.34, color: "#4a5052", ...o });
  // Lies along x. The texture runs around it, so the names read upright at the front
  const tube = (r, width, material, x) => { const g = new T.CylinderGeometry(r, r, width, 220, 1, true); g.rotateZ(Math.PI / 2); const m = new T.Mesh(g, material); m.position.x = x; turn.add(m); return m; };
  const lip = (r1, r2, x, dir, material) => { const g = new T.RingGeometry(r1, r2, 180); g.rotateY(dir * Math.PI / 2); const m = new T.Mesh(g, material); m.position.x = x; turn.add(m); };

  const rings = [], wide = 3.3, gap = 0.5, count = 5;
  let from = 0;
  for (let i = 0; i < count; i++) {
    const x = (i - (count - 1) / 2) * (wide + gap), lines = 22, H = 4096, W = 700, mine = Array.from({ length: lines }, () => names[from++ % names.length]);
    const art = (ink, ground, orange) => paint(W, H, (g) => {
      g.fillStyle = ground; g.fillRect(0, 0, W, H);
      g.textBaseline = "middle"; g.font = "104px Outfit, sans-serif";
      mine.forEach((n, k) => { const y = (k + 0.5) * H / lines; g.fillStyle = k % 7 === 3 ? orange : ink; const s = Math.min(1, (W - 130) / g.measureText(n).width); g.save(); g.translate(92, y); g.scale(s, 1); g.fillText(n, 0, 0); g.restore(); });
      g.fillStyle = ink; for (let k = 0; k < lines * 5; k++) g.fillRect(0, k * H / (lines * 5) + 16, k % 5 === 2 ? 52 : 26, 5);
    });
    // Painted lettering: brighter and duller than the metal around it
    const skin = metal({ color: "#ffffff", map: art("#f3f5f1", "#3a4042", "#9cc6d6"), metalnessMap: art("#000000", "#ffffff", "#000000"), emissiveMap: art("#59605e", "#000000", "#3d5c68"), emissive: "#ffffff", emissiveIntensity: 0.55 });
    for (const t of [skin.map, skin.metalnessMap, skin.emissiveMap]) { t.center.set(0.5, 0.5); t.rotation = 0; }
    skin.map.colorSpace = T.SRGBColorSpace; skin.emissiveMap.colorSpace = T.SRGBColorSpace;
    const ring = tube(R, wide, skin, x), g = ring.geometry, uv = g.attributes.uv;
    // Swap the directions: along the barrel is across the picture, around it is down
    for (let k = 0; k < uv.count; k++) { const a = uv.getX(k), b = uv.getY(k); uv.setXY(k, 1 - b, a); }
    for (const t of [skin.map, skin.metalnessMap, skin.emissiveMap]) t.wrapT = T.RepeatWrapping;
    rings.push(ring);
    // A knurled grip between the rings
    if (i < count - 1) {
      const teeth = paint(2048, 8, (c, w, h) => { for (let k = 0; k < 256; k++) { const y = c.createLinearGradient(k * 8, 0, k * 8 + 8, 0); y.addColorStop(0, "#000"); y.addColorStop(0.5, "#fff"); y.addColorStop(1, "#000"); c.fillStyle = y; c.fillRect(k * 8, 0, 8, h); } });
      tube(R + 0.13, gap * 0.62, metal({ color: "#2b3032", bumpMap: teeth, bumpScale: 7, roughness: 0.42 }), x + (wide + gap) / 2);
      for (const d of [-1, 1]) { lip(R - 0.1, R + 0.13, x + (wide + gap) / 2 + d * gap * 0.31, d, metal({ color: "#858b8c", side: T.DoubleSide })); tube(R + 0.02, 0.05, metal({ color: d > 0 && i % 2 ? "#c4602b" : "#8d9495", roughness: 0.2 }), x + (wide + gap) / 2 + d * gap * 0.42); }
      tube(R - 0.12, gap, metal({ color: "#101314", roughness: 0.6 }), x + (wide + gap) / 2);
    }
  }
  let tall = false;
  return {
    size(w, h, scale = 1) {
      tall = w <= h; renderer.setPixelRatio(Math.min(2, devicePixelRatio || 1, Math.sqrt(2300000 / (w * h))) * scale); renderer.setSize(w, h, false);
      camera.aspect = w / h; camera.position.set(0, 0.1, tall ? 20 : 17); camera.setViewOffset(w, h, 0, -h * (tall ? 0.21 : 0.245), w, h); camera.updateProjectionMatrix();
    },
    draw(p, time, x, y) {
      rings.forEach((r, i) => { r.rotation.x = (i % 2 ? -1 : 1) * (p * 2.5 + time * 0.035) + i * 1.7; });
      turn.rotation.set(0.05 * y, (p - 0.5) * 0.24 + x * 0.05, -0.035 + 0.07 * (p - 0.5)); turn.position.x = (tall ? 1.9 : 0.6) * (0.5 - p) * 2;
      renderer.render(scene, camera);
    },
    dispose() { renderer.dispose(); renderer.forceContextLoss(); },
  };
}
