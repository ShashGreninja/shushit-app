// Runs inside the page, where a site asks for the camera and the rest. It passes every request on
// unchanged and only notes that it happened. It never sees the sound, the picture or the position.
(() => {
  const tell = (what, state) => document.dispatchEvent(new CustomEvent("shushit-use", { detail: what + " " + state }));
  const wrap = (target, name, make) => {
    const real = target && target[name];
    if (typeof real !== "function") return;
    try { target[name] = Object.defineProperty(make(real), "name", { value: name }); } catch { /* the browser keeps this one to itself */ }
  };
  // A stream is in use until all of its tracks have stopped
  const follow = (what, tracks) => {
    if (!tracks.length) return;
    let live = tracks.length;
    tell(what, "started");
    tracks.forEach((track) => {
      let over = false;
      const end = () => { if (!over) { over = true; if (--live === 0) tell(what, "stopped"); } };
      const stop = track.stop;
      track.stop = function () { stop.call(track); end(); };
      track.addEventListener("ended", end);
    });
  };
  const media = window.MediaDevices && MediaDevices.prototype;
  wrap(media, "getUserMedia", (real) => function (...args) {
    const answer = real.apply(this, args);
    answer.then((stream) => { follow("microphone", stream.getAudioTracks()); follow("camera", stream.getVideoTracks()); }, () => {});
    return answer;
  });
  wrap(media, "getDisplayMedia", (real) => function (...args) {
    const answer = real.apply(this, args);
    answer.then((stream) => follow("screen", stream.getVideoTracks()), () => {});
    return answer;
  });
  const place = window.Geolocation && Geolocation.prototype;
  for (const name of ["getCurrentPosition", "watchPosition"]) wrap(place, name, (real) => function (found, ...rest) {
    if (typeof found !== "function") return real.call(this, found, ...rest);
    let told = false;
    return real.call(this, function (position) { if (!told) { told = true; tell("location", "used"); } found.call(this, position); }, ...rest);
  });
})();
