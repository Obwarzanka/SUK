# SUK – symulator LCS
# © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
# Zakaz edycji bez zgody autora.

"""
Pulpit LCS z kilku stacji SUK: łączy gotowe pulpity zdalne SimRail (<stacja>_zob.json + <stacja>_zob.simrail.json,
wynik zob_do_suk.py) w jeden układ – stacje obok siebie od lewej, w kolejności argumentów.

- Każda stacja zostaje swoją stroną pulpitu (pages) ze swoim kodem posterunku (GW:, PS:…) – identyfikatory węzłów,
  zwrotnic, sygnalizatorów i odcinków już mają prefiks kodu, więc się nie zderzają.
- Bez prefiksu są tylko szlaki (szA…) i krawędzie (e0…) – dostają prefiks kodu stacji („GW:szA”, „GW:e0”). Napis szlaku
  na pulpicie zostaje bez zmian (szA).
- Odcinki szlaku narysowane na obu sąsiednich stacjach (ten sam obiekt gry, np. l4_it1713 na Górze Włodowskiej i w Psarach)
  stają się jednym odcinkiem SUK (identyfikator ze stacji z lewej) – zajętość widać na obu rysunkach.
- Ten sam sygnalizator gry na dwóch stacjach (np. semafor wjazdowy Knapówki kn_b pokazany na pulpicie Włoszczowej jako WJ):
  w mapie zostaje właściciel (sygnalizator, który nie jest powtarzaczem/tarczą ostrzegawczą; przy remisie – stacja, której
  prefiks nazwy gry pasuje do kodu), a kopia u sąsiada staje się aliasem „<właściciel>~L<n>” – pulpit zdalny pokazuje
  ten sam stan, a polecenie z kopii idzie do obiektu gry właściciela.
- Mapa ID gry → SUK (<wynik>.simrail.json) ma wszystkie posterunki gry (pole „posterunki”) – pulpit zdalny i klient SRK
  biorą posterunek obiektu z kodu w identyfikatorze SUK (pole „posts” układu: kod → nazwa posterunku w grze).

Użycie: python -I lcs_polacz.py <wynik.json> "<nazwa LCS>" <stacja1_zob.json> <stacja2_zob.json> [...]
"""
import json, sys, os, re, collections

sys.stdout.reconfigure(encoding="utf-8")
if len(sys.argv) < 5:
    print(__doc__); sys.exit(2)
wyj, nazwa_lcs, wejscia = sys.argv[1], sys.argv[2], sys.argv[3:]
ODSTEP = 200                       # odstęp między stacjami [j.] – jak między obrazami w zob_do_suk.py
TYPY_POWT = {"to", "sp", "tm"}     # powtarzacze / tarcze – kopie cudzych semaforów (WJ, WY) na pulpicie sąsiada


def wczytaj(p):
    return json.load(open(p, encoding="utf-8"))


def plik_mapy(p):
    return p[:-len(".json")] + ".simrail.json"


def przemianuj(o, zm):
    """Zamiana identyfikatorów (wartości tekstowe i klucze słowników) wg słownika zm – dokładne dopasowanie."""
    if isinstance(o, dict):
        return {zm.get(k, k): przemianuj(v, zm) for k, v in o.items()}
    if isinstance(o, list):
        return [przemianuj(v, zm) for v in o]
    if isinstance(o, str):
        return zm.get(o, o)
    return o


def przesun(o, dx):
    """Przesunięcie w poziomie: pola x, x0, x1 i punkty pts."""
    if isinstance(o, dict):
        w = {}
        for k, v in o.items():
            if k in ("x", "x0", "x1") and isinstance(v, (int, float)): w[k] = round(v + dx, 1)
            elif k == "pts" and isinstance(v, list): w[k] = [[round(p[0] + dx, 1)] + list(p[1:]) for p in v]
            else: w[k] = przesun(v, dx)
        return w
    if isinstance(o, list):
        return [przesun(v, dx) for v in o]
    return o


# ------------------------------------------------------------------ wczytanie stacji
stacje = []
for p in wejscia:
    if not os.path.exists(p): sys.exit(f"Brak pulpitu stacji: {p} (najpierw nowa_stacja.cmd / uruchom_pulpit.cmd)")
    d = wczytaj(p)
    mp = plik_mapy(p)
    m = wczytaj(mp) if os.path.exists(mp) else {"posterunki": [], "mapa": {}}
    kod = d.get("code") or "PO"
    if any(s["kod"] == kod for s in stacje): sys.exit(f"Dwie stacje z tym samym kodem posterunku {kod} – zmień kod jednej (nowa_stacja.cmd <stacja> <KOD>)")
    stacje.append({"plik": p, "d": d, "m": m, "kod": kod})

# ------------------------------------------------------------------ szlaki i krawędzie bez prefiksu → z prefiksem kodu
for s in stacje:
    d, k = s["d"], s["kod"]
    zm = {b: f"{k}:{b}" for b in d.get("blocks", {}) if ":" not in b}
    zm.update({e["id"]: f"{k}:{e['id']}" for e in d.get("edges", []) if ":" not in e.get("id", ":")})
    etyk = {b: v.get("label") for b, v in d.get("blocks", {}).items()}
    d = przemianuj(d, zm)
    for b, lab in etyk.items():          # napis szlaku na pulpicie bez prefiksu
        if f"{k}:{b}" in d.get("blocks", {}): d["blocks"][f"{k}:{b}"]["label"] = lab or b
    s["d"] = d


# ------------------------------------------------------------------ wspólne obiekty gry
def rodzaj(d, sid):
    b = sid.split("~")[0]
    if b in d.get("signals", {}): return "sig"
    if b in d.get("switches", {}): return "sw"
    if b in d.get("derailers", {}): return "der"
    if b in d.get("blocks", {}): return "blk"
    return "sec"


