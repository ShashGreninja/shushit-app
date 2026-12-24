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

  /* The first eye is drawn at display resolution once per resize. Scrolling
     moves the two layers and opens a circular view through the pupil, onto a
     film that starts as soon as there is something of it to see. */
  (function () {
    function dismiss() {
      root.classList.remove('opening');
      if (entrance && entrance.currentTime < 850) entrance.cancel();
      removeEventListener('keydown', dismiss);
      removeEventListener('scroll', dismiss);
      removeEventListener('pointerdown', dismiss);
    }
    if (root.classList.contains('opening')) {
      addEventListener('keydown', dismiss);
      addEventListener('scroll', dismiss, { passive: true });
      addEventListener('pointerdown', dismiss);
      $('.intro').addEventListener('animationend', function (event) {
        if (event.animationName === 'lift-intro') dismiss();
      });
    }
    if (!root.classList.contains('eye-soon')) return;
    var box = $('#eye'), stage = $('.eye-stage', box), canvas = $('.iris', box);
    var scene = $('.eye-scene', box), frame = $('.eye-case', box), picture = $('.eye-pic', box);
    var ctx = canvas.getContext('2d');
    root.classList.remove('eye-soon');
    if (!ctx || !CSS.supports('clip-path', 'circle(10px)')) return;
    box.classList.add('is-live');
    var width, height, center, run, radius, entrance;

    var film = picture, buttons = $('.eye-buttons', box), sound = $('button', buttons), button = sound.nextElementSibling, held = false;
    film.controls = false;
    film.muted = true;
    buttons.hidden = false;
    function name() { button.textContent = film.ended ? 'Watch again' : film.paused ? 'Play' : 'Pause'; }
    ['play', 'pause', 'ended'].forEach(function (event) { film.addEventListener(event, name); });
    // A browser may refuse to start it, to save power for example. The button then says Play
    function start() { var going = film.play(); if (going) going.catch(name); }
    // Browsers only let a film start by itself on mute
    sound.addEventListener('click', function () {
      film.muted = !film.muted;
      sound.textContent = film.muted ? 'Turn sound on' : 'Turn sound off';
      if (!film.muted && film.paused) { held = false; start(); }
    });
    button.addEventListener('click', function () {
      held = !film.paused;
      if (held) film.pause(); else start();
    });
    function follow(p) {
      var seen = p > .16 && box.getBoundingClientRect().bottom > innerHeight * .25, open = p > .9;
      if (seen && !held && film.paused && !film.ended) start();
      if (!seen && !film.paused) film.pause();
      // Back at the top it goes to its beginning, ready for the next look
      if (p < .02 && !held && film.currentTime > 0) film.currentTime = 0;
      buttons.style.opacity = open ? 1 : 0;
      buttons.style.visibility = open ? 'visible' : 'hidden';
    }

    function paintIris() {
      var density = Math.min(devicePixelRatio || 1, 2);
      var span = Math.min(width * .46, radius * 3.1);
      var canvasHeight = radius * 3.6;
      canvas.width = Math.round(width * density);
      canvas.height = Math.round(canvasHeight * density);
      canvas.style.height = canvasHeight + 'px';
      canvas.style.top = (center - canvasHeight / 2) + 'px';
      ctx.setTransform(density, 0, 0, density, canvas.width / 2, canvas.height / 2);
      var tau = Math.PI * 2;
      function disc(size, fill) {
        ctx.beginPath();
        ctx.arc(0, 0, size, 0, tau);
        ctx.fillStyle = fill;
        ctx.fill();
      }
      function gradient(stops, size) {
        var color = ctx.createRadialGradient(0, 0, 0, 0, 0, size);
        stops.forEach(function (stop) { color.addColorStop(stop[0], stop[1]); });
        return color;
      }
      ctx.save();
      ctx.scale(span / radius, 1);
      disc(radius * 1.7, gradient([[0, '#6832FF99'], [.53, '#5323D74D'], [1, '#10032700']], radius * 1.7));
      ctx.restore();

      // Fine strands cross at the corners, like the two edges of a glass lens.
      var ribbon = ctx.createLinearGradient(-span, 0, span, 0);
      [[0, '#7540FF00'], [.14, '#7950FF'], [.33, '#D6BFFF'], [.56, '#9360FF'],
        [.78, '#C5AEFF'], [1, '#633AFF00']].forEach(function (stop) { ribbon.addColorStop(stop[0], stop[1]); });
      ctx.strokeStyle = ribbon;
      ctx.globalCompositeOperation = 'lighter';
      [-1, 1].forEach(function (side) {
        for (var i = 0; i < 52; i++) {
          var t = i / 51, lift = side * radius * (1.08 + .29 * t);
          var edge = radius * (t - .5) * .82;
          ctx.globalAlpha = i === 0 ? .98 : .10 + .18 * (1 - t);
          ctx.lineWidth = i === 0 ? 1.7 : .72;
          ctx.beginPath();
          ctx.moveTo(-span, side * edge);
          ctx.bezierCurveTo(-span * .68, -side * edge, -span * .54, lift, 0, lift);
          ctx.bezierCurveTo(span * .48, lift, span * .74, side * edge, span, -side * edge);
          ctx.stroke();
        }
      });
      ctx.globalCompositeOperation = 'source-over';
      ctx.globalAlpha = 1;
      ctx.scale(radius, radius);
      disc(1.04, gradient([[0, '#0A031D'], [.46, '#1A0932'], [.52, '#9D64FF'], [.66, '#5026B3'],
        [.87, '#24104F'], [.94, '#7241ED'], [.96, '#D7CAFF'], [.97, '#3D1D88'], [1, '#643AFF00']], 1.04));
      var seed = 31;
      function random() {
        seed = seed * 16807 % 2147483647;
        return seed / 2147483647;
      }
      ctx.globalCompositeOperation = 'lighter';
      for (var ray = 0; ray < 1600; ray++) {
        var angle = ray * tau / 1600;
        var start = .45 + random() * .23, finish = .71 + random() * .27;
        var bend = .033 * Math.sin(angle * 19) + random() * .024;
        ctx.strokeStyle = ray % 6 ? '#9364FF' : '#CCE7FF';
        ctx.globalAlpha = .09 + random() * .48;
        ctx.lineWidth = .001 + random() * .004;
        ctx.beginPath();
        ctx.moveTo(start * Math.cos(angle), start * Math.sin(angle));
        ctx.quadraticCurveTo(.72 * Math.cos(angle + bend), .72 * Math.sin(angle + bend),
          finish * Math.cos(angle), finish * Math.sin(angle));
        ctx.stroke();
      }
      ctx.globalAlpha = 1;
      ctx.globalCompositeOperation = 'source-over';
      disc(.54, gradient([[0, '#010105'], [.78, '#050310'], [.86, '#170E31'], [.9, '#CDA8FF'], [1, '#7754FB00']], .54));
      var gloss = ctx.createLinearGradient(0, -.92, 0, .1);
      gloss.addColorStop(0, '#E4E0FF95');
      gloss.addColorStop(.65, '#AA85FF19');
      gloss.addColorStop(1, '#ADA1FF00');
      ctx.beginPath();
      ctx.ellipse(0, -.41, .78, .53, 0, 0, tau);
      ctx.fillStyle = gloss;
      ctx.fill();
      ctx.translate(.36, -.43);
      disc(.105, '#F9FAFF');
      ctx.translate(.17, .13);
      disc(.042, '#C6FF72');
    }

    function measure() {
      width = root.clientWidth;
      height = stage.clientHeight;
      var above = box.getBoundingClientRect().top + scrollY;
      var gap = clamp(width * .075, 68, 144);
      radius = Math.min(width * .194, Math.max(width * .095, (innerHeight - above - gap - 34) / 2.75), 248);
      center = gap + radius * 1.34;
      run = above + Math.min(height * .57, width * .66);
      var ratio = width <= 560 ? 1350 / 1080 : 1080 / 1920;
      var file = 'video/shushit' + (width <= 560 ? '-tall' : '');
      if (film.getAttribute('src') !== file + '.mp4') { film.poster = file + '.webp'; film.src = file + '.mp4'; name(); }
      var w = Math.min(width - 2 * clamp(width * .044, 16, 88), (height - 64) / ratio, 1640);
      var h = w * ratio;
      box.style.height = (height * 1.45 + run - above) + 'px';
      box.style.marginBottom = -Math.max(0, (height - h) / 2 - 32) + 'px';
      picture.style.width = w + 'px';
      picture.style.height = h + 'px';
      picture.style.left = (width - w) / 2 + 'px';
      picture.style.top = (height - h) / 2 + 'px';
      buttons.style.right = ((width - w) / 2 + 14) + 'px';
      buttons.style.top = ((height + h) / 2 - 58) + 'px';
      frame.style.width = (w + 10) + 'px';
      frame.style.height = (h + 10) + 'px';
      paintIris();
      draw();
    }

    function draw() {
      var p = clamp(scrollY / run, 0, 1);
      var reveal = smooth((p - .18) / .82);
      var offset = (height / 2 - center) * smooth(p / .82);
      canvas.style.transform = 'translateY(' + offset + 'px) scale(' + (1 + 1.7 * reveal) + ')';
      canvas.style.opacity = 1 - smooth((p - .37) / .37);
      scene.style.opacity = smooth((p - .17) / .20);
      scene.style.transform = 'translateY(' + (center + offset - height / 2) + 'px) rotateX(' +
        (12 * (1 - reveal)) + 'deg) scale(' + (.79 + .21 * reveal) + ')';
      var aperture = mix(radius * .52, Math.hypot(width, height) / 2, reveal * reveal);
      scene.style.clipPath = p === 1 ? 'none' : 'circle(' + aperture + 'px at center)';
      frame.style.opacity = smooth((p - .72) / .28);
      stage.style.setProperty('--stage-light', .36 * reveal);
      follow(p);
    }
    measure();
    if (canvas.animate && root.classList.contains('opening')) {
      entrance = canvas.animate([{ opacity: 0, transform: 'scale(.88)' }, { opacity: 1, transform: 'scale(1)' }],
        { delay: 850, duration: 1100, easing: 'cubic-bezier(.16,1,.3,1)', fill: 'backwards' });
      addEventListener('scroll', function () { entrance.cancel(); }, { once: true });
    }
    onScroll.push(draw);
    addEventListener('resize', measure);
    if (document.fonts) document.fonts.ready.then(measure);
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
      Relaxed: 'Why did a puzzle game use your location?',
      Balanced: 'Why did a wallpaper app use your mic last night?',
      Strict: 'Did you mean to share your screen on that call?'
    };
    var KINDS = { Browser: 'Browsers', Calls: 'Calls and messages', Recording: 'Recording and dictation', Assistant: 'AI assistants', Game: 'Games', Windows: 'Parts of Windows', Other: 'Other known apps', Unknown: 'Unrecognised apps' };
    var DOING = { m: 'mic', c: 'camera', l: 'location', s: 'screen' };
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
          note.textContent = 'Used your ' + things;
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

  /* ---- The names of the apps slide as the page moves ---- */
  (function () {
    var box = $('#known'), rows = all('.known-row', box);
    if (calm) return;
    function draw() {
      var r = box.getBoundingClientRect(), part = clamp((innerHeight - r.top) / (innerHeight + r.height), 0, 1);
      rows.forEach(function (row, i) {
        var spare = Math.max(0, row.offsetWidth - root.clientWidth);
        row.style.transform = 'translateX(' + (-spare * (i ? 1 - part : part)).toFixed(1) + 'px)';
      });
    }
    draw(); onScroll.push(draw);
  })();

  /* ---- The mailing list. The form also works without this, by leaving the page ---- */
  all('.join').forEach(function (form) {
    form.addEventListener('submit', function (event) {
      var note = $('.join-note', form), button = $('button', form);
      event.preventDefault();
      if (!form.getAttribute('action')) { note.textContent = 'The list isn’t open yet. Please try again later.'; return; }
      button.disabled = true;
      fetch(form.action, { method: 'POST', body: new FormData(form), headers: { Accept: 'application/json' } }).then(function (reply) {
        if (!reply.ok) throw new Error();
        form.reset();
        note.textContent = 'You’re on the list.';
      }).catch(function () { note.textContent = 'That didn’t work. Please try again.'; }).then(function () { button.disabled = false; });
    });
  });

  /* Real privacy cases in the orange eye. */
  (function () {
    var stories = [
      ['Your location became an ad.', 'The FTC said InMarket didn’t fully tell people their location would be used for targeted ads. It’s now banned from selling precise locations.', 'https://www.ftc.gov/news-events/news/press-releases/2024/05/ftc-finalizes-order-inmarket-prohibiting-it-selling-or-sharing-precise-location-data'],
      ['Your privacy app sold your privacy.', 'The FTC said Avast’s antivirus collected people’s information and sold it without their consent. Avast agreed to pay $16.5 million.', 'https://consumer.ftc.gov/consumer-alerts/2024/02/software-provider-avast-will-pay-165-million-compromising-consumers-privacy'],
      ['Your most private answers became ads.', 'The FTC said BetterHelp shared health answers with Facebook, Snapchat and others for ads, after promising privacy. It agreed to pay $7.8 million.', 'https://www.ftc.gov/news-events/news/press-releases/2023/07/ftc-gives-final-approval-order-banning-betterhelp-sharing-sensitive-health-data-advertising'],
      ['The security camera became a privacy risk.', 'The FTC said Ring gave staff and contractors access to customers’ private videos and didn’t keep hackers out. Customers got over $5.6 million back.', 'https://www.ftc.gov/news-events/news/press-releases/2024/04/ftc-sends-refunds-ring-customers-stemming-2023-settlement-over-charges-company-failed-block']
    ];
    var index = 0;
    var content = $('#story-title').parentNode;
    // The grid reserves the largest story's space at the current viewport width.
    stories.forEach(function (story) {
      var measure = content.cloneNode(true);
      measure.className = 'story-measure';
      measure.removeAttribute('aria-live');
      measure.removeAttribute('aria-atomic');
      measure.setAttribute('aria-hidden', 'true');
      all('[id]', measure).forEach(function (el) { el.removeAttribute('id'); });
      $('h2', measure).textContent = story[0];
      $('p', measure).textContent = story[1];
      $('a', measure).removeAttribute('href');
      content.parentNode.appendChild(measure);
    });
    var motion, revision = 0;
    function updateStory() {
      $('#story-title').textContent = stories[index][0];
      $('#story-text').textContent = stories[index][1];
      $('#story-link').href = stories[index][2];
      $('#story-count').textContent = (index + 1) + ' / ' + stories.length;
    }
    function show(step) {
      index = (index + step + stories.length) % stories.length;
      var current = ++revision;
      var visible = getComputedStyle(content);
      var opacity = visible.opacity, transform = visible.transform;
      if (motion) motion.cancel();
      if (calm || !content.animate) {
        updateStory();
        return;
      }
      motion = content.animate([
        { opacity: opacity, transform: transform },
        { opacity: 0, transform: 'translateY(' + (-step * 8) + 'px)' }
      ], { duration: 180, easing: 'ease-in', fill: 'forwards' });
      motion.onfinish = function () {
        if (current !== revision) return;
        updateStory();
        motion.cancel();
        motion = content.animate([
          { opacity: 0, transform: 'translateY(' + (step * 12) + 'px)' },
          { opacity: 1, transform: 'translateY(0)' }
        ], { duration: 360, easing: 'cubic-bezier(.16,1,.3,1)' });
      };
    }
    $('.story-controls').hidden = false;
    $('#story-prev').addEventListener('click', function () { show(-1); });
    $('#story-next').addEventListener('click', function () { show(1); });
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
