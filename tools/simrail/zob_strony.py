# SUK – symulator LCS
# © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
# Zakaz edycji bez zgody autora.

"""Zobrazowanie z gry (jeden duży obraz) → kilka obrazów (stron) z osobnym układem rzędów na każdej (zob_uklad.pakuj).

Cięcia pionowe z dala od zwrotnic, symboli i łączników, tam gdzie przecina się najmniej torów; tor przecięty –
kawałek na każdej stronie z tym samym obwodem gry. Na każdej stronie ciągi torów poziomych co 32 j. od góry
(kolejność jak w rysunku, bez nowych skrzyżowań), łączniki krótkie, x bez zmian. Panel „Polecenia” pulpitu
(stały rozmiar na ekranie) – strona poszerzana, a tory w prawym górnym rogu obniżane, aż nic nie leży pod panelem.

WAŻNE: podział odcinków na obwody („Przelicz podział odcinków” w edytorze) zrobić PRZED tym skryptem, na rysunku z gry.
Po nim tylko zob_do_suk.py (Buduj pulpit SUK) – nie „Przelicz podział” / „Podział od nowa”, bo podział jest
proporcjonalny do długości rysunku i rozjechałby się z grą.

Użycie:
  python zob_strony.py <wej>.zob.json <wej>.simrail.json <wyj>.zob.json <wyj>.simrail.json [--strony N]
         [--okno 1585x438] [--top 128]
Wejście – pierwszy obraz pliku zobrazowania; wyjście – N obrazów „<nazwa> 1..N” i mapa gry do nich.
"""
import json, sys, os, uuid, copy, collections, argparse
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); import zob_uklad as uklad
ap = argparse.ArgumentParser(description='Zobrazowanie z gry → kilka stron z osobnym układem rzędów')
ap.add_argument('zob'); ap.add_argument('mapa'); ap.add_argument('wyj_zob'); ap.add_argument('wyj_mapa')
ap.add_argument('--strony', type=int, default=4, help='liczba stron (domyślnie 4)')
ap.add_argument('--okno', default='1585x438', help='rozmiar obszaru rysunku pulpitu w px (z panelami zdarzeń i alarmów)')
ap.add_argument('--top', type=int, default=128, help='y pierwszego rzędu torów [j.]')
A = ap.parse_args()
zp, mp, oz, om, n = A.zob, A.mapa, A.wyj_zob, A.wyj_mapa, A.strony
d = json.load(open(zp, encoding='utf-8')); m = json.load(open(mp, encoding='utf-8'))
# plik z nazwą stylu (wersja 3, PLAN_EDYTOR_MOR.md § 2a) – to narzędzie zna tylko obrazy w wersji 2, stylu by nie przeniosło
if d.get("wyglad") or d.get("version", 2) > 2: raise SystemExit(f"Zobrazowanie w stylu „{d.get('wyglad')}” – to narzędzie obsługuje tylko pliki w wersji 2")
o = d['obrazy'][0]; mo = m['obrazy'][o['id']]
W = {w['id']: w['p'] for w in o['wezly']}; OD = {s['id']: s for s in o['odcinki']}
deg = collections.Counter(x for s in o['odcinki'] for x in (s['a'], s['b']))
def ex(e):
    if e.get('na') in OD: s = OD[e['na']]; a, b = W[s['a']], W[s['b']]; return a[0] + (b[0] - a[0]) * e.get('t', 0)
    if e.get('na') in W: return W[e['na']][0]
    return e['p'][0] if e.get('p') else None
zle = []   # (x0, x1) zakazane
for e in o['elementy']:
    x = ex(e); w = (e.get('rozm') or [0])[0]
    if x is not None: zle.append((x - 16, x + w + 16))
for k, v in deg.items():
    zle.append((W[k][0] - (24 if v >= 3 else 4), W[k][0] + (24 if v >= 3 else 4)))
H = []
for s in o['odcinki']:
    a, b = W[s['a']], W[s['b']]
    if a[1] == b[1]: H.append((min(a[0], b[0]), max(a[0], b[0])))
    else: zle.append((min(a[0], b[0]) - 4, max(a[0], b[0]) + 4))
x0, x1 = min(p[0] for p in W.values()), max(p[0] for p in W.values())
kand = [x for x in range(x0 + 200, x1 - 200, 8) if not any(a < x < b for a, b in zle)]
def przec(x): return sum(1 for a, b in H if a < x < b)
cuts = []
for i in range(1, n):
    c = x0 + (x1 - x0) * i / n; zas = (x1 - x0) / n / 3
    cuts.append(min((x for x in kand if abs(x - c) <= zas), key=lambda x: przec(x) * 60 + abs(x - c)))
