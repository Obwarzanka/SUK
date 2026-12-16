# SUK – symulator LCS
# © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
# Zakaz edycji bez zgody autora.

"""
Topologia gry SimRail → propozycje przypięć zobrazowania (zob_do_suk.py; plan: ROZWOJ.md 2026-12-07 „autopodział”).

Mod SimRailMost zapisuje w zrzucie logiki (zrzut_*.json, sekcja „fizyczne”) dla każdego elementu fizycznego (tor tNNNN, zwrotnica,
rozjazd krzyżowy, wykolejnica): sąsiadów („sasiedzi”), obwody (izolacje LogicalIsolated, „obwody”) i długość (pola.field_Public_Double_0).
Z tego graf torów gry. Rysunek z edytora zobrazowania jest schematyczny (nie wszystkie zwrotnice gry są narysowane, ramiona
bywają odwrócone), więc dopasowanie idzie tylko między pewnymi punktami:

1. kotwice – zwrotnice rysunku z obiektem gry (mapa, numer z opisu jednoznaczny w nastawniach obszaru, sąsiedztwo w grze);
2. łańcuch rysunku (odcinki przez węzły stopnia 2) między dwiema kotwicami ↔ najkrótsza droga w grze między tymi zwrotnicami
   (także przez zwrotnice nienarysowane); obwody po kolei z długościami torów;
3. granice obwodów rzutowane na łańcuch proporcjonalnie do długości, dosunięte do sygnalizatora / wykolejnicy / przerwy / węzła
   w pobliżu; odcinek z jednym obwodem – propozycja przypięcia, z kilkoma – propozycja podziału (edytor: „Przyjmij podziały
   i izolacje”). Nic nie zmienia się samo – człowiek przyjmuje.

Zrzut ma ~190 MB, więc wynik (elementy fizyczne posterunków obszaru i ich otoczenie) leży w <zobrazowanie>.topologia_gry.json
(pamięć podręczna, od nowa przy nowszym zrzucie albo innych posterunkach). Brak zrzutu z sąsiadami – brak propozycji.
"""
import json, os, glob, re, heapq, collections, math

TYPY = {"PhysicalTrack": "t", "PhysicalSwitch": "z", "PhysicalSwitchCross": "zk", "PhysicalDerail": "w", "PhysicalCrossing": "p"}
ZWROTNICE = ("z", "zk")
OTOCZENIE_M = 3000          # ile metrów toru poza elementami posterunków obszaru trzymać w pamięci podręcznej
# tory szlaku (w grze bez posterunku) – dalej: szlak między dwiema stacjami obszaru (Gałkówek – Andrzejów, ~8 km) musi być w pamięci
# w całości, inaczej droga między zwrotnicami obu stacji szła objazdem przez inne stacje albo jej nie było (tor szlaku bez obwodu)
OTOCZENIE_SZLAKU_M = 15000
LIMIT_DROGI_M = 6000        # najdłuższe ramię zwrotnicy w grze (sąsiednie zwrotnice, tor szlaku do krawędzi rysunku)
LIMIT_DROGI_KOTWIC_M = 15000  # najdłuższa droga w grze między dwiema kotwicami (łańcuch rysunku bez zwrotnic – także cały szlak)
WERSJA = 3
# prefiks nastawni w ID gry: „z_2020_KPm_3” → „2020_KPm”, „z_B_18” / „B_A” → „B” (Będzin – bez numeru linii)
_RE_PREF = re.compile(r"^(?:z_)?((?:\d+_)?[A-Za-z]+)_")


def _norm(n):
    import unicodedata
    return unicodedata.normalize("NFC", (n or "").strip()).casefold()


class Topologia:
    def __init__(self, el, zrodlo):
        self.el = el              # nazwa → (typ, długość, [sąsiedzi], [obwody], posterunek)
        self.zrodlo = zrodlo

    def typ(self, n): return self.el[n][0] if n in self.el else None
    def dl(self, n): return self.el[n][1] if n in self.el else 0.0
    def sas(self, n): return self.el[n][2] if n in self.el else []
    def obw(self, n):
        """Obwody (izolacje) elementu; „Automat …” (LogicalIsolated do samoczynnego zwalniania tarcz, sygnałów) – nie obwód zajętości."""
        return [o for o in self.el[n][3] if not o.startswith("Automat ")] if n in self.el else []
    def zwrotnica(self, n): return self.typ(n) in ZWROTNICE

    def droga(self, a, b, limit=LIMIT_DROGI_M):
        """Najkrótsza droga a → b (Dijkstra po długościach); lista nazw od a do b albo None."""
        dist, prev, q = {a: 0.0}, {}, [(0.0, a)]
        while q:
            d, n = heapq.heappop(q)
            if n == b: break
            if d > dist.get(n, 1e18) or d > limit: continue
            for s in self.sas(n):
                if s not in self.el: continue
                nd = d + max(self.dl(s), 0.1)
                if nd < dist.get(s, 1e18): dist[s] = nd; prev[s] = n; heapq.heappush(q, (nd, s))
        if b not in dist or b == a: return None
        p = [b]
        while p[-1] != a: p.append(prev[p[-1]])
        return p[::-1]

    def sasiednie_zwrotnice(self, z, limit=LIMIT_DROGI_M):
        """Zwrotnice osiągalne z z bez przechodzenia przez inną zwrotnicę (każdym ramieniem)."""
        wyn = set()
        for s in self.sas(z):
            prev, cur, L = z, s, 0.0
            while cur and cur in self.el and not self.zwrotnica(cur) and L < limit:
                L += self.dl(cur)
                nast = [x for x in self.sas(cur) if x != prev]
                prev, cur = cur, (nast[0] if nast else None)
            if cur and self.zwrotnica(cur) and cur != z: wyn.add(cur)
        return wyn

    def obwody_drogi(self, droga):
        """
        Obwody kolejno wzdłuż drogi: [(obwód, od, do)] w metrach i długość. Zwrotnice końcowe liczą się połową długości (węzeł rysunku
        to punkt zwrotnicy, a jej obwód sięga w łańcuch – na łączniku dwóch zwrotnic granica wypada w środku); z kilku obwodów zwrotnicy
        końcowej – ten wspólny z sąsiednim elementem drogi.
        """
        el = []
        for i, n in enumerate(droga):
            ob = list(self.obw(n)); L = max(self.dl(n), 0.1)
            if i in (0, len(droga) - 1):
                L /= 2
                sas = set(self.obw(droga[1 if i == 0 else -2])) if len(droga) > 1 else set()
                if len(ob) > 1 and set(ob) & sas: ob = [x for x in ob if x in sas][:1]
                elif len(ob) > 1: ob = ob[:1]
            el.append((n, L, ob))
        odc, poz = [], 0.0
        for i, (n, L, ob) in enumerate(el):
            if len(ob) > 1:            # tor na styku dwóch obwodów: najpierw ten, który był przed nim
                pop = odc[-1][0] if odc else None
                nast = set(el[i + 1][2]) if i + 1 < len(el) else set()
                ob.sort(key=lambda o: 0 if o == pop else 2 if o in nast else 1)
            for k, o in enumerate(ob):
                a, b = poz + L * k / len(ob), poz + L * (k + 1) / len(ob)
                if odc and odc[-1][0] == o: odc[-1] = (o, odc[-1][1], b)
                else: odc.append((o, a, b))
            poz += L
        return odc, poz