wlasciciele = collections.defaultdict(list)     # nazwa gry → [(nr stacji, id SUK)]
for i, s in enumerate(stacje):
    for g, sid in s["m"].get("mapa", {}).items(): wlasciciele[g].append((i, sid))

mapa = {}
zmiany = [dict() for _ in stacje]               # per stacja: stare id SUK → nowe
licznik_alias = collections.Counter()
raport = collections.Counter()
for g, lista in wlasciciele.items():
    if len(lista) == 1:
        mapa[g] = lista[0][1]; continue
    rodz = {rodzaj(stacje[i]["d"], sid) for i, sid in lista}
    if rodz == {"sec"}:
        # odcinek szlaku na dwóch stacjach – jeden odcinek SUK (z lewej stacji)
        i0, sid0 = lista[0]
        for i, sid in lista[1:]:
            if sid != sid0: zmiany[i][sid] = sid0
        mapa[g] = sid0; raport["odcinki wspólne"] += 1
        continue

    def punkty(x):
        i, sid = x
        d = stacje[i]["d"]; b = sid.split("~")[0]
        typ = d.get("signals", {}).get(b, {}).get("type")
        pref = g.split("_")[0].lower()
        kod = stacje[i]["kod"].lower()
        return (typ not in TYPY_POWT, "~" not in sid, kod.startswith(pref) or pref.startswith(kod))
    wl = max(lista, key=punkty)
    mapa[g] = wl[1]
    baza_wl = wl[1].split("~")[0]
    for x in lista:
        if x is wl: continue
        i, sid = x
        licznik_alias[baza_wl] += 1
        zmiany[i][sid] = f"{baza_wl}~L{licznik_alias[baza_wl]}"
        raport["kopie obiektów sąsiada (alias)"] += 1

for i, s in enumerate(stacje):
    if zmiany[i]: s["d"] = przemianuj(s["d"], zmiany[i])

# ------------------------------------------------------------------ złożenie obok siebie
SLOWNIKI = ("sections", "nodes", "switches", "signals", "derailers", "blocks", "boundaries", "farEnds", "trackEnds", "ports", "bumpers")
LISTY = ("edges", "platforms", "labels", "crossings", "dashed", "routeRules", "gaps", "trainFields", "noEndMark")
wynik = {"name": f"{nazwa_lcs} (LCS z SimRail – pulpit zdalny)", "code": "LCS", "orient": "ab"}
for k in SLOWNIKI: wynik[k] = {}
for k in LISTY: wynik[k] = []
wynik["pages"], wynik["posts"] = [], {}
x, wys = 0.0, 0
for s in stacje:
    d = s["d"]
    x0 = min([p["x0"] for p in d.get("pages", [])] or [0])
    dx = x - x0
    d = przesun(d, dx)
    for k in SLOWNIKI:
        for kk, vv in (d.get(k) or {}).items():
            if kk in wynik[k] and wynik[k][kk] != vv and k != "sections":
                print(f"UWAGA: {k} „{kk}” w dwóch stacjach – zostaje pierwszy")
                continue
            wynik[k].setdefault(kk, vv)
    for k in LISTY: wynik[k] += d.get(k) or []
    wynik["pages"] += d.get("pages", [])
    wynik["posts"].update(d.get("posts", {}))
    x = max([p["x1"] for p in d.get("pages", [])] or [x + d.get("width", 0)]) + ODSTEP
    wys = max(wys, d.get("height", 0))
wynik["width"] = round(x - ODSTEP)
wynik["height"] = wys
wynik["source"] = "lcs_polacz.py z " + ", ".join(os.path.basename(s["plik"]) for s in stacje)

# posterunki gry: kolejność stacji, nazwy z map stacji (pisownia jak w grze)
posterunki = []
for s in stacje:
    for p in s["m"].get("posterunki") or [s["d"].get("posts", {}).get(s["kod"], "")]:
        if p and p not in posterunki: posterunki.append(p)
# „posts” układu = nazwy posterunków gry (po nich klient SRK wybiera posterunek obiektu)
for s in stacje:
    pm = s["m"].get("posterunki") or []
    if len(pm) == 1: wynik["posts"][s["kod"]] = pm[0]

os.makedirs(os.path.dirname(os.path.abspath(wyj)), exist_ok=True)
json.dump(wynik, open(wyj, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
mp_wyj = plik_mapy(wyj)
stara = wczytaj(mp_wyj) if os.path.exists(mp_wyj) else {}
json.dump({"opis": f"Mapa ID gry → SUK pulpitu LCS {nazwa_lcs} ({', '.join(posterunki)}).", "posterunki": posterunki,
           "mapa": dict(sorted(mapa.items()))}, open(mp_wyj, "w", encoding="utf-8"), ensure_ascii=False, indent=1)

print(f"{nazwa_lcs}: stacji {len(stacje)} ({', '.join(s['kod'] for s in stacje)}), posterunki gry: {', '.join(posterunki)}")
print(f" - węzłów {len(wynik['nodes'])}, torów {len(wynik['edges'])}, zwrotnic {len(wynik['switches'])}, sygnalizatorów {len(wynik['signals'])}, "
      f"szlaków {len(wynik['blocks'])}, obiektów gry w mapie {len(mapa)}")
for k, v in raport.items(): print(f" - {k}: {v}")
if stara.get("posterunki") and stara["posterunki"] != posterunki: print(f" - posterunki zmienione (było: {', '.join(stara['posterunki'])})")
print(f" - wynik: {wyj}")
