// Renders the film twice, wide and tall for phones, and puts both on the site.
//   node render.mjs            the finished films
//   node render.mjs --draft X  quick versions in folder X, nothing on the site changes
// Needs ffmpeg and the HyperFrames skill. It works in a temporary folder because Windows paths here get too long.
import fs from "node:fs";
import os from "node:os";
import path from "node:path";
import { execFileSync } from "node:child_process";

const here = import.meta.dirname, draft = process.argv.indexOf("--draft");
const out = draft > 0 ? path.resolve(process.argv[draft + 1]) : path.join(here, "..", "site", "video");
const cli = path.join(os.homedir(), ".claude", "skills", "hyperframes", "scripts", "plugin-cli.mjs");
const work = fs.mkdtempSync(path.join(os.tmpdir(), "film-"));
const run = (program, args) => execFileSync(program, args, { cwd: work, stdio: ["ignore", "ignore", "inherit"] });

for (const part of ["assets", "compositions", "hyperframes.json", "meta.json", "package.json"]) fs.cpSync(path.join(here, part), path.join(work, part), { recursive: true });
fs.mkdirSync(out, { recursive: true });
const wide = fs.readFileSync(path.join(here, "index.html"), "utf8");
// The scenes rearrange themselves when the picture is taller than it is wide
const taller = (text) => text.replaceAll('data-height="1080"', 'data-height="1350"').replaceAll("height=1080", "height=1350").replaceAll("height: 1080px", "height: 1350px").replaceAll('data-width="1920"', 'data-width="1080"').replaceAll("width=1920", "width=1080").replaceAll("width: 1920px", "width: 1080px");

for (const name of ["shushit", "shushit-tall"]) {
  fs.writeFileSync(path.join(work, "index.html"), name === "shushit" ? wide : taller(wide));
  if (name === "shushit-tall") for (const scene of fs.readdirSync(path.join(work, "compositions"))) {
    const file = path.join(work, "compositions", scene);
    fs.writeFileSync(file, taller(fs.readFileSync(file, "utf8")));
  }
  const master = path.join(work, name + ".mp4");
  run(process.execPath, [cli, "render", "-o", master, "--fps", "30", "--quality", draft > 0 ? "draft" : "high", "--quiet"]);
  const film = path.join(out, name + ".mp4");
  run("ffmpeg", ["-loglevel", "error", "-y", "-i", master, "-i", path.join(work, "assets", "music.m4a"), "-map", "0:v", "-map", "1:a", "-c:a", "copy", "-c:v", "libx264", "-preset", "veryslow", "-crf", "25", "-pix_fmt", "yuv420p", "-movflags", "+faststart", film]);
  run("ffmpeg", ["-loglevel", "error", "-y", "-ss", "0", "-i", film, "-frames:v", "1", "-c:v", "libwebp", "-quality", "82", path.join(out, name + ".webp")]);
  console.log(name, Math.round(fs.statSync(film).size / 1024) + " KB");
}
fs.rmSync(work, { recursive: true, force: true });