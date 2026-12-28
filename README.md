# Shushit

A Windows app that shows which apps used your mic, camera, location and screen, and lets you turn off what you don't want. A small browser extension refuses cookie banners and shows which websites used them.

Nothing leaves your PC by itself. "Search the web" on an app opens a DuckDuckGo search for its file name and maker, "Send feedback" opens your email app, and "Check for updates" opens the download page.

**[Download the test version](https://github.com/ShashGreninja/shushit-site/releases)** for Windows 11, or read the [privacy policy](https://shashgreninja.github.io/shushit-site/privacy/).

## What's in each folder

| Folder | What it is |
|---|---|
| `app/` | The Windows app. `KnownApps.txt` explains common programs, one per line, and is the easiest place to help out. `KnownApps-sources.csv` says where those reasons come from. |
| `cli/` | The same scan as a command. |
| `installer/` | The installer and uninstaller. |
| `extension/` | The extension for Chrome and Edge. It has its own README. |
| `website/` | The landing page and the privacy policy. |
| `store/` | The Microsoft Store package and its listing. |
| `logo/` | The logo. The app draws it from the same shapes, in `MainWindow.xaml`. |
| `releases/` | The notes that go with each download. |

The app, installer and extension keep their tests in a folder inside their own.

## Building

You need Windows 11 and nothing else. It uses the C# compiler that comes with Windows.

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1 -Setup
```

That runs the tests and leaves `Shushit.exe` and `ShushitSetup.exe` in `bin/`. Without `-Setup` it only makes the app. The version is in `app/Version.cs`.

GitHub does the same build for every change to `main`.

## The app

A scan opens Windows Settings off-screen to read it, closing it first if you have it open, so hold off typing until it's done.

Windows logs only some kinds of screen capture, so that list can have gaps. Older versions of Windows don't log any, and the app says so.

Your choices are kept in `%APPDATA%\Shushit\settings.txt`. Run it with `--settings some-file.txt` to try things without touching them. What it switches off is written to `changes.txt`, next to the settings, before it presses anything. That's how it can undo it.

`.\build.ps1 -Store` builds the simpler version for the Microsoft Store. It only looks, and none of the code that switches things is in it.

## The installer

It installs for one user, in `%LOCALAPPDATA%\Programs\Shushit`, and never asks for an administrator. `--silent` does it without a window.

It adds a Start menu shortcut and, if you leave the box ticked, "Open in Shush mode" when you right-click a program or its shortcut. Watching and a desktop shortcut are offered too, but not ticked. The browser extension goes in a folder next to the app. Browsers don't let an installer add it, so the last screen leads to the Websites page, which shows people how.

Before it replaces or removes anything it starts the app with `--leave`, which ends Shush mode and closes the copy that's open. `--leave back` also turns access back on.

To remove Shushit, use Windows Settings > Apps > Installed apps.

## The website

`website/site/` is the finished landing page and privacy policy. Open `index.html` in there to see it. To change the landing page, edit `website/landing/src/`, then run this in `website/landing/`:

```powershell
npm install
npm run build
```

The download section takes its version, address and checksum from `website/landing/release.json`. It says "Coming soon" until `online` is `true`, so change that only once the installer and `install.ps1` are really online. The privacy policy and `install.ps1` are published from their own repo, `shushit-site`, so a change to them has to be copied across.

## Packing it for the Microsoft Store

`.\store\package.ps1` makes `bin/store/Shushit-test.msix`, a test package for your own PC. Add `-Store` to make `Shushit.msix`, the one to upload. `.\build.ps1 -Screenshots` retakes the pictures for the listing, using made-up apps.

## Testing on a real PC

`build.ps1` runs the tests that need nothing but the code. These start the real app or installer:

- `.\installer\tests\setup.ps1 .\bin\ShushitSetup.exe` installs, updates and uninstalls in a folder of its own, next to any real installation.
- `.\app\tests\first-run.ps1` and `websites.ps1` only look.
- `.\website\landing\test-install.ps1 -Setup .\bin\ShushitSetup.exe` tries the PowerShell command from a small server on your PC.

Careful: `journey.ps1`, `several.ps1` and `shush.ps1` in `app/tests/` really do switch access off and on. They put it back at the end, but if you kill one halfway, check Settings > Privacy & security.

## Code signing policy

Releases aren't signed yet, so Windows warns people who download them. We're applying for free signing from the SignPath Foundation. Once we have it, only installers built by GitHub from this repo will be signed, and each one will be approved by hand.

- Author, reviewer and approver: [ShashGreninja](https://github.com/ShashGreninja)
- Privacy: this program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. See the [privacy policy](https://shashgreninja.github.io/shushit-site/privacy/).

## Licence

Shushit is under the GNU GPL, version 3 (`LICENSE`). The Outfit font has its own licence, next to it in `app/fonts/`.
