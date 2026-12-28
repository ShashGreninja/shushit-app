// node build.mjs  ->  writes the page into ../site, where it opens without a server
// node build.mjs <folder> ready  ->  the same into another folder, as it will look once the download is online
// node build.mjs <folder> ready https://shushit.app/  ->  the same for our other address. Both show the page, neither forwards
import fs from "node:fs"; import path from "node:path"; import { buildSync } from "esbuild"; import { pathToFileURL } from "node:url";
// The site's address. Shared links, search engines and the sitemap need it in full
const HOME = process.argv[4] || "https://shashgreninja.github.io/shushit-site/";
const site = process.argv[2] || "../site/";
// What people can download. "online" stays false until the installer and the script can really be reached
const release = JSON.parse(fs.readFileSync("release.json", "utf8")); release.online ||= process.argv[3] === "ready"; release.script = HOME + "install.ps1";
const shared = { bundle: true, minify: true, define: { RELEASE: JSON.stringify(release) } };
buildSync({ entryPoints: ["src/main.js"], ...shared, format: "iife", target: "es2022", outfile: site + "page.js" });
buildSync({ entryPoints: ["src/style.css"], ...shared, outfile: site + "page.css", external: ["*.ttf", "*.webp"] });

// The markup is filled in here, so that it's there without scripts too
buildSync({ entryPoints: ["src/parts.js"], bundle: true, format: "esm", define: shared.define, outfile: "node_modules/.parts.mjs" });
const parts = await import(pathToFileURL(path.resolve("node_modules/.parts.mjs")));
const html = fs.readFileSync("src/index.html", "utf8").replace(/<!-- ([a-z]+) -->/g, (all, name) => {
  const part = parts[name]; if (part === undefined) throw new Error("no part called " + name);
  return typeof part === "function" ? part() : part;
});
fs.writeFileSync(site + "index.html", html.replaceAll('"HOME', '"' + HOME));
fs.writeFileSync(site + "sitemap.xml", `<?xml version="1.0" encoding="UTF-8"?>
<urlset xmlns="http://www.sitemaps.org/schemas/sitemap/0.9">
${["", "privacy/"].map((p) => `  <url><loc>${HOME + p}</loc></url>`).join("\n")}
</urlset>
`);
fs.writeFileSync(site + "robots.txt", `User-agent: *
Allow: /

Sitemap: ${HOME}sitemap.xml
`);
fs.writeFileSync(site + "install.ps1", fs.readFileSync("src/install.ps1", "utf8").replaceAll("\r\n", "\n").replaceAll("VERSION", release.version).replace("SCRIPT", release.script).replace("ADDRESS", release.installer).replace("HASH", release.sha256));
fs.writeFileSync(site + "LICENSES.txt", "three.js\n\n" + fs.readFileSync("node_modules/three/LICENSE", "utf8"));
console.log(Math.round(fs.statSync(site + "page.js").size / 1024) + " KB of script");
