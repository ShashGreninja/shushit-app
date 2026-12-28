# Shushit: product spec

The name and logo were chosen on 2026-12-24. The name has not had a trademark check. Written 2026-12-24 from an interview with the founder.

**How to read this:** items marked **[Decided]** came from the interview. Items marked **[Proposed]** are defaults filled in while writing, and can be changed freely. Items marked **[Unverified]** must be tested before anything depends on them.

## 1. Summary

People accept cookies and app permissions without reading them, because refusing takes effort. This product answers on their behalf.

It is a Windows app that finds and removes unnecessary app permissions, watches for unexpected camera, microphone and location use, and controls what websites may ask for. An optional browser extension adds automatic cookie rejection. The user picks one preset, then receives one short summary a week.

**Headline [Decided]:** "Never think about it again."

**Why it could win:** each half already exists. Brave and free extensions handle cookie banners, and O&O ShutUp10 handles Windows permissions. The bet is that one simple product covering both, for people who will not switch browsers or study settings, is worth having. The research for this spec was not exhaustive, so treat the gap as a hypothesis.

**Against antivirus apps:** they are ahead on blocking. [Kaspersky](https://support.kaspersky.com/us/kaspersky-for-windows/82474) and [Bitdefender](https://www.bitdefender.com/consumer/support/answer/2028/) can stop an app reaching the webcam as it happens, and [ESET](https://www.eset.com/us/home/protection-plans/learn-more-about-privacy-protection/) alerts on the webcam and microphone. So never sell this as "tells you who used your camera". They ask whether a program is trusted. We ask whether a trusted program needs what it takes, which is where most everyday data collection happens. We also show the history, cover location and screen, and will answer cookie banners. This comes from their public pages, not from testing them.

**Research:** papers we can build on, and where they disagree with this plan, are in [research-papers.md](research-papers.md).

## 2. Decisions

| Topic | Decision |
|---|---|
| Goal | A real business |
| First platform | Windows desktop |
| Shape | Windows app that works alone, plus an optional extension |
| Browsers | Chrome, Edge, Brave, Opera, Firefox |
| Behaviour | Decide automatically, then report |
| Setup | Three presets: Relaxed, Balanced (preselected), Strict |
| Decision engine | Rules by app category, running on the device |
| First run | Show existing exposure, one-click fix, with undo |
| When a block gets in the way | Prompt at that moment, with one-click allow |
| Ordinary desktop programs | Watch and alert |
| "Accept or pay" walls | Accept, then wipe the site's cookies |
| Reporting | Weekly summary; immediate alerts only for suspicious activity |
| Data | Activity never leaves the device |
| Family sync | Rules only, end-to-end encrypted |
| Free tier | The whole app on your own computer, whatever system it runs (2026-12-28) |
| Paid tier | Family mode only (2026-12-28) |
| Price | Decided after testing |
| Source code | Everything open source |
| If Microsoft adds app prompts | Become the autopilot that answers them |
| Validation | Release a free scanner first |
| Launch | Scanner on the Microsoft Store; full app from our own website, as an unsigned beta first, then signed free through SignPath if it accepts us |
| Builder | One person, full-time |

### Not in v1
- Phones and Macs. iOS offers no way for an app to manage other apps' permissions. Google Play [prohibits](https://support.google.com/googleplay/android-developer/answer/10964491) using its Accessibility API to take autonomous actions, which rules out the obvious Android route.
- Cutting off an app's internet access.
- Kernel drivers.
- Intercepting secure web traffic. It would remove the need for an extension, but would let the app read users' browsing.
- Cloud or on-device AI, and community ratings.

## 3. What Windows allows

These limits shape the product and its marketing.

**Checked on the founder's PC (Windows build 26300, read-only):**

| Permission | Store apps with their own setting | Desktop programs with their own setting | Desktop programs with recorded use |
|---|---|---|---|
| Camera | 11 of 11 | 0 of 3 | 3 of 3 |
| Microphone | 12 of 14 | 0 of 9 | 9 of 9 |
| Location | 11 of 13 | 0 of 12 | 12 of 12 |

The records are in `HKCU\Software\Microsoft\Windows\CurrentVersion\CapabilityAccessManager\ConsentStore`. This is one PC on one build.

**Those usage records are out of date.** Found 2026-12-24 while building the scanner: on this PC, Windows stopped updating them on 18 October 2026. The history moved to a database that only the system account can read. [One developer reports](https://github.com/ClementG91/winsight/pull/203) the same on builds 26200 and 26300 after an October update; no Microsoft source was found.

| Need | Where to get it |
|---|---|
| Past use, for the scanner | The Settings pages. They show every app's ID, switch and last use, without administrator rights |
| Live mic use, for alerts | Windows audio sessions **[Unverified here]** |
| Live camera use, for alerts | The Media Foundation sensor activity monitor **[Unverified here]** |
| Live location use, for alerts | **No source found yet** |

On this build, the Settings page also says every app can get an *approximate* location, and that the switches only control the precise one. Never tell users that "off" hides their location completely.

**Changing a permission, tested 2026-12-24.** Target: Snipping Tool's microphone access, without administrator rights. After each change, Windows itself was asked whether the app had access.

| Method | Stored value | Windows' answer |
|---|---|---|
| Write "Deny" to the registry | Deny | **Still allowed**, after 10 seconds and after an app restart |
| Flip the switch on the Settings page by automation | Deny | **Denied in 142 ms**, and still denied after an app restart |
| Flip it back on | Allow | Allowed in 143 ms |

What this means:
- **Never write these registry values directly.** The app would report "blocked" while access stayed open. The registry route was not retested after a reboot.
- **Operating the Settings page works.** Each switch carries the app's exact ID, so it can be matched without relying on names or language.
- It is a workaround, not an official interface. A Settings window is involved, and a Windows update could break it.
- **Always confirm with Windows after a change** (`AppCapability.CheckAccess`, which was used here on a running app) and report only confirmed results.

**Doing it out of sight, tested 2026-12-24** with Settings already open:

| Settings window | Result |
|---|---|
| Minimised | **Fails.** The switch cannot be found |
| Moved off-screen | **Works** in about 30 ms, including after switching to another Settings page |

Off-screen, Settings still takes keyboard focus on every action, so typing would go to an invisible window:

| Approach | Focus lost per action |
|---|---|
| Nothing special | Until something gives it back (the full 2.5 seconds measured) |
| Marking the window "do not activate" | No improvement |
| Handing focus back immediately | About 15 ms, close to the smallest gap the test could measure |

**Starting Settings from closed, tested 2026-12-24.** This is the usual case for real users. Eight hidden attempts over two runs:

| Question | Result |
|---|---|
| Was the window ever visible? | **No.** 0 ms on screen in every attempt where it was measured |
| Did the permission change? | **5 of 8 attempts.** In two, the switch never appeared; in one, pressing it returned an error |
| How long did a successful change take? | About 0.5 to 1.7 seconds from launch |
| Could focus be handed back? | **Not reliably.** In the second run, each successful change cost 2 to 2.5 seconds of focus, the whole time Settings was open. The 15 ms result above applied only when Settings was already open |
| Were other permissions affected? | No. 70 stored permissions were compared before and after the final run, with none changed |

**Idle-time changes with retries, tested 2026-12-24.** Each change started with Settings closed, ran after at least 15 seconds without input, and was checked with Windows before and after closing Settings. Up to four attempts were allowed.

| Measure | Result |
|---|---|
| Changes confirmed by Windows | **100 of 100** |
| Worked at the first try | 98; the other 2 worked on the second |
| Cause of both failed attempts | Pressing the switch returned an error |
| Time per successful attempt | Median 1.0 second, slowest 1.25 |
| Visible on screen | 0 ms |
| Focus returned to the previous window by itself | 102 of 102 attempts |
| Other permissions changed | 0 of 70 |

This version did not fight for focus while Settings loaded, unlike the earlier 5-of-8 test. That probably explains the improvement, but it was not tested separately.

Limits of this result: one app, one permission, one PC, one sitting. With no failures in 100, the true failure rate could still be up to about 3%. Nobody used the PC during the run, so pausing for a returning user was never exercised.

Design consequences:
- **Make unattended changes only when the user is idle,** and let Settings take focus and give it back naturally.
- **Idle is not the same as absent.** Someone watching a full-screen film gives no input, and losing focus for a second could disturb it. Also skip changes during full-screen video, games, calls and presentations.
- **A locked PC is untested,** and is a common idle state. If changes fail while locked, wait until it is unlocked.
- **Confirm with Windows and retry,** up to four times. After that, tell the user instead of retrying forever.
- Always close the hidden window, including after a failure. A leftover one made the next normal opening of Settings appear off-screen.
- For "Fix all", which the user starts, show Settings or a clear "working" screen. Hiding is unnecessary there.
- **Unexplained side effect:** during the tests, Xbox Game Bar's stored camera entry went from "Prompt" to blank, although no test targeted it. The tests had opened the Camera page, but the cause was not established. Compare every app's permissions before and after each change, not only the one being changed.
- Never move or reuse a Settings window the user has open, including a minimised one. For a scan the user started, close it the way its X button does, then open a fresh one. The user can choose to be asked first. Always-on enforcement still waits, because nobody asked for that change at that moment.
- Put the hidden window back in its original place before closing it. Otherwise Windows remembers the wrong position; this was found and fixed in the scanner.
- Hidden windows that operate Settings may look suspicious to security software. Disclose this behaviour plainly in the app and source.
- Not yet tested: other apps, camera and location, other PCs and Windows versions, and changing many apps in a row.

Scripts and results are in `tests/`.

| Target | See | Block | Notes |
|---|---|---|---|
| Store apps | Yes | Yes, per app, by operating the Settings page | Worked for one app on one PC; direct registry changes do not work |
| Desktop programs (Chrome, Zoom, Discord) | Yes | Not per program | One shared switch per permission, so v1 watches and alerts |
| Website permissions | Needs extension for site names | Likely **[Unverified]** | Through browser policies or the extension |
| Cookie banners | Needs extension | Needs extension | The banner is inside the page |

**Marketing rule:** never claim the app "blocks" desktop programs. Say it "watches" them and "alerts you".

**Changing ground:** Microsoft [announced](https://winbuzzer.com/2026/02/10/microsoft-brings-ios-style-permissions-to-windows-11-xcxwbn/) phone-style permission prompts in February 2026. Per-app camera and microphone prompts for desktop programs are [confirmed by Microsoft](https://techcommunity.microsoft.com/blog/windows-itpro-blog/giving-you-more-control-over-camera-microphone-and-location/4559374) on 23 September 2026, along with location. They are in the Experimental Insider channel, with a prompt the first time a newly installed app asks. There is no general release date, and nothing about letting other apps manage them.

Once that reaches everyone, "not per program" in the table above stops being true. The full app might then switch desktop programs off the way it does Store apps **[Unverified]**. Test it on an Experimental build before designing version 1.

**Checked again 2026-12-27:**
- [Windows Report](https://windowsreport.com/?p=1514022) says it has reached a Beta build. There is still no general release date. The founder's PC, build 26300.10251, stores no choice for single desktop programs yet.
- Microsoft says existing programs keep the access they had, and newly installed ones ask. So a PC full of old programs stays open until someone goes through the list, which is what Shushit is for.
- Test builds reportedly drop the shared "Let desktop apps access" switch. Shushit reads that switch, and skips switches on desktop programs. **Both need changing before this reaches everyone,** and need a real page from such a build to test against.
- **Update, later the same day:** Microsoft now says "over the next couple of months", and an admin policy that denies single signed apps may work sooner. See [desktop-app-control-research.md](desktop-app-control-research.md).
- Until then there are two other ways. A driver of our own, which "Not in v1" rules out, or turning the shared switch off for every desktop program at once. Muting one program's microphone doesn't work: [Windows ties it to the whole microphone](https://learn.microsoft.com/en-us/windows/win32/api/audioclient/nn-audioclient-isimpleaudiovolume).

## 4. User experience

### 4.1 First run
1. Install and open. No account.
2. The app scans locally and shows a plain result, for example: "9 apps can use your location. 6 don't seem to need it."
3. The user picks a preset. Balanced is preselected.
4. **Fix all** applies the preset. The user can expand the list and untick items first.
5. A result screen separates "Switched off", "Watching" and "Needs you". **Undo all** stays available.
6. The app lists the browsers it found and offers cookie protection for each. The user approves the extension inside each browser. Skipping is fine.

The scan must be useful before asking for administrator rights. Request them only when a chosen feature needs them, and say why.

### 4.2 Presets [Proposed contents]

| | Relaxed | Balanced | Strict |
|---|---|---|---|
| Store apps | Turn off access that is clearly unrelated | Allow only what the app's category needs | Turn everything off until allowed |
| Unknown apps | Leave, and list in the summary | Turn off camera, mic and location | Turn everything off |
| Website location, camera, mic | Site may ask | Site may ask only after the user clicks something relevant | Blocked until allowed |
| Website notifications | Blocked | Blocked | Blocked |
| Optional cookies | Reject | Reject | Reject |
| Accept-or-pay walls | Accept, then wipe | Accept, then wipe | Ask the user |
| Desktop program alerts | Unknown programs only | Unexpected for the category | Every first use |

The Strict row for accept-or-pay walls departs from the general decision, because saying "yes" to tracking contradicts what a Strict user chose. Confirm this.

### 4.3 When a block gets in the way
- Applies to Store apps and websites, where something was really blocked.
- Only prompts if the affected app or site is in front of the user.
- Offers **Allow this time**, **Always allow** and **Keep blocked**. With no answer, it stays blocked.
- One prompt per app and permission per session.
- Detecting a blocked attempt by a Store app is **[Unverified]**. If it cannot be done, the tray menu offers "Something not working?" with recent blocks and one-click undo.

When a switched-off permission comes back on, always-on enforcement waits for a pause in use. Until then, show "This app got microphone access back" with a **Fix now** button, which makes the change straight away.

### 4.4 Alerts for desktop programs
Example: "Notepad Helper started using your microphone. We don't expect that from this kind of app."

- Actions: **This is fine**, **Open settings**, **Learn more**.
- Access has already started when the alert appears, and the wording must not hide that.
- A website using the mic appears to Windows as the browser. Naming the site requires the extension.

### 4.5 Cookie banners
1. Recognise the banner and choose the most private option.
2. If rejection is not offered, detect an accept-or-pay wall.
3. For a wall, accept, then clear that site's cookies and stored data when its last tab closes.
4. If the banner is not recognised, leave it alone. Never guess.

Edge cases:
- **Signed-in users:** wiping would sign them out. Do not wipe a site the user has marked "Keep me signed in"; offer this the first time it matters.
- **Limits:** wiping does not undo data already sent to the site while it was open. Say so in the help text.
- **Broken page:** the extension menu has "Pause on this site", which also reloads the page.
- **Private windows:** off unless the user allows the extension there. Never record history from them.

### 4.6 Weekly summary
One notification a week, opening a page with:
- cookie requests refused
- walls **accepted and then wiped**, counted separately and never as "refused"
- app permissions switched off or restored
- unexpected camera, mic or location use
- anything that needs the user

If nothing happened, send nothing. Use only counted events, with no estimated or inflated numbers.

### 4.7 Uninstalling
Offer to restore the original permissions, and remove every browser setting the app created. The app must never leave a browser locked in a state the user cannot change.

## 5. Decision rules

Each app gets a category from a signed list shipped with the product. A match uses the publisher's signature or package identity, not only the file name, since names are easy to fake.

| Category | Camera | Mic | Location | Contacts |
|---|---|---|---|---|
| Video calls | Yes | Yes | No | Optional |
| Maps and weather | No | No | Yes | No |
| Browser | Yes, managed per site | Yes, managed per site | Yes, managed per site | No |
| Games | No | Optional | No | No |
| Voice recorder | No | Yes | No | No |
| Utilities | No | No | No | No |
| Unknown | By preset | By preset | By preset | By preset |

"Optional" means off, with a prompt when needed.

**Order of precedence:** the user's own choice, then family rules, then the preset and category rule, then the unknown-app default.

**Every decision stores a reason** in plain language, such as "Games don't usually need your location". If the product cannot explain a decision, it must not make it.

**Rule updates** are downloaded as one signed file, the same for everybody. The request must not include installed apps or visited sites. An update may not override a user's choice. If the signature check fails, keep the previous rules.

## 6. Architecture

```
Windows app (tray + dashboard)
 |- Scanner       reads the Settings pages
 |- Watcher       notices live camera and mic use (location: no source yet)
 |- Rules engine  decides and records why
 |- Enforcer      applies and undoes changes
 |- Local store   settings, history, undo log
 |- Elevated helper   only for browser policies; runs on demand
 |
 +-- local connection --> Browser extension
                           |- Cookie banner handler
                           |- Site permission handler
                           |- Wipe-on-close
```

**Technology [Proposed]:**
- App: C# and .NET, for direct access to Windows features.
- Extension: TypeScript, one codebase with small per-browser differences.
- Connection: the browsers' native messaging feature, restricted to the product's own extension ID.
- Cookie rules: start from [DuckDuckGo's autoconsent](https://www.github.com/duckduckgo/autoconsent), licensed MPL-2.0. Its page doesn't mention Consent-O-Matic rules, so don't count on those.
- Store: local SQLite database, readable only by the user's Windows account.

**Website permissions, two routes:**
1. With the extension: use the browser's own site-settings feature where available. Firefox support differs and needs its own check.
2. Without it: use the [policies Chrome reads from the registry](https://support.google.com/chrome/a/answer/9131254?hl=en), and their equivalents. **[Unverified]** on home PCs. These are likely to need administrator rights and may show a "managed by your organization" message, which would alarm users unless explained first.

If a policy already exists, for example on a work PC, do not touch it. Tell the user that their organisation controls that setting.

**Extension without the app:** cookie rejection still works, using the Balanced preset.
**App without the extension:** everything except cookies and site names works.

### Stored data
| Record | Fields |
|---|---|
| App | identity, publisher, category |
| Decision | app or site, permission, result, reason, rule version, time |
| Change | setting, old value, new value, time, undone or not |
| Usage | app, permission, start, end |
| User rule | app or site, permission, choice, expiry |

History is kept for 30 days on the free tier **[Proposed]**. Users can delete it at any time.

## 7. Privacy and security

- **The promise:** "Your activity never leaves your device." Not "nothing leaves", because family rules and update checks do.
- No analytics, accounts or advertising in the free tier.
- Problem reports are written by the user, who sees the exact contents before sending. There is no automatic reporting.
- Family sync carries rules only. Keys stay on the devices, so the server cannot read the contents. It still sees that an account exists, when it syncs and from which address; the privacy policy must say so.
- **Family rules can reveal activity.** A rule for a specific site or app shows someone uses it. Sync only presets and rules the user marks as shared.
- **Misuse:** family controls must not become a way to spy on a partner. Every managed PC shows who manages it, can leave at any time, and never exposes its history.
- Sign all releases and rule files, and keep the signing key off the development PC.
- Anything running on the PC may try to talk to the app. The elevated helper accepts only a short fixed list of actions, never arbitrary commands or registry paths.

## 8. Business

### Free and paid
**Decided 2026-12-28.** This replaces the earlier plan, which also charged for always-on enforcement, custom rules and full history.

| Free | Paid |
|---|---|
| Everything on your own computer: scan, switching off, Shush mode, "Keep things off", rules, alerts, history, websites and the extension | Family mode: looking after several people's computers, with shared rules |

- **Charge for the service, not the code.** Family mode needs a server that somebody has to run.
- **Never charge by operating system.** Linux and Mac versions follow the same split.
- **Never move something from free to paid.** Say from the first release that family mode will be a paid extra.
### Main tension: everything open source, but paid features
Anyone could build a copy with paid features unlocked, so nothing that runs only on the user's own PC is paid.
- **Family mode's code inside the app is open too.** SignPath signs nothing with closed parts in it. People pay for the service behind it.
- **Never sell the same code under a second, commercial licence.** SignPath rules that out.
- Protect the name and logo as trademarks, so copies cannot pose as the original.
- The app is under GPL 3, which requires modified versions to stay open **[Chosen 2026-12-28, can still change until the source is published]**. AGPL for the sync server **[Proposed]**. Check compatibility with reused cookie rules.
- Accept that some technical users will never pay. They bring trust and contributions.

### Launch
**The scanner goes on the Microsoft Store.** [Signing is free there and people see no security warning](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options). `store/package.ps1` builds the package. Installed on the test PC on 2026-12-24, it found exactly what the normal build found, carried over the old settings and changed no permission.
- **On a second PC,** a friend's, the scan finished, the times matched Windows Settings, and Settings worked normally afterwards. They learned that Docker had used their location. Their Windows version is not confirmed yet.
- **It could be rejected.** [Rule 10.2.8](https://learn.microsoft.com/en-us/windows/apps/publish/store-policies) wants "supported methods" and consent for changing Windows settings or the "settings UI". The scanner changes no permission, but it closes Settings, opens it off-screen and blocks input to it. If it is refused, the same scanner goes on the website.
- **The account must be the founder's.** Microsoft checks an ID and a selfie. Registration is free for individuals in most countries; India was not confirmed.
- **The privacy policy** is at https://shashgreninja.github.io/shushit-site/privacy/, since the rules always ask desktop apps for one. Update it before the app handles information any differently.
- **The Store page** is written in `store/listing/`. The scanner goes live by itself as soon as it passes review.
- **Versions** can't start with 0 and must end with 0, so the first release is 1.0.0.0.
- **Icons:** the package has one size of each. Sharp icons at every screen scaling need Microsoft's packaging tools.

**The full app comes from our own website,** as an installer. It has to press switches in Windows Settings through accessibility tools, which the Store rules probably don't allow. The founder doesn't want to pay for a certificate now **[Decided 2026-12-28]**. The order:
1. **An installer,** with an uninstaller that ends Shush mode first and removes everything Shushit added **[Built 2026-12-28]**. One file, no administrator, about 700 KB. Tried on the founder's PC only. The command line and the browser extension aren't in it yet.
2. **An unsigned beta** for 10 to 20 people we know. Windows warns them, and they have to choose "Run anyway". PCs with Smart App Control on may refuse it.
3. **Fix what they find,** then publish the source and release to everyone.
4. **Apply to [SignPath](https://signpath.org/terms).** It is free, but everything must be open source, already released and known to some people. It can refuse, end it without notice, or cancel the certificate for past releases too. Windows would name SignPath Foundation as the publisher. Its terms say nothing about paid services, so **ask before relying on it**.
5. **Buy our own certificate** once family mode earns money, about $150 to $300 a year. The warning may come back for a while after the change **[Inferred]**.

Checked again on 2026-12-28:
- **A Store package can't hold the full app as it is.** [What it writes for the current user stays private to the package](https://learn.microsoft.com/en-us/windows/msix/desktop/flexible-virtualization), so browsers wouldn't find the link to the extension and Windows wouldn't start Shushit after a restart in Shush mode **[Inferred, not tried]**. A special permission lifts that, and it has to be justified to Microsoft.
- **An ordinary installer can be listed in the Store too,** but [it has to be signed, installed silently and hosted by us](https://learn.microsoft.com/en-us/windows/apps/publish/publish-your-app/msi/app-package-requirements), and the same Store rules apply.
- **Signing from India:** Microsoft's $9.99 a month service [takes individuals only from the USA and Canada](https://learn.microsoft.com/en-us/azure/artifact-signing/quickstart). That leaves an ordinary certificate, or SignPath.
- **No certificate removes the download warning straight away.** [Even the expensive kind stopped doing that in 2024](https://learn.microsoft.com/en-us/windows/apps/package-and-deploy/code-signing-options). It goes once enough people have installed it, so always sign with the same name.
- **"Open in Shush mode" on right-click [Built 2026-12-28].** The installer adds it for programs and shortcuts, under "Show more options" on Windows 11. The short menu needs [a separate signed component](https://learn.microsoft.com/en-us/windows/apps/desktop/modernize/integrate-packaged-app-with-file-explorer). It would use the same code as "Until an app closes".

### Pricing test
Nobody has shown yet that they would pay. **Before building family mode,** ask the mailing list whether they would use it and what for. Then offer different prices (yearly or one-time) as a pre-order, and compare **actual purchases**, not survey answers.

### Legal checks before launch
- Whether accepting consent walls for users creates problems for the user or the company. Setup must make this behaviour clear.
- Extension store rules on data use and on clicking consent dialogs.
- Regulation could shrink the cookie problem. California will [require browsers to offer an opt-out signal](https://iapp.org/news/a/california-governor-signs-new-law-requiring-in-browser-opt-out-preference-signal) from 1 January 2027. An EU browser-level consent proposal has reportedly been [dropped from the Council's text](https://inimino.org/eu-strips-article-88b-cookie-banners-stay/), though Parliament has not settled its position. The extension should also send the Global Privacy Control signal.

## 9. Build plan

Each phase must earn the next one.

### Phase 0: Technical tests
Answer these with throwaway code, on normal home PCs running both the current public Windows release and a preview build:
1. Can the app reliably change a Store app's permission, and does Windows keep the change? **Partly answered:** yes through the Settings page, no through the registry (section 3). **The proposed pass mark, 99 of 100 hidden changes confirmed by Windows, was met on one PC with 100 of 100,** using idle-time changes and retries. Still to test: a locked PC, a user returning mid-change, many different apps in a row, surviving a reboot, and the current public Windows release.
2. Can it notice camera, mic and location use within about two seconds? The old registry records can no longer answer this; use the live sources in section 3.
3. Can it detect that a Store app was blocked?
4. Do Chrome, Edge, Brave, Opera and Firefox obey policies on a home PC, and what does the user see?
5. How many cookie banners do the existing open rules handle, across 100 popular sites in the target countries?

**If the rest of test 1 fails,** the app becomes a guide that opens the right Settings page, and "never think about it again" is no longer true for app permissions. Reconsider the product before continuing.

### Phase 1: Free scanner
A read-only tool showing which apps can use, and recently used, the camera, mic, location and screen. It asks for no administrator rights and changes nothing. It later becomes the first-run screen.

**Status:** seventh version built on 2026-12-24 in `src/Scanner`.

- **Pages:** Overview, Apps, Rules and Settings. Overview is a dark dashboard of cards and charts; Apps is one table, filtered by permission, with a panel at the side for one app's details. Dark is the default, and light is a setting.
- **One set of sizes:** four text sizes (12, 14, 20 and 34), one font (Outfit), and the same card corners, padding and gaps on every page. They live in `Pieces.cs` and `MainWindow.xaml`, so new pages should be built from those parts.
- **Charts:** they count each app's latest use, because that is all Windows keeps. They show when apps were last active, not how often. Never label them as totals.
- **Wording:** one short sentence per fact. Say why an app is flagged, not how the rules work.
- **During a scan:** a progress bar and the step it is on. No promised time, since that depends on the PC.
- **Rules:** the three presets decide which kinds of app are expected to use what. Anything else is pointed out as "worth a look". The rules look only at the kind of app and the permission, never at behaviour, and the presets are our own judgement rather than data. Every rule can be changed. Any app can also get its own rules, which win over its kind and survive a change of preset; "This is fine" makes one. The "?" names the rule behind each flag. Rules never block anything in the scanner, and the page says so.
- **Who asked, for shared helpers like COM Surrogate:** shown only for programs marked `Helper` in `KnownApps.txt`. Windows doesn't record it, and the parent process is always a Windows service. The "?" shows what else Windows logged within three seconds, as a clue rather than proof. On the test PC, Windows Backup finished in the same second as COM Surrogate's location use. The full app could do better by watching live, when the helper's command line names the component it is running.

- **Screen capture:** read from two Settings pages, one for capturing without asking and one for capturing without the coloured border Windows draws as a warning. On the test PC only the second had any uses. Older ways of capturing leave no record, so the app says the list can have gaps. Where Windows has no such page, it says "Not available" and never shows zero.
- **What to add next:** website permissions, then apps that start with Windows. Leave out contacts, calendar, email and files: desktop programs can usually reach them without asking and nothing is logged, so any number would be false comfort. Only add a permission the scanner can report truthfully.
- **Typing during a scan:** the hidden Settings window holds the keyboard for about 8 seconds and opens with a real switch focused, so a stray key could have changed a permission. The scan now turns off all input to that window: 44 test key presses moved nothing. Those keys are lost, so the loader warns about it. Handing the keyboard back instead made Settings stop loading. Closing the scanner mid-scan puts Settings back, and the next scan repairs it after a crash.
- **One list:** a row per app, with its latest microphone, camera, location and screen use.
- **Periods:** 7 days (the default), 30 days, 1 year and all time. Windows only gives each app's *latest* use, so one scan covers every period and switching is instant. Older uses come from the out-of-date registry records in section 3; on the test PC they reach back to July 2026.
- **"?" on each app:** says what it is, who made it and why it might need the permission. It works offline from the file's own details and `KnownApps.txt`.
- **Web search:** a button opens the browser with only the file name and maker, never the folder, which can contain the user's name.
- **No AI lookup yet:** a key shipped inside an open-source app is public, and OpenRouter's free limit is shared by the whole account (50 requests a day, or 1,000 after buying credits). It would need a small server of ours, and would send app names off the device, so it must be opt-in.

Before release it still needs testing on other PCs, the current public Windows release and a non-English Windows, plus a signed build, a trademark check on the name, and a way to send feedback.

Because there are no analytics, measure with downloads, voluntary feedback, an optional email list and 10 to 15 user conversations.

**Continue if [Proposed]:** at least 1,000 downloads in the first month, at least 100 people join the list for the full version, and most people interviewed are surprised by something it found. **Set the final numbers before launch,** so the result cannot be explained away.

### After the scanner launches
The founder's list, 2026-12-24 **[Decided]**. The order is **[Proposed]**, and building the full app still waits for the scanner's results.

| Order | What | Notes |
|---|---|---|
| 1 | A bigger list of known apps | Shushit had no entry for Docker, which the first outside tester noticed. **Built** on `feature/more-apps` as version 1.0.1.0, with a kind for developer tools. Send it once 1.0.0.0 is live |
| 2 | Our own website, then the full app | Start with a page and an email list. The app is Phase 2 |
| 3 | A command-line version | Easiest once scanning is separated from the window, which the full app needs anyway. A scan would still open Settings, so it needs a signed-in desktop |
| 4 | Live updates for each website, not just the browser | Needs the extension, because Windows only sees the browser. Build it with cookie rejection, Phase 3 |
| 5 | Family mode | Rules only, encrypted. Needs a server, so it stays last in Phase 4 |
| 6 | Other systems, Linux first | Close to a new product: the window and the scan are both Windows-only. What Linux records about app use is **[Unverified]** |

### Phase 2: Windows app v1
Presets, one-click fix, undo, watcher, alerts, weekly summary, website permissions, signed updates, clean uninstall.

**Status, 2026-12-26:** built locally, each part on its own branch, each branch starting from the one before: `feature/switch-off`, `feature/first-run`, `feature/site-permissions`, `feature/site-names`, `feature/clear-on-leaving`, `feature/start-and-restore`, `feature/cookie-check`, `feature/starts-with-windows`, `feature/cli-more`, `feature/keep-it-off`. The last one holds everything. None of it is in the Store version, which stays on `feature/scanner`.

- **Two versions from one source.** `build.ps1` makes the full one, `build.ps1 -Store` the one that can't change anything.
- **Access page:** what is on but not expected, ticked and ready to switch off, with the reason; the preset; every change so far, with undo. It is the first thing a new user sees after the first scan.
- **How a switch is pressed:** in Windows Settings, held off-screen. The change is written down before it is made, and only a fresh scan decides whether it worked.
- **Tested on the real thing:** Snipping Tool's microphone, off and on again, with all 70 stored permissions the same afterwards. The same journey through the app's own buttons (`tests\journey.ps1`) passed on 2026-12-27: switch off, then "Put it all back". Its first run found that "Put it all back" said it was done without doing it, which is fixed.
- **Several at once:** four switches for two apps, on three Settings pages, went off in 6 seconds and came back in 6 with "Undo all" (`tests\several.ps1`, 2026-12-27). All 70 stored permissions were the same afterwards. One run on one PC; longer lists are untested.
- **A locked PC can't scan or switch.** Windows pauses Settings behind the lock screen. The app says so.
- **"Not decided yet" counts as off** in Windows, so undo never gives an app more than it had.
- **When something comes back on:** looked at every 30 seconds while watching. It tells the user once. It switches it off again only if "Keep things off" is on (Phase 4).
- **Website permissions** went through the extension (route 1). Browser policies (route 2) were not needed.
- **Uninstalling:** "Put it all back" in Settings undoes every switch, stops watching and starting with Windows, and removes the link with the browser.
- **Starts with Windows:** the Access page lists what starts by itself, and which of those apps used something. It only reads. Changing it opens Windows' own page.
- **What watching costs,** measured with `tests\watching-cost.ps1` on one PC: 63 ms of processor time in 46 seconds (0.14% of one core), 64 MB of memory, and no network connections. That is a short look, not the week of normal use section 10 asks for.
- **Command line:** also `sites`, `starts` and `changes`.
- **Websites page,** built 2026-12-27 because the founder missed the sites inside Chrome's details: one row per site, the same table and filters as Apps, and it follows along while open. `tests\websites.ps1` tries it in the real app with made-up sites.
- **Problem log,** in `problems.txt` next to the settings: failed scans and switches, files that couldn't be read or saved, messages from the browser that were refused, and crashes. It stays on the PC for 30 days, and leaves out website names and the person's own folder name. The extension also tells apart "can't find the app", "not let in", "stopped" and "said no".
- **Not caught:** when another app starts Shushit, Windows may keep its registry entries private, and the browser can't find it. Shushit can't tell. The extension does say that the app can't be found. Quitting Shushit and opening it from File Explorer should fix it **[Unverified]**.
- **Where to get it:** the releases page of the public site repo, which "Check for updates" opens. The first beta went up on 2026-12-28.
- **The browser extension** comes with the installer from 1.1.1, but people have to add it to their browser by hand. [Chrome](https://developer.chrome.com/docs/extensions/how-to/distribute/install-extensions) only takes an extension from an installer when it's in the Chrome Web Store, and still asks. [Edge Add-ons](https://learn.microsoft.com/en-us/microsoft-edge/extensions/publish/create-dev-account) costs nothing to publish in; the Chrome Web Store has a [one-time fee](https://developer.chrome.com/docs/webstore/register). Each store gives the extension a new address, which has to go in `Sites.cs`.

### Phase 3: Extension
Chrome and Edge first, then Brave and Opera, then Firefox. Cookie rejection, walls, wipe-on-close, connection to the app.

**Status, 2026-12-26:** version 0.2.0 in `extension/`, tested in Chrome and Edge.

- **Refuses banners** on 15 consent tools and Ryanair's own banner, and tells sites not to sell or share data (Global Privacy Control).
- **Blocks** the camera, microphone, location and notifications, on one site or all of them.
- **Walls:** not recognised by themselves. The user accepts one, then turns on "Clear when I leave". This is the "ask first" the research notes recommend, and replaces accepting for them **[Proposed]**.
- **Clear when I leave:** cookies and stored data go with the site's last tab, or at the next start if the whole browser was closed. Counted apart from refusals.
- **Connected to the app:** the app names the site behind a browser, and counts refusals in the weekly summary. The browser starts the app for each message, and only our extension's address is let in. Nothing goes over the network.
- **Every extra permission is asked for when it is first used,** not at install.
- **Before release:** stores give the extension a new address, which has to be added in `src/Scanner/Sites.cs`. The privacy policy must cover website names. Brave, Opera and Firefox are untested. Banners need a look from inside the EU, because most sites show none in India.

### Phase 4: Paid tier
Family mode only. Ask people and test the price first, because it is the only part that needs servers.

**"Keep things off" was planned as a paid feature and is now free.** Its first version, from 2026-12-27, is on `feature/keep-it-off` and is off by default.

- When a switch comes back on, the user is told first. Shushit switches it off again only after two minutes without input, and not while the PC is locked, something fills the screen, the microphone or camera is in use, or Windows Settings is open.
- **Once for each switch [Proposed].** Windows doesn't say who turned it back on, and it may have been the user. If it comes back a second time, Shushit only mentions it.
- "Keep on" always wins.
- **Tried on one real switch, 2026-12-27** (`tests\journey.ps1 -KeepOff`): off again after about a minute, remembered, and put back afterwards with every stored permission the same. The first try found a crash when Shushit scans before its window was ever shown, which is fixed. Not tried: several coming back at once, or someone returning halfway.

### Later
Answer Windows' own prompts if Microsoft allows it. Linux comes before Android. Consider internet blocking.

## 10. Acceptance criteria for v1

- A new user goes from opening the app to a finished fix in under two minutes, without reading documentation.
- **Undo all** returns every changed setting to its earlier value, checked by comparing before and after.
- Uninstalling with "restore" leaves no browser policy or changed permission behind.
- Unexpected mic use by a desktop program triggers an alert within two seconds **[subject to test 2]**.
- Network monitoring during a week of normal use shows only update checks, with no app or site names.
- Every entry in the history shows a reason.
- Common call, map and recording apps work under Balanced with at most one prompt each.
- Existing work policies are never changed.
- No wall that was accepted is counted as refused.
- The app has no noticeable effect on battery or speed; set a measured limit during Phase 2.

Extension criteria: at least 80% of recognised banners in the 100-site test end in rejection **[Proposed; revise after test 5]**, and no unrecognised page is clicked.

## 11. Risks

| Risk | Effect | Response |
|---|---|---|
| Microsoft builds this into Windows | Parts become redundant | Become the autopilot. **This depends on Microsoft letting outside apps set those permissions, which is unknown** |
| A Windows update changes the Settings page the app relies on | Fixes and always-on enforcement stop working | Confirm every change with Windows, test on preview builds, and fall back to opening the right page for the user |
| Hidden changes fail or take keyboard focus | "Keep things off" is unreliable or interrupts people | Make changes when the PC is idle, confirm and retry; this passed 100 of 100 on one PC. If it fails on other PCs or Windows versions, drop unattended enforcement and offer a one-click "restore my choices" instead |
| Security software flags the app | Users cannot install it | Sign releases, use documented features where possible, contact vendors early |
| A wrong block during an important call | Uninstall and bad reviews | Cautious defaults, quick prompt, instant undo |
| Cookie rules break as sites change | Constant upkeep for one person | Reuse and contribute to shared rules |
| People like it but do not pay | No business | Test price before building family sync |
| Too much for one person | Nothing ships | Each phase is useful alone |

## 12. Open questions

1. Trademark check on the name Shushit.
2. Launch countries. This affects which cookie banners matter and what the law requires.
3. Should every preset ask at accept-or-pay walls, not only Strict? These sites set 42 times more tracking cookies, and wiping can't undo what was already sent.
4. Family mode's price and payment structure.
5. The sync server's licence, and a last look at the app's (GPL 3). Publishing the source is hard to undo, so settle this first.
6. **What "lifetime free access" gives the first 1,000 people on the mailing list,** now that the app is free for everyone. The landing page's questions promise "everything we add to Shushit, including features that others will pay for", which includes family mode. That page isn't live yet, so it can still change. Free family mode for life would cost us server money for each of them. A free first year or a lasting discount is safer. Whoever joined under the old promise keeps it.
7. Final pass marks for the scanner.
7. How long can the project run before it needs income?

## Sources

- Windows permission plans: [WinBuzzer](https://winbuzzer.com/2026/02/10/microsoft-brings-ios-style-permissions-to-windows-11-xcxwbn/), [Mallory](https://mallory.ai/stories/01a01834-8eed-7786-93e6-47781ac20005)
- Mac limits: [Eclectic Light Company](https://eclecticlight.co/2023/02/09/should-you-reset-its-database-or-delete-it-the-woes-of-tcc/)
- Android limits: [Google Play policy](https://support.google.com/googleplay/android-developer/answer/10964491)
- Competitors: [Brave](https://brave.com/privacy-updates/21-blocking-cookie-notices/), [O&O ShutUp10](https://www.oo-software.com/en/shutup10/editions), [Consent-O-Matic](https://github.com/cavi-au/Consent-O-Matic), [AdGuard](https://adguard.com/en/blog/everything-about-https-filtering/)
- Browsers: [Chrome policies](https://support.google.com/chrome/a/answer/9131254?hl=en), [Chrome extension installation](https://developer.chrome.com/docs/extensions/how-to/distribute/install-extensions)
- Law: [IAPP on California AB 566](https://iapp.org/news/a/california-governor-signs-new-law-requiring-in-browser-opt-out-preference-signal), [EU Article 88b status](https://inimino.org/eu-strips-article-88b-cookie-banners-stay/)

These were read as search summaries, not in full, and several are secondary reporting. Recheck any that a major decision rests on.
