// Die Szenen. Jede baut ihre Bühne einmal auf und liefert eine Funktion, die das Bild zur Zeit t zeichnet.
const LISTE = {
  b1: { pic: 'berge', age: 'jetzt' }, b2: { pic: 'rechnung', age: '20 Min.', hit: [17, 12, 51, 17] }, b3: { pic: 'chart', age: '21 Std.' },
  adr: { k: 'ort', t: 'Alexanderplatz 1, 10178 Berlin', app: 'Maps', age: '23 Std.' },
  lnk: { k: 'link', t: 'https://example.com/fotos/wochenende', app: 'Browser', age: '2 Min.' },
  wa: { k: 'text', t: 'Treffen wir uns um 18 Uhr am Hauptbahnhof?', app: 'Nachrichten', age: '5 Min.' },
  cod: { k: 'code', t: 'const isl = new Island({ eyes: true });', app: 'Editor', age: '12 Min.' },
  far: { k: 'farbe', t: '#0A84FF', app: 'Design', age: '1 Std.' },
  ml: { k: 'text', t: 'Danke dir, das passt perfekt so! Ich schicke dir die Unterlagen morgen früh.', app: 'Mail', age: '1 T.' },
  dat: { k: 'datei', t: 'Rechnung_Mai.pdf', app: 'Explorer', age: '2 T.' },
};
const PICS = ['b1', 'b2', 'b3'];
const ALLES = [['Angeheftet', ['adr']], ['Heute', ['lnk', 'wa', 'cod', 'far']], ['Gestern', ['ml']], ['Früher', ['dat']]];
const SC = {};

// 1 ─ Win + V: Fenster am Cursor, anheften, einfügen
SC.verlauf = { dur: 9.2, build(p) {
  el(p, 'desk'); const cam = camera(p);
  const d = win(cam.c, 70, 70, 700, 480, 'Neue Nachricht');
  el(d.b, 'txt', { left: 34, top: 28 }, 'Hi Mia,\n\nhier sind die Fotos vom Wochenende: ');
  const w0 = 312, link = el(d.b, 'txt new', { left: 34, top: 112, color: '#0A64D6' }, LISTE.lnk.t);
  const car = el(d.b, 'caret', {});
  const cw = clipWindow(cam.c, LISTE), cap = captions(p, [[.4, 2.6, ['Win', 'V'], 'Verlauf am Cursor'], [2.9, 5.3, [], 'Anheften, was bleiben soll'], [5.6, 8.9, ['↵'], 'Einfügen', [6.75]]]), cur = pointer(cam.c);
  const L0 = layout(PICS, ALLES), L1 = layout(PICS, [['Angeheftet', ['wa', 'adr']], ['Heute', ['lnk', 'cod', 'far']], ['Gestern', ['ml']], ['Früher', ['dat']]]);
  const X = 470, Y = 62;
  return t => {
    cam.to(kf(t, [[.6, [640, 360, 1]], [1.7, [625, 352, 1.14]], [7.5, [625, 352, 1.14]], [8.4, [560, 340, 1.12]]]));
    const open = tw(t, .85, .45, E.spring) * (1 - tw(t, 7.45, .25, E.in)), pin = tw(t, 4.35, .6, E.spring);
    const y0 = L0.wa.y, y1 = L1.lnk.y;
    const [mx, my] = kf(t, [[1.3, [1090, 640]], [2.7, [X + 200, Y + y0 + 4], E.io], [3.1, [X + 200, Y + y0 + 4]], [3.95, [X + 216, Y + y0 + 1]], [5.1, [X + 216, Y + y0 + 1]], [6.1, [X + 330, Y + y1 + 6]], [7.6, [X + 330, Y + y1 + 6]], [8.6, [1060, 560]]]);
    let sel = 'b1', selFrom = 'b1', selK = 1;
    if (t >= 2.45 && t < 5.65) { sel = 'wa'; selFrom = 'wa'; }
    if (t >= 5.65) { sel = 'lnk'; selFrom = 'wa'; selK = tw(t, 5.65, .28, E.spring); }
    cw.draw({ x: X, y: Y, open, from: L0, to: L1, k: pin, sel, selFrom, selK, origin: '10px 60px', btn: sel === 'wa' ? tw(t, 2.5, .2) : tw(t, 5.75, .2),
      hot: ['wa', 1, hold(t, 3.8, 4.7, .15)], lift: { wa: pulse(t, 4.3, .65) }, ok: tw(t, 6.85, .12), look: { ...look(X + 30, Y + 30, mx, my), lid: Math.max(blink(t, 2.2, 5.2), .7 * hold(t, 6.85, 7.4, .12)) } });
    vis(link, t > 6.85 ? 1 : 0); link.style.background = `rgba(10,132,255,${.22 * (1 - tw(t, 7.9, .9))})`;
    css(car, { left: t > 6.85 ? 36 + link.offsetWidth : 34, top: 116 }); car.style.opacity = (t * 1.7 % 1) < .55 || (t > 6.8 && t < 7.6) ? 1 : 0;
    cur.draw(t, mx, my, [4.3], cl((t - 1.2) * 4)); cap(t);
  };
} };