def _zrzuty(katalogi):
    # zrzut_serwer_* (stan serwera) nie ma topologii – tylko zrzuty logiki
    return sorted({z for k in katalogi for z in glob.glob(os.path.join(k, "zrzut_*.json"))
                   if not os.path.basename(z).startswith("zrzut_serwer_")}, key=os.path.getmtime, reverse=True)


def wczytaj(zob_plik, katalogi, ids_gry, nazwy_gry, raport):
    """Topologia obszaru zobrazowania: z pamięci podręcznej albo z najnowszego zrzutu logiki z sąsiadami. None – brak danych."""
    plik_c = (zob_plik[:-len(".zob.json")] if zob_plik.endswith(".zob.json") else zob_plik) + ".topologia_gry.json"
    try: cache = json.load(open(plik_c, encoding="utf-8"))
    except (OSError, ValueError): cache = {}
    zrz = _zrzuty(katalogi)
    klucz_post = sorted({_norm(n) for n in nazwy_gry if n})
    if cache.get("wersja") == WERSJA and cache.get("el") and (not zrz or (cache.get("zrodlo") == os.path.basename(zrz[0])
            and cache.get("czas", 0) >= os.path.getmtime(zrz[0]))) and set(ids_gry) <= set(cache.get("ids", [])) | set(cache["el"]):
        return Topologia({k: tuple(v) for k, v in cache["el"].items()}, cache.get("zrodlo"))
    for z in zrz[:3]:
        try:
            with open(z, encoding="utf-8-sig") as f: d = json.load(f)
        except (OSError, ValueError, MemoryError): continue
        fiz = d.get("fizyczne") or []
        if not any("sasiedzi" in e for e in fiz[:50]): continue
        post_log = {e["klucz"]: e.get("posterunek") for e in d.get("logiczne") or []}
        # obwody – tylko izolacje (LogicalIsolated); „Automat …” i inne obiekty logiczne przypięte do toru to nie obwody zajętości
        izol = {e["klucz"] for e in d.get("logiczne") or [] if (e.get("pola") or {}).get("Type") == "LogicalIsolated"}
        el = {}
        for e in fiz:
            t = TYPY.get((e.get("pola") or {}).get("Type"))
            if not t: continue
            dl = (e.get("pola") or {}).get("field_Public_Double_0") or 0.0
            el[e["klucz"]] = (t, round(float(dl), 2) if isinstance(dl, (int, float)) and math.isfinite(dl) else 0.0,
                              [s for s in e.get("sasiedzi") or [] if s], [o["nazwa"] for o in e.get("obwody") or [] if o.get("nazwa") in izol],
                              e.get("posterunek") or "")
        del d, fiz
        # posterunki obszaru: z nazw (zakładka Gra / rejestr – nazwa gry na początku) i z obiektów gry w mapie
        posty = set()
        for n in ids_gry:
            for x in [y.strip() for y in n.split(";")]:
                if x in el and el[x][4]: posty.add(el[x][4])
                elif post_log.get(x): posty.add(post_log[x])
        nz = [_norm(n) for n in nazwy_gry if n]
        for p in {v[4] for v in el.values() if v[4]}:
            if any(_norm(p) == n or n.startswith(_norm(p) + " ") for n in nz): posty.add(p)
        prefy = {m.group(1) for n in ids_gry if (m := _RE_PREF.match(n))}
        ob_mapy = {x.strip() for n in ids_gry for x in n.split(";")}
        ziarno = [k for k, v in el.items() if v[4] in posty or k in ob_mapy or set(v[3]) & ob_mapy
                  or ((m := _RE_PREF.match(k)) and m.group(1) in prefy)]
        if not ziarno:
            raport.append(f"topologia gry: w {os.path.basename(z)} brak elementów posterunków zobrazowania – bez propozycji z topologii")
            return None
        # otoczenie: do OTOCZENIE_M po torach od elementów obszaru, elementy bez posterunku (tory szlaku) – do OTOCZENIE_SZLAKU_M
        dist = {k: 0.0 for k in ziarno}; q = [(0.0, k) for k in ziarno]
        while q:
            dd, n = heapq.heappop(q)
            if dd > dist.get(n, 1e18): continue
            for s in el[n][2]:
                if s not in el: continue
                nd = dd + max(el[s][1], 0.1)
                if nd <= (OTOCZENIE_M if el[s][4] else OTOCZENIE_SZLAKU_M) and nd < dist.get(s, 1e18): dist[s] = nd; heapq.heappush(q, (nd, s))
        wyn = {k: el[k] for k in sorted(dist)}
        cache = {"opis": "Topologia gry (zrzut logiki moda SimRailMost): element fizyczny → [typ, długość m, sąsiedzi, obwody, posterunek]. "
                         "Pamięć podręczna zob_do_suk.py – można usunąć.",
                 "wersja": WERSJA, "zrodlo": os.path.basename(z), "czas": os.path.getmtime(z), "posterunki": sorted(posty),
                 "ids": sorted(ob_mapy), "el": wyn}
        try:
            with open(plik_c, "w", encoding="utf-8") as f: json.dump(cache, f, ensure_ascii=False, separators=(",", ":"))
        except OSError: pass
        raport.append(f"topologia gry z {os.path.basename(z)}: {len(wyn)} elementów fizycznych (posterunki {', '.join(sorted(posty))})")
        return Topologia(wyn, os.path.basename(z))
    if cache.get("el"):
        return Topologia({k: tuple(v) for k, v in cache["el"].items()}, cache.get("zrodlo"))
    raport.append("topologia gry: brak zrzutu logiki z sąsiadami (zrzut_*.json moda SimRailMost) – bez propozycji z topologii")
    return None


