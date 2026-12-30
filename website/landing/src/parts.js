// Pieces of markup, written into the page when it is built, so they are there without scripts too
import { APPS, THINGS, KINDS, STORIES, FACTS, ASKS, RULES, LIST, odd, reason } from "./data.js";
import { eye, shapes, SHUT, MARKS } from "./eye.js";
const q = (t) => t.replaceAll("'", "\u2019");
const icon = (a) => `<svg class="icon" viewBox="0 0 24 24" style="--hue:${a.hue}" aria-hidden="true">${a.icon}</svg>`;

export const mark = `<svg class="mark" viewBox="0 0 182 40" role="img" aria-label="Shushit"><path d="M3 15Q20 31 37 15M20 23V32.5M9.500 20.500L5.500 27.500M30.500 20.500L34.500 27.500" fill="none" stroke="currentColor" stroke-width="4.200" stroke-linecap="round"/><g transform="translate(-41.500 -11.800)" fill="currentColor"><path d="M101.54 46.09Q98.17 46.09 95.75 44.98Q93.33 43.88 91.32 41.64L95.27 37.73Q96.58 39.24 98.19 40.07Q99.79 40.9 101.92 40.9Q103.86 40.9 104.92 40.2Q105.99 39.51 105.99 38.27Q105.99 37.15 105.29 36.45Q104.59 35.75 103.45 35.25Q102.31 34.75 100.94 34.28Q99.56 33.82 98.21 33.22Q96.85 32.62 95.71 31.71Q94.57 30.8 93.87 29.43Q93.18 28.05 93.18 25.96Q93.18 23.45 94.4 21.63Q95.61 19.81 97.78 18.86Q99.95 17.91 102.77 17.91Q105.64 17.91 108.02 18.92Q110.4 19.93 111.95 21.67L108 25.58Q106.76 24.3 105.5 23.68Q104.25 23.06 102.66 23.06Q101.07 23.06 100.14 23.66Q99.21 24.26 99.21 25.38Q99.21 26.43 99.91 27.07Q100.61 27.7 101.75 28.17Q102.89 28.63 104.26 29.1Q105.64 29.56 106.99 30.18Q108.35 30.8 109.49 31.75Q110.63 32.7 111.33 34.15Q112.02 35.6 112.02 37.73Q112.02 41.64 109.24 43.86Q106.45 46.09 101.54 46.09ZM127.77 45.66V34.94Q127.77 33.47 126.87 32.56Q125.96 31.65 124.56 31.65Q123.59 31.65 122.86 32.06Q122.12 32.46 121.7 33.22Q121.27 33.97 121.27 34.94L118.99 33.82Q118.99 31.61 119.92 29.95Q120.85 28.28 122.51 27.38Q124.18 26.47 126.34 26.47Q128.55 26.47 130.21 27.38Q131.88 28.28 132.79 29.89Q133.7 31.5 133.7 33.63V45.66ZM115.35 45.66V17.56H121.27V45.66ZM145.85 46.09Q143.25 46.09 141.26 45.02Q139.27 43.96 138.15 42.08Q137.02 40.2 137.02 37.77V26.85H142.95V37.69Q142.95 38.66 143.27 39.35Q143.6 40.05 144.26 40.44Q144.92 40.82 145.85 40.82Q147.16 40.82 147.94 39.99Q148.71 39.16 148.71 37.69V26.85H154.63V37.73Q154.63 40.2 153.51 42.08Q152.39 43.96 150.41 45.02Q148.44 46.09 145.85 46.09ZM165.2 46.13Q163.53 46.13 161.93 45.7Q160.32 45.27 158.95 44.48Q157.57 43.69 156.61 42.64L159.97 39.24Q160.9 40.24 162.18 40.8Q163.46 41.37 164.97 41.37Q166.01 41.37 166.57 41.06Q167.13 40.75 167.13 40.2Q167.13 39.51 166.46 39.14Q165.78 38.77 164.73 38.48Q163.69 38.19 162.53 37.84Q161.37 37.5 160.32 36.88Q159.28 36.26 158.62 35.15Q157.96 34.05 157.96 32.35Q157.96 30.53 158.89 29.19Q159.82 27.86 161.52 27.09Q163.22 26.31 165.51 26.31Q167.91 26.31 169.94 27.14Q171.97 27.98 173.25 29.6L169.88 33.01Q168.99 31.96 167.89 31.54Q166.78 31.11 165.74 31.11Q164.73 31.11 164.23 31.4Q163.73 31.69 163.73 32.23Q163.73 32.81 164.38 33.16Q165.04 33.51 166.09 33.78Q167.13 34.05 168.29 34.44Q169.45 34.83 170.5 35.48Q171.54 36.14 172.2 37.24Q172.86 38.35 172.86 40.13Q172.86 42.87 170.79 44.5Q168.72 46.13 165.2 46.13ZM188.49 45.66V34.94Q188.49 33.47 187.59 32.56Q186.68 31.65 185.28 31.65Q184.32 31.65 183.58 32.06Q182.84 32.46 182.42 33.22Q181.99 33.97 181.99 34.94L179.71 33.82Q179.71 31.61 180.64 29.95Q181.57 28.28 183.23 27.38Q184.9 26.47 187.06 26.47Q189.27 26.47 190.93 27.38Q192.6 28.28 193.51 29.89Q194.42 31.5 194.42 33.63V45.66ZM176.07 45.66V17.56H181.99V45.66Z"/><path d="M198.21 45.66V26.85H204.13V45.66ZM210.98 45.66V19.07H216.9V45.66ZM206.72 31.88V26.85H221.16V31.88Z"/><circle cx="201.17" cy="21.06" r="3.9"/></g></svg>`;