// 2 ─ Suche, auch in Bildern
SC.suche = { dur: 6.4, build(p) {
  el(p, 'desk'); const cam = camera(p);
  const cw = clipWindow(cam.c, LISTE), cap = captions(p, [[.3, 2.5, [], 'Einfach lostippen'], [2.8, 6.1, [], 'Findet auch Wörter auf Bildern']]);
  const zoom = el(cam.c, 'tile', { width: 330, height: 206, zIndex: 30, borderRadius: 18, boxShadow: '0 20px 50px rgba(0,0,0,.4)' }, PIC.rechnung);
  el(zoom, 'abs', { left: '23%', top: '12%', width: '42%', height: '17%', background: 'rgba(10,132,255,.38)', borderRadius: 4 });
  const L0 = layout(PICS, ALLES), L1 = layout(['b2'], [['Früher', ['dat']]]), X = 425, Y = 62;
  return t => {
    cam.to(kf(t, [[2.5, [640, 360, 1]], [3.6, [850, 232, 1.46]]]));
    const word = 'rechnung', n = Math.floor(cl((t - 1.1) / 1.25) * word.length + .001), q = word.slice(0, n), f = tw(t, 2.55, .55, E.spring), dm = tw(t, 1.35, .3);
    const dim = {}; ['b1', 'b3', 'adr', 'lnk', 'wa', 'cod', 'far', 'ml', 's:Angeheftet', 's:Heute', 's:Gestern'].forEach(i => dim[i] = dm);
    cw.draw({ x: X, y: Y, open: tw(t, .1, .45, E.spring), from: L0, to: L1, k: f, sel: 'b2', selO: tw(t, 2.7, .2), q, dim, hit: tw(t, 1.7, .3), look: { px: .8, py: mix(-.1, .9, f), lid: blink(t, .9, 4.4) } });
    const z = tw(t, 3.2, .55, E.spring), a = [X + 20, Y + 89, 94], b = [900, 150, 330];
    css(zoom, { left: mix(a[0], b[0], z), top: mix(a[1], b[1], z), transform: `scale(${mix(94 / 330, 1, z)})`, transformOrigin: '0 0' }); vis(zoom, cl(z * 5));
    cap(t);
  };
} };

// 3 ─ Kopier-Stapel: anhaken, Als Stapel, dreimal Strg + V
SC.stapel = { dur: 12.6, build(p) {
  el(p, 'desk'); const cam = camera(p);
  const T = { nam: { k: 'text', t: 'Mia Sommer', app: 'Notizen', age: '1 Min.' }, str: { k: 'ort', t: 'Lindenweg 12, 50667 Köln', app: 'Notizen', age: '1 Min.' }, em: { k: 'text', t: 'mia@example.com', app: 'Notizen', age: '2 Min.' }, ...LISTE };
  delete T.adr; delete T.wa; delete T.ml; delete T.dat;
  const d = win(cam.c, 64, 84, 520, 430, 'Bestellung');
  el(d.b, 'abs', { left: 34, top: 24, fontSize: 24, fontWeight: 700 }, 'Lieferadresse');
  const ids = ['nam', 'str', 'em'];
  const F = [['Name', 'nam'], ['Anschrift', 'str'], ['E-Mail', 'em']].map(([n, id], i) => {
    el(d.b, 'abs', { left: 34, top: 76 + 84 * i, fontSize: 13, fontWeight: 600, color: '#666670' }, n);
    const b = el(d.b, 'abs', { left: 34, top: 98 + 84 * i, width: 440, height: 44, borderRadius: 10, border: '1.5px solid #D8D8E0', background: '#fff' });
    return { b, s: el(b, 'abs new', { left: 10, top: 8, fontSize: 16, lineHeight: '26px', padding: '0 5px' }, T[id].t), c: el(b, 'caret', { left: 14, top: 10 }) };
  });
  const cw = clipWindow(cam.c, T), card = stackCard(cam.c, ids.map(i => T[i].t)), isl = stackIsland(p, ids.map(i => T[i].t));
  const V = [7.2, 8.15, 9.1], cap = captions(p, [[.4, 3.3, [], 'Haken setzen: einfach darüberziehen'], [3.6, 6, [], 'Als Stapel übernehmen'], [6.5, 10.6, ['Strg', 'V'], 'fügt immer den nächsten ein', V.map(v => v - .05)]]), cur = pointer(cam.c);
  const L = layout(PICS, [['Heute', ['nam', 'str', 'em', 'lnk', 'cod', 'far']]]), X = 610, Y = 62, cx = X + 31;
  return t => {
    cam.to(kf(t, [[5.5, [640, 360, 1]], [6.6, [330, 306, 1.28]], [10.9, [330, 306, 1.28]], [11.9, [640, 360, 1]]]));
    const g = tw(t, 5.35, .28, E.in), open = tw(t, .1, .45, E.spring) * (1 - g);
    const [mx, my] = kf(t, [[.5, [900, 600]], [1.35, [cx + 2, Y + L.nam.y + 3]], [1.6, [cx + 2, Y + L.nam.y + 3]], [2.7, [cx + 2, Y + L.em.y + 6]], [3.2, [cx + 2, Y + L.em.y + 6]], [4.6, [X + 442 + 155, Y + 64 + 114 + 18]], [5.6, [X + 442 + 155, Y + 64 + 114 + 18]], [6.7, [560, 560]]]);
    const hitT = ids.map(id => 1.55 + 1.15 * E.io(0) + (L[id].y - L.nam.y) / (L.em.y - L.nam.y) * .95), marks = {}, pops = {};
    ids.forEach((id, i) => { if (t >= hitT[i]) { marks[id] = i + 1; pops[id] = tw(t, hitT[i], .35, E.pop); } });
    const n = ids.reduce((s, id, i) => s + tw(t, hitT[i], .3, E.out), 0), at = Object.keys(marks).pop() || 'nam';
    cw.draw({ x: X, y: Y, open, to: L, sel: at, selO: 0, marks, pops, rail: tw(t, 1.45, .25), look: { ...look(X + 30, Y + 30, mx, my), lid: blink(t, 1, 3.4) } });
    card.draw(X + 442, Y, Math.max(n, .001), tw(t, 1.7, .4, E.spring) * (1 - g), hold(t, 4.45, 5.4, .15));
    const rolled = V.reduce((s, v) => s + tw(t, v + .05, .3, E.spring), 0);
    isl.draw({ n: 3 - rolled, i: Math.min(2, V.filter(v => t > v + .12).length), show: tw(t, 5.55, .6, E.spring), fin: tw(t, 9.75, .45, E.io), gone: tw(t, 11, .6, E.io), eye: { ...look(420, 34, 300, 300), lid: Math.max(blink(t, 6.6, 9.6), ...V.map(v => .6 * pulse(t, v, .3))) } });
    F.forEach(({ b, s, c }, i) => {
      const done = t >= V[i], act = t >= 5.9 && (i ? t >= V[i - 1] + .3 : true) && t < V[i] + .3;
      vis(s, done ? 1 : 0); s.style.background = `rgba(48,209,88,${.35 * (1 - tw(t, V[i] + .3, .7))})`; s.style.transform = `translateY(${mix(-8, 0, tw(t, V[i], .25, E.spring))}px)`;
      b.style.borderColor = act ? '#0A84FF' : '#D8D8E0'; c.style.opacity = act && !done && (t * 1.7 % 1) < .55 ? 1 : 0;
    });
    cur.draw(t, mx, my, [5.2], cl((t - .4) * 4), t > 1.5 && t < 2.75 ? 1 : 0); cap(t);
  };
} };

