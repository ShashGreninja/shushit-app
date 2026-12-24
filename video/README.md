# Shushit in 20 seconds

The film that plays in the first eye on the landing page. It has no sound, because it starts by itself and browsers only allow that for silent films.

**The story:** you tap Allow four times, faster each time. You forgot. They didn't. Three apps use the microphone, the location and the camera. Then our eye opens, we go in through its pupil, and the app shows who, when and why.

**What is real:** the app is shown with the Store screenshots, which use made-up apps. Every name on the green wall is in `src/Scanner/KnownApps.txt` on `feature/more-apps`. The permission questions and the three "used your" shots are drawings.

**To change it:** each scene is one file in `compositions/`. Then run `node render.mjs`, which makes a wide version and a tall one for phones, and puts both in `site/video/`.