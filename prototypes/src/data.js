// Everything the pages say that isn't part of a scene. The apps are made up; the stories and the names are real.
export const APPS = [
  { name: "Web Browser", kind: "Browser", hue: "#2F7DE1", icon: '<circle cx="12" cy="12" r="9"/><path d="M3 12h18M12 3c5 5 5 13 0 18M12 3c-5 5-5 13 0 18"/>', uses: { m: "Yesterday, 15:10", c: "Yesterday, 15:10", l: "Today, 12:32", s: "3 days ago" } },
  { name: "Video Calls", kind: "Calls", hue: "#13A085", icon: '<rect x="2.5" y="6" width="13" height="12" rx="2.5"/><path d="M15.5 11l6-3.500v9l-6-3.500"/>', uses: { m: "Today, 11:05", c: "Today, 11:05", s: "2 days ago" } },
  { name: "Wallpaper Changer", kind: "Unknown", hue: "#D9437F", maker: "Unknown, and not signed", icon: '<rect x="3" y="3" width="15" height="15" rx="3"/><path d="M4 16l5-5 7 7M21 7v11a3 3 0 0 1-3 3H7"/><circle cx="13" cy="8" r="1"/>', uses: { m: "Yesterday, 21:48" } },
  { name: "Weather", kind: "Windows", hue: "#C97F0A", icon: '<circle cx="12" cy="12" r="4"/><path d="M12 3v1.500M12 19.500v1.500M3 12h1.500M19.500 12H21M5.600 5.600l1 1M17.400 17.400l1 1M5.600 18.400l1-1M17.400 6.600l1-1"/>', uses: { l: "Today, 09:15" } },
  { name: "Block Puzzle", kind: "Game", hue: "#E56F2A", icon: '<rect x="2" y="6" width="20" height="12" rx="6"/><path d="M6 12h4M8 10v4"/><circle cx="15" cy="13" r=".7"/><circle cx="18" cy="11" r=".7"/>', uses: { l: "3 days ago" } },
  { name: "Screen Recorder", kind: "Recording", hue: "#D9433B", icon: '<rect x="3" y="4" width="18" height="13" rx="2"/><path d="M8 21h8M10 17v4M14 17v4"/>', uses: { m: "2 days ago", s: "Yesterday, 18:05" } },
  { name: "AI Assistant", kind: "Assistant", hue: "#4957D8", icon: '<path d="M12 3a9 9 0 1 1-4.300 16.900L3 21l1.100-4.700A9 9 0 0 1 12 3zM8.500 10.500h7M8.500 14h4"/>', uses: { m: "4 days ago" } },
  { name: "PDF Converter", kind: "Other", hue: "#B5423A", maker: "Unknown, and not signed", icon: '<path d="M14 3H7a2 2 0 0 0-2 2v14a2 2 0 0 0 2 2h10a2 2 0 0 0 2-2V8zM14 3v5h5"/>', uses: { c: "5 days ago" } },
];
export const THINGS = { m: "microphone", c: "camera", l: "location", s: "screen" };
export const KINDS = { Browser: "Browser", Calls: "Calls and messages", Unknown: "Not recognised", Windows: "Part of Windows", Game: "Game", Recording: "Recording", Assistant: "AI assistant", Other: "Other apps" };
const PLURAL = { Browser: "browsers", Calls: "calling apps", Unknown: "unrecognised apps", Windows: "parts of Windows", Game: "games", Recording: "recording apps", Assistant: "AI assistants", Other: "this kind of app" };
export const RULES = {
  Relaxed: { Browser: "mcls", Calls: "mcls", Recording: "mcls", Assistant: "mcls", Game: "m", Windows: "mcls", Other: "mcls", Unknown: "" },
  Balanced: { Browser: "mcls", Calls: "mcs", Recording: "mcs", Assistant: "mc", Game: "m", Windows: "mcls", Other: "", Unknown: "" },
  Strict: { Browser: "mc", Calls: "mc", Recording: "ms", Assistant: "m", Game: "", Windows: "l", Other: "", Unknown: "" },
};
/** What an app used that this preset doesn't expect, as letters. */
export const odd = (app, preset) => Object.keys(app.uses).filter((k) => !RULES[preset][app.kind].includes(k));
export const reason = (app, preset) => {
  const off = odd(app, preset).map((k) => THINGS[k]), list = off.length > 1 ? off.slice(0, -1).join(", ") + " and " + off[off.length - 1] : off[0];
  return off.length ? list[0].toUpperCase() + list.slice(1) + (off.length > 1 ? " aren't" : " isn't") + " expected for " + PLURAL[app.kind] + "." : "Nothing unusual. This is what " + PLURAL[app.kind] + " normally use.";
};
export const STORIES = [
  ["Your location became an ad.", "The FTC said InMarket didn't fully tell people their location would be used for targeted ads. It's now banned from selling precise locations.", "InMarket, 2024", "https://www.ftc.gov/news-events/news/press-releases/2024/05/ftc-finalizes-order-inmarket-prohibiting-it-selling-or-sharing-precise-location-data"],
  ["Your antivirus sold your browsing.", "The FTC said Avast collected people's information and sold it without their consent. Avast agreed to pay $16.5 million.", "Avast, 2024", "https://consumer.ftc.gov/consumer-alerts/2024/02/software-provider-avast-will-pay-165-million-compromising-consumers-privacy"],
  ["Your private answers became ads.", "The FTC said BetterHelp shared health answers with Facebook, Snapchat and others, after promising privacy. It agreed to pay $7.8 million.", "BetterHelp, 2023", "https://www.ftc.gov/news-events/news/press-releases/2023/07/ftc-gives-final-approval-order-banning-betterhelp-sharing-sensitive-health-data-advertising"],
  ["Your security camera had an audience.", "The FTC said Ring gave staff and contractors access to customers' private videos. Customers got over $5.6 million back.", "Ring, 2023", "https://www.ftc.gov/news-events/news/press-releases/2024/04/ftc-sends-refunds-ring-customers-stemming-2023-settlement-over-charges-company-failed-block"],
];
export const FACTS = [
  ["Reads", "Which apps can use your mic, camera, location and screen, and when they last did."],
  ["Sends", "Nothing, unless you click to search the web for an app's name."],
  ["Changes", "Nothing in Windows. It can't block an app."],
  ["Saves", "Your choices, in one small file on your PC."],
];
export const ASKS = [
  ["When can I get it?", "Soon. It will be in the Microsoft Store. It's free, and it needs Windows 11."],
  ["What do the first 1,000 people get?", "Lifetime free access to everything we add to Shushit, including features that others will pay for. The scanner itself is free for everyone."],
  ["Does it block apps?", "No. It shows you what happened and explains it. To change something, it opens the right page in Windows Settings."],
  ["Can it show every use?", "No. Windows keeps only the latest time each app used something, and it doesn't record every kind of screen capture."],
  ["Why does it open Windows Settings?", "Shushit uses Settings to check access. If Settings is already open, Shushit closes it first. You can choose to be asked."],
  ["Can I set my own rules?", "Yes. Choose a preset, then fine-tune it for individual apps."],
];
export const NAMES = ["Chrome", "Discord", "Zoom", "Docker", "Steam", "OBS Studio", "Slack", "Firefox", "Teams", "WhatsApp", "Telegram", "Signal", "Notion", "Spotify", "Valorant", "Fortnite", "Minecraft", "Roblox", "Elden Ring", "Overwatch", "Photoshop", "Blender", "Figma", "Cursor", "ChatGPT", "Claude", "Brave", "Opera", "Vivaldi", "Skype", "Webex", "Audacity", "VLC", "Audition", "Premiere", "DaVinci Resolve", "CapCut", "Illustrator", "Lightroom", "Canva", "Obsidian", "Postman", "GitHub", "PyCharm", "WebStorm", "Rider", "Sublime", "Notepad++", "Unity", "Unreal", "Godot", "Arduino", "Android Studio", "Copilot", "Perplexity", "Ollama", "LM Studio", "Grammarly", "Otter", "Krisp", "Voicemod", "ShareX", "Lightshot", "Snagit", "Camtasia", "Bandicam", "Loom", "TeamViewer", "AnyDesk", "Parsec", "Dropbox", "OneDrive", "Google Drive", "Evernote", "Todoist", "Thunderbird", "Outlook", "Excel", "PowerPoint", "OneNote", "Rocket League", "Apex", "Destiny", "Cyberpunk", "Genshin", "League of Legends", "Dota", "Counter-Strike", "PUBG", "Rust", "Terraria", "Hades", "Stardew", "Palworld", "Baldur", "Starfield", "Witcher", "Skyrim", "Fallout", "Civilization", "Battlefield", "Halo", "Forza", "Epic Games", "Ubisoft", "Battle.net", "Rockstar", "Xbox", "GeForce", "Streamlabs", "VirtualBox", "VMware", "Tailscale", "NordVPN", "ExpressVPN", "Proton", "Bitwarden", "1Password", "KeePass", "Malwarebytes", "Avast", "Norton", "McAfee", "Element", "Viber", "LINE", "Messenger", "Instagram", "TikTok", "Netflix", "iTunes", "Tidal", "Deezer", "Ableton", "Reaper", "Cubase", "GIMP", "Krita", "Inkscape", "LibreOffice", "Zotero", "Duolingo", "MATLAB", "SketchUp", "SolidWorks", "Fusion", "Arc", "Tor", "Thorium", "Waterfox", "LibreWolf", "Zen", "Floorp", "Windsurf", "Zed", "Warp", "GitKraken", "FileZilla", "PuTTY", "WinSCP", "DBeaver", "Wireshark"];
