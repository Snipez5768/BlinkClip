// BlinkClip · Bausteine für Mockups und Videos.
// Alles ist eine reine Funktion der Zeit: seek(t) zeichnet immer dasselbe Bild. So lassen sich Videos Bild für Bild aufnehmen.
const cl = (x, a = 0, b = 1) => Math.min(b, Math.max(a, x));
const mix = (a, b, k) => a + (b - a) * k;
function bez(x1, y1, x2, y2) {
  const f = (a, b, s) => 3 * (1 - s) * (1 - s) * s * a + 3 * (1 - s) * s * s * b + s * s * s;
  return t => {
    if (t <= 0) return 0; if (t >= 1) return 1;
    let lo = 0, hi = 1;
    for (let i = 0; i < 24; i++) { const m = (lo + hi) / 2; f(x1, x2, m) < t ? lo = m : hi = m; }
    return f(y1, y2, (lo + hi) / 2);
  };
}
// die Kurven aus docs/design-blink.md
const E = { io: bez(.4, 0, .2, 1), out: bez(.16, .84, .3, 1), spring: bez(.34, 1.3, .5, 1), pop: bez(.3, 1.6, .5, 1), in: bez(.4, 0, 1, 1), lin: x => x };
const tw = (t, a, d, e = E.io) => e(cl((t - a) / d));
const pulse = (t, a, d) => t > a && t < a + d ? Math.sin(Math.PI * (t - a) / d) : 0;
/** hold: rein bei a (Dauer d), raus bei b */
const hold = (t, a, b, d = .25, e = E.io) => tw(t, a, d, e) * (1 - tw(t, b, d, E.io));
/** Schlüsselbilder: [[zeit, wert, kurve?], …], Wert = Zahl oder Liste */
function kf(t, k) {
  if (t <= k[0][0]) return k[0][1];
  for (let i = 1; i < k.length; i++) if (t < k[i][0]) {
    const [t0, a] = k[i - 1], [t1, b, e = E.io] = k[i], q = e((t - t0) / (t1 - t0));
    return Array.isArray(a) ? a.map((v, j) => mix(v, b[j], q)) : mix(a, b, q);
  }
  return k[k.length - 1][1];
}
const UNIT = new Set(['opacity', 'zIndex', 'fontWeight', 'lineHeight', 'flex']);
function css(el, s) { for (const k in s) el.style[k] = typeof s[k] === 'number' && !UNIT.has(k) ? s[k] + 'px' : s[k]; return el; }
function el(p, cls = '', s = {}, html) {
  const d = document.createElement('div'); d.className = cls; css(d, s);
  if (html != null) d.innerHTML = html;
  if (p) p.appendChild(d);
  return d;
}
function icon(p, name, size, s = {}, w = 2) {
  const v = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  v.setAttribute('viewBox', '0 0 24 24'); v.setAttribute('class', 'ico');
  v.style.strokeWidth = w; v.innerHTML = `<path d="${ICON[name]}"/>`;
  css(v, { width: size, height: size, ...s });
  p.appendChild(v); return v;
}
const mid = (name, box, size) => ({ left: (box - size) / 2, top: (box - size) / 2 });
function vis(e, o) { e.style.opacity = o; e.style.visibility = o <= .001 ? 'hidden' : 'visible'; }