// The logo's shut eye in a ring of marks, drawn before any script has loaded
export const waking = () => `<div class="opening" aria-hidden="true"><svg>${shapes(eye(SHUT))}</svg><div>${Array.from({ length: MARKS }, (_, i) => `<i${i % 12 ? "" : ' class="main"'} style="--i:${i}"></i>`).join("")}</div></div>`;
export const lids = () => shapes(eye(SHUT));

export const presets = () => `<fieldset class="presets"><legend>How strict should Shushit be?</legend>${Object.keys(RULES).map((r) => `<label><input type="radio" name="preset" value="${r}"${r === "Balanced" ? " checked" : ""}><span>${r}</span></label>`).join("")}</fieldset>`;

export const detail = (app, preset) => `<div class="detail-top">${icon(app)}<div><h3>${app.name}</h3><p>${KINDS[app.kind]}</p></div></div>
<dl><div><dt>${odd(app, preset).length ? "Why it's flagged" : "Why it's not flagged"}</dt><dd>${reason(app, preset)}</dd></div>
<div><dt>Last used</dt>${Object.entries(app.uses).map(([k, t]) => `<dd class="use${odd(app, preset).includes(k) ? " odd" : ""}"><span>${THINGS[k][0].toUpperCase() + THINGS[k].slice(1)}</span><span>${t}</span></dd>`).join("")}</div>
${app.maker ? `<div><dt>Made by</dt><dd>${app.maker}</dd></div>` : ""}</dl>`.replaceAll("'", "\u2019");

export const ledger = () => `<div class="ledger" data-ledger data-ui>
<div class="ledger-main"><table><caption>Made-up apps, and when each last used something</caption><thead><tr><th scope="col">App</th>${Object.values(THINGS).map((t) => `<th scope="col">${t[0].toUpperCase() + t.slice(1)}</th>`).join("")}</tr></thead><tbody>
${APPS.map((a, i) => `<tr data-app="${i}"><th scope="row"><button type="button" aria-pressed="${i === 2}">${icon(a)}<span>${a.name}</span></button></th>${Object.keys(THINGS).map((k) => `<td data-k="${k}"${k === Object.keys(a.uses)[0] ? ' class="first"' : ""} data-label="${THINGS[k]}">${a.uses[k] ? `<span>${a.uses[k]}</span>` : ""}</td>`).join("")}</tr>`).join("\n")}
</tbody></table></div><div class="detail" data-detail aria-live="polite">${detail(APPS[2], "Balanced")}</div></div>`;

const SUMS = ["Banned", "$16.5m", "$7.8m", "$5.6m"];
export const stories = () => STORIES.map(([h, t, who, url], i) => `<li class="story rise"><b class="sum" aria-hidden="true">${SUMS[i]}</b><h3>${q(h)}</h3><div><p>${q(t)}</p><a href="${url}">${who}</a></div></li>`).join("\n");
export const facts = () => `<dl class="facts">${FACTS.map(([a, b]) => `<div class="rise"><dt>${a}</dt><dd>${q(b)}</dd></div>`).join("")}</dl>`;
export const asks = () => ASKS.map(([a, b], i) => `<details name="asks"${i ? "" : " open"}><summary>${q(a)}<svg viewBox="0 0 24 24" aria-hidden="true"><path d="M4 9Q12 18 20 9"/></svg></summary><p>${q(b)}</p></details>`).join("\n");
/* global RELEASE */
const soon = "<span class=\"soon\">Coming soon</span>", command = `irm ${RELEASE.script} | iex`;
export const places = () => `<li class="place main rise"><h3>Installer</h3><p>The full version. You don\u2019t need to be an administrator.</p>
${RELEASE.online ? `<a class="btn" href="${RELEASE.installer}">Download for Windows</a>` : soon}
${RELEASE.online ? `<div class="fine"><p>Windows will probably warn you, because we haven\u2019t signed Shushit yet. Choose <b>More info</b>, then <b>Run anyway</b>.</p>
<p>Test version ${RELEASE.version}, ${(RELEASE.bytes / 1e6).toFixed(1)}&nbsp;MB. SHA-256 checksum:<br><code>${RELEASE.sha256.toLowerCase()}</code></p></div>` : ""}</li>
<li class="place rise"><h3>Prefer the terminal?</h3><p>Use PowerShell or Terminal, not Command Prompt.</p>
${RELEASE.online ? `<div class="command"><code id="command">${command}</code><button type="button" class="btn" data-copy="command" aria-label="Copy the command">Copy</button></div>
<p class="fine">It checks the download, installs it and opens Shushit. Windows usually doesn\u2019t warn you this way. <a href="${RELEASE.source}">Read the script</a></p>` : soon}</li>
<li class="place rise"><h3>Microsoft Store</h3><p>A simpler version that only looks, and never changes anything.</p>
<a class="btn" href="${RELEASE.store}">Get it from the Store</a>
<p class="fine">Windows won\u2019t warn you, and the Store keeps it up to date.</p></li>`;
export const join = () => `<form class="join" method="post"${LIST ? ` action="${LIST}"` : ""} novalidate><p>The first 1,000 people on the mailing list get lifetime free access.</p><div class="field"><label for="email">Your email address</label><input id="email" name="email_address" type="email" autocomplete="email" placeholder="you@example.com" required aria-describedby="said"><button class="btn">Join</button></div><p class="said" id="said" role="status"></p></form>`;
