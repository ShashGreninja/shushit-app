# Store listing

What to paste into each box in Partner Center. The pictures are in this folder.

## Description

See which apps have used your microphone, camera, location and screen, and when they last did.

Most of us tap Allow and move on. ShushIt scans your PC, puts every app in one clear list, and points out the ones doing something you wouldn't expect, like a wallpaper app that used your microphone last night.

What you can do with it:
Look back over 7 days, 30 days, a year or everything Windows still has.
Click the question mark beside an app to see who made it, where it is and why it was flagged.
Choose how strict to be with the Relaxed, Balanced and Strict presets, or set your own rules for each kind of app, or for a single app.
Find Store apps that still have access they haven't used.
Jump to the right page in Windows Settings when you want to change something.

Private by design:
Scans happen on your PC, and ShushIt never sends the results anywhere. There are no accounts, no ads and no tracking. The one button that goes online searches the web for an app's name, and only when you click it.

Good to know:
ShushIt shows you what happened. It doesn't block apps or change their permissions.
Windows only keeps the latest time each app used something, so ShushIt can't show every use. Windows doesn't record every kind of screen capture either, so some may be missing.
To read this information, ShushIt opens Windows Settings out of sight during a scan and closes it afterwards. If you have Settings open, it closes that first. You can choose to be asked instead.

## Short description

See which apps used your microphone, camera, location and screen, and when. ShushIt scans your PC, flags anything unusual and explains why. No accounts, no ads and no tracking.

## Product features

One per box:

- Microphone, camera, location and screen use in one list
- Flags apps that do something unusual for their kind
- Explains who made an app and why it was flagged
- Relaxed, Balanced and Strict presets, plus your own rules
- Look back over 7 days, 30 days, a year or all time
- Finds Store apps with access they haven't used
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
| `1-overview.png` | Everything that used your microphone, camera, location and screen, at a glance. |
| `2-apps.png` | Every app in one list, with the last time it used each one. |
| `3-details.png` | See why an app was flagged, who made it and where it is. |
| `4-rules.png` | Pick a preset or decide what each kind of app is expected to use. |
| `5-settings.png` | Clear settings, and a plain answer on what ShushIt reads, sends and saves. |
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
| Website | Leave empty until there is one |
| Publishing | As soon as it passes certification |
| Package | `bin\store\Shushit.msix`, made by `.\store\package.ps1 -Store` |

Answer the age rating questions yourself. The app has no user content, chat, purchases or ads, and doesn't share anyone's location.

## Why it needs runFullTrust

Paste this under Restricted capabilities on Submission options. The limit is 500 characters:

> ShushIt is a classic desktop app (WPF, .NET Framework), so it needs runFullTrust to run. It reads which apps used the microphone, camera, location and screen capture, from the Windows Settings privacy pages (UI Automation) and CapabilityAccessManager registry records. To say what each app is, it also reads app names, publishers, icons, signatures, running programs and event log source names. It runs as the normal user, installs no service or driver, and changes no permission.

## Notes for certification

These go on the Additional Testing Information page:

> No account or setup is needed. ShushIt scans when it opens, or when you press Scan again.
>
> During a scan it opens the Windows Settings privacy pages off-screen, reads them with UI Automation, and closes them. It turns off input to that window while it reads, so stray key presses can't change a setting. If Settings is already open, ShushIt closes it first. To be asked instead, turn off "Close Windows Settings before a scan" on the Settings page.
>
> ShushIt only reads. It never presses a switch or changes a permission or any other Windows setting. Buttons such as "Windows microphone settings" open the normal Settings page for the user to decide.
>
> A PC where no app has used these permissions will show an empty list. Using the Camera or Sound Recorder app first gives the scan something to find.
>
> More on runFullTrust: ShushIt reads the current user's and the PC's CapabilityAccessManager records in the registry. When the user opens the details of a shared Windows helper such as COM Surrogate, it also reads the running programs and the names of event log sources, to suggest what started it. It never asks for administrator rights.