// ------------------------------------------------------------------ Bilder (alles selbst gezeichnet)
const PIC = {
  berge: `<svg viewBox="0 0 320 200" preserveAspectRatio="xMidYMid slice" width="100%" height="100%"><defs><linearGradient id="ga" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#2B3A78"/><stop offset=".55" stop-color="#E58E8A"/><stop offset="1" stop-color="#FFD39B"/></linearGradient></defs><rect width="320" height="200" fill="url(#ga)"/><circle cx="222" cy="104" r="22" fill="#FFF1D0"/><path d="M0 150L70 82l46 44 44-62 70 78 38-32 52 48v42H0z" fill="#4B3B6E"/><path d="M0 172l60-34 70 30 74-38 116 46v24H0z" fill="#271F45"/></svg>`,
  rechnung: `<svg viewBox="0 0 320 200" preserveAspectRatio="xMidYMid slice" width="100%" height="100%"><rect width="320" height="200" fill="#ECE9E2"/><rect x="62" y="14" width="196" height="200" rx="6" fill="#fff"/><text x="80" y="52" font-size="27" font-weight="700" fill="#1b1b1f" font-family="Segoe UI">Rechnung</text><g fill="#B9B9C2"><rect x="80" y="70" width="110" height="8" rx="4"/><rect x="80" y="88" width="150" height="8" rx="4"/><rect x="80" y="106" width="92" height="8" rx="4"/></g><rect x="80" y="132" width="160" height="2" fill="#ddd"/><rect x="80" y="148" width="58" height="12" rx="6" fill="#30D158"/><rect x="184" y="148" width="56" height="12" rx="6" fill="#1b1b1f"/></svg>`,
  chart: `<svg viewBox="0 0 320 200" preserveAspectRatio="xMidYMid slice" width="100%" height="100%"><rect width="320" height="200" fill="#15172B"/><g fill="#5E6BFF"><rect x="40" y="112" width="28" height="60" rx="6"/><rect x="82" y="84" width="28" height="88" rx="6"/><rect x="124" y="98" width="28" height="74" rx="6"/><rect x="166" y="58" width="28" height="114" rx="6"/><rect x="208" y="72" width="28" height="100" rx="6"/></g><rect x="250" y="34" width="28" height="138" rx="6" fill="#FF9F0A"/></svg>`,
};
/** die Beispiel-Webseite, die fotografiert wird: 520 × 320 */
function konto(p, s) {
  const c = el(p, 'abs', { width: 520, height: 320, background: '#F6F6FA', color: '#17171b', overflow: 'hidden', ...s });
  el(c, 'abs', { left: 32, top: 26, fontSize: 25, fontWeight: 700 }, 'Neues Konto');
  el(c, 'abs', { left: 32, top: 62, fontSize: 13.5, color: '#74747e' }, 'In einer Minute startklar.');
  [['E-Mail', 'mia@example.com', 98], ['Passwort', 'Sonnenblume-42', 166]].forEach(([a, b, y]) => {
    el(c, 'abs', { left: 32, top: y, fontSize: 12, fontWeight: 600, color: '#5a5a64' }, a);
    el(c, 'abs', { left: 32, top: y + 20, width: 270, height: 38, borderRadius: 9, background: '#fff', border: '1px solid #D8D8E0', fontSize: 15, lineHeight: '36px', paddingLeft: 13 }, b);
  });
  el(c, 'abs', { left: 32, top: 252, width: 150, height: 40, borderRadius: 10, background: '#5B5FEF', color: '#fff', fontSize: 14, fontWeight: 600, textAlign: 'center', lineHeight: '39px' }, 'Konto anlegen');
  const a = el(c, 'abs', { left: 336, top: 0, width: 184, height: 320, background: 'linear-gradient(160deg,#6C70FF,#B07CF0 60%,#FFB59E)' });
  el(a, 'abs', { left: 36, top: 92, width: 112, height: 112, borderRadius: 56, background: 'rgba(255,255,255,.26)' });
  el(a, 'abs', { left: 64, top: 120, width: 56, height: 56, borderRadius: 28, background: 'rgba(255,255,255,.75)' });
  return c;
}

