# Shushit for Chrome and Edge

Says no to optional cookies, and shows which sites used your camera, microphone, location or screen.

- It presses a site's own reject button, on 15 consent tools and one site's own banner it recognises. On anything else it does nothing.
- A refusal is only counted once the banner has gone.
- Its notes stay in the browser for 30 days. It sends nothing anywhere and remembers nothing from private windows.
- It can block the camera, microphone, location or notifications, on one site or on all of them. It asks for that permission the first time you use it. The browser's own site settings do the blocking, and go back to what they were when you unblock.
- A block on every site also covers sites you had allowed in the browser. Let one through by opening it and pressing "Blocked".
- It can clear a site's cookies and stored data when you close its last tab. For an "accept or pay" wall, accept it yourself and then turn on "Clear when I leave". That signs you out, and can't take back what the site already saw.
- It can pass its notes to the Shushit app on the same PC, so the app can name the site and not just the browser. Turn on "Website names" in the app, then press "Connect to the app" here. If the app can't be reached later, the extension says since when, and what to do.
- It tells sites not to sell or share your data, with the Global Privacy Control signal.

## Not done yet

- "Accept or pay" walls aren't recognised by themselves: you answer them.
- Most of the consent tools were tested on small copies of their banners. On 40 real sites, visited in Chrome from India on 26 December 2026, it refused the banners on eight, and counted a ninth inside a frame that the test can't name. Five still showed something that looked like a notice. Two of those, Der Spiegel and Osano, offer no reject button, and the other three use tools it doesn't know. Most sites showed no banner at all from there, so it needs a look from inside the EU: `node extension/test/live-sites.mjs`.
- The checks on copies pass in Chrome, Edge and Chromium. Connecting to the app also passes in Chromium posing as Brave and as Opera. The real Brave and Opera are untested, and so is Firefox.
- Screen sharing is noted the same way as the camera, but has no test.
- Firefox.

## Try it

Open `chrome://extensions`, turn on Developer mode, choose "Load unpacked" and pick this folder.

## Test it

    node --test extension/test/log.test.mjs extension/test/access.test.mjs extension/test/link.test.mjs extension/test/leave.test.mjs
    node extension/test/browser.mjs all
    node extension/test/browser.mjs sites

The last two and `extension\test\with-app.ps1`, which tries it together with the app, open a separate, hidden browser with a made-up camera.