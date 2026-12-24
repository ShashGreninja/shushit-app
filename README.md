# Privacy autopilot (working title)

A Windows app that turns off permissions your apps don't need, and tells you when something unexpected uses your mic, camera or location. A small browser extension will reject cookie banners.

The first piece is a free scanner. It shows which apps have used your mic, camera and location, and when. It only reads, never changes anything, and sends nothing anywhere.


- `.plans/privacy-autopilot-spec.md` is the product spec.
- `src/Scanner/` is the scanner.
- `tests/scanner/` has its tests. The rest of `tests/` is experiments, with the output of each run next to its script.

## Building the scanner

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\build.ps1
```

That runs the tests and leaves `PrivacyScanner.exe` in `bin/`. It uses the C# compiler that comes with Windows, so there's nothing to install.

A scan takes about six seconds. It opens Windows Settings off-screen to read it, so close Settings first and hold off typing until it's done.

## Running the experiments

They need Windows 11 and Windows PowerShell 5.1. No admin rights.

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\tests\idle-retry-test.ps1 -Changes 10
```

Careful: most of these really do switch Snipping Tool's microphone access off and on. They put it back at the end, but if you kill one halfway, check Settings > Privacy & security > Microphone.