// ------------------------------------------------------------------ Augen, Zeiger, Hinweis unten links
function eyes(p, x, y, sc = 1) {
  const g = el(p, 'abs', { left: x, top: y, width: 0, height: 0 });
  const one = dx => {
    const e = el(g, 'abs', { left: dx * sc - 4.5 * sc, top: -8 * sc, width: 9 * sc, height: 16 * sc, borderRadius: 4.5 * sc, background: '#fff', overflow: 'hidden' });
    const pu = el(e, 'abs', { width: 6.2 * sc, height: 10 * sc, borderRadius: 3 * sc, background: '#1C1C1E' });
    return { e, pu };
  };
  const both = [one(-7.25), one(7.25)];
  /** px, py: Blick (−1…1), lid: 0 offen … 1 zu, sy: Größe */
  return { g, draw({ px = 0, py = 0, lid = 0, sy = 1, o = 1 } = {}) {
    vis(g, o);
    both.forEach(({ e, pu }) => {
      css(pu, { left: (1.4 + cl(px, -1, 1) * .95) * sc, top: (3 + cl(py, -1, 1) * 2.4) * sc });
      e.style.transform = `scaleY(${Math.max(.09, (1 - lid) * sy)})`;
    });
  } };
}
const look = (ex, ey, x, y) => { const dx = x - ex, dy = y - ey; return { px: dx / (Math.abs(dx) + 60), py: dy / (Math.abs(dy) + 60) }; };
const blink = (t, ...at) => Math.max(0, ...at.map(a => pulse(t, a, .17)));

function pointer(p) {
  const c = el(p, 'abs', { width: 0, height: 0, zIndex: 90 });
  const ring = el(c, 'abs', { left: -15, top: -15, width: 30, height: 30, borderRadius: 15, border: '2px solid #0A84FF' });
  const v = el(c, 'abs', { left: -2, top: -2, filter: 'drop-shadow(0 2px 3px rgba(0,0,0,.4))' }, `<svg width="22" height="28" viewBox="0 0 22 28"><path d="M2 2v20.5l5.2-4.8 3.5 8 3.7-1.6-3.5-7.9 7.1-.5z" fill="#111" stroke="#fff" stroke-width="1.7" stroke-linejoin="round"/></svg>`);
  /** at = Zeiten der Klicks */
  return { c, draw(t, x, y, at = [], o = 1, press = 0) {
    css(c, { left: x, top: y }); vis(c, o);
    let k = 1, d = press; for (const a of at) { if (t >= a && t < a + .5) k = (t - a) / .5; d = Math.max(d, pulse(t, a - .08, .22)); }
    ring.style.transform = `scale(${mix(.3, 1.5, E.out(k))})`; ring.style.opacity = 1 - k;
    v.style.transform = `scale(${1 - .14 * d})`; v.style.transformOrigin = '3px 3px';
  } };
}
/** list: [von, bis, ['Win','V'], 'Text', [weitere Tastendrücke]] */
function captions(p, list) {
  const all = list.map(([a, b, keys, text, hits = []]) => {
    const c = el(p, 'cap', { zIndex: 95 }, keys.map(k => `<kbd>${k}</kbd>`).join('') + (text ? `<span>${text}</span>` : ''));
    if (!keys.length) c.style.paddingLeft = '14px';
    return { a, b, c, hits: keys.length ? [a + .35, ...hits] : [], k: [...c.querySelectorAll('kbd')] };
  });
  return t => all.forEach(({ a, b, c, hits, k }) => {
    vis(c, cl((t - a) / .16) * (1 - cl((t - b) / .18)));
    c.style.transform = `translateY(${mix(26, 0, tw(t, a, .42, E.spring))}px)`;
    const d = Math.max(0, ...hits.map(h => pulse(t, h - .1, .3)));
    k.forEach(e => css(e, { transform: `translateY(${2 * d}px)`, boxShadow: `0 ${2 - 2 * d}px 0 #4a4a4e`, background: d > .3 ? '#0A84FF' : '#2C2C2E' }));
  });
}
function win(p, x, y, w, h, title) {
  const o = el(p, 'win', { left: x, top: y, width: w, height: h });
  el(o, 'bar', {}, `${title}<i style="right:16px">✕</i><i style="right:46px">☐</i><i style="right:76px">—</i>`);
  return { o, b: el(o, 'body') };
}

