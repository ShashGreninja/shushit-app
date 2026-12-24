(function () {
  'use strict';
  var root = document.documentElement;
  var calm = matchMedia('(prefers-reduced-motion: reduce)').matches;
  var $ = function (s, el) { return (el || document).querySelector(s); };
  var all = function (s, el) { return Array.prototype.slice.call((el || document).querySelectorAll(s)); };
  var clamp = function (v, a, b) { return Math.min(b, Math.max(a, v)); };
  var mix = function (a, b, t) { return a + (b - a) * t; };
  var smooth = function (t) { t = clamp(t, 0, 1); return t * t * (3 - 2 * t); };
  root.classList.add('js');

  /* ---- The eye ------------------------------------------------------------
     One shape for the whole page, taken from the logo. Two lids meet at the
     corners. `open` lifts the upper lid, `square` turns the eye into a window.
     `lid` is how thick the lids are in the middle. They thin out at the corners. */
  var STEPS = 48, XS = [];
  for (var i = 0; i <= STEPS; i++) XS.push(-Math.cos(Math.PI * i / STEPS));

  function eye(e) {
    var up = '', low = '', upOut = '', lowOut = '', back = '', q = e.square || 0, top = mix(e.down, -e.up, e.open);
    function reach(x, h) {
      var lens = Math.pow(1 - x * x, .88), r = Math.min(e.round || 0, h), d = Math.abs(x) * e.half - (e.half - r);
      var box = d <= 0 ? 1 : (h - r + Math.sqrt(Math.max(0, r * r - d * d))) / h;
      return q ? mix(lens, box, q) : lens;
    }
    XS.forEach(function (x, i) {
      var px = (e.x + x * e.half).toFixed(1);
      var ya = e.y + top * reach(x, Math.abs(top) || 1), yb = e.y + e.down * reach(x, e.down), k = (e.lid || 0) * (.06 + .94 * (1 - x * x));
      var go = (i ? 'L' : 'M') + px + ' ';
      up += go + ya.toFixed(1); upOut = 'L' + px + ' ' + (ya - k).toFixed(1) + upOut;
      low += go + yb.toFixed(1); lowOut = 'L' + px + ' ' + (yb + k).toFixed(1) + lowOut;
      back = 'L' + px + ' ' + yb.toFixed(1) + back;
    });
    var lash = '';
    if (e.lash) [-.56, 0, .56].forEach(function (x) {
      var px = e.x + x * e.half, py = e.y + e.down * reach(x, e.down) + (e.lid || 0) * .5, lean = x * .9, n = Math.hypot(lean, 1);
      lash += 'M' + px.toFixed(1) + ' ' + py.toFixed(1) + 'L' + (px + lean / n * e.lash).toFixed(1) + ' ' + (py + e.lash / n).toFixed(1);
    });
    return { up: up + upOut + 'Z', low: low + lowOut + 'Z', fill: up + back + 'Z', lash: lash || 'M0 0' };
  }

  function tween(ms, step, done) {
    var from = null;
    requestAnimationFrame(function tick(now) {
      if (from === null) from = now;
      var t = clamp((now - from) / ms, 0, 1);
      step(1 - Math.pow(1 - t, 4));
      if (t < 1) requestAnimationFrame(tick); else if (done) done();
    });
  }

  var onScroll = [], queued = false;
  function redraw() { if (!queued) { queued = true; requestAnimationFrame(function () { queued = false; onScroll.forEach(function (f) { f(); }); }); } }

  /* ---- First screen: the eye opens, then becomes the app ---- */
  (function () {
    var box = $('#eye'), stage = $('.eye-stage', box), scene = $('.eye-scene', stage), frame = $('.eye-case', scene);
    var lens = $('.eye-lens', scene), pic = $('.eye-pic', lens), svg = $('svg', scene);
    if (!root.classList.contains('eye-soon')) return;
    box.classList.add('is-live');
    root.classList.remove('eye-soon');
    var low = $('[data-low]', svg), up = $('[data-up]', svg), lash = $('[data-lash]', svg), light = $('[data-light]', svg);
    var opened = 0, m;

    function measure() {
      var vw = root.clientWidth, vh = stage.clientHeight, phone = vw <= 560, tablet = !phone && vw <= 1024, ratio = phone ? 1028 / 680 : 1350 / 2400;
      var side = clamp(vw * .044, 16, 88);
      var w = Math.min(vw - 2 * side, (vh - 32) / ratio, 1640), above = box.getBoundingClientRect().top + scrollY;
      var stroke = clamp(vw * .021, 13, 38), lashes = clamp(vw * .05, 34, 84);
      var half = vw / 2 - Math.max(side, stroke);
      var room = clamp(vh - above - lashes - stroke * 2.6 - 16, phone ? 210 : 260, half * (phone ? 1.5 : tablet ? 1.36 : .86));
      m = { vw: vw, vh: vh, w: w, h: w * ratio, stroke: stroke, lashes: lashes, half: half, room: room, y: stroke + 26 + room / 2, ax: tablet ? .3 : .5, ay: phone ? .14 : tablet ? .4 : .27, run: vh * (phone ? .6 : tablet ? .55 : .72) + above };
      // At rest the eye looks at the four counts, so that "1 to check" reads whole
      m.zoom = (phone ? .92 : tablet ? 1.3 : .9) * 2 * half / w;
      // Hold the finished window for a moment before the page moves on
      box.style.height = (vh + m.run - above + vh * .18) + 'px';
      // A short window in a tall screen: let the next section come up to meet it
      box.style.marginBottom = -Math.max(0, (vh - m.h) / 2 - (tablet ? 20 : 48)) + 'px';
      pic.style.width = m.w + 'px';
      pic.style.height = m.h + 'px';
      frame.style.width = (m.w + 10) + 'px';
      frame.style.height = (m.h + 10) + 'px';
      svg.setAttribute('viewBox', '0 0 ' + vw + ' ' + vh);
    }

    function draw() {
      var p = clamp(scrollY / m.run, 0, 1);
      if (p === 1 && draw.last === 1) return;
      draw.last = opened === 1 ? p : 0;
      var grow = smooth(p), square = smooth((p - .3) / .7), y = mix(m.y, m.vh / 2, grow);
      var e = { x: m.vw / 2, y: y, half: mix(m.half, m.w / 2, square), up: mix(m.room / 2, m.h / 2, grow), down: mix(m.room / 2, m.h / 2, grow), open: opened, square: square, round: mix(4, 20, square), lid: m.stroke * (1 - smooth((p - .45) / .5)), lash: m.lashes * (1 - smooth(p / .6)) };
      var zoom = mix(m.zoom, 1, square), s = eye(e), left = 1 - smooth((p - .45) / .5);
      var tilt = Math.sin(p * Math.PI) * smooth(p / .32);
      scene.style.transform = 'rotateX(' + (tilt * 9).toFixed(2) + 'deg) rotateY(' + (tilt * (m.vw <= 560 ? -9 : -14)).toFixed(2) + 'deg) scale(' + (1 - tilt * .07).toFixed(3) + ')';
      stage.style.setProperty('--stage-light', .14 + tilt * .48);
      frame.style.opacity = smooth((p - .8) / .2);
      lens.style.setProperty('--reflection', tilt * .64);
      lens.style.clipPath = 'path("' + s.fill + '")';
      pic.style.transform = 'translate(' + ((m.vw - m.w) / 2 + (.5 - mix(m.ax, .5, grow)) * m.w * zoom).toFixed(1) + 'px,' + (y - m.h / 2 + (.5 - mix(m.ay, .5, grow)) * m.h * zoom).toFixed(1) + 'px) scale(' + zoom.toFixed(4) + ')';
      low.setAttribute('d', s.low); up.setAttribute('d', s.up); lash.setAttribute('d', s.lash);
      lash.style.strokeWidth = (m.stroke * .82 * left).toFixed(1);
      svg.style.opacity = left < .02 ? 0 : 1;
      var r = m.stroke * .95 * (1 - smooth(p / .5)) * smooth(opened * 2 - 1);
      light.setAttribute('r', r.toFixed(1));
      light.setAttribute('cx', (m.vw / 2 + m.half * .83).toFixed(1)); light.setAttribute('cy', (y - m.room * .4).toFixed(1));
    }

    measure(); draw();
    onScroll.push(draw);
    addEventListener('resize', function () { measure(); draw.last = 0; redraw(); });
    if (document.fonts) document.fonts.ready.then(function () { measure(); draw.last = 0; draw(); });
    setTimeout(function () { tween(1500, function (t) { opened = t; draw.last = 0; draw(); }); }, 350);
  })();

  /* ---- The list. These are Shushit's real presets (src/Scanner/Settings.cs) ----
     What each kind of app is expected to use: m = microphone, c = camera, l = location, s = screen */
  (function () {
    var PRESETS = {
      Relaxed:  { Browser: 'mcls', Calls: 'mcls', Recording: 'mcls', Assistant: 'mcls', Exam: 'mcls', Game: 'm', Windows: 'mcls', Other: 'mcls', Helper: 'mcls', Unknown: '' },
      Balanced: { Browser: 'mcls', Calls: 'mcs', Recording: 'mcs', Assistant: 'mc', Exam: 'mcs', Game: 'm', Windows: 'mcls', Other: '', Helper: '', Unknown: '' },
      Strict:   { Browser: 'mc', Calls: 'mc', Recording: 'ms', Assistant: 'm', Exam: 'mcs', Game: '', Windows: 'l', Other: '', Helper: '', Unknown: '' }
    };
    var NOTES = {
      Relaxed: 'Flags only unrecognised apps, and games using more than your mic.',
      Balanced: 'Flags anything unusual for that kind of app.',
      Strict: 'Expects only the basics, like the mic and camera for calls.'
    };
    var KINDS = { Browser: 'Browsers', Calls: 'Calls and messages', Recording: 'Recording and dictation', Assistant: 'AI assistants', Game: 'Games', Windows: 'Parts of Windows', Other: 'Other known apps', Unknown: 'Unrecognised apps' };
    var DOING = { m: 'microphone', c: 'camera', l: 'location', s: 'screen capture' };
    var OPEN = { Relaxed: .5, Balanced: .76, Strict: 1 }, AT = { Relaxed: 0, Balanced: 1, Strict: 2 };
    var body = $('.apps tbody'), rows = all('tr', body), small = matchMedia('(max-width: 820px)'), radios = all('.presets input'), svg = $('#count'), pupil = $('[data-pupil]', svg), number = $('text', svg);
    var open = calm ? .76 : 0, seen = calm, run = 0;

    function look(o) {
      var e = { x: 200, y: 140, half: 184, up: 122, down: 122, open: o, lid: 17, lash: 36 }, s = eye(e);
      $('[data-fill]', svg).setAttribute('d', s.fill); $('[data-up]', svg).setAttribute('d', s.up);
      $('[data-low]', svg).setAttribute('d', s.low); $('[data-lash]', svg).setAttribute('d', s.lash);
      pupil.setAttribute('transform', 'translate(200 ' + (140 + mix(122, 0, o)).toFixed(1) + ')');
    }
    function turn(to) {
      var from = open, mine = ++run;
      if (calm) { open = to; look(to); return; }
      tween(900, function (t) { if (mine === run) { open = mix(from, to, t); look(open); } });
    }

    /* On a phone the flagged apps come first, in their usual order, and the rows glide to their new places.
       The rows really move in the page, so a screen reader hears the order that is shown. */
    function arrange(glide) {
      var order = small.matches ? rows.filter(isFlagged).concat(rows.filter(function (r) { return !isFlagged(r); })) : rows;
      var animate = glide && small.matches && !calm && rows[0].animate;
      var before = animate && rows.map(function (r) { return r.getBoundingClientRect().top; });
      if (animate) rows.forEach(function (r) { r.getAnimations().forEach(function (motion) { motion.cancel(); }); });
      if (order.some(function (r, i) { return body.children[i] !== r; })) order.forEach(function (r) { body.appendChild(r); });
      if (!animate) return;
      var deltas = rows.map(function (r, i) { return before[i] - r.getBoundingClientRect().top; });
      rows.forEach(function (r, i) {
        var by = deltas[i];
        if (Math.abs(by) > 1) r.animate([{ transform: 'translateY(' + by + 'px)' }, { transform: 'none' }], { duration: 330, easing: 'cubic-bezier(.2, .8, .2, 1)' });
      });
    }
    function isFlagged(r) { return r.classList.contains('flagged'); }

    function use(name, glide) {
      var flagged = 0;
      rows.forEach(function (row) {
        var kind = row.getAttribute('data-kind'), odd = [];
        all('td span', row).forEach(function (cell) {
          if (cell.classList.contains('off')) return;
          var k = cell.getAttribute('data-k'), hit = PRESETS[name][kind].indexOf(k) < 0;
          cell.classList.toggle('hit', hit);
          if (hit) odd.push(DOING[k]);
        });
        var label = KINDS[kind], note = $('.kind', row);
        if (odd.length) {
          flagged++;
          var things = odd.length > 1 ? odd.slice(0, -1).join(', ') + ' and ' + odd[odd.length - 1] : odd[0];
          var plain = /^AI/.test(label) ? label : label.charAt(0).toLowerCase() + label.slice(1);
          note.textContent = things.charAt(0).toUpperCase() + things.slice(1) + (odd.length > 1 ? " aren't" : " isn't") + ' expected for ' + plain + '.';
        } else note.textContent = label;
        row.classList.toggle('flagged', odd.length > 0);
      });
      arrange(glide);
      number.textContent = flagged;
      if (glide && !calm && number.animate) {
        number.getAnimations().forEach(function (motion) { motion.cancel(); });
        number.animate([{ transform: 'scale(.76)', opacity: .55 }, { transform: 'scale(1.08)', offset: .65 }, { transform: 'none' }], { duration: 360, easing: 'cubic-bezier(.2, .8, .2, 1)' });
      }
      $('#verdict').textContent = flagged + ' of ' + rows.length + ' apps worth a look';
      $('#note').textContent = NOTES[name];
      $('.presets').style.setProperty('--at', AT[name]);
      if (seen) turn(OPEN[name]);
    }

    var now = function () { return radios.filter(function (r) { return r.checked; })[0].value; };
    radios.forEach(function (r) { r.addEventListener('change', function () { use(r.value, true); }); });
    look(open); use(now());
    small.addEventListener('change', function () { arrange(false); });
    if (!calm) whenSeen([svg], .4, function () { seen = true; turn(OPEN[now()]); });
  })();

  /* ---- The orange eye opens as it arrives ---- */
  (function () {
    var box = $('#tester'), path = $('path', box);
    function draw() {
      var w = box.clientWidth, h = box.clientHeight, r = box.getBoundingClientRect(), vh = innerHeight;
      if (r.top > vh || r.bottom < 0) return;
      var o = calm ? 1 : smooth((vh - r.top) / (vh * .3 + h * .5));
      path.parentNode.setAttribute('viewBox', '0 0 ' + w + ' ' + h);
      var half = w < 820 ? w * .86 : w * .56;
      path.setAttribute('d', eye({ x: w / 2, y: h / 2, half: half, up: h / 2 * mix(.12, 1, o), down: h / 2 * mix(.12, 1, o), open: 1 }).fill);
    }
    draw(); onScroll.push(draw);
  })();

  /* ---- The last eye goes to sleep ---- */
  (function () {
    var svg = $('#end-eye');
    svg.innerHTML = '<defs><linearGradient id="end-tone" gradientUnits="userSpaceOnUse" x1="0" y1="0" x2="0" y2="100%"><stop stop-color="#A273FF"/><stop offset="1" stop-color="#6A35F0"/></linearGradient><clipPath id="end-clip"><path data-fill/></clipPath></defs><g clip-path="url(#end-clip)"><rect data-white fill="#F7F7F8"/><circle data-pupil fill="#3A1499"/></g><path class="lid full" data-low/><path class="lid full" data-up/><path class="lid" data-lash/><circle data-light fill="#A6E847"/>';
    function draw() {
      var b = svg.getBoundingClientRect(), w = b.width, h = b.height, vh = innerHeight;
      if (b.top > vh) return;
      var left = root.scrollHeight - vh - scrollY, o = calm ? 0 : smooth((left - vh * .02) / (h * .75));
      var k = clamp(w * .021, 13, 38), lash = clamp(w * .05, 34, 84), side = clamp(w * .044, 16, 88), tall = (h - lash - k * 2.4) / 2;
      var e = { x: w / 2, y: k + tall, half: w / 2 - Math.max(side, k), up: tall, down: tall, open: o, lid: k, lash: lash }, s = eye(e);
      svg.setAttribute('viewBox', '0 0 ' + w + ' ' + h);
      $('[data-lash]', svg).style.strokeWidth = k * .82;
      ['fill', 'low', 'up', 'lash'].forEach(function (n) { $('[data-' + n + ']', svg).setAttribute('d', s[n]); });
      var white = $('[data-white]', svg); white.setAttribute('width', w); white.setAttribute('height', h);
      var pupil = $('[data-pupil]', svg); pupil.setAttribute('cx', w / 2); pupil.setAttribute('cy', e.y); pupil.setAttribute('r', tall * .72);
      var light = $('[data-light]', svg); light.setAttribute('cx', w / 2 + e.half * .83); light.setAttribute('cy', e.y - tall * .55); light.setAttribute('r', k * .95 * (1 - smooth(o * 2.5)));
    }
    draw(); onScroll.push(draw);
  })();

  /* ---- Entrances ---- */
  function whenSeen(items, part, then) {
    if (!('IntersectionObserver' in window)) { items.forEach(then); return; }
    var io = new IntersectionObserver(function (hits) { hits.forEach(function (h) { if (h.isIntersecting) { io.unobserve(h.target); then(h.target); } }); }, { threshold: part });
    items.forEach(function (el) { io.observe(el); });
  }
  whenSeen(all('.rise'), .08, function (el) { el.classList.add('in'); });

  /* ---- Links within the page. What they lead to is put in place first, so nothing is still moving on arrival ---- */
  function ready(hash) {
    var el = hash.length > 1 && document.getElementById(hash.slice(1));
    if (!el) return;
    if (el.tagName === 'DETAILS') el.open = true;
    all('.rise', el.closest('section')).forEach(function (r) { r.classList.add('now', 'in'); });
  }
  all('a[href^="#"]').forEach(function (a) { a.addEventListener('click', function () { ready(a.hash); }); });
  addEventListener('hashchange', function () { ready(location.hash); });
  ready(location.hash);

  addEventListener('scroll', redraw, { passive: true });
  addEventListener('resize', redraw);
})();
