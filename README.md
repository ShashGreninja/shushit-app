# Shushit

A Windows app that turns off permissions your apps don't need, and tells you when something unexpected uses your mic, camera or location. A small browser extension refuses cookie banners and shows which websites used them.

The first piece is a free scanner. It shows which apps have used your mic, camera and location or captured your screen, and when. It only reads and never changes anything. The full version can also switch off a Store app's access from its Access page, and turn it back on. Nothing leaves your PC by itself. "Search the web" on an app opens a DuckDuckGo search for its file name and maker, "Send feedback" opens your email app, and "Check for updates" opens the download page.

- `.plans/privacy-autopilot-spec.md` is the product spec.
- `src/Scanner/` is the scanner. `KnownApps.txt` in there explains common programs, one per line, and is the easiest place to help out.
- `src/Setup/` is the installer and uninstaller.
- `src/Cli/` is the command-line version.
- `releases/` has the notes that go with each download.
- `apps/reasons.csv` says where the reasons for known apps come from.
- `pitches/` has three ideas for pitching it.
- `logo/` holds the logo. The app draws it from the same shapes, in `MainWindow.xaml`.
- `src/Scanner/fonts/` holds Outfit, the font the scanner uses. It is free to ship under the licence next to it.
- `tests/scanner/` has its tests. The rest of `tests/` is experiments, with the output of each run next to its script.

## Building the scanner

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1
```

That runs the tests and leaves `Shushit.exe` in `bin/`. It uses the C# compiler that comes with Windows, so there's nothing to install.

A scan opens Windows Settings off-screen to read it, closing it first if you have it open, so hold off typing until it's done.

Windows logs only some kinds of screen capture, so that list can have gaps. Older versions of Windows don't log any, and the scanner says so.

Your choices are kept in `%APPDATA%\Shushit\settings.txt`. If you used it while it was called Privacy Scanner, your old choices are copied over the first time it opens. Run it with `--settings some-file.txt` to try things without touching them.

## Making the installer

Add `-Setup` to the build, and `bin/ShushitSetup.exe` holds everything. It installs for one user, in `%LOCALAPPDATA%\Programs\Shushit`, and never asks for an administrator. `--silent` does it without a window. The version is in `src/Scanner/Version.cs`.

It adds a Start menu shortcut and, if you leave the box ticked, "Open in Shush mode" when you right-click a program or its shortcut. Watching and a desktop shortcut are offered too, but not ticked. The browser extension goes in a folder next to the app. Browsers don't let an installer add it, so the last screen leads to the Websites page, which shows people how. Before it replaces or removes anything it starts the app with `--leave`, which ends Shush mode and closes the copy that's open. `--leave back` also turns access back on.

`tests/setup.ps1` installs, updates and uninstalls in a folder of its own, next to any real installation.

It isn't signed yet, so Windows warns people who download it.

Shushit is under the GNU GPL, version 3 (`LICENSE`). The installer puts it next to the app, with the licence of the Outfit font.

## Packing it for the Microsoft Store

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\store\package.ps1
```

That makes `bin/store/Shushit-test.msix`, a test package for your own PC. Add `-Store` to make `Shushit.msix`, the one to upload.

`store/listing/` has the words and pictures for the Store page. `.\build.ps1 -Screenshots` takes the pictures again, using made-up apps.

## The website

`site/` is the landing page and the [privacy policy page](https://shashgreninja.github.io/shushit-site/privacy/). Open `site/index.html` to see it. The privacy page is published from its own public repo, `shushit-site`, so a change there has to be copied across. The landing page isn't online yet.

The landing page is made from `landing/`. To change it, edit `landing/src/`, then run this in `landing/`:

```powershell
npm install
npm run build
```

The download section takes its version, address and checksum from `landing/release.json`. It says "Coming soon" until `online` is `true`, so change that only once the installer and `site/install.ps1` are really online. `landing/test-install.ps1 -Setup <ShushitSetup.exe>` tries the script without touching an installed Shushit.

## The browser extension

`extension/` holds Shushit for Chrome and Edge. Its README says what it does and how to try it. `build.ps1` copies it next to the app, without its tests.

## The two versions

`.\build.ps1` builds the full version. `.\build.ps1 -Store` builds the one for the Microsoft Store, without any of the switching code: `Access.cs` and `Switching.cs` are left out.

What the full version switches off is written to `changes.txt`, next to the settings, before it presses anything. That's how it can undo it.

## Running the experiments

They need Windows 11 and Windows PowerShell 5.1. No admin rights.

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\tests\idle-retry-test.ps1 -Changes 10
```

Careful: most of these really do switch Snipping Tool's microphone access off and on. They put it back at the end, but if you kill one halfway, check Settings > Privacy & security > Microphone.
