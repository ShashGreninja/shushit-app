# Store listing

What to paste into each box in Partner Center. The pictures are in this folder.

## Description

See which apps have used your microphone, camera, location and screen, and when they last did.

Most of us tap Allow and move on. Shushit scans your PC, puts every app in one clear list, and points out the ones doing something you wouldn't expect, like a wallpaper app that used your microphone last night.

What you can do with it:
Look back over 7 days, 30 days, a year or everything Windows still has.
Click an app to see who made it, where it is and why it was flagged.
Choose how strict to be with the Relaxed, Balanced and Strict presets, or set your own rules for each kind of app, or for a single app.
Find Store apps that still have access they haven't used.
Turn on watching to hear when an app you wouldn't expect starts using your microphone or camera.
Jump to the right page in Windows Settings when you want to change something.

Private by design:
Scans happen on your PC, and Shushit never sends the results anywhere. There are no accounts, no ads and no tracking. Searching the web for an app, sending feedback and checking for updates all open outside Shushit, and only when you press them.

Good to know:
Shushit shows you what happened. It doesn't block apps or change their permissions.
Windows only keeps the latest time each app used something, so Shushit can't show every use. Windows doesn't record every kind of screen capture either, so some may be missing.
To read this information, Shushit opens Windows Settings out of sight during a scan and closes it afterwards. If you have Settings open, it closes that first. You can choose to be asked instead.

Watching is off until you turn it on, works while Shushit is running, and can't see location or screen use. Its history stays on your PC for 30 days.

## What's new in this version

A calmer design with a new logo and a Home page.
Recognises more than 1,000 apps, with a new kind for developer tools.
Optional watching: a notice when an app you wouldn't expect starts using your microphone or camera.
A weekly summary, if you turn on watching.
The first scan now waits until you press the button.
Quick links to send feedback and check for updates.

## Short description

See which apps used your microphone, camera, location and screen, and when. Shushit scans your PC, flags anything unusual and explains why. No accounts, no ads and no tracking.

## Product features

One per box:

- Microphone, camera, location and screen use in one list
- Flags apps that do something unusual for their kind
- Explains who made an app and why it was flagged
- Relaxed, Balanced and Strict presets, plus your own rules
- Look back over 7 days, 30 days, a year or all time
- Finds Store apps with access they haven't used
- Optional notices when an app you wouldn't expect uses your microphone or camera
- Dark and light themes
- Scan results stay on your PC

## Search terms

One per box, seven at most:

- privacy
- app permissions
- microphone access
- camera access
- location access
- privacy scanner
- screen capture

## Pictures

Upload them as Desktop screenshots, in this order. All the apps in them are made up.

| File | Caption |
|---|---|
| `1-home.png` | Everything that used your microphone, camera, location and screen, at a glance. |
| `2-apps.png` | Every app in one list, with the last time it used each one. |
| `3-details.png` | See why an app was flagged, who made it and where it is. |
| `4-rules.png` | Pick a preset or decide what each kind of app is expected to use. |
| `5-settings.png` | Choose how it looks, when it scans, and whether it watches your mic and camera. |
| `6-light.png` | A light theme too. |

`tile-300.png` goes under Store logos, as the 1:1 app tile icon.

## The other pages

| Question | Answer |
|---|---|
| Price | Free |
| Category | Security, Personal security |
| Does it access, collect or transmit personal information? | Yes. It reads which apps used what, even though it sends none of it |
| Privacy policy | https://shashgreninja.github.io/shushit-site/privacy/ |
| Support contact | helloanswer12346@gmail.com |
| Automatic backups to OneDrive | Off, because the privacy policy says settings stay on the PC |
| Website | Empty for now. It could be https://shushit.app/ |
| Publishing | As soon as it passes certification |
| Package | `bin\store\Shushit.msix`, made by `.\store\package.ps1 -Store` |

Answer the age rating questions yourself. The app has no user content, chat, purchases or ads, and doesn't share anyone's location.

## Why it needs runFullTrust

Paste this under Restricted capabilities on Submission options. The limit is 500 characters:

> Shushit is a classic desktop app (WPF, .NET Framework), so it needs runFullTrust to run. It reads which apps used the microphone, camera, location and screen capture, from the Windows Settings privacy pages (UI Automation) and CapabilityAccessManager registry records. To say what each app is, it also reads app names, publishers, icons, signatures, running programs and event log source names. It runs as the normal user, installs no service or driver, and changes no permission.

## Notes for certification

These go on the Additional Testing Information page:

> No account or setup is needed. The first time it opens, press the button to scan. After that, Shushit scans when it opens, or when you press Scan again.
>
> During a scan it opens the Windows Settings privacy pages off-screen, reads them with UI Automation, and closes them. It turns off input to that window while it reads, so stray key presses can't change a setting. If Settings is already open, Shushit closes it first. To be asked instead, turn off "Close Windows Settings before a scan" on the Settings page.
>
> Shushit only reads. It never presses a switch or changes a permission or any other Windows setting. Buttons such as "Windows microphone settings" open the normal Settings page for the user to decide.
>
> Watching is off by default. If "Watch the microphone and camera" is turned on in Shushit's settings, Shushit stays by the clock after its window is closed. It shows a Windows notification when an app starts using the microphone or camera and the user's rules don't expect it. To end it, right-click its icon and choose Quit. It doesn't start with Windows.
>
> A PC where no app has used these permissions will show an empty list. Using the Camera or Sound Recorder app first gives the scan something to find.
>
> More on runFullTrust: Shushit reads the current user's and the PC's CapabilityAccessManager records in the registry. When the user opens the details of a shared Windows helper such as COM Surrogate, it also reads the running programs and the names of event log sources, to suggest what started it. It never asks for administrator rights.
