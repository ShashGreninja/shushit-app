# Controlling one desktop app: what's possible

Researched 2026-12-27. Reading only: nothing below has been tried by us yet. "Read here" means it was seen on the founder's PC (Windows 11 Home, build 26300.10251).

## Short answer

It looks possible for the camera, microphone and location, without a driver. It isn't possible in any supported way for screen capture.

## Ways that could work

### A. Windows' own switch for each desktop app (the main route)
- Microsoft said on 17 December 2026 that it leaves the Insider program "over the next couple of months" ([post](https://techcommunity.microsoft.com/blog/windows-itpro-blog/get-ready-for-per-app-camera-microphone-and-location-controls/4583436)).
- Each desktop app gets a prompt on first use and a switch in Settings. Apps that already had access keep it, with no prompt.
- Shushit could press those switches the way it does for Store apps. **Not tested.**
- Available now in Beta build 26220.9836, and Experimental 26340.9233, 28120.3302 and 29698.1000.
- Unsigned apps sit in their own section. Whether each can be switched separately in Settings is unknown.
- No public way was found for one app to set another app's access directly.

### B. Windows' admin policy that denies chosen apps (might work sooner)
- `LetAppsAccessMicrophone_ForceDenyTheseNamespaces`, and the same for `Camera` and `Location` ([guide](https://learn.microsoft.com/en-us/windows/client-management/manage-desktop-app-privacy-access)). Windows 11 24H2 and later.
- Read here: `AppPrivacy.admx` defines it as a list under `HKLM\Software\Policies\Microsoft\Windows\AppPrivacy`, and `CapabilityAccessManager.dll` has the name in it.
- Needs administrator rights. The app has to be restarted afterwards.
- Goes by signing certificate, so all of a publisher's apps with that certificate are blocked together. Unsigned apps can only be blocked as a group.
- The ID comes from the event log Privacy-Auditing/Operational, which needs administrator rights to read.
- **Unknown:** whether it works without Intune, on Home, or while route A is still switched off. Microsoft's [reference](https://learn.microsoft.com/en-us/windows/client-management/mdm/policy-csp-privacy) lists Pro, Enterprise, Education and IoT, not Home, and has the older name `...TheseCertificates`.
- Never put a Windows component on the list. `netsh.exe`, `dllhost.exe` and `svchost.exe` use location here, and share certificates with other parts of Windows.

### C. Closed by default (a workaround for today)
- Keep the shared "Let desktop apps access" switch off, and open it only while an app the person approved is running.
- No administrator rights. While it's open, every desktop app has access. **Pressing the shared switch is not tested.**

### D. Notice and react (a fallback)
- Shushit already sees live microphone and camera use. It could offer to close the app.
- It can't promise that nothing was recorded first, and closing an app can lose work. Nothing similar for location or screen.

## Ruled out

| Way | Why |
|---|---|
| Muting one app's microphone | Tied to the whole microphone ([Microsoft](https://learn.microsoft.com/en-us/windows/win32/api/endpointvolume/nn-endpointvolume-iaudioendpointvolume)). [One test](https://github.com/vzwrt13/NexusVox/pull/486) silenced every app on one microphone and did nothing on another |
| Sending an app to a silent microphone | Needs a virtual microphone driver, and an app that picks its own microphone probably ignores it |
| Our own driver | Certificate from [$359 a year](https://www.ssl.com/products/software-integrity/code-signing/ev-sole-proprietor/), and [full Windows lab testing from the second half of 2027](https://techcommunity.microsoft.com/blog/hardware-dev-center/driver-certification-requirements-are-changing-attestation-signing-for-testing-w/4583417). Windows opens the camera on the app's behalf, so a driver can't easily tell whose request it is |
| Putting code inside the other app | Likely to upset antivirus and anti-cheat, and the app can get around it |
| Sandboxes and repackaging | Breaks updates, logins or the app itself |
| Writing "Deny" in the registry | Didn't work for Store apps in our own test. No proof found for desktop apps |

## Limits of any of these
- Microsoft says desktop apps "might still" reach the camera or microphone with the shared switch off ([support page](https://support.microsoft.com/en-us/windows/privacy/windows-camera-microphone-and-privacy)). This is a privacy control, not protection from malware.
- A helper program can show up instead of the app itself.
- Screen capture: no way to deny one desktop app, and Windows records only some of it.

## On the founder's PC
- 14 of the desktop programs Windows recorded are still where it recorded them. 13 are signed, so route B could name them. Five of the 13 are parts of Windows or Microsoft apps.
- Rocket League and Epic's web helper share a certificate, so they'd be blocked together.
- Only 5 Store apps are allowed any of these permissions. That's all Shushit can switch off today.

## Who else does this
- **Kaspersky** blocks the camera and microphone for single desktop apps. **Bitdefender** and **ESET** block the camera.
- **WinSight** and **MicCamWatch** are free and open source, and show camera and microphone use.
- No tool was found that ties the website to the browser's entry in the same list.

## What to test, in order
1. **Route B on this PC.** As administrator: get one signed app's ID, deny it, restart it, check that it fails and that another publisher's app still works, then remove the policy.
2. **Route A on a test PC or virtual machine** with the Beta build: press the switch from Shushit, and check that recording really stops.
3. With an app denied, try the less common ways of recording.
