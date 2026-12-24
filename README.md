# Privacy autopilot (working title)

A Windows app that turns off permissions your apps don't need, and tells you when something unexpected uses your mic, camera or location. A small browser extension will reject cookie banners.

Nothing is built yet. So far there's a plan and a set of experiments.

- `.plans/privacy-autopilot-spec.md` is the product spec.
- `tests/` has the experiments, with the output of each run next to its script.

## Running the experiments

They need Windows 11 and Windows PowerShell 5.1. No admin rights.

```powershell
powershell -NoProfile -ExecutionPolicy RemoteSigned -File .\tests\idle-retry-test.ps1 -Changes 10
```

Careful: most of these really do switch Snipping Tool's microphone access off and on. They put it back at the end, but if you kill one halfway, check Settings > Privacy & security > Microphone.
