# Shushit for Chrome and Edge

Says no to optional cookies, and shows which sites used your camera, microphone, location or screen.

- It presses a site's own reject button, on 14 consent tools it recognises. On anything else it does nothing.
- A refusal is only counted once the banner has gone.
- Its notes stay in the browser for 30 days. It sends nothing anywhere and remembers nothing from private windows.
- It can't block anything. The browser's own site settings do that.

## Not done yet

- "Accept or pay" walls: they are left for you to answer.
- The rules for the consent tools were tested on small copies of their banners, not on live sites.
- Screen sharing is noted the same way as the camera, but has no test.
- Firefox.

## Try it

Open `chrome://extensions`, turn on Developer mode, choose "Load unpacked" and pick this folder.

## Test it

    node --test extension/test/log.test.mjs
    node extension/test/browser.mjs

The second one opens a separate, hidden browser with a made-up camera.