// 4 ─ Screenshot: Bereich aufziehen, das Bild fliegt in die Ecke
const SHOT = { x: 330, y: 150, w: 520, h: 320 }, ECKE = { w: 220, h: 220 * 320 / 520 };
ECKE.x = 1280 - 16 - ECKE.w; ECKE.y = 720 - 16 - ECKE.h;
function browser(p) {
  const d = win(p, 210, 70, 760, 500, 'Konto anlegen');
  css(d.b, { background: '#E7E7EF' }); konto(d.b, { left: SHOT.x - 210, top: SHOT.y - 106, borderRadius: 0 });
  return d;
}
/** ein Screenshot als frei bewegliches Bild: zeichnet ihn in das Rechteck r */
function shotPic(p, z = 30) {
  const o = el(p, 'abs', { zIndex: z, overflow: 'hidden', transformOrigin: '0 0' }), c = konto(o, { left: 0, top: 0 });
  return { o, c, draw(x, y, w, rad, op = 1, rot = 0, sh = 1) { const k = w / 520; css(o, { left: x, top: y, width: 520, height: 320, borderRadius: rad / k, boxShadow: `0 ${10 / k}px ${30 / k}px rgba(0,0,0,${.4 * sh})`, transform: `scale(${k}) rotate(${rot}deg)` }); vis(o, op); } };
}
function crosshair(p) { return el(p, 'abs', { zIndex: 14 }, '<svg width="26" height="26" viewBox="0 0 26 26" style="position:absolute;left:-13px;top:-13px"><path d="M0 13h26M13 0v26" stroke="#fff" stroke-width="2.6"/><path d="M.8 13h24.4M13 .8v24.4" stroke="#000" stroke-width="1.1"/></svg>'); }
SC.screenshot = { dur: 8.6, build(p) {
  el(p, 'desk'); browser(p);
  const dim = el(p, 'abs', { zIndex: 10, boxShadow: '0 0 0 3000px rgba(0,0,0,.42)' }), sel = el(p, 'abs', { zIndex: 11, border: '1.5px solid #fff' });
  const g = [0, 1, 2, 3].map(i => el(sel, 'abs', { width: 9, height: 9, borderRadius: 5, background: '#fff', left: i % 2 ? 'calc(100% - 4px)' : -5, top: i > 1 ? 'calc(100% - 4px)' : -5 }));
  const tag = el(p, 'abs num', { zIndex: 12, background: 'rgba(0,0,0,.8)', borderRadius: 9, padding: '3px 8px', fontSize: 12, fontWeight: 600, whiteSpace: 'nowrap' });
  const bar = el(p, 'abs glass', { zIndex: 13, height: 56, borderRadius: 19, width: 238, left: 521 });
  const x = el(bar, 'abs', { left: 11, top: 15, width: 24, height: 24, borderRadius: 12, background: 'rgba(255,255,255,.14)' }); icon(x, 'X', 13, mid('', 24, 13));
  [['Area', 'Bereich'], ['Window', 'Fenster'], ['Screen', 'Ganz']].forEach(([ic, n], i) => { const b = el(bar, 'abs', { left: 46 + 62 * i, top: 6, width: 58, height: 42, borderRadius: 12, background: i ? 'none' : '#3A3A3C', color: i ? '#AEAEB2' : '#fff', fontSize: 10.5, textAlign: 'center', paddingTop: 24 }, n); const v = icon(b, ic, 17, { left: 20.5, top: 6 }); if (!i) v.style.strokeDasharray = '4 3.4'; });
  const cross = crosshair(p);
  const pic = shotPic(p), shade = el(p, 'abs', { zIndex: 31, left: ECKE.x, top: ECKE.y, width: ECKE.w, height: ECKE.h, borderRadius: 12, background: 'rgba(0,0,0,.45)' });
  const rb = ['Eye', 'Download'].map((n, i) => { const b = el(shade, 'abs', { left: 63 + 50 * i, top: ECKE.h / 2 - 22, width: 44, height: 44, borderRadius: 22, background: 'rgba(30,30,32,.85)' }); icon(b, n, 20, mid('', 44, 20)); return b; });
  const cap = captions(p, [[.3, 4.2, ['Strg', 'Alt', 'S'], 'Screenshot'], [4.6, 8.3, [], 'Liegt bereit, ohne Datei']]), cur = pointer(p);
  return t => {
    const fr = t >= .85 && t < 4.05, S = SHOT, k = tw(t, 2, 1.55);
    const [cx, cy] = kf(t, [[.9, [980, 560]], [1.8, [S.x, S.y]], [2, [S.x, S.y]], [3.55, [S.x + S.w, S.y + S.h]]]);
    const w = Math.max(0, cx - S.x), h = Math.max(0, cy - S.y), drag = t >= 2 && t < 4.05;
    css(dim, drag ? { left: S.x, top: S.y, width: w, height: h } : { left: 0, top: 0, width: 0, height: 0 }); vis(dim, fr ? tw(t, .85, .2) : t > 1 ? 1 - tw(t, 4.05, .25) : 0);
    css(sel, { left: S.x, top: S.y, width: w, height: h }); vis(sel, drag ? 1 : 0);
    css(tag, { left: S.x + w / 2 - 34, top: S.y + h + 10 }); tag.textContent = `${Math.round(w * 1.5)} × ${Math.round(h * 1.5)}`; vis(tag, drag && w > 60 ? 1 : 0);
    css(bar, { top: 642, transform: `translateY(${mix(90, 0, tw(t, .95, .55, E.spring))}px)` }); vis(bar, fr ? tw(t, .95, .2) : t > 1 ? 1 - tw(t, 4.05, .2) : 0);
    css(cross, { left: cx, top: cy }); vis(cross, fr ? 1 : 0);
    const f = tw(t, 4.05, .75, bez(.45, .05, .25, 1)), hv = hold(t, 6, 7.8, .2);
    const pw = mix(S.w, ECKE.w, f), px = mix(S.x, ECKE.x, f), py = mix(S.y, ECKE.y, f) - 120 * Math.sin(Math.PI * f), b = 1 + .05 * pulse(t, 4.75, .3);
    pic.draw(px - (b - 1) * pw / 2, py - (b - 1) * pw * .3, pw * b, mix(0, 12, f), t >= 4.05 ? 1 : 0, 0, f);
    vis(shade, hv); rb.forEach((e, i) => { const q = tw(t, 6 + .06 * i, .35, E.pop), ho = i === 0 ? hold(t, 6.6, 7.7, .2) : 0; e.style.transform = `scale(${q * (1 + .1 * ho)})`; e.style.background = `rgba(${mix(30, 72, ho)},${mix(30, 72, ho)},${mix(32, 76, ho)},.9)`; });
    const [mx, my] = kf(t, [[4.4, [S.x + S.w, S.y + S.h]], [6, [ECKE.x + 150, ECKE.y + 100]], [6.6, [ECKE.x + 88, ECKE.y + 72]], [7.6, [ECKE.x + 88, ECKE.y + 72]], [8.3, [960, 500]]]);
    cur.draw(t, mx, my, [], t < .85 ? 0 : cl((t - 4.1) * 6)); cap(t);
  };
} };