// ------------------------------------------------------------------ das Win + V-Fenster
const KIND = { text: ['Text', '#8E8E93', '#161618'], link: ['Link', '#0A84FF', '#02172C'], code: ['Code', '#BF5AF2', '#1F0E28'], ort: ['MapPin', '#FF453A', '#2A0C0A'], datei: ['File', '#40C8E0', '#0B2024'], bild: ['Photo', '#FF9F0A', '#2A1B03'], farbe: [null, '#0A84FF', '#0A84FF'] };
/** Lage aller Teile für eine Liste: pics = Bilder, groups = [[Überschrift, [Einträge]], …] */
function layout(pics, groups, wide = false) {
  const m = {}, W = wide ? 315 : 430, pitch = wide ? 46 : 52, first = wide ? 33 : 35, gap = wide ? 40.6 : 44.6;
  let lab = wide ? 183 : 71, last = 0;
  if (pics.length) {
    if (!wide) m['s:Bilder'] = { y: 69.6 };
    pics.forEach((id, i) => m[id] = wide ? { x: 20 + 80 * i, y: 109, w: 64, h: 44 } : { x: 20 + 110 * i, y: 89, w: 94, h: 72 });
    lab = wide ? 183 : 191;
  } else if (wide) lab = 126;
  groups.forEach(([name, ids]) => {
    m['s:' + name] = { y: lab };
    ids.forEach((id, i) => { m[id] = { y: lab + first + pitch * i }; last = m[id].y; });
    lab = last + gap;
  });
  m.H = wide ? 660 : Math.min(597, last + 74); m.last = last;
  return m;
}
function clipWindow(p, items) {
  const o = el(p, 'pop', { zIndex: 20 });
  const list = el(o, 'abs', { left: 0, top: 0, right: 0, bottom: 0 });
  const clip = el(list, 'abs', { left: 0, right: 0, top: 58, overflow: 'hidden' });
  const inner = el(clip, 'abs', { left: 0, top: -58, width: 430, height: 900 });
  const selBg = el(inner, 'row', { background: '#1C1C1E', right: 'auto' });
  const rail = el(inner, 'abs', { left: 0, top: 0 });
  const V = {}, secs = {};
  const eye = eyes(o, 30, 30, .85);
  const head = el(o, 'abs', { left: 54, right: 14, top: 0, height: 58 });
  const box = el(head, 'abs', { left: 0, right: 72, top: 14, height: 32, borderRadius: 16, background: '#1C1C1E' });
  icon(box, 'Search', 13, { left: 12, top: 9.5, color: '#98989f' });
  const q = el(box, 'abs', { left: 34, top: 7, fontSize: 13, lineHeight: '18px', whiteSpace: 'pre' });
  const qc = el(box, 'abs', { top: 8, width: 1.5, height: 16, background: '#0A84FF' });
  const hb = ['Stack', 'Gear'].map((n, i) => { const b = el(head, 'abs', { right: 36 * (1 - i), top: 15, width: 30, height: 30, borderRadius: 15, background: '#1C1C1E', color: '#d0d0d5' }); icon(b, n, 14, mid(n, 30, 14)); return b; });
  const foot = el(list, 'abs', { left: 0, right: 0, height: 24, display: 'flex', justifyContent: 'center', gap: '6px' },
    [['↵', 'einfügen'], ['tab', 'auswählen'], ['strg A', 'alle'], ['esc', 'zu']].map(([a, b]) => `<div class="hint" style="position:static"><b>${a}</b>${b}</div>`).join(''));
  for (const id in items) {
    const it = items[id];
    if (it.pic) {
      const c = el(inner, 'abs', {});
      const ring = el(c, 'abs', { inset: '-4px', borderRadius: 16, border: '2px solid #0A84FF' });
      const im = el(c, 'tile', { inset: 0 }, PIC[it.pic]);
      const age = el(im, 'age', {}, it.age || 'jetzt');
      const hit = it.hit ? el(im, 'abs', { left: `${it.hit[0]}%`, top: `${it.hit[1]}%`, width: `${it.hit[2]}%`, height: `${it.hit[3]}%`, background: 'rgba(10,132,255,.42)', borderRadius: 3 }) : null;
      V[id] = { c, ring, im, age, hit, pic: true };
    } else {
      const c = el(inner, 'row', { right: 'auto' });
      const bg = el(c, 'fill', { borderRadius: 15, background: 'rgba(48,209,88,.11)' });
      const [ic, fg, back] = KIND[it.k];
      const kd = el(c, 'kind', { background: it.farbe || back, color: fg });
      if (ic) icon(kd, ic, 14, mid(ic, 28, 14));
      const ttl = el(c, 'ttl', { color: it.k === 'link' ? '#64ABFF' : it.k === 'code' ? '#D7B2FF' : '#fff', ...(it.k === 'code' ? { fontFamily: 'Cascadia Code,Consolas,monospace', fontSize: 12.3 } : {}) }, it.t);
      const sub = el(c, 'sub', {}, `${it.app} · ${it.age}`);
      const act = el(c, 'abs', { right: 0, top: 0, width: 262, height: 50 });
      const acts = ['StackPlus', 'Pin', 'Copy', 'Trash', 'Dots'].map((n, i) => { const b = el(act, 'rb', { left: 5 + 32 * i, top: 10 }); icon(b, n, 15, mid(n, 30, 15)); return b; });
      const ins = el(act, 'blue', { right: 8, top: 10, width: 89, height: 30 });
      icon(ins, 'Enter', 13, { left: 10, top: 8.5 }); el(ins, 'abs', { left: 28, top: 7 }, 'Einfügen');
      const ok = el(act, 'blue', { right: 8, top: 10, width: 89, height: 30, background: '#30D158', color: '#04200c' });
      icon(ok, 'Check', 13, { left: 8, top: 8.5 }, 3); el(ok, 'abs', { left: 25, top: 7 }, 'Eingefügt');
      V[id] = { c, bg, kd, ttl, sub, act, acts, ok, txt: it.t };
    }
  }
  const nodes = {};
  const line = {};
  /**
   * s.from/s.to/s.k = Übergang zwischen zwei Lagen, s.sel = gewählter Eintrag, s.selFrom/s.selK = von wo das Grau gleitet,
   * s.marks = {id: Nummer}, s.rail = 0…1, s.q = Suchtext, s.hot = [Eintrag, Knopf], s.ok = 0…1 „Eingefügt“
   */
  return { o, V, list, eye, head, inner, hb, box, clip, foot, W: 430, draw(s) {
    const k = s.k ?? 1, A = s.from || s.to, B = s.to, W = s.W ?? 430, H = s.H ?? mix(A.H, B.H, k), wide = s.wide || 0;
    css(o, { left: s.x, top: s.y, width: W, height: H });
    const op = s.open ?? 1; vis(o, cl(op * 2.2));
    o.style.transform = `scale(${mix(.82, 1, op)})`; o.style.transformOrigin = s.origin || '20px 0';
    css(clip, { height: Math.max(0, (wide ? H - 58 - 40 : H - 43 - 58)) });
    css(foot, { top: H - 35 });
    const lw = mix(414, 306, wide);
    const at = id => { const a = A[id], b = B[id]; if (a && b) return { ...b, y: mix(a.y, b.y, k), x: mix(a.x || 0, b.x || 0, k), w: mix(a.w || 0, b.w || 0, k), h: mix(a.h || 0, b.h || 0, k), o: 1 }; if (a) return { ...a, o: 1 - cl(k * 1.6) }; if (b) return { ...b, o: cl(k * 1.6 - .6) }; return null; };
    for (const key of new Set([...Object.keys(A), ...Object.keys(B)])) if (key.startsWith('s:')) {
      secs[key] ??= el(inner, 'lab', {}, key.slice(2).toUpperCase());
      const a = at(key); css(secs[key], { top: a.y - 7 }); vis(secs[key], a.o * (1 - (s.dim?.[key] || 0)));
    }
    for (const key in secs) if (!A[key] && !B[key]) vis(secs[key], 0);
    const sf = at(s.selFrom || s.sel), st = at(s.sel), sk = s.selK ?? 1;
    if (st && sf) { css(selBg, { top: mix(sf.y, st.y, sk) - 25, width: lw }); vis(selBg, (V[s.sel].pic ? 0 : 1) * (s.selO ?? 1)); } else vis(selBg, 0);
    for (const id in V) {
      const v = V[id], a = at(id);
      if (!a) { vis(v.c, 0); continue; }
      const on = s.sel === id ? sk * (s.selO ?? 1) : 0, off = 1 - (s.dim?.[id] || 0) * .72;
      vis(v.c, a.o * off);
      if (v.pic) {
        css(v.c, { left: a.x, top: a.y, width: a.w, height: a.h }); v.ring.style.opacity = on; v.age.style.opacity = 1 - wide;
        if (v.hit) v.hit.style.opacity = s.hit || 0;
        continue;
      }
      const lift = s.lift?.[id] || 0;
      css(v.c, { top: a.y - 25, width: lw, zIndex: lift > .01 ? 5 : 1, transform: `scale(${1 + .03 * lift})`, background: lift > .01 ? `rgba(44,44,46,${lift})` : 'none', boxShadow: `0 8px 20px rgba(0,0,0,${.6 * lift})` });
      const btn = on * (1 - wide) * (s.btn ?? 1), m = s.marks?.[id], r = s.rail || 0;
      v.bg.style.opacity = m ? r : 0; v.kd.style.opacity = 1 - r;
      css(v.ttl, { top: mix(7, 16, wide), width: wide > .5 ? 172 : btn > .4 ? 98 : 350 });
      const sw = v.sw ??= v.sub.offsetWidth;
      css(v.sub, { left: mix(46, 298 - sw, wide), top: mix(27, 17.5, wide) });
      if (wide > .5) v.ttl.style.width = (298 - sw - 46 - 12) + 'px';
      vis(v.act, btn);
      v.acts.forEach((b, i) => { const h = s.hot && s.hot[0] === id && s.hot[1] === i ? (s.hot[2] ?? 1) : 0; css(b, { background: `rgba(72,72,76,${.8 * h})`, color: h > .5 ? '#fff' : '#c9c9ce' }); b.firstChild.style.transform = `scale(${1 + .28 * h})`; });
      vis(v.ok, s.sel === id ? (s.ok || 0) : 0);
      if (s.q !== undefined) { const i = s.q ? v.txt.toLowerCase().indexOf(s.q.toLowerCase()) : -1; const h = i < 0 ? v.txt : v.txt.slice(0, i) + '<mark>' + v.txt.slice(i, i + s.q.length) + '</mark>' + v.txt.slice(i + s.q.length); if (v.h !== h) v.ttl.innerHTML = v.h = h; }
    }
    // die Leiste mit den Punkten
    const r = s.rail || 0, ids = Object.keys(V).filter(id => !V[id].pic && B[id]).sort((a, b) => B[a].y - B[b].y);
    vis(rail, r);
    ids.forEach((id, i) => {
      const n = nodes[id] ??= el(rail, 'dot', { zIndex: 3 }), m = s.marks?.[id], pk = m ? (s.pops?.[id] ?? 1) : 0, y = at(id).y;
      const d = mix(14, 21, pk);
      css(n, { left: 31 - d / 2, top: y - d / 2, width: d, height: d, background: m ? '#30D158' : '#000', border: m ? '0' : '2px solid #0A84FF', fontSize: 11, lineHeight: d + 'px', transform: `scale(${m ? mix(.7, 1, pk) : 1})` });
      const nt = m ? String(m) : ''; if (n.textContent !== nt) n.textContent = nt;
      const nx = ids[i + 1];
      const l = line[id] ??= el(rail, 'abs', { width: 4, borderRadius: 2, left: 29 });
      if (nx && at(nx).y - y < 60) { const g = m && s.marks?.[nx] && Math.abs(s.marks[nx] - m) === 1; css(l, { top: y + 8, height: at(nx).y - y - 16, background: g ? '#30D158' : '#0A4A8C' }); vis(l, 1); } else vis(l, 0);
    });
    if (q._t !== (s.q || '')) { q._t = s.q || ''; q.textContent = q._t || 'Tippen zum Suchen'; q.style.color = q._t ? '#fff' : '#8E8E93'; }
    css(qc, { left: 35 + (q._t ? q.offsetWidth : 0), opacity: s.q ? 1 : 0 });
    if (s.look) eye.draw(s.look);
    hb.forEach((b, i) => { const h = s.hb?.[i] || 0; b.style.background = `rgb(${mix(28, 72, h)},${mix(28, 72, h)},${mix(30, 76, h)})`; b.firstChild.style.transform = `scale(${1 + .25 * h}) rotate(${i ? 60 * h : 0}deg)`; });
  } };
}

