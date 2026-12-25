// node build.mjs  ->  writes the page into ../site, where it opens without a server
import fs from "node:fs"; import path from "node:path"; import { buildSync } from "esbuild"; import { pathToFileURL } from "node:url";
const site = "../site/", shared = { bundle: true, minify: true };
buildSync({ entryPoints: ["src/main.js"], ...shared, format: "iife", target: "es2022", outfile: site + "page.js" });
buildSync({ entryPoints: ["src/style.css"], ...shared, outfile: site + "page.css", external: ["*.ttf", "*.webp"] });

// The markup is filled in here, so that it's there without scripts too
buildSync({ entryPoints: ["src/parts.js"], bundle: true, format: "esm", outfile: "node_modules/.parts.mjs" });
const parts = await import(pathToFileURL(path.resolve("node_modules/.parts.mjs")));
const html = fs.readFileSync("src/index.html", "utf8").replace(/<!-- ([a-z]+) -->/g, (all, name) => {
  const part = parts[name]; if (part === undefined) throw new Error("no part called " + name);
  return typeof part === "function" ? part() : part;
});
fs.writeFileSync(site + "index.html", html);
fs.writeFileSync(site + "LICENSES.txt", "three.js\n\n" + fs.readFileSync("node_modules/three/LICENSE", "utf8"));
console.log(Math.round(fs.statSync(site + "page.js").size / 1024) + " KB of script");