// 5 ─ Editor: Pfeil, Nummern, Verpixeln, Fertig
SC.editor = { dur: 12.4, build(p) {
  el(p, 'desk'); browser(p);
  const back = el(p, 'fill hinten', { background: 'rgba(8,8,14,.78)', zIndex: 20 });
  const R = { x: 316, y: 104, w: 832 * .78 }, K = R.w / 520; // 1,248-fach
  const pic = shotPic(p), ink = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
  ink.setAttribute('viewBox', '0 0 520 320'); css(ink, { position: 'absolute', left: 0, top: 0, width: 520, height: 320, overflow: 'visible' });
  let px = ''; let sd = 7; const rnd = () => (sd = sd * 16807 % 2147483647) / 2147483647;
  for (let y = 0; y < 3; y++) for (let x = 0; x < 13; x++) { const v = Math.round(150 + 95 * rnd()); px += `<rect x="${41 + 10 * x}" y="${190 + 10 * y}" width="10.3" height="10.3" fill="rgb(${v},${v},${v + 6})"/>`; }
  ink.innerHTML = `<defs><clipPath id="pxc"><rect x="41" y="190" width="0" height="30"/></clipPath></defs><g clip-path="url(#pxc)">${px}</g><path class="a" d="M318 236L198 268" stroke="#FF453A" stroke-width="6" stroke-linecap="round" fill="none"/><path class="b" d="M218 250L196 268.5 224 276" stroke="#FF453A" stroke-width="6" stroke-linecap="round" stroke-linejoin="round" fill="none"/>` + [[322, 137], [322, 205]].map(([x, y], i) => `<g class="n"><circle cx="${x}" cy="${y}" r="14" fill="#0A84FF"/><text x="${x}" y="${y + 5.5}" font-size="16" font-weight="700" fill="#fff" text-anchor="middle" font-family="Segoe UI">${i + 1}</text></g>`).join('');
  pic.c.appendChild(ink);
  const clipR = ink.querySelector('rect'), A = ink.querySelector('.a'), B = ink.querySelector('.b'), N = [...ink.querySelectorAll('.n')], len = A.getTotalLength();
  const isl = el(p, 'abs', { left: 580, top: 14, width: 120, height: 34, borderRadius: 17, background: '#000', zIndex: 40 }), ey = eyes(isl, 60, 17);
  const top = el(p, 'fill', { zIndex: 41 });
  const cx = el(top, 'abs', { left: R.x, top: 60, width: 34, height: 34, borderRadius: 17, background: '#3A3A3C' }); icon(cx, 'X', 14, mid('', 34, 14));
  const pill = (r, w, ic, tx, bg) => { const b = el(top, 'abs', { left: R.x + R.w - r - w, top: 60, width: w, height: 34, borderRadius: 17, background: bg, fontSize: 13, fontWeight: 600, lineHeight: '33px', paddingLeft: 35, whiteSpace: 'nowrap' }, tx); icon(b, ic, 15, { left: 13, top: 9.5 }, 2.2); return b; };
  pill(208, 112, 'Scan', 'Textmodus', '#2C2C2E'); pill(96, 104, 'Copy', 'Als Kopie', '#2C2C2E'); const ok = pill(0, 88, 'Check', 'Fertig', '#0A84FF');
  const tools = ['Undo', 'Redo', 'Pointer', 'Pencil', 'Highlight', 'ArrowUpRight', 'Square', 'Circle', 'Letter', 'Number', 'Pixels', 'Crop'], TX = i => 24 + 42 * i + (i > 1 ? 14 : 0), names = { 5: 'Pfeil', 9: 'Nummern', 10: 'Verpixeln' };
  const cb = el(p, 'abs', { left: 640 - 270 + 0, top: 634, width: 540, height: 54, borderRadius: 27, background: '#000', zIndex: 42, boxShadow: '0 0 0 .5px rgba(255,255,255,.18),0 14px 34px rgba(0,0,0,.4)' });
  const mark = el(cb, 'abs', { top: 6, width: 42, height: 42, borderRadius: 21, background: '#3A3A3C' });
  el(cb, 'abs', { left: 99, top: 16, width: 1, height: 22, background: '#3a3a3c' });
  const ti = tools.map((n, i) => { const v = icon(cb, n, 18, { left: TX(i) - 9 + 3, top: 18, color: i < 2 ? '#5a5a5e' : '#c9c9ce' }); if (n === 'Pointer') v.style.strokeWidth = 2; return v; });
  const dot = el(cb, 'abs', { top: 41, width: 5, height: 5, borderRadius: 3 });
  const tip = el(p, 'abs', { zIndex: 43, top: 598, height: 26, borderRadius: 13, background: '#000', fontSize: 12, fontWeight: 600, lineHeight: '25px', padding: '0 11px', whiteSpace: 'nowrap', boxShadow: '0 0 0 .5px rgba(255,255,255,.2)' });
  const cur = pointer(p), cap = captions(p, [[.3, 2.2, [], 'Rechtsklick: bearbeiten'], [2.7, 6.6, [], 'Pfeile und Nummern'], [6.9, 9.9, [], 'Passwort verpixeln'], [11, 12.2, [], 'Liegt sofort bereit']]);
  const P = (x, y) => [R.x + x * K, R.y + y * K], TB = i => [370 + TX(i) + 3, 662];
  const steps = [[1.7, 5], [4.35, 9], [6.75, 10]];
  return t => {
    const f = tw(t, 1, .6, bez(.3, .9, .3, 1)), g = tw(t, 10.35, .7, bez(.45, .05, .25, 1)), q = f * (1 - g), ui = tw(t, 1.35, .4, E.spring) * (1 - tw(t, 10.25, .2));
    pic.draw(mix(ECKE.x, R.x, q), mix(ECKE.y, R.y, q) - 90 * Math.sin(Math.PI * g), mix(ECKE.w, R.w, q), mix(12, 4, q), 1);
    vis(back, q); vis(top, ui); top.style.transform = `translateY(${mix(-14, 0, ui)}px)`;
    vis(cb, ui); cb.style.transform = `translateY(${mix(40, 0, ui)}px)`;
    vis(isl, ui);
    const pts = [[.0, [980, 470]], [.75, [ECKE.x + 110, ECKE.y + 70]], [1.3, [ECKE.x + 110, ECKE.y + 70]], [2.1, TB(5)], [2.45, TB(5)], [3, P(318, 236)], [3.1, P(318, 236)], [3.8, P(196, 268)], [3.95, P(196, 268)], [4.5, TB(9)], [4.75, TB(9)], [5.3, P(322, 137)], [5.5, P(322, 137)], [6.05, P(322, 205)], [6.25, P(322, 205)], [6.9, TB(10)], [7.15, TB(10)], [7.75, P(41, 188)], [7.85, P(41, 188)], [8.7, P(172, 221)], [8.95, P(172, 221)], [9.7, [R.x + R.w - 44, 78]], [10.4, [R.x + R.w - 44, 78]], [11.6, [1010, 500]]];
    const [mx, my] = kf(t, pts);
    ey.draw({ ...look(640, 31, mx, my), lid: Math.max(blink(t, 2.6, 6.5, 9.4), .7 * hold(t, 10.1, 10.6, .1)) });
    let ix = 5; if (t > 4.6) ix = 9; if (t > 7) ix = 10;
    const mk = kf(t, [[2.2, TX(3)], [2.5, TX(5), E.spring], [4.6, TX(5)], [4.9, TX(9), E.spring], [7, TX(9)], [7.3, TX(10), E.spring]]);
    css(mark, { left: mk - 21 + 3 }); css(dot, { left: mk + .5, background: ix === 5 ? '#FF453A' : ix === 9 ? '#0A84FF' : 'transparent' });
    ti.forEach((v, i) => { if (i > 1) { const d = Math.abs(mk - TX(i)); v.style.color = d < 16 ? '#fff' : '#c9c9ce'; const h = my > 630 ? cl(1 - Math.abs(mx - 373 - TX(i)) / 60) * ui : 0; v.style.transform = `scale(${1 + .42 * h})`; } else if (i === 0) v.style.color = t > 3.8 ? '#c9c9ce' : '#5a5a5e'; });
    const near = my > 632 && ui > .9 ? tools.findIndex((_, i) => Math.abs(mx - 373 - TX(i)) < 14) : -1;
    if (names[near]) { tip.textContent = names[near]; css(tip, { left: 373 + TX(near), transform: 'translateX(-50%)' }); vis(tip, 1); } else vis(tip, 0);
    const a = tw(t, 3.1, .7); A.style.strokeDasharray = len; A.style.strokeDashoffset = len * (1 - a); A.style.opacity = a > 0 ? 1 : 0;
    B.style.opacity = cl((a - .8) * 5);
    N.forEach((e, i) => { const at = [5.45, 6.2][i]; e.style.transformBox = 'fill-box'; e.style.transformOrigin = 'center'; e.style.transform = `scale(${tw(t, at, .4, E.pop)})`; });
    clipR.setAttribute('width', Math.max(0, 131 * tw(t, 7.85, .85)));
    const gr = tw(t, 9.6, .25); ok.style.background = `rgb(${mix(10, 48, gr)},${mix(132, 209, gr)},${mix(255, 88, gr)})`; ok.style.transform = `scale(${1 - .06 * pulse(t, 10.02, .22)})`;
    cur.draw(t, mx, my, [.9, 2.3, 4.6, 5.45, 6.2, 7, 10.1], 1, (t > 3.05 && t < 3.85) || (t > 7.8 && t < 8.75) ? 1 : 0); cap(t);
  };
} };

