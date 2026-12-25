import * as T from "three";
// Rings of a lens barrel, engraved with app names, that turn as you scroll.
// The names are on a strip longer than a ring is round, and the strip moves, so new names keep coming over the top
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

  const rings = [], wide = 2.9, gap = 0.44, count = 6, ROUND = 26, lines = Math.floor(names.length / count), H = Math.min(8192, renderer.capabilities.maxTextureSize), W = Math.round(wide * ROUND * H / (lines * TAU * R) / 4) * 4;
  const sheet = document.createElement("canvas"); sheet.width = W; sheet.height = H;
  const pen = sheet.getContext("2d", { willReadFrequently: true }), row = H / lines;
  for (let i = 0; i < count; i++) {
    const x = (i - (count - 1) / 2) * (wide + gap);
    pen.fillStyle = "#000"; pen.fillRect(0, 0, W, H); pen.fillStyle = "#fff";
    pen.textBaseline = "middle"; pen.font = row * 0.57 + "px Outfit, sans-serif";
    for (let k = 0; k < lines; k++) {
      // Neighbouring rings start with well known names in turn
      const n = names[k * count + i], s = Math.min(1, W * 0.83 / pen.measureText(n).width);
      pen.save(); pen.translate(W * 0.135, (k + 0.52) * row); pen.scale(s, s); pen.fillText(n, 0, 0); pen.restore();
      for (let j = 0; j < 5; j++) pen.fillRect(0, (k + (j + 0.5) / 5) * row - row * 0.013, W * (j === 2 ? 0.075 : 0.037), Math.max(1.5, row * 0.027));
    }
    const all = pen.getImageData(0, 0, W, H).data, ink = new Uint8Array(W * H);
    for (let k = 0; k < ink.length; k++) ink[k] = all[k * 4];
    const strip = new T.DataTexture(ink, W, H, T.RedFormat);
    strip.wrapT = T.RepeatWrapping; strip.minFilter = T.LinearMipmapLinearFilter; strip.magFilter = T.LinearFilter; strip.generateMipmaps = true; strip.anisotropy = most; strip.needsUpdate = true;
    strip.repeat.y = ROUND / lines;
    // Painted lettering: brighter and duller than the metal around it
    const skin = metal({ color: "#ffffff", map: strip });
    skin.onBeforeCompile = (s) => {
      s.fragmentShader = s.fragmentShader
        .replace("#include <map_fragment>", "float ink = texture2D(map, vMapUv).r; float pick = step(abs(mod(floor(vMapUv.y * " + lines + ".0), 7.0) - 3.0), 0.5); diffuseColor.rgb *= mix(vec3(0.042, 0.051, 0.054), mix(vec3(0.9, 0.91, 0.87), vec3(0.33, 0.56, 0.67), pick), ink);")
        .replace("#include <metalnessmap_fragment>", "float metalnessFactor = metalness * (1.0 - ink);")
        .replace("#include <emissivemap_fragment>", "totalEmissiveRadiance += ink * mix(vec3(0.055, 0.064, 0.06), vec3(0.025, 0.058, 0.076), pick);");
    };
    const ring = tube(R, wide, skin, x), g = ring.geometry, uv = g.attributes.uv;
    // Swap the directions: along the barrel is across the strip, around it is down. The seam goes to the back
    for (let k = 0; k < uv.count; k++) { const a = uv.getX(k), c = uv.getY(k); uv.setXY(k, 1 - c, 1 - a); }
    g.rotateX(Math.PI);
    rings.push(strip);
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
      // In turns. Each ring has its own pace, like a combination lock
      rings.forEach((strip, i) => { strip.offset.y = ((i % 2 ? -1 : 1) * (p * (1.9 + 0.35 * ((i * 2) % 3)) + time * 0.008) + i * 0.27) * strip.repeat.y; });
      turn.rotation.set(0.05 * y, (p - 0.5) * 0.24 + x * 0.05, -0.035 + 0.07 * (p - 0.5)); turn.position.x = (tall ? 1.9 : 0.6) * (0.5 - p) * 2;
      renderer.render(scene, camera);
    },
    dispose() { renderer.dispose(); renderer.forceContextLoss(); },
  };
}
