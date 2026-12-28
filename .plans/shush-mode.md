# Shush mode: what was tried, and what comes later

## Tried on the founder's PC, 2026-12-28 (Windows 11 Home, build 26300)
Turning off "Let apps access your microphone" (and the same for the camera and location) needs no administrator. While it was off, an ordinary desktop program was refused every time:

| | Ways tried | Result |
|---|---|---|
| Microphone | WASAPI, waveIn | Refused |
| Camera | Media Foundation, DirectShow | Refused |
| Location | System.Device.Location, Windows' Geolocator | Refused |

- "Let desktop apps access" goes grey and shows off with it, and comes back by itself. Windows keeps its stored value the whole time.
- A program that was already recording, or already had the camera open, was cut off within about a second. Whether such a program picks it up again by itself afterwards wasn't tested.
- Pressing only "Let desktop apps access" stops desktop programs too (tried with the microphone). Store apps keep theirs.
- Not tried: programs that go around Windows on purpose, or run as administrator. Microsoft says desktop apps "might still" get through.

## Not built: cutting off an app's internet
- **How:** a Windows Firewall rule that blocks outgoing traffic for one program file (`New-NetFirewallRule -Direction Outbound -Program <path> -Action Block`), removed when Shush mode ends.
- **Needs an administrator**, so a Windows prompt when it goes on and when it goes off, or a helper service.
- **Risks:** online games stop working. A crash leaves the rule behind, and removing it needs the prompt again. A rule covers one file, so launchers and helpers need their own. Other firewalls and VPNs may ignore it, and an app running as administrator can remove it.