// 6 ─ Text vom Bildschirm
SC.text = { dur: 8.2, build(p) {
  el(p, 'desk'); const cam = camera(p);
  const v = el(cam.c, 'abs', { left: 60, top: 70, width: 640, height: 400, borderRadius: 14, overflow: 'hidden', boxShadow: '0 24px 60px rgba(8,10,30,.4)', background: 'linear-gradient(150deg,#24304F,#5C4A7C)' });
  el(v, 'abs', { left: 60, top: 92, fontSize: 32, fontWeight: 700 }, 'Willkommen im Café');
  el(v, 'abs', { left: 60, top: 156, fontSize: 21, lineHeight: '34px', whiteSpace: 'pre' }, 'WLAN: Gast-Netz\nCode: kaffee-2026');
  el(v, 'abs', { right: 48, top: 82, width: 116, height: 116, borderRadius: 58, background: '#FFB26B' }); el(v, 'abs', { right: 78, top: 112, width: 56, height: 56, borderRadius: 28, background: '#24304F' });
  el(v, 'abs', { left: 24, right: 24, bottom: 26, height: 5, borderRadius: 3, background: 'rgba(255,255,255,.25)' }); el(v, 'abs', { left: 24, width: 236, bottom: 26, height: 5, borderRadius: 3, background: '#fff' }); el(v, 'abs', { left: 254, bottom: 21.5, width: 14, height: 14, borderRadius: 7, background: '#fff' });
  const n = win(cam.c, 760, 110, 440, 300, 'Notiz'); const tx = el(n.b, 'txt new', { left: 26, top: 26, padding: '0 4px' }, 'WLAN: Gast-Netz\nCode: kaffee-2026'), car = el(n.b, 'caret', {});
  const dim = el(cam.c, 'abs', { zIndex: 10, boxShadow: '0 0 0 3000px rgba(0,0,0,.42)' }), sel = el(cam.c, 'abs', { zIndex: 11, border: '1.5px solid #fff' });
  const toast = el(p, 'abs', { zIndex: 30, right: 16, bottom: 16, width: 292, height: 48, borderRadius: 24, background: '#000', boxShadow: '0 0 0 .5px rgba(255,255,255,.2),0 10px 26px rgba(0,0,0,.4)' });
  const bd = el(toast, 'abs', { left: 10, top: 10, width: 28, height: 28, borderRadius: 14, background: '#30D158' }); icon(bd, 'Check', 15, mid('', 28, 15), 2.8);
  el(toast, 'abs', { left: 49, top: 6, fontSize: 13.5, fontWeight: 600 }, 'Text kopiert'); el(toast, 'abs', { left: 49, top: 25, width: 225, fontSize: 11.5, color: '#9a9aa0', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }, '2 Zeilen · WLAN: Gast-Netz Code: kaffee-2026');
  const cap = captions(p, [[.3, 3.9, ['Strg', 'Alt', 'T'], 'Text vom Bildschirm'], [5, 7.9, ['Strg', 'V'], 'Aus dem Bild wird Text', [5.75]]]), cur = pointer(cam.c), cross = crosshair(cam.c);
  const S = { x: 108, y: 222, w: 260, h: 78 };
  return t => {
    cam.to(kf(t, [[.7, [640, 360, 1]], [1.8, [400, 290, 1.3]], [3.5, [400, 290, 1.3]], [4.7, [930, 290, 1.42]]]));
    const [cx, cy] = kf(t, [[.9, [640, 560]], [1.7, [S.x, S.y]], [1.9, [S.x, S.y]], [3, [S.x + S.w, S.y + S.h]], [3.3, [S.x + S.w, S.y + S.h]], [4.6, [900, 320]]]);
    const w = Math.max(0, cx - S.x), h = Math.max(0, cy - S.y), fr = t > .85 && t < 3.25, drag = t >= 1.9 && t < 3.25;
    css(dim, drag ? { left: S.x, top: S.y, width: w, height: h } : { left: 0, top: 0, width: 0, height: 0 }); vis(dim, fr ? tw(t, .85, .2) : t >= 3.25 ? 1 - tw(t, 3.25, .25) : 0);
    css(sel, { left: S.x, top: S.y, width: w, height: h }); vis(sel, drag ? 1 : 0);
    const a = tw(t, 3.35, .38, E.pop), g = tw(t, 7, .3, E.in); vis(toast, cl((t - 3.35) * 7) * (1 - g)); css(toast, { transform: `translateX(${320 * g}px) scale(${mix(.9, 1, a)})`, transformOrigin: '100% 100%' });
    const on = t >= 5.8; vis(tx, on ? 1 : 0); tx.style.background = `rgba(10,132,255,${.22 * (1 - tw(t, 6.3, .9))})`; css(car, { left: on ? 178 : 30, top: on ? 58 : 30 }); car.style.opacity = (t * 1.7 % 1) < .55 ? 1 : 0;
    css(cross, { left: cx, top: cy }); vis(cross, fr ? 1 : 0); cur.draw(t, cx, cy, [4.75], fr ? 0 : 1); cap(t);
  };
} };

