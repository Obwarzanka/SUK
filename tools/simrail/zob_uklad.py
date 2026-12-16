# SUK – symulator LCS
# © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
# Zakaz edycji bez zgody autora.

"""Układanie rzędów obrazu zobrazowania (z rysunku gry) – moduł dla zob_strony.py: ciągi torów poziomych w rzędy co P j.
od góry z zachowaniem kolejności ciągów nachodzących na siebie, łączniki krótkie; x bez zmian. Wolny prostokąt w prawym górnym
rogu (panel poleceń): PANEL_X, PANEL_H."""
import collections, statistics
def pakuj(o, P=32, P2=48, TOP=96, PANEL_X=None, PANEL_H=0, MARG=40, G=8, DL=None):
    W = {w['id']: list(w['p']) for w in o['wezly']}
    adj = collections.defaultdict(list)
    for s in o['odcinki']:
        a, b = W[s['a']], W[s['b']]
        k = 'H' if a[1] == b[1] else ('V' if a[0] == b[0] else 'D')
        adj[s['a']].append((s['b'], k)); adj[s['b']].append((s['a'], k))
    # ciągi poziome
    run = {}; runs = []
    for n in W:
        if n in run or not any(k == 'H' for _, k in adj[n]): continue
        i = len(runs); st = [n]; run[n] = i; mem = []
        while st:
            x = st.pop(); mem.append(x)
            for y, k in adj[x]:
                if k == 'H' and y not in run: run[y] = i; st.append(y)
        runs.append({'n': mem, 'y': W[mem[0]][1], 'x0': min(W[m][0] for m in mem), 'x1': max(W[m][0] for m in mem)})
    # węzły poza ciągami: narożnik łącznika (D+V) -> (ciąg, przesunięcie), koniec pionu -> względem drugiego końca
    kotwica = {}
    for _ in range(3):   # skosy 8 j. (także podzielone) – sztywno z ciągiem
        for n in W:
            if n in run or n in kotwica: continue
            for y, k in adj[n]:
                if k == 'D' and y in run: kotwica[n] = (run[y], W[n][1] - W[y][1]); break
                if k == 'D' and y in kotwica: r, off = kotwica[y]; kotwica[n] = (r, off + W[n][1] - W[y][1]); break
    for _ in range(3):   # pion zakończony bez toru (stopień 1) – sztywno z sąsiadem
        for n in W:
            if n in run or n in kotwica or len(adj[n]) != 1: continue
            y, k = adj[n][0]
            if k == 'V' and y in run: kotwica[n] = (run[y], W[n][1] - W[y][1])
            elif k == 'V' and y in kotwica: r, off = kotwica[y]; kotwica[n] = (r, off + W[n][1] - W[y][1])
    # łączniki: para ciągów
    # węzły podziału na łącznikach (stopień 2, piony/skosy) – proporcjonalnie między zakotwiczonymi końcami łańcucha
    miedzy = {}
    for n in W:
        if n in run or n in kotwica: continue
        konce = []
        for y0, _ in adj[n][:2]:
            prev, cur = n, y0
            while cur not in run and cur not in kotwica and len(adj[cur]) == 2:
                nx = adj[cur][0][0] if adj[cur][0][0] != prev else adj[cur][1][0]; prev, cur = cur, nx
            konce.append(cur)
        if len(konce) == 2 and all(c in run or c in kotwica for c in konce): miedzy[n] = tuple(konce)
    pol = collections.defaultdict(list); potrz = {}; lacz = []
    for n in W:
        if n in run or n not in kotwica: continue
        for y, k in adj[n]:
            if k != 'V': continue
            prev, cur, ile = n, y, 0
            while cur in miedzy:
                ile += 1; nx = adj[cur][0][0] if adj[cur][0][0] != prev else adj[cur][1][0]; prev, cur = cur, nx
            if cur in kotwica and cur not in run and kotwica[cur][0] != kotwica[n][0]:
                a, b = kotwica[n][0], kotwica[cur][0]; pol[a].append(b); lacz.append((a, b, W[n][0]))
                potrz[a, b] = max(potrz.get((a, b), 0), 16 + 8 * (ile + 1))
    bez = [n for n in W if n not in run and n not in kotwica and n not in miedzy]
    # elementy wolne (napisy, PIP, kozły z p) -> najbliższy ciąg; poszerzają jego zakres
    OD = {s['id']: s for s in o['odcinki']}
    wolne = {}
    for e in o['elementy']:
        if not e.get('p'): continue
        ex, ey = e['p']; w = (e.get('rozm') or [len(''.join(op.get('tekst', '') for op in e.get('opisy', []))) * 7, 0])[0]
        cy = ey + (e.get('rozm') or [0, 0])[1] / 2
        def odl(i): return max(0, runs[i]['x0'] - ex - w, ex - runs[i]['x1'])
        if e['typ'] == 'napis':   # napis sąsiada – pod końcem toru
            kand = [i for i in range(len(runs)) if 0 <= ey - runs[i]['y'] <= 48 and odl(i) < 200]
            best = min(kand, key=lambda i: odl(i) + abs(ey - runs[i]['y'] - 16) * 2) if kand else None
        else: best = None
        if best is None: best = min(range(len(runs)), key=lambda i: abs(runs[i]['y'] - cy) * 3 + odl(i))
        wolne[e['id']] = (best, ey - runs[best]['y'])
        r = runs[best]; r['x0'] = min(r['x0'], ex); r['x1'] = max(r['x1'], ex + w)
    # opisy ciągu: (x, strona) – strona +1 pod torem, -1 nad torem
    op = collections.defaultdict(list)
    def px(e):
        s = OD.get(e.get('na'))
        if s: a, b = W[s['a']], W[s['b']]; return a[0] + (b[0] - a[0]) * e.get('t', 0), s['a']
        return None, None
    for e in o['elementy']:
        x, n = px(e)
        if x is None or n not in run and n not in kotwica: continue
        r = run[n] if n in run else kotwica[n][0]
        for o2 in e.get('opisy', []):
            dd = o2.get('d') or [0, 0]
            if dd[1]: op[r].append((x + dd[0], 1 if dd[1] > 0 else -1, len(o2.get('tekst', '')) * 4 + 6))
    for e in o['elementy']:
        if e['id'] in wolne: r = wolne[e['id']][0]; w = (e.get('rozm') or [60])[0]; op[r] += [(e['p'][0] + w / 2, 1, w / 2 + 4), (e['p'][0] + w / 2, -1, w / 2 + 4)]
    def odstep(i, j):    # i nad j
        for (x1, s1, w1) in op[i]:
            if s1 < 0: continue
            for (x2, s2, w2) in op[j]:
                if s2 > 0: continue
                if abs(x1 - x2) < w1 + w2: return P2
        return P
    # kolejność: ciągi nachodzące na siebie (z zapasem) – wyżej pozostaje wyżej
    N = len(runs); nad = [[] for _ in range(N)]; pod = [[] for _ in range(N)]; ODS = {}
    for i in range(N):
        for j in range(N):
            a, b = runs[i], runs[j]
            if a['y'] < b['y'] and a['x0'] - MARG < b['x1'] and b['x0'] - MARG < a['x1']:
                nad[j].append(i); pod[i].append(j); ODS[i, j] = max(odstep(i, j), potrz.get((i, j), 0), potrz.get((j, i), 0))
    kol = sorted(range(N), key=lambda i: runs[i]['y'])
    def gora(i): return TOP + PANEL_H if PANEL_X is not None and runs[i]['x1'] > PANEL_X else TOP
    if DL is None:
        ny = {}
        for i in kol: ny[i] = max([ny[j] + ODS[j, i] for j in nad[i]] + [gora(i)])
        H = max(ny.values())
        # dociąganie do sąsiadów z łączników (mediana), w granicach kolejności; kilka przejść
        for it in range(60):
            zm = 0
            for i in (kol if it % 2 == 0 else kol[::-1]):
                lo = max([ny[j] + ODS[j, i] for j in nad[i]] + [gora(i)]); hi = min([ny[j] - ODS[i, j] for j in pod[i]] + [H])
                if not pol[i]: continue
                t = statistics.median_low([ny[j] for j in pol[i]])
                v = min(max(round(t / G) * G, lo), hi)
                if v != ny[i]: ny[i] = v; zm += 1
            if not zm: break

    else:
        # luźniej: kolejność zostaje dla długich ciągów i połączonych łącznikiem; krótkie wchodzą w wolne miejsca,
        # bez nowych skrzyżowań łącznika z torem
        Y0 = [r['y'] for r in runs]
        dl = [r['x1'] - r['x0'] >= DL for r in runs]
        ovl = collections.defaultdict(set)
        for i in range(N):
            for j in range(N):
                if i != j and runs[i]['x0'] - MARG < runs[j]['x1'] and runs[j]['x0'] - MARG < runs[i]['x1']: ovl[i].add(j)
        lx = collections.defaultdict(list)
        for a_, b_, x in lacz: lx[a_].append((b_, x)); lx[b_].append((a_, x))
        gap = {}
        def odst(i, j, yi, yj):
            u, l_ = (i, j) if yi < yj else (j, i)
            k = (u, l_)
            if k not in gap: gap[k] = max(odstep(u, l_), potrz.get((u, l_), 0), potrz.get((l_, u), 0))
            return gap[k]
        def pokrywa(c, x): return runs[c]['x0'] - 8 <= x <= runs[c]['x1'] + 8
        def miedzy0(c, a_, b_): lo, hi = sorted((Y0[a_], Y0[b_])); return lo < Y0[c] < hi
        def ok(i, y, ny):
            for j in ovl[i]:
                if j not in ny: continue
                if abs(y - ny[j]) < odst(i, j, y, ny[j]): return False
                if (dl[i] and dl[j]) and (Y0[i] < Y0[j]) != (y < ny[j]): return False
            for j, x in lx[i]:
                if j not in ny: continue
                if (Y0[i] < Y0[j]) != (y < ny[j]) or abs(y - ny[j]) < potrz.get((i, j), potrz.get((j, i), 2 * G)): return False
                lo, hi = sorted((y, ny[j]))
                for c, yc in ny.items():
                    if c not in (i, j) and pokrywa(c, x) and lo < yc < hi and not miedzy0(c, i, j): return False
            for a_, b_, x in lacz:
                if a_ in ny and b_ in ny and i not in (a_, b_) and pokrywa(i, x):
                    lo, hi = sorted((ny[a_], ny[b_]))
                    if lo < y < hi and not miedzy0(i, a_, b_): return False
            return True
        cov = collections.defaultdict(list)
        for a_, b_, x in lacz:
            for c in range(N):
                if c not in (a_, b_) and pokrywa(c, x): cov[c].append((a_, b_))
        def ok2(i, y, ny):
            for j in ovl[i]:
                if j not in ny: continue
                if abs(y - ny[j]) < odst(i, j, y, ny[j]): return False
                if (dl[i] and dl[j]) and (Y0[i] < Y0[j]) != (y < ny[j]): return False
            for j, x in lx[i]:
                if j not in ny: continue
                if (Y0[i] < Y0[j]) != (y < ny[j]) or abs(y - ny[j]) < potrz.get((i, j), potrz.get((j, i), 2 * G)): return False
                lo, hi = sorted((y, ny[j]))
                for c in ovl[i] | ovl[j]:
                    if c in ny and c not in (i, j) and pokrywa(c, x) and lo < ny[c] < hi and not miedzy0(c, i, j): return False
            for a_, b_ in cov[i]:
                if a_ in ny and b_ in ny:
                    lo, hi = sorted((ny[a_], ny[b_]))
                    if lo < y < hi and not miedzy0(i, a_, b_): return False
            return True
        ny = {}
        for i in kol: ny[i] = max([ny[j] + ODS[j, i] for j in nad[i]] + [gora(i)])
        for it in range(12):
            zm = 0
            for i in kol:
                cur = ny.pop(i); best = cur; y = gora(i)
                while y < cur:
                    if ok2(i, y, ny): best = y; break
                    y += G
                ny[i] = best
                if best != cur: zm += 1
            for i in (kol if it % 2 else kol[::-1]):
                if not pol[i]: continue
                t_ = round(statistics.median_low([ny[j] for j in pol[i]]) / G) * G
                cur = ny.pop(i); best = cur; krok = G if t_ > cur else -G; y = cur
                while y != t_:
                    y += krok
                    if y >= gora(i) and ok2(i, y, ny): best = y
                ny[i] = best
                if best != cur: zm += 1
            if not zm: break
    dy = {i: ny[i] - runs[i]['y'] for i in range(N)}
    stareY = {n: W[n][1] for n in W}
    for n in W:
        if n in run: W[n][1] += dy[run[n]]
        elif n in kotwica: r, off = kotwica[n]; W[n][1] = ny[r] + off
    stare = {n: W[n][1] for n in miedzy}
    lan = collections.defaultdict(list)
    for n, (a, b) in miedzy.items():
        if stareY[a] > stareY[b]: a, b = b, a
        lan[a, b].append(n)
    for (a, b), ns in lan.items():
        ns.sort(key=lambda n: stare[n]); ya0, yb0 = stareY[a], stareY[b]; ya, yb = W[a][1], W[b][1]
        p = [ya + (stare[n] - ya0) * (yb - ya) / (yb0 - ya0) if yb0 != ya0 else ya for n in ns]
        p = [round(v / 4) * 4 for v in p]
        for i in range(len(p)): p[i] = max(p[i], (p[i - 1] if i else ya) + 8)
        for i in range(len(p) - 1, -1, -1): p[i] = min(p[i], (p[i + 1] if i + 1 < len(p) else yb) - 8)
        for n, v in zip(ns, p): W[n][1] = v
    for w in o['wezly']: w['p'] = W[w['id']]
    for e in o['elementy']:
        if e['id'] in wolne:
            r, off = wolne[e['id']]
            if e['typ'] == 'polePip':
                h = e['rozm'][1]; c = (off + h / 2) * P / 96; e['rozm'][1] = 24; e['p'][1] = round(ny[r] + c - 12)
            else: e['p'][1] = ny[r] + (round(off * P / 96) if abs(off) > 24 else off)
    # rozmiar
    ys = [p[1] for p in W.values()] + [e['p'][1] + (e.get('rozm') or [0, 0])[1] for e in o['elementy'] if e.get('p')]
    o['wys'] = (max(ys) + 64 + 7) // 8 * 8
    return W
