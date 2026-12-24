# Handoff to Codex (2026-12-24)

Shushit is a free Windows 11 scanner (C# 5, WPF, .NET Framework 4.8) that shows which apps used the microphone, camera, location and screen, and flags unusual use. It only shows and explains; it never blocks.

Read first: `.plans/privacy-autopilot-spec.md`, `.plans/research-papers.md`, `store/listing/listing.md`.

## State

| Work | Where | State |
|---|---|---|
| Version 1.0.0.0 | tag `store-1.0.0.0` | Set up in Partner Center to publish as soon as it passes review. Not known whether the user has clicked Submit |
| Update 1.0.1.0 | branch `feature/more-apps`, main folder | About 130 more programs, committed. Not yet scanned for real or packaged |
| Bigger app list | same branch, **uncommitted**: `src/Scanner/KnownApps.txt`, `tests/scanner/ScannerTests.cs` | First pass: 179 to 1,350 names, 137 tests passed. Second pass was started and may have left partial edits |
| Landing page | branch `feature/landing-page`, folder `.worktrees/landing`, **uncommitted** in `site/` | First pass done. Second pass was started and may have left partial edits |

Two Claude subagents were doing the second passes. Check `git status` and `git diff` in both folders before editing.

Working files: `C:\Users\shasw\AppData\Local\Temp\claude\s\677122214643\scratchpad` (`apps\sources.csv`, `landing\final` screenshots, `code\check-sources.mjs`). This is a temp folder and can be cleared.

## Left to do: app list

All 740 names citing Discord, GitHub or Steam were found in those sources. The other 431 (mostly file.net and Microsoft Store) were not checked. The reasons have no sources yet.

1. Find evidence for each new microphone, camera, location and screen reason, or blank it. Record it in `apps\reasons.csv`. Diablo IV voice chat has guides supporting it.
2. Remove "Sharing where you are in a chat." from WhatsApp and Skype. Keep Unigram's only with a source. Same test for f.lux, Speedtest, HP Smart and the VPNs.
3. Add other versions where a name fits only one: Python 3.13, Ubuntu, GIMP 3.2, Ableton, Cubase, AutoHotkey and similar.
4. Retry popular gaps if a source exists: SketchUp, Maya, InDesign, Jabra Direct, VirtualDJ, calibre, FortiClient, JioMeet and others.
5. Split vague groups such as "A small independent game."
6. Don't change the kind of Outlook or BingNews; that changes what gets flagged and is the user's decision.

Matching is by file name only, so never add generic names.

## Left to do: landing page

Keep the opening eye, preset control, orange eye, violet band and plain copy. The demo's presets match `Settings.cs`.

1. Desktop demo: fill the empty space under the counting eye; make the verdict text larger.
2. Phone demo: a preset change must be visible without scrolling. Flagged apps first, tighter rows.
3. Phone: "Every flag comes with a reason" shows the wrong picture. Use the reason panel (`img/why.webp`).
4. One consistent secondary text size, about 18-20px on desktop.
5. One section gap throughout; balance the violet band's padding.
6. "Find access you forgot about": align the two panels, and give looking back its own heading.
7. Hero: close the gap at 768 wide; at 1440 show complete, readable content.
8. "Good to know": use the empty left column or the full width.
9. Check 320, 390, 768, 1440 and 1920 wide, keyboard use, reduced motion, and scripts off.

Store button: `data-store="soon"` on line 8 of `site/index.html`; change to `"live"` once the app is published. No requests to other hosts, no invented claims, no em dashes.

## Rules from the user

- Local git only. **No push, deploy or publishing without the user's yes.** The landing page isn't to go online until they've seen it.
- Commit as `shaswat_2301ec26@iitp.ac.in`, in small commits with short plain subjects.
- Short plain wording; polished, uniform UI.
- Don't overwrite `bin/store/Shushit.msix`; it is the submitted package.
- Send 1.0.1.0 only after 1.0.0.0 is live, and after a real scan and a package build.

Build and test without touching the screen: `.\build.ps1 -Out <temp folder>`. Avoid `-Live` and `-Screenshots` unless the user agrees, because they take over the screen.

## After this

Agreed order: website, then the full app; command-line version; live updates per website with cookie rejection; family mode; Linux.

Open question for the user: should accept-or-pay cookie walls ask first instead of accepting?