// 7 ─ Ansichten: kompakt → breit → Einstellungen
SC.ansichten = { dur: 11.2, build(p) {
  el(p, 'desk');
  const cw = clipWindow(p, LISTE), X = 440, Y = 30, cap = captions(p, [[.4, 4.2, ['Strg', 'B'], 'Breite Ansicht', [1.15]], [6, 10.9, [], 'Alles einstellbar']]), cur = pointer(p);
  const L0 = layout(PICS, ALLES), L1 = layout(PICS, ALLES, true);
  L1.b1.x = 20;
  // rechte Seite
  const chips = el(cw.list, 'abs', { left: 14, top: 68, height: 28 }); let cx = 0;
  const ch = [['Alles', 48], ['Text', 43], ['Links', 48], ['Bilder', 51], ['Code', 49]].map(([n, w], i) => { const b = el(chips, 'abs', { left: cx, top: 0, width: w, height: 28, borderRadius: 14, background: i ? '#1C1C1E' : '#fff', color: i ? '#b9b9be' : '#000', fontSize: 11.5, fontWeight: i ? 400 : 600, textAlign: 'center', lineHeight: '27px' }, n); cx += w + 5; return b; });
  const R = el(cw.list, 'abs', { left: 346, top: 0, width: 418, height: 660 });
  const metaP = el(R, 'abs', { left: 0, top: 70, fontSize: 12, color: '#98989f', paddingLeft: 31, lineHeight: '22px' }, 'Browser · Link · 2 Min.'); const mk = el(metaP, 'abs', { left: 0, top: 0, width: 22, height: 22, borderRadius: 7, background: '#02172C', color: '#0A84FF' }); icon(mk, 'Link', 12, mid('', 22, 12));
  const pre = el(R, 'abs', { left: 0, top: 102, width: 418, height: 450, borderRadius: 18, background: '#111113', overflow: 'hidden' });
  const pA = el(pre, 'abs', { left: 32, top: 92, width: 354, height: 221, borderRadius: 10, overflow: 'hidden' }, PIC.berge), pB = el(pre, 'abs', { left: 24, top: 22, right: 24, fontSize: 19, lineHeight: '28px', color: '#64ABFF', wordBreak: 'break-all' }, LISTE.lnk.t);
  const act = el(R, 'abs', { left: 0, top: 562, width: 418, height: 40, borderRadius: 20, background: '#1C1C1E', color: '#c9c9ce' });
  ['StackPlus', 'Scan', 'Eye', 'Pencil', 'Download', 'Copy', 'Trash'].forEach((n, i) => icon(act, n, 15, { left: 15 + 32 * i, top: 12.5 }));
  const ins = el(act, 'blue', { right: 5, top: 5, width: 92, height: 30, paddingLeft: 30, lineHeight: '29px' }, 'Einfügen'); icon(ins, 'Enter', 13, { left: 11, top: 8.5 });
  // Einstellungen
  const st = el(cw.o, 'abs', { left: 0, right: 0, top: 58, bottom: 0, background: '#000', overflow: 'hidden', zIndex: 3 });
  const sh = el(cw.o, 'abs', { left: 54, top: 20, fontSize: 14.5, fontWeight: 600, zIndex: 4 }, 'Einstellungen');
  const grp = (y, name, rows) => {
    const g = el(st, 'abs', { left: 0, right: 0, top: y }); el(g, 'lab', {}, name.toUpperCase());
    const b = el(g, 'set', { top: 20, height: rows.length * 47 + 6 }), sw = [];
    rows.forEach(([a, c, v], i) => {
      el(b, 'abs', { left: 14, top: (c ? 8 : 17) + 47 * i, fontSize: 13 }, a); el(b, 'abs', { left: 14, top: 26 + 47 * i, fontSize: 11, color: '#8E8E93' }, c);
      if (typeof v === 'string') el(b, 'abs num', { right: 12, top: 14 + 47 * i, height: 26, borderRadius: 9, background: '#2C2C2E', fontSize: 12, fontWeight: 600, lineHeight: '25px', padding: '0 11px' }, v);
      else { const s = el(b, 'sw', { top: 15 + 47 * i }), k = el(s, ''); k.outerHTML = '<i></i>'; sw.push({ s, on: v }); }
    });
    return { g, sw };
  };
  const G = [grp(8, 'Allgemein', [['Mit Windows starten', '', 0], ['Win + V übernehmen', 'aus = Windows\' eigene Zwischenablage', 1]]),
    grp(142, 'Verlauf', [['Einträge behalten', 'Angeheftetes zählt nicht mit', '80'], ['Text in Bildern finden', 'die Suche kennt auch Wörter auf Bildern', 1], ['Passwörter nach 1 Minute löschen', 'erkannte Passwörter und Schlüssel', 1]]),
    grp(324, 'Tastenkürzel', [['Liste öffnen', '', 'Win + V'], ['Screenshot', '', 'Strg + Alt + S'], ['Kopier-Stapel an/aus', '', 'Strg + Alt + V']])];
  const paint = (s, k) => { s.style.background = `rgb(${mix(57, 48, k)},${mix(57, 209, k)},${mix(61, 88, k)})`; s.firstChild.style.left = mix(2, 18, k) + 'px'; };
  return t => {
    const w = tw(t, 1.3, .55, E.spring) * (1 - tw(t, 5.75, .4, E.io)), set = tw(t, 6, .6, E.spring), W = mix(430, 779, w), gearX = X + W - 29;
    const lnk = t >= 3.35;
    const [mx, my] = kf(t, [[1.7, [1000, 680]], [2.9, [X + 180, Y + L1.lnk.y + 4]], [4.4, [X + 180, Y + L1.lnk.y + 4]], [5.35, [X + 750, Y + 32]], [5.9, [X + 750, Y + 32]], [7.6, [X + 396, Y + 58 + 8 + 20 + 28]], [8.6, [X + 396, Y + 58 + 8 + 20 + 28]], [9.8, [X + 200, Y + 540]]]);
    cw.draw({ x: X, y: Y, W, H: mix(mix(597, 660, w), 572, set), open: tw(t, .1, .45, E.spring), from: L0, to: L1, k: w, wide: w, sel: lnk ? 'lnk' : 'b1', btn: 0, hb: [0, hold(t, 5.2, 5.95, .15)], look: { ...look(X + 30, Y + 30, mx, my), lid: blink(t, .8, 4.6, 8.9) } });
    vis(chips, tw(t, 1.55, .3) * cl(w * 2 - 1)); vis(R, cl(w * 3 - 2));
    [metaP, pre, act].forEach((e, i) => { const q = tw(t, 1.6 + .09 * i, .45, E.spring); e.style.opacity = cl(q); e.style.transform = `translateY(${mix(26, 0, q)}px)`; });
    const c = lnk ? tw(t, 3.35, .2) : 0; vis(pA, 1 - c); vis(pB, c); vis(metaP, c * cl(w * 3 - 2));
    vis(sh, set); vis(st, set > 0 ? 1 : 0); st.style.transform = `translateY(${mix(620, 0, set)}px)`; vis(cw.head, 1 - cl(set * 3)); cw.list.style.transform = `translateY(${-160 * set}px)`; vis(cw.list, 1 - cl(set * 1.4 - .3));
    G.forEach(({ g, sw }, i) => { g.style.transform = `translateY(${mix(70, 0, tw(t, 6.1 + .09 * i, .6, E.spring))}px)`; sw.forEach(({ s, on }, j) => paint(s, i === 0 && j === 0 ? tw(t, 7.95, .28, E.spring) : on)); });
    cur.draw(t, mx, my, [3.35, 5.7, 7.95], cl((t - 1.6) * 4)); cap(t);
  };
} };

