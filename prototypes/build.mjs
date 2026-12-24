// node build.mjs  ->  one folder for each page, which open without a server
import fs from "node:fs"; import path from "node:path"; import { buildSync } from "esbuild"; import { pathToFileURL } from "node:url";
const pages = ["eclipse", "aperture", "address"].filter((p) => fs.existsSync("src/" + p + "/index.html"));
const loader = { ".obj": "text", ".glsl": "text" };
buildSync({ entryPoints: ["src/parts.js"], bundle: true, format: "esm", outfile: "node_modules/.parts.mjs" });
const parts = await import(pathToFileURL(path.resolve("node_modules/.parts.mjs")));
const three = fs.readFileSync("node_modules/three/LICENSE", "utf8"), face = fs.readFileSync("src/scenes/face.LICENSE", "utf8");
fs.mkdirSync("fonts", { recursive: true });
for (const f of ["Outfit-Regular.ttf", "Outfit-OFL.txt"]) fs.copyFileSync("../../../src/Scanner/fonts/" + f, "fonts/" + f);
fs.writeFileSync("LICENSES.txt", "three.js\n\n" + three + "\n\nThe face in the microphone scene is a changed version of the canonical face model from Google MediaPipe.\n\n" + face);
let now;
for (const page of pages) {
  fs.mkdirSync(page, { recursive: true });
  buildSync({ entryPoints: [`src/${page}/main.js`], bundle: true, minify: true, format: "iife", target: "es2022", outfile: page + "/page.js", loader });
  buildSync({ entryPoints: [`src/${page}/style.css`], bundle: true, minify: true, outfile: page + "/page.css", external: ["*.ttf", "*.webp"] });
  const sums = ["Banned", "$16.5m", "$7.8m", "$5.6m"];
  now = parts.stories((i) => page !== "aperture" ? "" : `<b class="sum" aria-hidden="true">${sums[i]}</b>`);
  const html = fs.readFileSync(`src/${page}/index.html`, "utf8").replace(/<!-- ([a-z]+)(?:: (.*?))? -->/g, (all, name, value) => { const part = page !== "eclipse" && name === "stories" ? now : parts[name]; if (part === undefined) throw new Error("no part called " + name); return typeof part === "function" ? part(...(value ? [value] : [])) : part; });
  fs.writeFileSync(page + "/index.html", html);
  console.log(page, Math.round(fs.statSync(page + "/page.js").size / 1024) + " KB of script");
}
fs.copyFileSync("src/choose.html", "index.html");