# ------------------------------------------------------------------ dopasowanie rysunku

ELEM_GRANICY = ("semafor", "tarcza", "powtarzacz", "pk", "wykolejnica", "przerwa")


def _nr(e): return next((d["tekst"] for d in e.get("opisy", []) if d.get("tekst")), "").strip()


# wykolejnica gry: „l1_b_wk2” → nastawnia „b”, numer „2”
_RE_WYK = re.compile(r"^(?:.*_)?([A-Za-z]+)_wk(\w+)$", re.IGNORECASE)


def _nr_wyk(e):
    """Numer wykolejnicy z opisu: „Wk2” / „wk 2” / „2” → „2”."""
    return re.sub(r"^wk\s*", "", _nr(e), flags=re.IGNORECASE).strip().casefold()


def dopasuj(T, o, m_el, m_odc, bez_el, bez_odc):
    """
    Propozycje z topologii dla obrazu o (rysunek v2). m_el / m_odc – przypięcia już znane (mapa, numer, położenie).
    Wynik: (elementy {id: (gra, stan)}, odcinki {id: {"gra"|None, "czesci": [(obwód, t0, t1)], "punkty": [[x, y]]}}, raport [str]).
    """
    W = {w["id"]: w["p"] for w in o["wezly"]}
    S = {s["id"]: s for s in o["odcinki"]}
    inc = collections.defaultdict(list)
    for s in o["odcinki"]: inc[s["a"]].append(s["id"]); inc[s["b"]].append(s["id"])
    na = collections.defaultdict(list)
    for e in o["elementy"]:
        if e.get("na"): na[e["na"]].append(e)
    rap = []
    # --- kotwice: zwrotnice rysunku w węźle
    zw_rys = {}                    # węzeł → element zwrotnicy
    for wid in W:
        for e in na.get(wid, []):
            if e["typ"] == "zwrotnica": zw_rys[wid] = e
    kotw, el_wyn = {}, {}
    for wid, e in zw_rys.items():
        g = m_el.get(e["id"])
        if g and T.zwrotnica(g): kotw[wid] = g
    # numer z opisu: jedyna zwrotnica gry o tym numerze w nastawniach obszaru (prefiks z kotwic, a bez nich – wszystkie w topologii)
    prefy = {m.group(1) for g in kotw.values() if (m := _RE_PREF.match(g))}
    po_nr = collections.defaultdict(set)
    for n, v in T.el.items():
        if v[0] in ZWROTNICE and (m := _RE_PREF.match(n)) and (not prefy or m.group(1) in prefy):
            po_nr[n[len(m.group(0)):]].add(n)
    uzyte = set(kotw.values())
    for wid, e in zw_rys.items():
        if wid in kotw or e["id"] in bez_el: continue
        nr = _nr(e).rstrip("+").strip()
        k = po_nr.get(nr, set()) - uzyte
        if nr and len(k) == 1:
            kotw[wid] = next(iter(k)); uzyte.add(kotw[wid]); el_wyn[e["id"]] = (kotw[wid], "numer")

    def lancuch(w0, sid0):
        segs, w, sid = [], w0, sid0
        while True:
            s = S[sid]; kier = 1 if s["a"] == w else -1
            segs.append((sid, kier))
            w = s["b"] if kier == 1 else s["a"]
            if len(inc[w]) != 2 or w in zw_rys: return w, segs
            sid = next(x for x in inc[w] if x != sid)

    # rozchodzenie: zwrotnica rysunku z numerem, osiągalna od kotwicy łańcuchem, w grze sąsiednia zwrotnica o tym numerze
    zmiana = True
    while zmiana:
        zmiana = False
        for wa, za in list(kotw.items()):
            sasg = T.sasiednie_zwrotnice(za)
            for sid in inc[wa]:
                wb, _ = lancuch(wa, sid)
                if wb in kotw or wb not in zw_rys or zw_rys[wb]["id"] in bez_el: continue
                nr = _nr(zw_rys[wb]).rstrip("+").strip()
                k = {g for g in sasg if g.endswith("_" + nr) or g == nr} - uzyte if nr else set()
                if len(k) == 1:
                    kotw[wb] = next(iter(k)); uzyte.add(kotw[wb]); el_wyn[zw_rys[wb]["id"]] = (kotw[wb], "topologia"); zmiana = True

    # zwrotnica bez numeru w nazwie gry (np. „z2188”): łańcuchami połączona z co najmniej dwiema kotwicami, a w grze jedyna zwrotnica
    # sąsiednia z nimi wszystkimi – ta (Mikołajów: 11 między 10 = z2189 i 16/17 = z2194cd)
    zmiana = True
    while zmiana:
        zmiana = False
        for wb, e in zw_rys.items():
            if wb in kotw or e["id"] in bez_el: continue
            def sas_obu(g):                  # rozjazd krzyżowy: obie połówki (ab ↔ cd bywają na rysunku zamienione)
                gg = {g} | ({_polowka(g)} if _polowka(g) in T.el else set())
                return set().union(*(T.sasiednie_zwrotnice(x) | {x} for x in gg))
            zb = [sas_obu(kotw[w2]) for sid in inc[wb] for w2, _ in [lancuch(wb, sid)] if w2 in kotw and w2 != wb]
            if len(zb) < 2: continue
            k = {g for g in set.intersection(*zb) - uzyte if not _polowka(g) or _polowka(g) not in uzyte}
            if len(k) == 1:
                kotw[wb] = next(iter(k)); uzyte.add(kotw[wb]); el_wyn[e["id"]] = (kotw[wb], "topologia"); zmiana = True

    # wykolejnice po numerze (decyzja właściciela 2026-12-07): „Wk2” → wykolejnica gry „…_wk2” (PhysicalDerail) posterunku kotwic
    # albo z tym samym prefiksem nastawni („l1_b_wk2” ↔ „z_B_18”); numer powtórzony na rysunku – bez przypięcia (do wyjaśnienia)
    posty_k = {T.el[g][4] for g in kotw.values() if g in T.el and T.el[g][4]}
    pref_k = {m.group(1).split("_")[-1].casefold() for g in kotw.values() if (m := _RE_PREF.match(g))}
    wyk_nr = collections.defaultdict(set)
    for n, v in T.el.items():
        if v[0] == "w" and (m := _RE_WYK.match(n)) and (v[4] in posty_k or m.group(1).casefold() in pref_k):
            wyk_nr[m.group(2).casefold()].add(n)
    wyk_rys = [e for e in o["elementy"] if e["typ"] == "wykolejnica" and e["id"] not in bez_el and not m_el.get(e["id"])]
    nr_rys = collections.Counter(_nr_wyk(e) for e in wyk_rys)
    uzyte_w = {g for g in m_el.values() if g}
    for e in wyk_rys:
        nr = _nr_wyk(e)
        if not nr: continue
        if nr_rys[nr] > 1: rap.append(f"wykolejnica „{_nr(e)}” na rysunku {nr_rys[nr]} razy – bez przypięcia po numerze"); continue
        k = wyk_nr.get(nr, set()) - uzyte_w
        if len(k) == 1: el_wyn[e["id"]] = (next(iter(k)), "numer"); uzyte_w |= k

    # --- łańcuchy między kotwicami
    def dl_seg(sid):
        s = S[sid]; pts = [W[s["a"]]] + [p for p in s.get("pkt") or []] + [W[s["b"]]]
        return sum(math.dist(p, q) for p, q in zip(pts, pts[1:]))

    odc_wyn, widziane, sprz = {}, set(), 0
    skale = []                                      # jednostki rysunku na metr gry (łańcuchy między kotwicami)
    uzyte_ramiona = collections.defaultdict(set)   # zwrotnica gry → pierwsze elementy dróg do innych kotwic
    szlaki = []                                     # łańcuchy od kotwicy do wolnego końca rysunku (tor szlaku)
    for wa, za in kotw.items():
        for sid in inc[wa]:
            wb, segs = lancuch(wa, sid)
            klucz = frozenset(x for x, _ in segs)
            if klucz in widziane or wb == wa: continue
            if wb not in kotw:
                if len(inc[wb]) == 1 and wb not in zw_rys: widziane.add(klucz); szlaki.append((wa, za, wb, segs))
                continue
            widziane.add(klucz)
            droga = T.droga(za, kotw[wb], LIMIT_DROGI_KOTWIC_M)
            if not droga: continue
            uzyte_ramiona[droga[0]].add(droga[1]); uzyte_ramiona[droga[-1]].add(droga[-2])
            ob, Lg = T.obwody_drogi(droga)
            if not ob or Lg <= 0: continue
            dl = [dl_seg(x) for x, _ in segs]; Lr = sum(dl)
            if Lr <= 0: continue
            # szlak między dwiema stacjami narysowany jednym łańcuchem: proporcja osobno w głowicach i na szlaku (semafory wjazdowe)
            mapuj = _mapa_szlaku(T, droga, ob, Lg, segs, dl, Lr, na)
            if mapuj: rap.append(f"topologia: szlak między {za} i {kotw[wb]} – granice stacja/szlak na semaforach wjazdowych")
            else:
                skale.append(Lr / Lg)
                mapuj = lambda g, Lg=Lg, Lr=Lr: g / Lg * Lr
            # obwody krótsze na rysunku niż pół kroku siatki (np. własny obwód zwrotnicy końcowej) – pominięte, sąsiedni zajmuje ich miejsce
            ob = [x for x in ob if mapuj(x[2]) - mapuj(x[1]) >= 4] or ob[:1]
            ob = [x for i, x in enumerate(ob) if i == 0 or x[0] != ob[i - 1][0]]
            # granice obwodów na łańcuchu [0, Lr] (jednostki rysunku)
            gr = [mapuj(b) for _, _, b in ob[:-1]]
            gr = _dosun(gr, segs, dl, Lr, S, W, na, inc)
            if gr is None: sprz += 1; continue
            # obwody każdego odcinka łańcucha
            granice = [0.0] + gr + [Lr]
            poz = 0.0
            for (x, kier), L in zip(segs, dl):
                czesci = []
                for i, (o_, _, _) in enumerate(ob):
                    a, b = max(granice[i], poz), min(granice[i + 1], poz + L)
                    if b - a > 0.5:
                        t0, t1 = (a - poz) / L, (b - poz) / L
                        if kier == -1: t0, t1 = 1 - t1, 1 - t0
                        czesci.append((o_, round(t0, 4), round(t1, 4)))
                czesci.sort(key=lambda c: c[1])
                if czesci and x not in bez_odc: odc_wyn[x] = czesci
                poz += L
    zaj_el = {g.casefold() for g in m_el.values() if g} | {g.casefold() for g, _ in el_wyn.values()}   # mapa bywa małymi literami
    skala = sorted(skale)[len(skale) // 2] if skale else None
    napisy = [((e["p"][0] + (e.get("opisy") or [{}])[0].get("d", [0, 0])[0], e["p"][1] + (e.get("opisy") or [{}])[0].get("d", [0, 0])[1]), _nr(e))
              for e in o["elementy"] if e["typ"] == "napis" and e.get("p") and _nr(e)]
    sz_ok, sz_bez = _szlaki(T, szlaki, kotw, uzyte_ramiona, S, W, na, inc, m_odc, bez_odc, dl_seg, odc_wyn, zaj_el, skala, napisy, m_el)
    if sz_ok or sz_bez: rap.append(f"topologia: torów szlaku (do krawędzi rysunku) z propozycją {sz_ok}" + (f", bez propozycji {sz_bez}" if sz_bez else ""))
    if sprz: rap.append(f"topologia: {sprz} łańcuchów bez propozycji (granice obwodów zbyt gęsto na rysunku)")
    # punkty podziału (całkowite, na linii odcinka – poziomo, pionowo, 45°)
    wyn = {}
    for x, cz in odc_wyn.items():
        s = S[x]
        if len(cz) == 1: wyn[x] = {"gra": cz[0][0], "czesci": cz, "punkty": []}; continue
        if s.get("pkt"): continue                         # odcinek z załamaniami (stary plik) – bez podziału
        a, b = W[s["a"]], W[s["b"]]
        n = max(abs(b[0] - a[0]), abs(b[1] - a[1]))
        pk, ok = [], True
        k_el = [min(max(e.get("t", 0.0), 0.0), 1.0) * n for e in na.get(x, []) if e["typ"] in ELEM_GRANICY]
        for _, _, t1 in cz[:-1]:
            k = t1 * n
            # przy symbolu – dokładnie w jego miejscu, inaczej na siatce (8 j. wzdłuż toru)
            k = round(next((ke for ke in k_el if abs(ke - k) <= 2), round(k / 8) * 8 if 0 < round(k / 8) * 8 < n else k))
            if k <= 0 or k >= n or (pk and k <= pk[-1][2]): ok = False; break
            pk.append([round(a[0] + (b[0] - a[0]) * k / n), round(a[1] + (b[1] - a[1]) * k / n), k])
        if ok: wyn[x] = {"gra": None, "czesci": cz, "punkty": [p[:2] for p in pk]}
    rap.append(f"topologia: kotwic {len(kotw)} (zwrotnice z numerem lub mapy), odcinków z propozycją {len(wyn)}, "
               f"do podziału {sum(1 for v in wyn.values() if v['punkty'])}")
    return el_wyn, wyn, rap


def klucze_elementow(o):
    """
    Klucz elementu obrazu niezależny od położenia: (typ, opis, numery zwrotnic na końcach łańcucha). Ta sama stacja narysowana na dwóch
    obrazach (np. Mikołajów na swoim obrazie i jako sąsiad na obrazie Żakowic) daje te same klucze – przypięcie z jednego obrazu
    pasuje do drugiego, choć numery („A”, „1”) powtarzają się w innych stacjach, a ID gry nie mają numeru („z2188”).
    Zwrotnica: numery zwrotnic sąsiednich łańcuchami; element na torze: numery zwrotnic na obu końcach łańcucha (koniec wolny – „”).
    """
    W = {w["id"] for w in o["wezly"]}
    S = {s["id"]: s for s in o["odcinki"]}
    inc = collections.defaultdict(list)
    for s in o["odcinki"]: inc[s["a"]].append(s["id"]); inc[s["b"]].append(s["id"])
    zw = {e["na"]: _nr(e).rstrip("+").strip() for e in o["elementy"] if e["typ"] == "zwrotnica" and e.get("na") in W}
    def koniec(w, sid):
        while True:
            s = S[sid]; w = s["b"] if s["a"] == w else s["a"]
            if len(inc[w]) != 2 or w in zw: return zw.get(w, "")
            sid = next(x for x in inc[w] if x != sid)
    wyn = {}
    for e in o["elementy"]:
        n = _nr(e).rstrip("+").strip()
        if not n or not e.get("na"): continue
        if e["na"] in W:
            sas = tuple(sorted(koniec(e["na"], sid) for sid in inc[e["na"]]))
        elif e["na"] in S:
            s = S[e["na"]]
            ka = s["a"] if s["a"] in zw or len(inc[s["a"]]) != 2 else None
            kb = s["b"] if s["b"] in zw or len(inc[s["b"]]) != 2 else None
            sas = tuple(sorted((zw.get(s["a"], "") if ka else koniec(s["b"], s["id"]),
                               zw.get(s["b"], "") if kb else koniec(s["a"], s["id"]))))
        else: continue
        if not any(sas): continue                 # bez żadnej zwrotnicy w pobliżu klucz nic nie mówi
        wyn[e["id"]] = (e["typ"], n, sas)
    return wyn


def _polowka(n):
    """Druga połówka rozjazdu krzyżowego gry (z_B_40ab ↔ z_B_40cd); rysunek bywa z ab i cd zamienionymi."""
    for a, b in (("ab", "cd"), ("cd", "ab")):
        if n.endswith(a): return n[:-2] + b
    return None


def _szlaki(T, szlaki, kotw, uzyte, S, W, na, inc, m_odc, bez_odc, dl_seg, odc_wyn, zaj_el, skala=None, napisy=(), m_el=None):
    """
    Tory szlaku: łańcuch rysunku od kotwicy do wolnego końca (krawędź obrazu, bez kozła). Tor ślepy (kozioł albo bez strzałki blokady
    i semafora wjazdowego, np. tory dworca czołowego) – ramię gry kończące się ślepo, granice jak między kotwicami (proporcja + _dosun). Drugiej kotwicy nie ma, więc proporcja długości
    nic nie mówi – granice obwodów stoją na symbolach: każda przerwa izolacyjna i semafor wjazdowy (zwrócony do stacji, najdalszy przed
    pierwszą przerwą). W grze – ramię zwrotnicy (albo drugiej połówki rozjazdu krzyżowego), które nie prowadzi do innej kotwicy.
    Wszystkie łańcuchy jednej zwrotnicy dostają ramiona razem (każde ramię najwyżej raz, największa suma ocen): obiekt gry z łańcucha
    na ramieniu (+100), obiekt ramienia przypięty gdzie indziej (−100), numer toru (+30), obwody z mapy na łańcuchu (+10 każdy), litera
    strzałki blokady (±15), napis sąsiedniej stacji (+5), pierwszy obwód zajęty gdzie indziej (propozycja −50, mapa −20). Remis – bez
    propozycji. Obwody po kolei od zwrotnicy (bez obwodu samej zwrotnicy).
    Wynik: (łańcuchy z propozycją, łańcuchy bez propozycji).
    """
    kotwice = set(kotw.values())
    ok = bez = 0
    m_el = m_el or {}
    # --- 1. łańcuchy i ramiona gry, które w ogóle pasują (tryb, nie do innej kotwicy)
    dane = []
    for wa, za, wb, segs in szlaki:
        # tor szlaku: strzałka blokady na łańcuchu albo semafor zwrócony do stacji; inaczej (kozioł na końcu, tor kończący się na krawędzi
        # rysunku – np. tory dworca czołowego) – tor ślepy: w grze ramię kończące się ślepo, granice z proporcji długości dosunięte do symboli
        koziol = any(e["typ"] == "koziol" for e in na.get(wb, []))
        dl = [dl_seg(x) for x, _ in segs]; Lr = sum(dl)
        if Lr <= 0: continue
        zn, poz = [], 0.0                             # (położenie od zwrotnicy, typ, zwrócony do stacji)
        for i, ((x, kier), L) in enumerate(zip(segs, dl)):
            for e in na.get(x, []):
                t = min(max(e.get("t", 0.0), 0.0), 1.0)
                zn.append((poz + (t if kier == 1 else 1 - t) * L, e["typ"], e.get("kier", 1) == -kier))
            poz += L
            if i < len(segs) - 1:
                w = S[x]["b"] if kier == 1 else S[x]["a"]
                zn.extend((poz, e["typ"], False) for e in na.get(w, []))
        # tryb: „szlak” (strzałka blokady / semafor wjazdowy), „koziol” (tor ślepy z kozłem – w grze też ślepy, proporcja długości),
        # „krawedz” (tor stacji do krawędzi obrazu, w grze ciągnie się dalej – np. połówka dworca na drugim obrazie): granice na symbolach
        # semafor zwrócony do stacji bez strzałki blokady – szlak tylko bez numeru toru (tor stacji z numerem: G4 zwrócony do zwrotnicy)
        nr_toru = any(t == "numerToru" for _, t, _ in zn)
        szlak = not koziol and any(t == "strzalkaBlokady" or (t == "semafor" and do_st and not nr_toru) for _, t, do_st in zn)
        tryb = "szlak" if szlak else "koziol" if koziol else "krawedz"
        wlasne = {za} | ({_polowka(za)} if _polowka(za) in T.el else set())
        kand = []
        for g in wlasne:
            for s in T.sas(g):
                if s in wlasne or s in uzyte.get(g, ()) or s not in T.el: continue
                droga, prev, cur, L = [g], g, s, 0.0
                while cur and cur in T.el and L < LIMIT_DROGI_M:
                    droga.append(cur)
                    if T.zwrotnica(cur): break
                    L += T.dl(cur)
                    nast = [y for y in T.sas(cur) if y != prev and y in T.el]
                    prev, cur = cur, (nast[0] if nast else None)
                if T.zwrotnica(droga[-1]) and droga[-1] in kotwice | wlasne: continue      # do innej kotwicy – tor stacji
                if tryb == "koziol" and (T.zwrotnica(droga[-1]) or [y for y in T.sas(droga[-1]) if y in T.el and y != droga[-2]]): continue
                kand.append(droga)
        dane.append(dict(wb=wb, segs=segs, dl=dl, Lr=Lr, zn=zn, tryb=tryb, wlasne=wlasne, kand=kand))

    # --- 2. ocena każdej pary łańcuch – ramię gry (wszystkie dowody naraz, bez kolejności reguł)
    # Przypięcia z mapy na łańcuchach tej samej zwrotnicy rozstrzyga się wspólnie – przyjęta kiedyś błędna propozycja (Koluszki: obwód
    # toru M na krótkim torze 128) nie blokuje już toru obok. Odcinki łańcuchów szlaku nie liczą się jako „przypięte gdzie indziej”.
    odc_szl = {x for c in dane for x, _ in c["segs"]}
    zaj_obw_mapa = {y.strip() for sid, g in m_odc.items() if sid in S and sid not in odc_szl and g for y in g.split(";")}
    zaj_obw_prop = {o for sid, cz in odc_wyn.items() if sid not in odc_szl for o, _, _ in cz}
    def post_k(d): return _norm(T.el.get(d[-1], (0, 0, 0, 0, ""))[4])
    for c in dane:
        segs, wlasne = c["segs"], c["wlasne"]
        wlasne_odc = {x for x, _ in segs}
        wezly_l = {S[x][k] for x, _ in segs for k in ("a", "b")}
        obw_zw0 = {o for g in wlasne for o in T.obw(g)}
        # obiekty gry przypięte na tym łańcuchu (wykolejnica, PK…) – bez zwrotnicy-kotwicy
        el_l = {m_el.get(e["id"], "").casefold() for x in wlasne_odc | wezly_l for e in na.get(x, []) if e["typ"] != "zwrotnica"} - {"", "-"}
        przyp = {y.strip() for x, _ in segs if m_odc.get(x) and m_odc[x] != "-" for y in m_odc[x].split(";")} - obw_zw0
        nr_t = {_nr(e) for x, _ in segs for e in na.get(x, []) if e["typ"] == "numerToru" and _nr(e)}
        lit = {_norm(re.sub(r"^\d+", "", _nr(e)).strip()) for x, _ in segs for e in na.get(x, []) if e["typ"] == "strzalkaBlokady"} - {""}
        nap = min(napisy, key=lambda x: math.dist(x[0], W[c["wb"]]))[1] if napisy else None
        # litera strzałki liczy się tylko, gdy pasuje do któregoś ramienia (nieznany skrót nie karze wszystkich)
        if not any(post_k(d) and any(post_k(d).startswith(t) for t in lit) for d in c["kand"]): lit = set()
        oceny = []
        for d in c["kand"]:
            el_d = {n.casefold() for n in d[1:] if n not in wlasne}
            obw_d = {o for n in d for o in T.obw(n)} - obw_zw0
            pierwszy = next((set(T.obw(n)) - obw_zw0 for n in d[1:] if n not in wlasne and set(T.obw(n)) - obw_zw0), set())
            o = 1.0                                                        # samo ramię – lepsze niż nic
            o += 100 * len(el_l & el_d)                                    # obiekt gry z tego łańcucha leży na ramieniu
            o -= 100 * len((el_d & zaj_el) - el_l)                         # obiekt ramienia przypięty gdzie indziej na rysunku
            o -= 50 * bool(pierwszy & zaj_obw_prop)                        # pierwszy obwód w propozycji między kotwicami
            o -= 20 * bool(pierwszy & zaj_obw_mapa)                        # pierwszy obwód przypięty gdzie indziej (mapa)
            o += 30 * any(re.search(rf"(?:^|_)it{re.escape(n)}[a-z]?$", ob, re.IGNORECASE) for n in nr_t for ob in obw_d)
            o += 10 * len(przyp & obw_d)                                   # obwody z mapy na tym łańcuchu
            if lit and post_k(d):                                          # strzałka „1K” ↔ posterunek na drugim końcu ramienia
                o += 15 if any(post_k(d).startswith(t) for t in lit) else -15
            if nap and post_k(d) and (post_k(d) == _norm(nap) or _norm(nap).startswith(post_k(d))): o += 5
            oceny.append(o)
        c["oceny"] = oceny

    # --- 3. wspólne przydzielanie przy każdej zwrotnicy (obie połówki rozjazdu krzyżowego razem): każde ramię najwyżej raz,
    # suma ocen największa; para z oceną ≤ 0 – bez ramienia. Łańcuch, który w równie dobrych przydziałach dostaje różne ramiona – bez propozycji.
    grupy = collections.defaultdict(list)
    for c in dane: grupy[frozenset(c["wlasne"])].append(c)
    for gr_ in grupy.values():
        ramiona = []
        for c in gr_:
            for d in c["kand"]:
                if tuple(d) not in ramiona: ramiona.append(tuple(d))
        naj, wybory = None, []
        def szukaj(i, uz, suma, wyb):
            nonlocal naj, wybory
            if i == len(gr_):
                if naj is None or suma > naj + 1e-9: naj, wybory = suma, [list(wyb)]
                elif abs(suma - naj) <= 1e-9: wybory.append(list(wyb))
                return
            wyb.append(None); szukaj(i + 1, uz, suma, wyb); wyb.pop()
            for d, o in zip(gr_[i]["kand"], gr_[i]["oceny"]):
                k = ramiona.index(tuple(d))
                if o <= 0 or k in uz: continue
                wyb.append(k); szukaj(i + 1, uz | {k}, suma + o, wyb); wyb.pop()
        if len(gr_) <= 6 and len(ramiona) <= 8: szukaj(0, frozenset(), 0.0, [])
        for i, c in enumerate(gr_):
            w = {wy[i] for wy in wybory}
            c["wybor"] = list(ramiona[next(iter(w))]) if len(w) == 1 and None not in w else None

    for c in dane:
        segs, dl, Lr, zn, tryb, wlasne = c["segs"], c["dl"], c["Lr"], c["zn"], c["tryb"], c["wlasne"]
        slepy = tryb == "koziol"
        if not c["wybor"]: bez += 1; continue
        kand = [c["wybor"]]
        ob, Lg = T.obwody_drogi(kand[0])
        obw_zw = {o for g in wlasne for o in T.obw(g)}
        if tryb == "szlak":
            while ob and ob[0][0] in obw_zw and len(ob) > 1: ob.pop(0)
        if not ob or Lg <= 0: bez += 1; continue
        if slepy:
            # tor ślepy: koniec toru w grze ≈ koniec łańcucha na rysunku, więc proporcja długości od zwrotnicy do końca
            ob = [x for x in ob if (x[2] - x[1]) / Lg * Lr >= 4] or ob[:1]
            ob = [x for i, x in enumerate(ob) if i == 0 or x[0] != ob[i - 1][0]]
            gr = _dosun([b / Lg * Lr for _, _, b in ob[:-1]], segs, dl, Lr, S, W, na, inc) if len(ob) > 1 else []
            if gr is None: bez += 1; continue
            ob = [o for o, _, _ in ob]
        else:
            ob = [o for o, _, _ in ob]
        if tryb == "krawedz":
            ob_l = [x for x in T.obwody_drogi(kand[0])[0]]
            # izolacja zwrotnicy sięga do pierwszego sygnału, dalej obwody po kolei na sygnałach i przerwach (za dużo symboli –
            # najpierw bez tarcz); pierwszy obwód to izolacja zwrotnicy tylko wtedy, gdy przed pierwszym symbolem jest miejsce
            sym = []
            for p, t in sorted((p, t) for p, t, _ in zn if t in ("przerwa", "semafor", "tarcza") and 8 <= p <= Lr - 0.5):
                if not sym or p - sym[-1][0] >= 8: sym.append((p, t))
            if len(sym) > len(ob) - 1: sym = [x for x in sym if x[1] != "tarcza"]
            gr = [p for p, _ in sym][:len(ob) - 1]
            if not gr and skala and ob_l:
                # bez symbolu: granice z długości w grze × skala rysunku tego obrazu (mediana łańcuchów między kotwicami)
                gr0 = [b * skala for _, _, b in ob_l[:-1] if b * skala < Lr - 8]
                gr = _dosun(gr0, segs, dl, Lr, S, W, na, inc) if gr0 else []
                if gr is None: bez += 1; continue
            elif not gr: bez += 1; continue                # bez symbolu i skali nie wiadomo, gdzie kończy się izolacja zwrotnicy
            ob = ob[:len(gr) + 1]
        # granice: przerwy i semafor wjazdowy; za dużo – najpierw bez semafora, potem bez dalszych przerw
        przerwy = [] if tryb == "szlak" else None
        if tryb == "szlak":
            for p in sorted(p for p, t, _ in zn if t == "przerwa" and 0 < p < Lr):
                if not przerwy or p - przerwy[-1] >= 1.0: przerwy.append(p)    # dwie przerwy w jednym miejscu – jedna granica
            do_pp = przerwy[0] if przerwy else Lr
            sem = [p for p, t, do_st in zn if t == "semafor" and do_st and 0 < p < do_pp]
            gr = sorted(przerwy + ([max(sem)] if sem else []))
            if len(gr) + 1 > len(ob) and sem: gr = przerwy
            gr = gr[:len(ob) - 1]
        granice = [0.0] + gr + [Lr]
        if any(b - a < 8.0 for a, b in zip(granice, granice[1:])): bez += 1; continue
        poz = 0.0
        for (x, kier), L in zip(segs, dl):
            czesci = []
            for i in range(len(granice) - 1):
                a, b = max(granice[i], poz), min(granice[i + 1], poz + L)
                if b - a > 0.5:
                    t0, t1 = (a - poz) / L, (b - poz) / L
                    if kier == -1: t0, t1 = 1 - t1, 1 - t0
                    czesci.append((ob[i], round(t0, 4), round(t1, 4)))
            czesci.sort(key=lambda c: c[1])
            if czesci and x not in bez_odc: odc_wyn[x] = czesci
            poz += L
        ok += 1
    return ok, bez


# Kara za symbol na łańcuchu bez granicy obwodu (w krokach dopasowania, jeden krok = KROK_DOP j. rysunku): w srk izolacja ma styk
# przy każdym semaforze, tarczy i przerwie izolacyjnej, przy wykolejnicy zwykle; PK i powtarzacz stoją gdziekolwiek.
KARA_SYMBOLU = {"przerwa": 4.0, "semafor": 2.5, "tarcza": 2.0, "wykolejnica": 1.0, "pk": 0.3, "powtarzacz": 0.2}
KARA_GRANICY = 2.0          # granica z gry bez symbolu (np. styk przy zwrotnicy) – tyle co odchyłka 2 kroków
KROK_DOP = 16.0


def _mapa_szlaku(T, droga, ob, Lg, segs, dl, Lr, na):
    """
    Łańcuch między kotwicami, który jest szlakiem między dwiema stacjami (szlak wewnętrzny, np. Gałkówek – Andrzejów, ~8 km na kilkuset
    jednostkach rysunku, głowice narysowane szeroko): sama proporcja długości stawiała granicę stacja/szlak daleko od semafora wjazdowego.
    W grze obwody szlaku leżą głównie na torach bez posterunku, obwody stacji – na torach posterunku; granica między nimi to miejsce
    semafora wjazdowego. Punkty zaczepienia: początek pierwszego i koniec ostatniego obwodu szlaku ↔ semafor wjazdowy zwrócony do stacji
    na początku łańcucha (najdalszy od niej) i do stacji na końcu (najdalszy od niej). Wynik: funkcja metry gry → jednostki rysunku
    (odcinkami liniowa) albo None (łańcuch nie jest szlakiem, brak semafora albo kolejność się nie zgadza).
    """
    # obwód → długość na torach bez posterunku / z posterunkiem (końcowe zwrotnice połową, jak w obwody_drogi)
    bez, z = collections.Counter(), collections.Counter()
    for i, n in enumerate(droga):
        o_ = T.obw(n)
        if not o_: continue
        L = max(T.dl(n), 0.1) / (2 if i in (0, len(droga) - 1) else 1) / len(o_)
        for x in o_: (z if T.el[n][4] else bez)[x] += L
    szl = [i for i, (o_, _, _) in enumerate(ob) if bez[o_] > z[o_]]
    if not szl or szl[0] == 0 or szl[-1] == len(ob) - 1: return None          # bez stacji po obu stronach – nie szlak między stacjami
    gA, gB = ob[szl[0]][1], ob[szl[-1]][2]
    # semafory wjazdowe na łańcuchu: położenie od początku, zwrócony do początku (stacji kotwicy początkowej) czy do końca
    sem, poz = [], 0.0
    for (x, kier), L in zip(segs, dl):
        for e in na.get(x, []):
            if e["typ"] == "semafor" and (e.get("styl") or "").startswith("wjazdowy"):
                t = min(max(e.get("t", 0.0), 0.0), 1.0)
                sem.append((poz + (t if kier == 1 else 1 - t) * L, e.get("kier", 1) == -kier))
        poz += L
    pA = max((p for p, do_pocz in sem if do_pocz), default=None)
    pB = min((p for p, do_pocz in sem if not do_pocz), default=None)
    if pA is None or pB is None or not (0 < pA < pB < Lr) or not (0 < gA < gB < Lg): return None
    xs, ys = [0.0, gA, gB, Lg], [0.0, pA, pB, Lr]
    def mapuj(g):
        for i in range(3):
            if g <= xs[i + 1] or i == 2: return ys[i] + (ys[i + 1] - ys[i]) * (g - xs[i]) / (xs[i + 1] - xs[i])
    return mapuj


def _dosun(gr, segs, dl, Lr, S, W, na, inc):
    """
    Granice obwodów (z proporcji długości w grze) dosunięte do symboli na torze. Rysunek jest schematyczny (głowice szersze, tory
    krótsze niż w grze), więc granica „za semaforem” wypadała kilkadziesiąt jednostek przed nim albo za nim, a dosuwanie po kolei
    do najbliższego symbolu brało cudzy semafor. Dlatego dopasowanie całego łańcucha naraz (programowanie dynamiczne, kolejność
    zachowana): granica ↔ symbol (przerwa, semafor, tarcza, wykolejnica, PK, powtarzacz), koszt = odchyłka od położenia z proporcji,
    symbol bez granicy i granica bez symbolu – kara (KARA_SYMBOLU, KARA_GRANICY). Granice
    bez symbolu przesuwają się razem z kotwicami po obu stronach (liniowo), potem do węzła łańcucha w pobliżu albo na siatkę.
    """
    el, w_poz, poz = [], [], 0.0                 # el: (położenie od początku łańcucha, kara za pominięcie)
    for i, ((x, kier), L) in enumerate(zip(segs, dl)):
        for e in na.get(x, []):
            if e["typ"] in ELEM_GRANICY:
                t = min(max(e.get("t", 0.0), 0.0), 1.0)
                el.append((poz + (t if kier == 1 else 1 - t) * L, KARA_SYMBOLU.get(e["typ"], 0.5)))
        poz += L
        if i < len(segs) - 1: w_poz.append(poz)
    # dwa symbole w jednym miejscu (semafory w obu kierunkach przy jednym styku) – jedno miejsce, większa kara
    el.sort()
    sym = []
    for p, k in el:
        if sym and p - sym[-1][0] < 1.0: sym[-1] = (sym[-1][0], max(sym[-1][1], k))
        else: sym.append((p, k))
    MIN = 8.0                     # najkrótsza część po podziale [j.] (jeden krok siatki)
    n, m = len(gr), len(sym)
    tol = max(48.0, min(96.0, 0.12 * Lr))        # dalej niż tyle od miejsca z proporcji – nie ten symbol
    G = [0.0] + list(gr) + [Lr]; P = [0.0] + [p for p, _ in sym] + [Lr]; K = [0.0] + [k for _, k in sym] + [0.0]
    pref_k = [0.0]
    for k in K[1:]: pref_k.append(pref_k[-1] + k)
    def kara_sym(j0, j1): return pref_k[j1 - 1] - pref_k[j0] if j1 - 1 > j0 else 0.0   # symbole j0+1 … j1-1
    # dp[(i, j)] – granica i (1…n) na symbolu j (1…m); (0, 0) początek, (n+1, m+1) koniec łańcucha
    dp, skad = {(0, 0): 0.0}, {}
    stany = [(0, 0)] + [(i, j) for i in range(1, n + 1) for j in range(1, m + 1)] + [(n + 1, m + 1)]
    for i, j in stany[1:]:
        best = None
        for (i0, j0), c0 in dp.items():
            if i0 >= i or j0 >= j: continue
            odch = 0.0 if (i, j) == (n + 1, m + 1) else abs(P[j] - G[i])
            if odch > tol: continue
            if P[j] - P[j0] < MIN * (i - i0): continue
            c = c0 + odch / KROK_DOP + KARA_GRANICY * (i - i0 - 1) + kara_sym(j0, j)
            if best is None or c < best: best, skad[(i, j)] = c, (i0, j0)
        if best is not None: dp[(i, j)] = best
    if (n + 1, m + 1) not in dp: return None
    kotw, s = {}, (n + 1, m + 1)
    while s != (0, 0): kotw[s[0]] = P[s[1]]; s = skad[s]
    kotw[0] = 0.0
    # granice bez symbolu: przesunięcie interpolowane między kotwicami, potem węzeł łańcucha (do 12 j.) albo siatka
    ki = sorted(kotw)
    wyn = []
    for i in range(1, n + 1):
        if i in kotw: wyn.append(kotw[i]); continue
        a = max(k for k in ki if k < i); b = min(k for k in ki if k > i)
        ga, gb = G[a], G[b]; oa, ob_ = kotw[a] - ga, kotw[b] - gb
        x = G[i] + oa + (ob_ - oa) * ((G[i] - ga) / (gb - ga) if gb > ga else 0.0)
        wz = min(w_poz, key=lambda p: abs(p - x), default=None)
        wyn.append(wz if wz is not None and abs(wz - x) <= 12.0 else x)
    pop = 0.0
    for i, x in enumerate(wyn):
        if not (pop + MIN <= x <= Lr - MIN * (n - i)): return None
        pop = x
    return wyn