// ─ Vorspann und Abspann
SC.intro = { dur: 3.6, build(p) {
  el(p, 'desk'); const sh = el(p, 'fill', { background: 'rgba(0,0,0,.12)' });
  const o = el(p, 'abs', { background: '#000', overflow: 'hidden', boxShadow: '0 30px 80px rgba(0,0,0,.45)' }), ey = eyes(o, 0, 0, 4.6);
  const n = el(o, 'abs', { left: 246, top: 38, fontSize: 82, fontWeight: 700, letterSpacing: '-2.5px', whiteSpace: 'nowrap', lineHeight: '100px' }, 'BlinkClip');
  const s = el(p, 'abs', { left: 0, right: 0, top: 486, textAlign: 'center', fontSize: 27, fontWeight: 600 }, 'Zwischenablage und Screenshots für Windows');
  return t => {
    const a = tw(t, .1, .55, E.spring), b = tw(t, 1.05, .65, E.spring), w = mix(mix(120, 300, a), 664, b), h = mix(40, 190, a);
    css(o, { left: 640 - w / 2, top: 350 - h / 2, width: w, height: h, borderRadius: h / 2 }); vis(o, cl(t * 8));
    css(ey.g, { left: mix(w / 2, 150, b), top: h / 2 }); ey.g.style.transform = `scale(${mix(.2, 1, a)})`;
    ey.draw({ px: kf(t, [[.6, 0], [1, 1], [1.7, 1], [2.1, 0]]), lid: Math.max(1 - tw(t, .35, .25), blink(t, 2.3, 2.55)) });
    vis(n, tw(t, 1.3, .35)); n.style.filter = `blur(${mix(8, 0, tw(t, 1.3, .4))}px)`;
    vis(s, tw(t, 1.75, .35)); s.style.transform = `translateY(${mix(16, 0, tw(t, 1.75, .5, E.spring))}px)`;
  };
} };
SC.outro = { dur: 4.4, build(p) {
  el(p, 'desk');
  const o = el(p, 'abs', { left: 430, top: 120, width: 420, height: 116, borderRadius: 58, background: '#000', boxShadow: '0 24px 70px rgba(0,0,0,.4)' }), ey = eyes(o, 92, 58, 2.8);
  el(o, 'abs', { left: 154, top: 23, fontSize: 48, fontWeight: 700, letterSpacing: '-1.4px', whiteSpace: 'nowrap', lineHeight: '60px' }, 'BlinkClip');
  const T = [['Win + V', 'Verlauf'], ['Strg + Alt + S', 'Screenshot'], ['Strg + Alt + T', 'Text vom Bildschirm'], ['Strg + Alt + V', 'Kopier-Stapel']].map(([k, n], i) => { const c = el(p, 'abs', { left: 110 + 270 * i, top: 318, width: 250, height: 112, borderRadius: 26, background: 'rgba(0,0,0,.86)', textAlign: 'center', paddingTop: 24 }, `<div style="font-size:21px;font-weight:700;color:#64ABFF">${k}</div><div style="font-size:17px;margin-top:6px">${n}</div>`); return c; });
  const s = el(p, 'abs', { left: 0, right: 0, top: 500, textAlign: 'center', fontSize: 25, fontWeight: 600 }, 'Verlauf nur im Arbeitsspeicher. Texterkennung auf deinem PC.');
  return t => {
    const a = tw(t, .05, .5, E.spring); vis(o, cl(t * 8)); o.style.transform = `scale(${mix(.8, 1, a)})`;
    ey.draw({ px: kf(t, [[.7, 0], [1, -1], [1.5, 1], [2, 0]]), py: kf(t, [[.7, 0], [1, 1], [1.5, 1], [2, 0]]), lid: Math.max(blink(t, .5, 2.6), .6 * hold(t, 3, 4, .2)) });
    T.forEach((c, i) => { const q = tw(t, .5 + .13 * i, .5, E.spring); vis(c, cl(q * 2)); c.style.transform = `translateY(${mix(40, 0, q)}px)`; });
    vis(s, tw(t, 1.3, .4));
  };
} };

// Der ganze Film: die Szenen nacheinander, kurz überblendet
const BLENDE = .35;
const folge = namen => ({ dur: namen.reduce((s, n) => s + SC[n].dur - BLENDE, BLENDE), build(p) {
  let at = 0;
  const parts = namen.map((n, i) => { const o = el(p, 'fill', { overflow: 'hidden', zIndex: i, isolation: 'isolate' }), x = { o, a: at, d: SC[n].dur, f: SC[n].build(o) }; at += x.d - BLENDE; return x; });
  return t => parts.forEach(({ o, a, d, f }, i) => { const on = t >= a && t <= a + d; o.style.display = on ? 'block' : 'none'; if (on) { f(t - a); o.style.opacity = i ? cl((t - a) / BLENDE) : 1; } });
} });
SC.auftakt = folge(['intro', 'verlauf']);
SC.film = folge(['intro', 'verlauf', 'suche', 'stapel', 'screenshot', 'editor', 'text', 'ansichten', 'outro']);