gr = [0] + cuts + [o['szer']]
print('cięcia', cuts, 'przecięte tory', [przec(c) for c in cuts])
M = 48; TOP = A.top
obrazy = []; mapy = {}
for i in range(n):
    L, R = gr[i], gr[i + 1]; sh = -L + (M if i else 0)
    z = copy.deepcopy(o); z['id'] = uuid.uuid4().hex[:8]; z['nazwa'] = f"{o['nazwa']} {i + 1}"; z['wycinki'] = []
    wez = {k: [p[0] + sh, p[1]] for k, p in W.items() if L < p[0] < R}
    ods, mod_ = [], {}; nowe = {}   # id odcinka -> (id kawałka, xa, xb)
    for s in o['odcinki']:
        a, b = W[s['a']], W[s['b']]
        ina, inb = s['a'] in wez, s['b'] in wez
        if ina and inb: ods.append(copy.deepcopy(s)); (mod_.__setitem__(s['id'], mo['odcinki'][s['id']]) if s['id'] in mo['odcinki'] else None); continue
        lo, hi = min(a[0], b[0]), max(a[0], b[0])
        if hi <= L or lo >= R: continue
        assert a[1] == b[1], ('cięcie przez nie-poziomy', s['id'])
        ends = []
        for nid, p, inn in ((s['a'], a, ina), (s['b'], b, inb)):
            if inn: ends.append(nid)
            else:
                k = 'c' + uuid.uuid4().hex[:7]; wez[k] = [(L if p[0] <= L else R) + sh, p[1]]; ends.append(k)
        pid = 'c' + uuid.uuid4().hex[:7]
        ods.append({**copy.deepcopy(s), 'id': pid, 'a': ends[0], 'b': ends[1]})
        if s['id'] in mo['odcinki']: mod_[pid] = mo['odcinki'][s['id']]
        nowe[s['id']] = (pid, a[0], b[0], max(lo, L), min(hi, R))
    els, mel = [], {}
    for e in o['elementy']:
        x = ex(e)
        if x is None or not (L <= x < R): continue
        e2 = copy.deepcopy(e)
        if e.get('na') in nowe:
            pid, xa, xb, cl, ch = nowe[e['na']]
            if not (cl <= x <= ch): continue
            na_, nb_ = (max(xa, L) if xa < xb else min(xa, R)), (min(xb, R) if xa < xb else max(xb, L))
            e2['na'] = pid; e2['t'] = 0 if nb_ == na_ else (x - na_) / (nb_ - na_)
        elif e.get('na') in OD and e['na'] not in {s['id'] for s in ods}: continue
        if e2.get('p'): e2['p'] = [e2['p'][0] + sh, e2['p'][1]]
        els.append(e2)
        if e['id'] in mo['elementy']: mel[e['id']] = mo['elementy'][e['id']]
    z['wezly'] = [{'id': k, 'p': p} for k, p in wez.items()]; z['odcinki'] = ods; z['elementy'] = els
    # strona na pulpicie: FitPage – szerokość szer*1,5+80, wysokość od min(70, ymin-60) do ymax+70, środek okna;
    # panel poleceń – stały prostokąt w prawym górnym rogu okna (AW × AH px, panel od x = AW-595, do y = 160)
    AW, AH = (float(v) for v in A.okno.lower().split('x'))
    baza = copy.deepcopy(z); px_, ph_ = None, 0
    for it in range(10):
        z = copy.deepcopy(baza)
        uklad.pakuj(z, TOP=TOP, PANEL_X=px_, PANEL_H=ph_)
        xs = [w['p'][0] for w in z['wezly']] + [e['p'][0] + (e.get('rozm') or [0])[0] for e in z['elementy'] if e.get('p')]
        ys = [w['p'][1] for w in z['wezly']]
        xr = max(xs) + 40; y0 = min(70, min(ys) - 60); y1 = max(ys) + 70; Hp = y1 - y0
        sh = AH / Hp
        z['szer'] = int(max(xr + M, (AW / sh - 80) / 1.5) + 7) // 8 * 8
        Wp = z['szer'] * 1.5 + 80; s = min(AW / Wp, sh); ox = (AW - Wp * s) / 2; oy = (AH - Hp * s) / 2
        zx = ((AW - 595 - ox) / s - 40) / 1.5; zy = (160 - oy) / s + y0
        wolne = all(not (w['p'][0] > zx - 24 and w['p'][1] < zy + 24) for w in z['wezly'])
        print(f"   {z['nazwa']} przejście {it}: skala {s:.2f}, panel od x {zx:.0f} do y {zy:.0f}, {'wolne' if wolne else 'tory pod panelem'}")
        if wolne: break
        px_, ph_ = zx - 24, zy - TOP + 40 + 16 * it
    z['strefy'] = [{'rodzaj': 'polecenia', 'prost': [int(zx), 0, int(z['szer'] - zx), int(zy)]}]
    z['napisStacji'] = [int(min(xs) + 220), TOP - 36]
    for w in z['wezly']: w['p'] = [int(round(v)) for v in w['p']]
    for e in z['elementy']:
        if e.get('p'): e['p'] = [int(round(v)) for v in e['p']]
    z['wys'] = int(z['wys'])
    obrazy.append(z); mapy[z['id']] = {'elementy': mel, 'odcinki': mod_}
    print(z['nazwa'], 'szer', z['szer'], 'wys', z['wys'], 'odcinków', len(ods), 'elementów', len(els), 'skala', round(s, 2))
print('elementów', sum(len(z['elementy']) for z in obrazy), 'z', len(o['elementy']))
d['obrazy'] = obrazy; m['obrazy'] = mapy
json.dump(d, open(oz, 'w', encoding='utf-8'), ensure_ascii=False, indent=2)
json.dump(m, open(om, 'w', encoding='utf-8'), ensure_ascii=False, indent=1)