// ------------------------------------------------------------------ Stapel-Karte und Insel
function stackCard(p, names) {
  const o = el(p, 'pop', { width: 212, zIndex: 19, borderRadius: 22 });
  icon(o, 'Stack', 13, { left: 14, top: 13 });
  const h = el(o, 'abs num', { left: 32, top: 11, fontSize: 12.5, fontWeight: 600 });
  el(o, 'abs', { left: 14, top: 31, fontSize: 9.5, color: '#8E8E93', lineHeight: '12px' }, 'Von oben nach unten · ziehen zum<br>Sortieren');
  const it = names.map((n, i) => {
    const y = 64 + 38 * i, g = el(o, 'abs', { left: 0, top: y, width: 212, height: 31 });
    if (i) el(g, 'abs', { left: 19, top: -14, width: 3, height: 21, background: '#30D158' });
    el(g, 'dot', { left: 12, top: 7, width: 17, height: 17, background: '#30D158', fontSize: 9.5, lineHeight: '17px' }, i + 1);
    const b = el(g, 'abs', { left: 39, top: 0, width: 161, height: 31, borderRadius: 10, background: '#1C1C1E', fontSize: 11, fontWeight: 600, lineHeight: '30px', paddingLeft: 9, whiteSpace: 'nowrap', overflow: 'hidden' }, `<span style="display:block;width:122px;overflow:hidden;text-overflow:ellipsis">${n}</span>`);
    icon(b, 'X', 11, { right: 8, top: 10, color: '#a0a0a6' });
    return g;
  });
  const f = el(o, 'abs', { left: 0, width: 212, height: 74 });
  el(f, 'abs', { left: 10, top: 0, width: 93, height: 28, borderRadius: 14, background: '#2C2C2E', fontSize: 11, textAlign: 'center', lineHeight: '27px' }, 'Aufheben');
  const as = el(f, 'abs', { left: 109, top: 0, width: 93, height: 28, borderRadius: 14, background: '#2C2C2E', fontSize: 11, lineHeight: '27px', paddingLeft: 32 }, 'Als Stapel');
  icon(as, 'Stack', 11, { left: 15, top: 8 });
  const all = el(f, 'abs', { left: 10, top: 34, width: 192, height: 30, borderRadius: 15, background: '#30D158', color: '#04200c', fontSize: 11.5, fontWeight: 600, lineHeight: '29px', paddingLeft: 70 }, 'Alle einfügen');
  icon(all, 'Enter', 12, { left: 52, top: 9 }, 2.6);
  /** n = Anzahl (darf zwischen zwei Zahlen liegen), hot = 0…1 auf „Als Stapel“ */
  return { o, draw(x, y, n, open, hot = 0) {
    css(o, { left: x, top: y, height: 64 + 38 * n + 76 }); vis(o, cl(open * 2));
    o.style.transform = `translateX(${mix(-26, 0, open)}px) scale(${mix(.94, 1, open)})`; o.style.transformOrigin = '0 30%';
    h.textContent = 'Stapel · ' + Math.max(1, Math.round(n));
    it.forEach((g, i) => { const q = cl(n - i); vis(g, q); g.style.transform = `translateY(${mix(-12, 0, q)}px)`; });
    css(f, { top: 64 + 38 * n + 2 });
    css(as, { background: `rgb(${mix(44, 10, hot)},${mix(44, 132, hot)},${mix(46, 255, hot)})` });
  } };
}
function stackIsland(p, next) {
  const o = el(p, 'abs', { left: 640, top: 14, zIndex: 40, background: '#000', overflow: 'hidden', boxShadow: '0 0 0 .5px rgba(255,255,255,.2),0 10px 28px rgba(0,0,0,.4)' });
  const c = el(o, 'abs', { left: 0, top: 0, width: 470, height: 42 });
  const ey = eyes(c, 27, 21, .85);
  el(c, 'abs', { left: 54, top: 10, width: 25, height: 17, borderRadius: 5, background: '#1C1C1E', border: '.5px solid #3a3a3c' });
  const card = el(c, 'abs', { left: 50, top: 14, width: 25, height: 17, borderRadius: 5, background: '#2C2C2E' }); icon(card, 'Text', 10, { left: 7.5, top: 3.5, color: '#98989f' });
  el(c, 'abs', { left: 92, top: 11, fontSize: 14, fontWeight: 600 }, 'Stapel');
  const wheel = el(c, 'abs', { left: 138, top: 8, width: 18, height: 26, overflow: 'hidden' });
  const roll = el(wheel, 'abs num', { left: 0, top: 0, width: 18, textAlign: 'center', fontSize: 17, fontWeight: 700, lineHeight: '26px', textShadow: '0 0 9px rgba(255,255,255,.7)' }, [0, 1, 2, 3, 4, 5].map(n => `<div>${n}</div>`).join(''));
  el(c, 'abs', { left: 161, top: 12, fontSize: 13, color: '#aeaeb2' }, 'übrig');
  const nx = next.map(n => el(c, 'abs', { left: 200, top: 12, width: 226, fontSize: 13, color: '#8E8E93', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }, '· als Nächstes: ' + n));
  const x = el(c, 'abs', { right: 9, top: 9, width: 24, height: 24, borderRadius: 12, background: '#2C2C2E' }); icon(x, 'X', 12, mid('', 24, 12));
  const done = el(o, 'fill', { background: '#30D158', color: '#04200c', fontSize: 14, fontWeight: 700 });
  const dt = el(done, 'abs', { left: 0, right: 0, top: 11, textAlign: 'center', paddingLeft: 20 }, 'Stapel fertig'); icon(dt, 'Check', 15, { left: 'calc(50% - 56px)', top: 2.5 }, 3);
  /** n = übrig (rollt), i = welcher Eintrag als Nächstes steht, show/fin/gone = 0…1 */
  return { draw({ n, i, show, fin = 0, gone = 0, eye = {} }) {
    const w = mix(mix(120, 470, show), 60, gone), h = mix(mix(34, 42, show), 5, gone);
    css(o, { width: w, height: h, marginLeft: -w / 2, borderRadius: h / 2, top: mix(mix(-60, 14, cl(show * 2.4)), -8, cl(gone * 2 - 1)) });
    vis(o, show > .001 ? 1 - cl(gone * 4 - 3) : 0);
    c.style.left = (w - 470) / 2 + 'px'; c.style.opacity = cl(show * 2.5 - 1.5);
    roll.style.transform = `translateY(${-26 * n}px)`;
    nx.forEach((e, j) => vis(e, 1 - cl(Math.abs(i - j) * 2)));
    done.style.transform = `translateX(${mix(-101, 0, fin)}%)`; dt.style.opacity = 1 - cl(gone * 4);
    ey.draw(eye);
  } };
}

// ------------------------------------------------------------------ Kamera: alles außer Hintergrund und Hinweisen
function camera(p) {
  const c = el(p, 'fill', { transformOrigin: '0 0' });
  /** f = [x, y, zoom]: dieser Punkt der Bühne steht in der Bildmitte */
  return { c, to([x, y, z]) { c.style.transform = `translate(${640 - x * z}px,${360 - y * z}px) scale(${z})`; } };
}
