# SUK – symulator LCS
# © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
# Zakaz edycji bez zgody autora.

"""
Zobrazowanie SUK (*.zob.json, wersja 2) + mapa ID SimRail (*.simrail.json z pulpit_do_zob.py) → układ SUK (station.json)
do PULPITU ZDALNEGO SimRail – bez UT. Topologię i zależności ma gra (jak pulpit EBI w SimRail: rysunek + ID obiektów);
tu powstaje tylko to, czego potrzebuje pulpit SUK: tory obrazu z obwodami, zwrotnice, sygnalizatory, szlaki, perony, napisy.

- Każdy obraz = strona pulpitu (obok siebie). Ten sam obiekt gry na dwóch obrazach: drugi dostaje nazwę z „~2” (SUK łączy je
  z jednym ID gry – stan i polecenia działają na obu).
- Odcinek rysunku → obwód gry z mapy. Odcinek dorysowany/podzielony w edytorze (nowe ID) dostaje obwód odcinka z gry, na którym
  leży (mapa pamięta położenie), albo obwód sąsiadów, gdy po obu końcach jest ten sam; inaczej – własny odcinek SUK (bez stanu z gry).
- Element bez ID gry (narysowany od nowa w edytorze) dostaje obiekt gry po numerze z opisu – ten sam rodzaj i numer co element
  z mapy (np. nowa zwrotnica „70” = z1949). Czego nie da się przypisać – lista w <wynik>.nieprzypisane.txt.
- Mapa dla okna „SimRail” / pulpitu zdalnego: <wynik>.simrail.json (ID gry → obiekt SUK).

- Rejestr posterunków (posterunki.json w katalogu stacji lub wyżej, albo --rejestr): kod, nazwa w grze i posterunki układu
  (pole „uklad” = nazwa pliku zobrazowania bez .zob.json). Bez rejestru – kod i nazwa z mapy (z pulpitu gry).
- Przypięcie „-” w mapie (edytor zobrazowania, zakładka Gra: „bez obiektu gry”) – element/odcinek celowo bez obiektu gry:
  bez podpowiedzi po numerze / położeniu / sąsiadach i bez wpisu w nieprzypisane.txt.
- Stan przypięć do edytora: <zobrazowanie>.przypiecia_gry.json obok zobrazowania (każdy element i odcinek: ID gry, skąd, kandydaci).

Użycie: python -I zob_do_suk.py koluszki.zob.json wynik.json [--zrzuty <katalog UserData/SimRailMost>] [--rejestr posterunki.json]
        python -I zob_do_suk.py koluszki.zob.json --tylko-przypiecia [--zrzuty …]   (tylko stan przypięć, bez pulpitu SUK)
"""
import json, sys, collections, re, os, shutil, csv, datetime, glob, unicodedata
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))     # -I nie dodaje katalogu skryptu
try: import topologia_gry                                         # topologia gry – propozycje podziałów (opcjonalnie)
except ImportError: topologia_gry = None

sys.stdout.reconfigure(encoding="utf-8")
def _opcja(n):
    if n in sys.argv:
        i = sys.argv.index(n); v = sys.argv[i + 1] if i + 1 < len(sys.argv) else None; del sys.argv[i:i + 2]; return v
    return None
ZRZUTY = _opcja("--zrzuty"); REJESTR = _opcja("--rejestr")
TYLKO_PRZYP = "--tylko-przypiecia" in sys.argv
ARGS = [a for a in sys.argv[1:] if not a.startswith("--")]
zob_plik = ARGS[0]; wyj = ARGS[1] if len(ARGS) > 1 else None
if not wyj and not TYLKO_PRZYP: raise SystemExit("Użycie: zob_do_suk.py <zobrazowanie.zob.json> <wynik.json> | --tylko-przypiecia")
BEZ = "-"              # przypięcie „bez obiektu gry” (świadomie)
ODSTEP = 200           # odstęp między obrazami na pulpicie [j.]
zob = json.load(open(zob_plik, encoding="utf-8-sig"))
# plik z nazwą stylu (wersja 3, PLAN_EDYTOR_MOR.md § 2a): styl przechodzi do pulpitu („wyglad”); nieznany styl – odmowa
WYGLAD = zob.get("wyglad")
ZNANE_WYGLADY = {"mor1"}
if (WYGLAD or zob.get("version", 2) > 2) and WYGLAD not in ZNANE_WYGLADY:
    raise SystemExit(f"Zobrazowanie w stylu „{WYGLAD}” – to narzędzie zna pliki w wersji 2 (EbiScreen) i style: {', '.join(sorted(ZNANE_WYGLADY))}")
# obraz EBI jest ciasny w poziomie (komórka 16 j.), symbole SUK mają stały rozmiar; MOR-1 – siatka 8 j., wymiary jak na pulpicie (1 : 1)
SKALA_X = 1.0 if WYGLAD == "mor1" else 1.5
mp = zob_plik[:-len(".zob.json")] + ".simrail.json" if zob_plik.endswith(".zob.json") else zob_plik + ".simrail.json"
mapa = json.load(open(mp, encoding="utf-8")) if os.path.exists(mp) else {"obrazy": {}, "kod": "PO", "posterunek": "Posterunek"}
POST = mapa.get("kod") or "PO"; NAZWA = mapa.get("posterunek") or "Posterunek"
# tor bez obwodu w grze (pusty railNetworkName – gra rysuje go kreskami, Łazy 301→301k, 347k, tory 355/356…): linia przerywana.
# Tylko przy mapie z pulpitu gry (pulpit_do_zob.py) – tam brak ID = gra nie ma obwodu. Mapa utworzona w edytorze („zrodlo”: „edytor”,
# starsze – opis) ma brak ID = jeszcze nieprzypięty: tor ciągły (uwaga właściciela 2026-11-30: KGA – 202 z 210 torów przerywanych).
# Obraz dołączony z innego zobrazowania (edytor, „Dołącz zobrazowanie…”) ma własne „zrodlo” w mapie obrazu.
MAPA_Z_EDYTORA = mapa.get("zrodlo") == "edytor" or "Utworzona w edytorze" in (mapa.get("opis") or "")
raport = []
UKLAD = os.path.basename(zob_plik)[:-len(".zob.json")] if zob_plik.endswith(".zob.json") else os.path.splitext(os.path.basename(zob_plik))[0]
def rejestr():
    """posterunki.json: podany, albo w katalogu zobrazowania i do 3 poziomów wyżej."""
    if REJESTR: return REJESTR if os.path.exists(REJESTR) else None
    kat = os.path.dirname(os.path.abspath(zob_plik))
    for _ in range(4):
        p = os.path.join(kat, "posterunki.json")
        if os.path.exists(p): return p
        kat = os.path.dirname(kat)
    return None
POSTERUNKI_REJ = []
_rp = rejestr()
if _rp:
    _wp = [p for p in json.load(open(_rp, encoding="utf-8")).get("posterunki", []) if (p.get("uklad") or "").lower() == UKLAD.lower()]
    if _wp:
        POST = (_wp[0].get("kod") or POST).upper(); NAZWA = _wp[0].get("nazwaGry") or NAZWA
        POSTERUNKI_REJ = [p["nazwaGry"] for p in _wp if p.get("nazwaGry")]
        if _wp[0].get("skalaX"):          # gęsty pulpit (np. Łazy – cały ekran EBI): 1.0 = proporcje jak w grze
            SKALA_X = float(_wp[0]["skalaX"]); raport.append(f"skala pozioma z rejestru: ×{SKALA_X}")
        raport.append(f"rejestr {os.path.basename(_rp)}: układ {UKLAD} → kod {POST}, posterunki gry {POSTERUNKI_REJ}")
        if len({(p.get("kod") or "").upper() for p in _wp}) > 1:
            raport.append(f"uwaga: układ {UKLAD} ma kilka kodów w rejestrze – pulpit dostaje kod pierwszego ({POST})")
    else: raport.append(f"rejestr {os.path.basename(_rp)}: brak układu {UKLAD} – kod i nazwa z mapy ({POST}, {NAZWA})")

# ------------------------------------------------ kilka posterunków gry w jednym zobrazowaniu (LCS, sąsiednie nastawnie)
# Lista posterunków: rejestr (wszystkie wpisy układu), potem mapa („posterunkiGry”: [{nazwa, kod}] – edytor, zakładka Gra).
# Pierwszy = główny (POST, NAZWA). Każdy element i odcinek dostaje kod swojego posterunku: ręcznie w mapie („posterunekEl”),
# z gry (pole „posterunek” zrzutu logiki moda, kolumna „stacja” obiektów serwera), po prefiksie nastawni w ID (zwrotnice
# i wykolejnice gra liczy bez posterunku: z_2020_KPm_3 → jak 2020_KPm_A), po sąsiednich odcinkach, inaczej – główny.
# Jeden posterunek – wynik jak dawniej.
def _klucz(n): return unicodedata.normalize("NFC", (n or "").strip()).casefold()
POSTY = []                                        # [(kod, nazwa gry)]
for p in (_wp if _rp and _wp else []): POSTY.append(((p.get("kod") or POST).upper(), p.get("nazwaGry") or NAZWA))
if not POSTY: POSTY.append((POST, NAZWA))
for p in mapa.get("posterunkiGry") or []:
    k = (p.get("kod") or "").strip().upper()
    if k and k not in {x for x, _ in POSTY}: POSTY.append((k, (p.get("nazwa") or "").strip() or k))
WIELE = len(POSTY) > 1
KODY = {k for k, _ in POSTY}
KOD_NAZWY = {_klucz(n): k for k, n in reversed(POSTY) if n}
if WIELE: raport.append("posterunki zobrazowania: " + ", ".join(f"{k} ({n})" for k, n in POSTY))
NAZWY_GRY = list(dict.fromkeys([NAZWA] + POSTERUNKI_REJ + [n for _, n in POSTY if n]))
def bez_obwodu(sec): return re.match(r"^[^:]+:_", sec) is not None

def krotka(n):
    return re.sub(r"^l\d+_[a-z]+_", "", n) if re.match(r"^l\d+_[a-z]+_i[tz]", n) else n
def sec_id(n, kod=None): return f"{kod or POST}:{krotka(n)}"

TYP_SUK = {("semafor", "wjazdowy"): "wjazdowy", ("semafor", "wjazdowyBezKonca"): "wjazdowy", ("semafor", "manewrowy"): "wyjazdowy",
           ("semafor", "pociagowy"): "wyjazdowy", ("semafor", None): "wyjazdowy", ("tarcza", None): "tm", ("powtarzacz", "sp"): "sp",
           ("powtarzacz", "to"): "to", ("powtarzacz", None): "sp", ("pk", None): "pk"}

wezly, krawedzie, switches, signals, derailers, bumpers = {}, [], {}, {}, {}, {}
platforms, labels, crossings, pages, sekcje = [], [], [], [], {}
track_labels = []                                 # numery torów w miejscu z edytora
linie, chlebki = [], []                           # linie (ramki okręgów) i chlebki („300k”) z edytora – bez znaczenia ruchowego
wskazniki = []                                     # wskaźniki stacji MOR-1 (nazwa, A / V, StZal, licznik, wzorzec barw)
opisy_odc, tryb_opisow = [], "nazadanie"            # opisy odcinków z edytora (MOR-1)
miejsce_bl = {}                                   # blokada gry → (x, y środka strzałki, przesunięcie opisu) z edytora
strzalki_bl = []                                  # (prefiks obrazu, odcinek obrazu) strzałek blokady liniowej
przerwy, okna_pip, bez_konca = set(), [], []    # węzły przerw z edytora, okna numeru pociągu (PIP), wjazdowe bez trójkąta końca
# powtórzenia stanu (edytor: „powtórzenie stanu”) – symbol pokazujący stan obiektu gry w innym miejscu pulpitu, np. semafor wjazdowy
# stacji sąsiedniej; obiekt SUK „gra:<ID gry>” bez węzła w torze – pulpit zdalny bierze jego stan i barwę z gry
powtorzenia = []
mapa_suk = {}                      # ID gry → id SUK (pierwsze wystąpienie)
# ten sam obiekt gry narysowany drugi raz (A Andrzejowa: powtarzacz WJ na obrazie Widzewa i A na obrazie Gałkówka) – dalsze
# obiekty SUK do pola „dodatkowe” mapy; dawniej zostawały bez stanu z gry (białe, choć podpisane)
mapa_dod = collections.defaultdict(list)
def przypnij(g, suk):
    if mapa_suk.setdefault(g, suk) != suk and suk not in mapa_dod[g]: mapa_dod[g].append(suk)
uzyte_nazwy = collections.Counter()
def unikalna(baza, rodzaj):
    """Nazwa w słowniku danego rodzaju (zwrotnice, sygnalizatory, wykolejnice osobno); powtórka = ten sam obiekt na drugim obrazie."""
    uzyte_nazwy[(rodzaj, baza)] += 1
    n = uzyte_nazwy[(rodzaj, baza)]
    return baza if n == 1 else f"{baza}~{n}"

RODZ_EL = {"zwrotnica": "zwr", "semafor": "syg", "tarcza": "syg", "powtarzacz": "syg", "pk": "syg", "wykolejnica": "wyk", "powtorzenieStanu": "syg"}
def opis_el(e): return next((d["tekst"] for d in e.get("opisy", []) if d.get("tekst")), "")
# Mapa pamięta też numery elementów i położenie odcinków z gry („numery”, „geom”) – po usunięciu/przerysowaniu w edytorze
# (nowe ID) przypisanie odtwarza się po numerze i po położeniu. Starsza mapa bez nich: uzupełnienie raz, z bieżącego rysunku.
uzup = False
for o in zob.get("obrazy", []):
    mo = mapa.get("obrazy", {}).get(o["id"])
    if not mo or ("numery" in mo and "geom" in mo): continue
    Wp = {w["id"]: w["p"] for w in o.get("wezly", [])}
    nr = collections.defaultdict(set)
    for e in o.get("elementy", []):
        if e["typ"] in RODZ_EL and opis_el(e) and mo.get("elementy", {}).get(e["id"]): nr[f"{RODZ_EL[e['typ']]}:{opis_el(e)}"].add(mo["elementy"][e["id"]])
    mo["numery"] = {k: sorted(v) for k, v in sorted(nr.items())}
    mo["geom"] = {s["id"]: Wp[s["a"]] + Wp[s["b"]] for s in o.get("odcinki", []) if mo.get("odcinki", {}).get(s["id"])}
    uzup = True
if uzup and os.path.exists(mp):
    json.dump(mapa, open(mp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
    raport.append(f"mapa uzupełniona o numery i położenie odcinków: {mp}")
# numer → ID gry (wszystkie obrazy); numer niejednoznaczny – bez podpowiedzi
po_numerze = collections.defaultdict(set)
for mo in mapa.get("obrazy", {}).values():
    for k, v in mo.get("numery", {}).items(): po_numerze[tuple(k.split(":", 1))].update(v if isinstance(v, list) else [v])
def na_odcinku(p, g, tol=2.5):
    """Punkt p leży na odcinku g=[x1,y1,x2,y2] (z tolerancją)."""
    x1, y1, x2, y2 = g; dx, dy = x2 - x1, y2 - y1; l2 = dx * dx + dy * dy
    if l2 == 0: return abs(p[0] - x1) <= tol and abs(p[1] - y1) <= tol
    t = ((p[0] - x1) * dx + (p[1] - y1) * dy) / l2
    if t < -0.01 or t > 1.01: return False
    return abs((p[0] - x1) * dy - (p[1] - y1) * dx) / l2 ** 0.5 <= tol
nieprzypisane, przyp_numer, przyp_obwod = [], [], 0
# odstępy SBL z edytora (element „odstepySbl”) z polami przypiętymi do izolacji gry (mapa: „pola”): tor pod rzędem pól wycięty,
# w jego miejscu kreski pól (jak kompilacja z UT, ObrKompilacja.Odstepy); po zbudowaniu szlaków – izolacje pól do odstępów szlaku
POLE_SBL, KROK_KOLUMNY = 40, 42                     # ObrSymbole.PoleSbl, KrokKolumny
# wymiary pól ze stylu (ObrStyl.Sbl): EbiScreen – 40 j., przerwa 6, kolumna; MOR-1 – 80 j., przerwa 2, bez kolumny (wzór Będzina)
if WYGLAD == "mor1": POLE_SBL = 80
PRZERWA_SBL = (2 if WYGLAD == "mor1" else 6) / 2
def dl_pola_sbl(e):
    """Długość pola odstępów SBL [j.] (jak ObrSymbole.DlPolaSbl): rozm[2], bez wpisu – POLE_SBL."""
    rz = e.get("rozm") or []
    return rz[2] if len(rz) >= 3 and rz[2] > 0 else POLE_SBL
wyciete_w = set()                                   # węzły toru wyciętego pod rzędem pól
pola_sbl_szlak = []                                 # {"el", "obraz", "koniec" (węzeł końca toru po wycięciu), "secs" (po kolei od stacji)}
def pola_sbl(e, Wp, przy_o):
    """Pola odstępów SBL elementu (jak ObrSymbole.PolaSbl): [(ax, ay, bx, by, kolumna)] po kolei od stacji, w j. obrazu; kierunek (ux, uy)."""
    w = e.get("na"); sas = przy_o.get(w, []) if w in Wp else []
    if not sas: return [], (1, 0)
    def kier(z):
        a = Wp[w]; b = Wp[z["b"] if z["a"] == w else z["a"]]
        return ((b[0] > a[0]) - (b[0] < a[0]), (b[1] > a[1]) - (b[1] < a[1]))
    k = -1 if e.get("kier", 1) < 0 else 1
    z = next((z for z in sas if (kier(z)[0] or kier(z)[1]) == k), sas[0]) if len(sas) == 2 else sas[0]
    kx, ky = kier(z); l = (kx * kx + ky * ky) ** 0.5 or 1; ux, uy = kx / l, ky / l
    x, y = Wp[w]
    n = max(0, e.get("pola") or 0); rz = e.get("rozm") or [0, -1]; mk = 0 if WYGLAD == "mor1" else max(0, rz[0]); cd = -1 if rz[1] < 0 else 1; D = dl_pola_sbl(e)
    res = [(x + ux * (j * D + PRZERWA_SBL), y + uy * (j * D + PRZERWA_SBL), x + ux * ((j + 1) * D - PRZERWA_SBL), y + uy * ((j + 1) * D - PRZERWA_SBL), False)
           for j in range(n - 1, -1, -1)]
    px, py = (cd, 0) if abs(uy) > 0.5 else (0, cd)
    res += [(x + ux * PRZERWA_SBL + px * KROK_KOLUMNY * c, y + uy * PRZERWA_SBL + py * KROK_KOLUMNY * c,
             x + ux * (D - PRZERWA_SBL) + px * KROK_KOLUMNY * c, y + uy * (D - PRZERWA_SBL) + py * KROK_KOLUMNY * c, True) for c in range(1, mk + 1)]
    return res, (ux, uy)
def napisy_pol_sbl(o, e, Wp, przy_o):
    """MOR-1 (wzór Będzina): nad każdym polem odstępów SBL nazwa z obrazu (it3037) – jak ObrKompilacja.Odstepy / ObrSymbole.SrodekPolaSbl.
    Pole przy stacji sięga do semafora wjazdowego, nazwa stoi nad jego częścią za strzałką blokady."""
    pola, _ = pola_sbl(e, Wp, przy_o)
    ods = {s["id"]: s for s in o["odcinki"]}
    def poz(x):
        s = ods.get(x.get("na"))
        if not s or s["a"] not in Wp or s["b"] not in Wp: return None
        (ax_, ay_), (bx_, by_) = Wp[s["a"]], Wp[s["b"]]; t = x.get("t", 0.5)
        return ax_ + (bx_ - ax_) * t, ay_ + (by_ - ay_) * t
    for i, (ax, ay, bx, by, kol) in enumerate(pola):
        op = (e.get("opisy") or [])[i] if i < len(e.get("opisy") or []) else None
        tekst = (op or {}).get("tekst") or ""
        if not tekst: continue
        cx, cy = (ax + bx) / 2, (ay + by) / 2
        L = ((bx - ax) ** 2 + (by - ay) ** 2) ** 0.5
        if i == 0 and not kol and L > 1e-6:
            ux, uy = (bx - ax) / L, (by - ay) / L
            def S(x):
                p = poz(x)
                if not p: return None
                dx, dy = p[0] - ax, p[1] - ay
                return dx * ux + dy * uy if abs(dx * uy - dy * ux) <= 4 else None
            kon = min([v for x in o["elementy"] if x["typ"] == "semafor" and x.get("styl") in ("wjazdowy", "wjazdowyBezKonca", "wjazdowyTylkoKoniec")
                       for v in [S(x)] if v is not None and L - 4 <= v <= L + 200] or [L])
            for x in o["elementy"]:
                if x["typ"] == "strzalkaBlokady" and (v := S(x)) is not None and v > 0 and v - 16 < kon: kon = max(8, v - 16)
            cx, cy = ax + ux * kon / 2, ay + uy * kon / 2
        d = (op or {}).get("d") or [0, 0]
        q = P((cx + d[0], cy + d[1]))
        labels.append({"x": q[0], "y": q[1], "text": tekst, "anchor": "middle", "size": 14.5})   # ObrStyl.Mor1.WysNapisu

przypiecia_gry, nieumieszczone, uzyte_gry = {}, set(), set()

def katalogi_szukania():
    """Gdzie szukać danych z gry (zrzuty pulpitu, obiekty_serwer_*.csv, przebiegi_gry.json): --zrzuty, potem katalog
    zobrazowania i do 4 poziomów wyżej (stacje/<układ>/edytor → UserData/SimRailMost)."""
    k = [ZRZUTY] if ZRZUTY else []
    kat = os.path.dirname(os.path.abspath(zob_plik))
    for _ in range(5): k.append(kat); kat = os.path.dirname(kat)
    return [x for i, x in enumerate(k) if x and os.path.isdir(x) and x not in k[:i]]
def zrzuty_pulpitu():
    """Zrzuty pulpitu gry (pulpit_<posterunek>_*.json z moda) – katalogi_szukania(), najnowszy pierwszy."""
    zrzuty = []
    # mod zamienia w nazwie pliku znaki inne niż litery i cyfry na „_” (Łódź Widzew → pulpit_Łódź_Widzew_…)
    nazwy = {f"pulpit_{n}_" for nz in NAZWY_GRY for n in (nz, re.sub(r"[^\w]", "_", nz))}
    for k in katalogi_szukania():
        if not os.path.isdir(k): continue
        zrzuty += [os.path.join(k, f) for f in os.listdir(k) if any(f.startswith(n) for n in nazwy) and f.endswith(".json")]
    return sorted(set(zrzuty), key=os.path.getmtime, reverse=True)
# Tor fizyczny → obwód. Nowsze zrzuty mają w railNetworkName elementu „tor;obwód” (np. „t40367;l1_kol_iz153”), starsze –
# sam tor („t40367”). Mod podaje zajętość obu, ale tor fizyczny jest zajęty tylko pod pociągiem, a pulpit EBI barwi cały
# obwód – mapa z samymi torami pokazywała więc zajętość przesuniętą względem gry. Odcinek dostaje obwód; tor leżący
# na dwóch obwodach – ten, na którym ma więcej komórek pulpitu (jak w pulpit_do_zob.py).
def tory_na_obwody():
    for z in zrzuty_pulpitu():
        try: el = json.load(open(z, encoding="utf-8")).get("elementy", [])
        except (OSError, ValueError): continue
        licz = collections.defaultdict(collections.Counter)
        for e in el:
            n = (e.get("pola") or {}).get("railNetworkName") or ""
            if ";" not in n: continue
            tor, obw = n.split(";", 1)
            licz[tor.strip()][obw.strip()] += len(e["pola"].get("cells") or []) or 1
        if licz:
            raport.append(f"obwody torów z zrzutu {os.path.basename(z)}: {len(licz)} torów")
            return {t: c.most_common(1)[0][0] for t, c in licz.items()}
    return {}
tor_obwod = tory_na_obwody()
# 2026-11-22: tor, który gra podaje jako własny element pulpitu (EBI300TrackRenderer w obiekty_serwer_*.csv), zostaje przy
# swoim stanie. Pulpit gry barwi każdy kawałek toru osobno: obwód zajęty zapala tylko kawałki na ułożonej gałęzi
# (zajętości_serwer: pociąg przez 9 na bok – iz9/13 i t39974 zajęte, t39928 13→C102 wolny). Przepięcie na obwód
# barwiło na SUK tory poza drogą pociągu (13–C102 czerwony przy jeździe 15→9→8).
def tory_z_wlasnym_stanem():
    for z in zrzuty_pulpitu():
        kat = os.path.dirname(z)
        csvy = sorted((f for f in os.listdir(kat) if f.startswith("obiekty_serwer_") and f.endswith(".csv")), reverse=True)
        for f in csvy:
            try:
                with open(os.path.join(kat, f), encoding="utf-8-sig") as p:
                    w = {r["obiekt"] for r in csv.DictReader(p, delimiter=";")
                         if r.get("stacja") in NAZWY_GRY and r.get("klasa") == "EBI300TrackRenderer"}
            except (OSError, KeyError, csv.Error): continue
            if w:
                raport.append(f"tory z własnym stanem w grze (bez przepinania na obwód): {len(w)} z {f}")
                return w
        break
    return set()
_wlasne = tory_z_wlasnym_stanem()
tor_obwod = {t: o for t, o in tor_obwod.items() if t not in _wlasne}
def obwod_gry(n):
    """Nazwa obwodu gry dla nazwy z mapy: „tor;obwód” → obwód, sam tor → jego obwód ze zrzutu, inaczej bez zmian."""
    if not n: return n
    if ";" in n:
        # tor z własnym stanem w grze zostaje sobą (jak sam tor niżej) – inaczej SUK barwi cały obwód, a nie gałąź drogi
        tor, obw = (x.strip() for x in n.split(";", 1))
        return tor if tor in _wlasne else obw
    return tor_obwod.get(n, n)
na_obwod = 0

# posterunek gry obiektu (tylko przy kilku posterunkach): zrzut logiki moda (zrzut_*.json, „logiczne”: klucz → posterunek; plik
# ma setki MB – czytany wyrażeniem regularnym, wynik w <zobrazowanie>.stacje_gry.json, od nowa przy nowszym zrzucie) i kolumna
# „stacja” najnowszych obiektów serwera. Zwrotnice i wykolejnice gra liczy bez posterunku – posterunek po prefiksie nastawni w ID.
_RE_LOG = re.compile(r'"klucz":\s*"((?:[^"\\]|\\.)*)",\s*"posterunek":\s*"((?:[^"\\]|\\.)*)"')
_RE_PREF = re.compile(r"^(?:[a-z]_)?(\d+_[A-Za-z]+)_")
def stacje_gry():
    if not WIELE: return {}
    plik_c = (zob_plik[:-len(".zob.json")] if zob_plik.endswith(".zob.json") else zob_plik) + ".stacje_gry.json"
    try: cache = json.load(open(plik_c, encoding="utf-8"))
    except (OSError, ValueError): cache = {}
    zrz = sorted({z for k in katalogi_szukania() for z in glob.glob(os.path.join(k, "zrzut_*.json"))}, key=os.path.getmtime, reverse=True)
    if zrz and (cache.get("zrodlo") != os.path.basename(zrz[0]) or cache.get("czas", 0) < os.path.getmtime(zrz[0])):
        st = {}
        for z in zrz[:3]:                     # najnowszy z logiką (zrzut bez „logiczne” – następny)
            try: tekst = open(z, encoding="utf-8").read()
            except (OSError, UnicodeError): continue
            for m_ in _RE_LOG.finditer(tekst):
                if m_.group(2): st[json.loads(f'"{m_.group(1)}"')] = json.loads(f'"{m_.group(2)}"')
            del tekst
            if st:
                cache = {"opis": "ID obiektu gry → posterunek gry (zrzut logiki moda SimRailMost). Pamięć podręczna zob_do_suk.py – można usunąć.",
                         "zrodlo": os.path.basename(z), "czas": os.path.getmtime(z), "stacje": dict(sorted(st.items()))}
                try: json.dump(cache, open(plik_c, "w", encoding="utf-8"), ensure_ascii=False, indent=0)
                except OSError: pass
                raport.append(f"posterunki obiektów gry ze zrzutu logiki {os.path.basename(z)}: {len(st)}")
                break
    st = dict(cache.get("stacje") or {})
    for k in katalogi_szukania():
        for f in sorted(glob.glob(os.path.join(k, "obiekty_serwer_*.csv")), reverse=True)[:1]:
            try:
                with open(f, encoding="utf-8-sig") as p:
                    for r in csv.DictReader(p, delimiter=";"):
                        if r.get("stacja") and r.get("obiekt"): st.setdefault(r["obiekt"], r["stacja"])
            except (OSError, KeyError, csv.Error): pass
    if not st: raport.append("posterunki obiektów gry: brak zrzutu logiki (zrzut_*.json) ani obiektów serwera – posterunek z mapy, sąsiadów albo główny")
    return st
STACJE_GRY = stacje_gry()

# blokady liniowe gry (zrzut logiki moda: obiekty LogicalLineBlock, klucz → posterunek) – do przypinania strzałek blokady.
# Gra nazywa je od semafora wjazdowego: <ID semafora w grze>bl (LC_S2bl, 2457_LW_Abl); bez semafora – od obwodu (t13544kbl,
# te tylko ręcznie). Pamięć podręczna <zobrazowanie>.blokady_gry.json, od nowa przy nowszym zrzucie.
_RE_BLK = re.compile(r'"klucz":\s*"((?:[^"\\]|\\.)*)",\s*"posterunek":\s*"((?:[^"\\]|\\.)*)",\s*"klasa":\s*"[^"]*LogicalLineBlock"')
def blokady_logiki():
    plik_c = (zob_plik[:-len(".zob.json")] if zob_plik.endswith(".zob.json") else zob_plik) + ".blokady_gry.json"
    try: cache = json.load(open(plik_c, encoding="utf-8"))
    except (OSError, ValueError): cache = {}
    # zrzut_serwer_* (stan serwera) nie ma części logicznej – tylko zrzuty logiki
    zrz = sorted({z for k in katalogi_szukania() for z in glob.glob(os.path.join(k, "zrzut_*.json"))
                  if not os.path.basename(z).startswith("zrzut_serwer")}, key=os.path.getmtime, reverse=True)
    if zrz and (cache.get("zrodlo") != os.path.basename(zrz[0]) or cache.get("czas", 0) < os.path.getmtime(zrz[0])):
        for z in zrz[:3]:                     # najnowszy z logiką (zrzut bez „logiczne” – następny)
            try: tekst = open(z, encoding="utf-8").read()
            except (OSError, UnicodeError): continue
            bl = {json.loads(f'"{m_.group(1)}"'): json.loads(f'"{m_.group(2)}"') for m_ in _RE_BLK.finditer(tekst)}
            del tekst
            if bl:
                cache = {"opis": "Blokady liniowe gry → posterunek (zrzut logiki moda SimRailMost). Pamięć podręczna zob_do_suk.py – można usunąć.",
                         "zrodlo": os.path.basename(z), "czas": os.path.getmtime(z), "blokady": dict(sorted(bl.items()))}
                try: json.dump(cache, open(plik_c, "w", encoding="utf-8"), ensure_ascii=False, indent=0)
                except OSError: pass
                raport.append(f"blokady liniowe ze zrzutu logiki {os.path.basename(z)}: {len(bl)}")
                break
    bl = dict(cache.get("blokady") or {})
    for k in mapa.get("blokady") or {}: bl.setdefault(k, "")
    return bl
BLOKADY_GRY = blokady_logiki()
_bl_male = {k.lower(): k for k in BLOKADY_GRY}
_naz_post = {_klucz(n) for n in NAZWY_GRY}
BLOKADY_POST = sorted(k for k, st in BLOKADY_GRY.items() if _klucz(st) in _naz_post)   # blokady posterunków zobrazowania
if not BLOKADY_GRY: raport.append("blokady liniowe: brak zrzutu logiki (zrzut_*.json) – strzałki blokady tylko z mapy (przypięte ręcznie)")
# blokady już przypięte do strzałek (wszystkie obrazy) – druga strzałka nie dostaje tej samej
_strz_ids = {e["id"] for o_ in zob.get("obrazy", []) for e in o_.get("elementy", []) if e["typ"] == "strzalkaBlokady"}
uzyte_bl = {v.lower() for mo_ in mapa.get("obrazy", {}).values() for k, v in (mo_.get("elementy") or {}).items() if k in _strz_ids and v and v != BEZ}
SYG_EL = ("semafor", "tarcza", "powtarzacz", "pk")
def sygnaly_od_strzalki(o, e):
    """Sygnalizatory na torze od strzałki blokady w obie strony (bez zwrotnic po drodze): [(odległość, element)].
    W każdą stronę do pierwszego sygnalizatora innego niż powtarzacz (tarcza To, powtarzacz WY stoją przy strzałce)."""
    od = {s["id"]: s for s in o["odcinki"]}
    przy_o = collections.defaultdict(list)
    for s in o["odcinki"]: przy_o[s["a"]].append(s); przy_o[s["b"]].append(s)
    zwr = {x.get("na") for x in o["elementy"] if x["typ"] == "zwrotnica"}
    syg = collections.defaultdict(list)
    for x in o["elementy"]:
        if x["typ"] in SYG_EL and x.get("na") in od: syg[x["na"]].append(x)
    wynik = []
    for kier0 in (-1, 1):                 # -1 – w stronę węzła a odcinka strzałki
        s, kier, t0, krok, odw = od.get(e["na"]), kier0, e.get("t", 0.5), 0, set()
        while s and s["id"] not in odw:
            odw.add(s["id"])
            lst = sorted((x for x in syg[s["id"]] if (x.get("t", 0.5) - t0) * kier >= 0), key=lambda x: (x.get("t", 0.5) - t0) * kier)
            stop = False
            for x in lst:
                wynik.append(((krok, abs(x.get("t", 0.5) - t0)), x))
                if x["typ"] != "powtarzacz": stop = True; break
            if stop: break
            w = s["b"] if kier > 0 else s["a"]
            if w in zwr: break
            dalej = [z for z in przy_o[w] if z["id"] != s["id"]]
            if len(dalej) != 1: break
            s = dalej[0]; kier = 1 if s["a"] == w else -1; t0 = 0.0 if kier > 0 else 1.0; krok += 1
    return wynik
przyp_blokady = []
_pref_st = collections.defaultdict(collections.Counter)
for _g, _s in STACJE_GRY.items():
    if (_m := _RE_PREF.match(_g)): _pref_st[_m.group(1)][_s] += 1
spoza_ukladu = collections.Counter()
def kod_gry(g):
    """Kod SUK posterunku obiektu gry i skąd („gra”, „prefiks”); (None, None) – nieznany albo posterunek spoza zobrazowania."""
    if not WIELE or not g or g == BEZ: return None, None
    for n in [x.strip() for x in g.split(";")][::-1]:      # „tor;obwód” – najpierw obwód
        for st, skad in ((STACJE_GRY.get(n), "gra"),
                         ((_pref_st[m_.group(1)].most_common(1)[0][0] if (m_ := _RE_PREF.match(n)) and _pref_st.get(m_.group(1)) else None), "prefiks")):
            if not st: continue
            k = KOD_NAZWY.get(_klucz(st))
            if k: return k, skad
            spoza_ukladu[st] += 1
            return None, None
    return None, None

# topologia gry (zrzut logiki z sąsiadami torów) – propozycje przypięć i podziałów między zwrotnicami z obiektem gry (topologia_gry.py)
TOPO = topologia_gry and topologia_gry.wczytaj(zob_plik, katalogi_szukania(),
                             sorted({v for mo in mapa.get("obrazy", {}).values() for g in ("elementy", "odcinki")
                                     for v in (mo.get(g) or {}).values() if v and v != BEZ}), NAZWY_GRY, raport)
x_off = 0
el_suk = {}                                       # id elementu obrazu → zwrotnica / sygnalizator SUK (blokada stacyjna)
x_obrazu = {}                                     # id obrazu → (przesunięcie x strony, posterunki strony)
kraw_inne = set()                                 # krawędzie obrazów dołączonych z mapą innego źródła (gra / edytor) niż główna
# wzorce: ta sama stacja na kilku obrazach – klucz elementu (typ, opis, sąsiednie zwrotnice) → ID gry z mapy innych obrazów
WZORCE = collections.defaultdict(set)
m0_wszystkie = {v for mo_ in mapa.get("obrazy", {}).values() for v in (mo_.get("elementy") or {}).values() if v}
if topologia_gry:
    for o_ in zob.get("obrazy", []):
        if not o_.get("wezly"): continue
        me_ = mapa.get("obrazy", {}).get(o_["id"], {}).get("elementy", {})
        for eid, k in topologia_gry.klucze_elementow(o_).items():
            if me_.get(eid) and me_[eid] != BEZ: WZORCE[k].add(me_[eid].casefold())
for oi, o in enumerate(zob.get("obrazy", [])):
    if not o.get("wezly"): continue
    m0 = mapa.get("obrazy", {}).get(o["id"], {})
    # obraz dołączony z innego zobrazowania (edytor, „Dołącz zobrazowanie…”): domyślny posterunek obrazu („posterunek” w mapie
    # obrazu – kod posterunku zobrazowania, z którego przyszedł) zamiast głównego, i źródło jego mapy (gra / edytor)
    POST_O = (m0.get("posterunek") or "").strip().upper()
    if POST_O not in KODY: POST_O = POST
    EDYTOR_O = m0["zrodlo"] == "edytor" if m0.get("zrodlo") else MAPA_Z_EDYTORA
    GLOWNY_O = (POST_O, "glowny" if POST_O == POST else "obraz")
    m = {"elementy": dict(m0.get("elementy", {})), "odcinki": dict(m0.get("odcinki", {}))}
    on = o.get("nazwa") or f"obraz {oi + 1}"
    # stan przypięć do edytora (zakładka Gra): skąd ID gry, kandydaci
    st_el, st_odc = {}, {}
    przypiecia_gry[o["id"]] = {"elementy": st_el, "odcinki": st_odc}
    # „-” – świadomie bez obiektu gry: bez podpowiedzi, bez wpisu w nieprzypisanych
    bez_el = {k for k, v in m["elementy"].items() if v == BEZ}; bez_odc = {k for k, v in m["odcinki"].items() if v == BEZ}
    for k in bez_el: del m["elementy"][k]
    for k in bez_odc: del m["odcinki"][k]
    ids_el = {e["id"] for e in o["elementy"]}; ids_odc = {s["id"] for s in o["odcinki"]}
    for eid, g in m["elementy"].items():
        if eid in ids_el: st_el[eid] = {"gra": g, "stan": "mapa"}
    for sid, g in m["odcinki"].items():
        if sid in ids_odc: st_odc[sid] = {"gra": g, "stan": "mapa"}
    for k in bez_el & ids_el: st_el[k] = {"gra": None, "stan": "bez"}
    for k in bez_odc & ids_odc: st_odc[k] = {"gra": None, "stan": "bez"}
    # elementy bez ID gry → z tej samej stacji na innym obrazie (klucz: typ, opis, sąsiednie zwrotnice), jeden obiekt gry
    if WZORCE:
        for eid, k in topologia_gry.klucze_elementow(o).items():
            if m["elementy"].get(eid) or eid in bez_el or len(WZORCE.get(k, ())) != 1: continue
            g = next(iter(WZORCE[k]))
            g = next((x for x in m0_wszystkie if x.casefold() == g), g)
            m["elementy"][eid] = g; st_el[eid] = {"gra": g, "stan": "numer"}
    # elementy bez ID gry → po numerze
    for e in o["elementy"]:
        if e["typ"] not in RODZ_EL or m["elementy"].get(e["id"]) or e["id"] in bez_el: continue
        nr = opis_el(e); kand = po_numerze.get((RODZ_EL[e["typ"]], nr), set())
        if len(kand) == 1:
            m["elementy"][e["id"]] = next(iter(kand)); przyp_numer.append(f"{on}: {e['typ']} {nr} → {m['elementy'][e['id']]}")
            st_el[e["id"]] = {"gra": m["elementy"][e["id"]], "stan": "numer"}
        else:
            nieprzypisane.append(f"{on}: {e['typ']} „{nr or '(bez numeru)'}” (id {e['id']})" +
                                 (f" – numer niejednoznaczny: {sorted(kand)}" if kand else " – brak obiektu gry o tym numerze"))
            st_el[e["id"]] = {"gra": None, "stan": "niejednoznaczny" if kand else "brak", "kandydaci": sorted(kand)}
    # strzałki blokady bez ID gry → blokada gry od semafora przy strzałce: <ID semafora w grze>bl (najbliższy sygnalizator
    # inny niż powtarzacz, potem powtarzacze); blokada musi być w zrzucie logiki i nie może mieć już innej strzałki
    for e in o["elementy"]:
        if e["typ"] != "strzalkaBlokady" or m["elementy"].get(e["id"]) or e["id"] in bez_el: continue
        kand_syg = sorted(sygnaly_od_strzalki(o, e) if e.get("na") else [], key=lambda x: (x[1]["typ"] == "powtarzacz", x[0]))
        g = None
        for _, x in kand_syg:
            gs = m["elementy"].get(x["id"])
            if gs and gs != BEZ and (k := _bl_male.get((gs + "bl").lower())) and k.lower() not in uzyte_bl: g = k; break
        if not g:
            # semafor jeszcze bez ID gry (zobrazowanie przed przypinaniem): po nazwie – jedyna blokada posterunku „…_<nazwa>bl”
            for _, x in kand_syg:
                gs = opis_el(x)
                kk = [k for k in BLOKADY_POST if gs and k.lower().endswith("_" + gs.lower() + "bl") and k.lower() not in uzyte_bl]
                if len(kk) == 1: g = kk[0]; break
        nr = opis_el(e)
        if g:
            m["elementy"][e["id"]] = g; uzyte_bl.add(g.lower())
            st_el[e["id"]] = {"gra": g, "stan": "semafor"}
            przyp_blokady.append(f"{on}: strzałka blokady {nr or e['id']} → {g} (sygnalizator {opis_el(x) or x['id']})")
        else:
            wolne = [k for k in BLOKADY_POST if k.lower() not in uzyte_bl]
            zajete = [k for _, x in kand_syg if (gs := m["elementy"].get(x["id"])) and gs != BEZ and (k := _bl_male.get((gs + "bl").lower()))]
            nieprzypisane.append(f"{on}: strzałka blokady „{nr or '(bez nazwy)'}” (id {e['id']}) – " +
                                 ((f"blokady od semaforów przy strzałce mają już inne strzałki: {', '.join(zajete)}" if zajete else
                                   "brak blokady gry od semafora przy strzałce (semafor bez ID gry i bez nazwy?)")
                                  + (f", wolne blokady posterunku: {', '.join(wolne)}" if wolne else "")
                                  if BLOKADY_GRY else "brak zrzutu logiki z blokadami – przypnij ręcznie"))
            st_el[e["id"]] = {"gra": None, "stan": "brak", "kandydaci": wolne}
    # odcinki bez obwodu → 1) leży na odcinku z gry (podział, przerysowanie w tym samym miejscu)
    Wp = {w["id"]: w["p"] for w in o["wezly"]}
    for s in o["odcinki"]:
        if m["odcinki"].get(s["id"]) or s["id"] in bez_odc: continue
        for sid, g in m0.get("geom", {}).items():
            if m["odcinki"].get(sid) and na_odcinku(Wp[s["a"]], g) and na_odcinku(Wp[s["b"]], g):
                m["odcinki"][s["id"]] = m["odcinki"][sid]; przyp_obwod += 1
                st_odc[s["id"]] = {"gra": m["odcinki"][sid], "stan": "polozenie"}; break
    # 1a) topologia gry: zwrotnice po numerze / sąsiedztwie w grze, odcinki między nimi – obwody drogi w grze (jeden – przypięcie,
    #     kilka – propozycja podziału do przyjęcia w edytorze; sam podział zmienia rysunek, więc tylko na życzenie człowieka)
    topo_odc = {}
    if TOPO:
        t_el, topo_odc, t_rap = topologia_gry.dopasuj(TOPO, o, m["elementy"], m["odcinki"], bez_el, bez_odc)
        raport.extend(f"{on}: {x}" for x in t_rap)
        nowe_el = set()
        for eid, (g, stan) in t_el.items():
            if not m["elementy"].get(eid):
                m["elementy"][eid] = g; st_el[eid] = {"gra": g, "stan": stan}; nowe_el.add(eid)
        if nowe_el: nieprzypisane[:] = [x for x in nieprzypisane if not any(f"(id {i})" in x for i in nowe_el)]
        for sid, p in topo_odc.items():
            if p["gra"] and not m["odcinki"].get(sid):
                m["odcinki"][sid] = p["gra"]; przyp_obwod += 1; st_odc[sid] = {"gra": p["gra"], "stan": "topologia"}
    # 2) obwód sąsiadów (ten sam po obu końcach), powtarzane dla łańcuchów nowych odcinków
    przy_w = collections.defaultdict(list)
    for s in o["odcinki"]: przy_w[s["a"]].append(s["id"]); przy_w[s["b"]].append(s["id"])
    zmiana = True
    while zmiana:
        zmiana = False
        for s in o["odcinki"]:
            if m["odcinki"].get(s["id"]) or s["id"] in bez_odc: continue
            obw_a = {m["odcinki"][x] for x in przy_w[s["a"]] if x != s["id"] and m["odcinki"].get(x)}
            obw_b = {m["odcinki"][x] for x in przy_w[s["b"]] if x != s["id"] and m["odcinki"].get(x)}
            wsp = obw_a & obw_b
            if len(wsp) == 1:
                m["odcinki"][s["id"]] = next(iter(wsp)); przyp_obwod += 1; zmiana = True
                st_odc[s["id"]] = {"gra": m["odcinki"][s["id"]], "stan": "sasiedzi"}
    for s in o["odcinki"]:
        if not m["odcinki"].get(s["id"]) and s["id"] not in bez_odc:
            nieprzypisane.append(f"{on}: odcinek toru {s['id']} {Wp[s['a']]}–{Wp[s['b']]} – bez obwodu gry (bez zajętości)")
            # kandydaci: obwody sąsiednich odcinków (po jednym końcu)
            kand = sorted({m["odcinki"][x] for w_ in (s["a"], s["b"]) for x in przy_w[w_] if x != s["id"] and m["odcinki"].get(x)})
            st_odc[s["id"]] = {"gra": None, "stan": "brak", "kandydaci": kand}
    # propozycje z topologii do edytora: podział odcinka (punkty, obwody części), inny obwód niż w mapie
    for sid, p in topo_odc.items():
        st = st_odc.setdefault(sid, {"gra": None, "stan": "brak"})
        if p["punkty"]:
            obw = [c[0] for c in p["czesci"]]
            st["podzial"] = {"punkty": p["punkty"], "obwody": obw}
            # przypięcie z mapy zgodne z podziałem (import .ebis: odcinek przypięty do toru gry tNNNN leżącego na obwodach z propozycji,
            # albo „tor;obwód” / tor z obwodem ze zrzutu) – edytor przyjmuje podział zamiast zgłaszać sprzeczność z ręcznym przypięciem
            g = m["odcinki"].get(sid)
            if g and g != BEZ and g not in obw:
                t_obw = set(TOPO.obw(g.split(";", 1)[0].strip()))
                if obwod_gry(g) in obw or (t_obw and t_obw <= set(obw)): st["podzial"]["zgodne"] = [g]
        elif st.get("gra") and obwod_gry(st["gra"]) != p["gra"] and st["gra"] != p["gra"]: st["topologia"] = p["gra"]
    # obiekty gry z mapy (pulpit gry), których nie ma już na rysunku – usunięte w edytorze
    uzyte_gry.update(m["elementy"].values()); uzyte_gry.update(m["odcinki"].values())
    for k, g in list(m0.get("elementy", {}).items()) + list(m0.get("odcinki", {}).items()):
        if g and g != BEZ and k not in ids_el and k not in ids_odc: nieumieszczone.add(g)
    # posterunek odcinków i elementów (kilka posterunków): ręcznie z mapy → z gry / prefiksu → sąsiedzi → element na odcinku → główny
    post_odc, post_el = {}, {}
    if WIELE:
        rp = m0.get("posterunekEl") or {}
        for s in o["odcinki"]:
            k = (rp.get("odcinki") or {}).get(s["id"], "").upper()
            post_odc[s["id"]] = (k, "reczny") if k in KODY else kod_gry(m["odcinki"].get(s["id"]))
        for e in o["elementy"]:
            if e["typ"] not in RODZ_EL and e["typ"] != "strzalkaBlokady": continue
            k = (rp.get("elementy") or {}).get(e["id"], "").upper()
            post_el[e["id"]] = (k, "reczny") if k in KODY else kod_gry(m["elementy"].get(e["id"]))
        zw_w = {e["na"]: post_el[e["id"]][0] for e in o["elementy"] if e["typ"] == "zwrotnica" and e.get("na") and post_el.get(e["id"], (None,))[0]}
        # fala od odcinków z posterunkiem z gry, wszystkie naraz (fronty dwóch posterunków spotykają się w połowie); sprzeczny – główny.
        # Ręczny wybór dotyczy tylko zaznaczonych – nie rozchodzi się po sąsiadach.
        while True:
            fala = {}
            for s in o["odcinki"]:
                if post_odc[s["id"]][0]: continue
                kand = {post_odc[x][0] for w_ in (s["a"], s["b"]) for x in przy_w[w_] if x != s["id"] and post_odc[x][0] and post_odc[x][1] != "reczny"}
                kand |= {zw_w[w_] for w_ in (s["a"], s["b"]) if w_ in zw_w}
                if len(kand) == 1: fala[s["id"]] = (next(iter(kand)), "sasiedzi")
            if not fala: break
            post_odc.update(fala)
        for s in o["odcinki"]:
            if not post_odc[s["id"]][0]: post_odc[s["id"]] = GLOWNY_O
        for e in o["elementy"]:
            if e["id"] in post_el and not post_el[e["id"]][0]:
                post_el[e["id"]] = (post_odc[e["na"]][0], "tor") if e.get("na") in post_odc else GLOWNY_O
        for sid, (k, z) in post_odc.items():
            if sid in st_odc: st_odc[sid].update(post=k, postZ=z)
        for eid, (k, z) in post_el.items():
            if eid in st_el: st_el[eid].update(post=k, postZ=z)
    def PO(sid): return post_odc[sid][0] if sid in post_odc else POST_O
    def PE(eid, sid=None): return post_el[eid][0] if eid in post_el else PO(sid) if sid else POST_O
    post_w = {}
    for e in o["elementy"]:
        if e["typ"] == "zwrotnica" and e.get("na"): post_w[e["na"]] = PE(e["id"])
    for s in o["odcinki"]: post_w.setdefault(s["a"], PO(s["id"])); post_w.setdefault(s["b"], PO(s["id"]))
    pref = f"{POST}:o{oi + 1}_"
    def P(p): return (round(p[0] * SKALA_X + x_off, 1), float(p[1]))
    W = {w["id"]: w for w in o["wezly"]}
    for w in o["wezly"]: wezly[pref + w["id"]] = {"x": P(w["p"])[0], "y": P(w["p"])[1], "kind": "", "ref": "", "post": post_w.get(w["id"], POST_O)}
    # rozciągnięcie ×SKALA_X psuje krótkie ukosy 45° (końcówki łączników „]”, narożniki): 8×8 → 12×8, końcówka wystaje
    # poza przerwę rozjazdu („∫” zamiast „]”). Węzeł po stronie poziomej przesuwa się tak, żeby ukos znów był 45° –
    # pion zostaje na swoim miejscu, rozjazd / początek narożnika przesuwa się wzdłuż toru o kilka j.
    przy_o = collections.defaultdict(list)
    for s in o["odcinki"]: przy_o[s["a"]].append(s); przy_o[s["b"]].append(s)
    def drugi_w(s, n): return s["b"] if s["a"] == n else s["a"]
    for s in o["odcinki"]:
        (ax, ay), (bx, by) = Wp[s["a"]], Wp[s["b"]]
        if not (ax != bx and abs(bx - ax) == abs(by - ay) <= 16): continue
        for u, v in ((s["a"], s["b"]), (s["b"], s["a"])):
            ux, uy = Wp[u]; vx, vy = Wp[v]
            pion_u = any(Wp[drugi_w(q, u)][0] == ux and Wp[drugi_w(q, u)][1] != uy for q in przy_o[u] if q is not s)
            poziom_v = all(Wp[drugi_w(q, v)][1] == vy for q in przy_o[v] if q is not s)
            if pion_u and poziom_v:
                wezly[pref + v]["x"] = round(wezly[pref + u]["x"] + (vx - ux), 1); break
    # elementy na odcinkach – podział odcinka w miejscach symboli (sygnalizator, wykolejnica = węzeł toru)
    na_odc = collections.defaultdict(list)
    for e in o["elementy"]:
        if e.get("na") and e["typ"] in ("semafor", "tarcza", "powtarzacz", "pk", "wykolejnica", "przerwa"): na_odc[e["na"]].append(e)
    el_wezel = {}
    for s in o["odcinki"]:
        obw0 = m["odcinki"].get(s["id"]); obw = obwod_gry(obw0)
        if obw != (obw0 or "").split(";", 1)[0].strip(): na_obwod += 1
        sec = sec_id(obw, PO(s["id"])) if obw else f"{PO(s['id'])}:_{s['id']}"
        if obw: mapa_suk.setdefault(obw, sec)
        a, b = pref + s["a"], pref + s["b"]
        pa, pb = (wezly[a]["x"], wezly[a]["y"]), (wezly[b]["x"], wezly[b]["y"])
        punkty = [(0.0, a)]
        for e in sorted(na_odc.get(s["id"], []), key=lambda e: e.get("t", 0)):
            t = min(max(e.get("t", 0), 0.0), 1.0)
            if t <= 0.001: el_wezel[e["id"]] = (a, s, e); continue
            if t >= 0.999: el_wezel[e["id"]] = (b, s, e); continue
            nidw = f"{pref}e{e['id']}"
            wezly[nidw] = {"x": round(pa[0] + (pb[0] - pa[0]) * t, 1), "y": round(pa[1] + (pb[1] - pa[1]) * t, 1), "kind": "", "ref": "", "post": PE(e["id"], s["id"])}
            punkty.append((t, nidw)); el_wezel[e["id"]] = (nidw, s, e)
        punkty.append((1.0, b))
        for (t0, u), (t1, v) in zip(punkty, punkty[1:]):
            if u == v: continue
            pu, pv = (wezly[u]["x"], wezly[u]["y"]), (wezly[v]["x"], wezly[v]["y"])
            dl = ((pv[0] - pu[0]) ** 2 + (pv[1] - pu[1]) ** 2) ** 0.5
            krawedzie.append({"a": u, "b": v, "pts": [list(pu), list(pv)], "sec": sec, "len": round(max(5.0, dl / 2), 1), "track": "", "line": "",
                              "id": f"e{len(krawedzie)}", "_seg": s["id"], "_kier": (pv[0] - pu[0], pv[1] - pu[1])})
            if s.get("styl") == "bezKontroli": krawedzie[-1]["noDetect"] = True     # tor bez kontroli niezajętości narysowany w edytorze
            if EDYTOR_O != MAPA_Z_EDYTORA: kraw_inne.add(krawedzie[-1]["id"])
    # zwrotnice
    for e in o["elementy"]:
        if e["typ"] != "zwrotnica" or not e.get("na"): continue
        lab = next((d["tekst"] for d in e.get("opisy", []) if d.get("tekst")), e["id"])
        kp = PE(e["id"]); num = unikalna(f"{kp}:{lab}", "zwr"); nw = pref + e["na"]
        wezly[nw]["kind"] = "switch"; wezly[nw]["ref"] = lab
        switches[num] = {"num": num, "node": nw, "label": lab, "post": kp}; el_suk[e["id"]] = num
        if (dd := next((d.get("d") for d in e.get("opisy", []) if d.get("tekst")), None)): switches[num]["lbl"] = dd   # opis z edytora
        if e.get("styl") == "plusBok": switches[num]["zas"] = "-"
        if m["elementy"].get(e["id"]): przypnij(m["elementy"][e["id"]], num)
    # sygnalizatory, wykolejnice
    for eid, (nw, s, e) in el_wezel.items():
        lab = next((d["tekst"] for d in e.get("opisy", []) if d.get("tekst")), "")
        # przerwa izolacyjna z edytora: pulpit rysuje przerwę w torze tylko tam (lista „gaps”), jak edytor; inne granice obwodów – ciągle
        if e["typ"] == "przerwa": przerwy.add(nw); continue
        if e["typ"] == "wykolejnica":
            kp = PE(eid, s["id"]); nm = unikalna(f"{kp}:{lab or eid}", "wyk"); wezly[nw]["kind"] = "derail"; wezly[nw]["ref"] = lab
            derailers[nm] = {"name": nm, "node": nw, "label": lab, "post": kp}
        else:
            kp = PE(eid, s["id"]); nm = unikalna(f"{kp}:{lab or eid}", "syg")
            typ = TYP_SUK.get((e["typ"], e.get("styl")), TYP_SUK.get((e["typ"], None), "tm"))
            # kierunek na rysunku: kier +1 – od A do B odcinka obrazu
            ax, ay = W[s["a"]]["p"]; bx, by = W[s["b"]]["p"]
            w_prawo = ((bx - ax) >= 0) == (e.get("kier", 1) > 0)
            signals[nm] = {"name": nm, "node": nw, "_w_prawo": w_prawo, "type": typ, "label": lab, "post": kp}; el_suk[eid] = nm
            if (dd := next((d.get("d") for d in e.get("opisy", []) if d.get("tekst")), None)): signals[nm]["lbl"] = dd
            if e.get("styl") == "pociagowy": signals[nm]["shunt"] = False
            if e.get("styl") == "wjazdowyBezKonca": bez_konca.append(nm)      # bez trójkąta końca przebiegu wyjazdowego (jak w edytorze)
        if m["elementy"].get(eid): przypnij(m["elementy"][eid], nm)
    for e in o["elementy"]:
        if e["typ"] == "strzalkaBlokady" and e.get("na"):
            strzalki_bl.append((pref, e["na"], m["elementy"].get(e["id"]) or "", opis_el(e)))
            # miejsce strzałki i jej opisu jak w edytorze (pulpit: BlockEnd.MarkX/MarkY, przesunięcie nazwy szlaku)
            so = next((s for s in o["odcinki"] if s["id"] == e["na"]), None)
            if so and m["elementy"].get(e["id"]):
                (ax, ay), (bx, by) = P(W[so["a"]]["p"]), P(W[so["b"]]["p"]); tt = e.get("t", 0.5)
                dd = next((d.get("d") for d in e.get("opisy", []) if d.get("tekst")), None)
                miejsce_bl[m["elementy"][e["id"]].lower()] = (round(ax + (bx - ax) * tt, 1), round(ay + (by - ay) * tt, 1), dd)
    # kozły, perony, napisy, przejazdy, numery torów
    for e in o["elementy"]:
        t = e["typ"]; tekst = next((d["tekst"] for d in e.get("opisy", []) if d.get("tekst")), "")
        if t == "koziol" and e.get("na") and pref + e["na"] in wezly: bumpers[pref + e["na"]] = {}
        elif t == "peron" and e.get("p"):
            r = e.get("rozm") or [64, 24]
            platforms.append({"name": tekst, "x": P(e["p"])[0], "y": e["p"][1], "w": round(r[0] * SKALA_X, 1), "h": r[1],
                              **({"edges": e["styl"]} if e.get("styl") in ("dol", "obie") else {})})     # odmiana krawędzi peronu (PulpitStyl.Peron)
        elif t == "napis" and e.get("p") and tekst:
            dd = next((d.get("d") for d in e.get("opisy", []) if d.get("tekst")), None) or [0, 0]   # przesunięcie opisu z edytora
            lb = {"x": P(e["p"])[0] + dd[0], "y": e["p"][1] + dd[1], "text": tekst,
                  "anchor": "nastawnia" if e.get("styl") == "nastawnia" else "middle" if tekst.startswith("„") else "start"}
            if e.get("wys"): lb["size"] = e["wys"]          # wysokość liter / skala ikony nastawni z edytora (domyślnie 10)
            labels.append(lb)
        elif t == "linia" and e.get("p") and e.get("pkt"):
            pts = [list(P([e["p"][0] + q[0], e["p"][1] + q[1]])) for q in e["pkt"] if len(q) == 2]
            if len(pts) >= 2: linie.append({"pts": pts, **({} if e.get("styl") == "ciagla" else {"dashed": True})})
        elif t == "chlebek" and e.get("p"):
            x, y = P(e["p"]); kr = -1 if e.get("kier", 1) < 0 else 1
            ch = {"x": x, "y": y, "dir": kr}
            if tekst:
                dd = next((d.get("d") for d in e.get("opisy", []) if d.get("tekst")), None) or [0, -12 if kr < 0 else 12]
                ch.update({"text": tekst, "tx": round(x + dd[0], 1), "ty": round(y + dd[1], 1)})
            chlebki.append(ch)
        elif t == "powtorzenieStanu":
            g = m["elementy"].get(e["id"])
            if not g or g == "-": continue
            # na torze: punkt odcinka (t), zwrot jak sygnalizatora (kier +1 – od A do B); poza torem – punkt i kier
            so = next((s for s in o["odcinki"] if s["id"] == e.get("na")), None) if e.get("na") else None
            if so:
                (ax, ay), (bx, by) = P(W[so["a"]]["p"]), P(W[so["b"]]["p"]); tt = e.get("t", 0.5)
                x, y = round(ax + (bx - ax) * tt, 1), round(ay + (by - ay) * tt, 1)
                dx = bx - ax if bx != ax else by - ay
                zw = 1 if (dx >= 0) == (e.get("kier", 1) > 0) else -1
            elif e.get("p"):
                x, y = P(e["p"]); zw = -1 if e.get("kier", 1) < 0 else 1
            else: continue
            dd = next((d.get("d") for d in e.get("opisy", [])), None) or [0, 18]
            obj = "gra:" + g; przypnij(g, obj); uzyte_gry.add(g)
            powtorzenia.append({"kind": "signal", "obj": obj, "x": x, "y": y, "dir": zw, "label": tekst, "lx": round(x + dd[0], 1), "ly": round(y + dd[1], 1)})
        elif t == "polePip" and e.get("p"):
            r = e.get("rozm") or [88, 68]
            okna_pip.append({"x": P(e["p"])[0], "y": float(e["p"][1]), "w": round(r[0] * SKALA_X, 1), "h": float(r[1])})
        elif t == "opisOdcinka" and WYGLAD and tekst:   # tylko style z opisami stale na obrazie (MOR-1); EbiScreen bez zmian
            # opis odcinka z edytora („it3071”, „JTS1”) – napis w miejscu z rysunku, widoczność jak „opisy odcinków” obrazu;
            # punkt: własny „p” albo punkt odcinka rysunku („na”, „t”) – tak zapisuje EZ opisy z nazw gry
            so = next((s for s in o["odcinki"] if s["id"] == e.get("na")), None) if e.get("na") else None
            if so and so["a"] in W and so["b"] in W:
                (ax, ay), (bx, by) = W[so["a"]]["p"], W[so["b"]]["p"]; tt = e.get("t", 0.5)
                px, py = ax + (bx - ax) * tt, ay + (by - ay) * tt
            elif e.get("p"): px, py = e["p"]
            else: continue
            dd = next((d.get("d") for d in e.get("opisy", []) if d.get("tekst")), None) or [0, 0]
            opisy_odc.append({"text": tekst, "x": round(P([px, py])[0] + dd[0], 1), "y": round(py + dd[1], 1)})
            tryb_opisow = o.get("opisyOdcinkow") or tryb_opisow
        elif t == "wskaznikStacji" and e.get("p"):
            # wskaźnik stacji (MOR-1): nazwa z kreską życia, A / V, StZal, licznik, wzorzec barw – bez obiektu gry
            wskazniki.append({"kind": e.get("styl") or "nazwa", "x": P(e["p"])[0], "y": float(e["p"][1]), "post": PE(e["id"])})
        elif t == "przejazd" and e.get("p"):
            r = e.get("rozm") or [0, 64]
            crossings.append({"name": tekst, "kind": "Y", "x": P(e["p"])[0], "y0": e["p"][1] - 16, "y1": e["p"][1] - 16 + r[1]})
        elif t == "numerToru" and e.get("na") and tekst:
            # miejsce numeru jak w edytorze: punkt odcinka (t) + przesunięcie opisu
            so = next((s for s in o["odcinki"] if s["id"] == e["na"]), None)
            if so:
                (ax, ay), (bx, by) = P(W[so["a"]]["p"]), P(W[so["b"]]["p"]); tt = e.get("t", 0.5)
                dd = next((d.get("d") for d in e.get("opisy", []) if d.get("tekst")), None) or [0, 0]
                track_labels.append({"text": tekst, "x": round(ax + (bx - ax) * tt + dd[0], 1), "y": round(ay + (by - ay) * tt + dd[1], 1)})
            for k in krawedzie:
                if k["_seg"] == e["na"]:
                    k["track"] = tekst; sekcje[k["sec"]] = {"tor": True}
                    for k2 in krawedzie:
                        if k2["sec"] == k["sec"]: k2["track"] = tekst
                    break
    # odstępy SBL z przypiętymi polami: tor pod rzędem pól (od końca toru do wnętrza) wycięty, kreski pól z izolacjami
    for e in o["elementy"]:
        if e["typ"] != "odstepySbl": continue
        if WYGLAD == "mor1": napisy_pol_sbl(o, e, Wp, przy_o)
        pl = [x or "" for x in (m0.get("pola") or {}).get(e["id"], [])]
        if not any(g and g != BEZ for g in pl): continue
        pola, (ux, uy) = pola_sbl(e, Wp, przy_o)
        if len(przy_o.get(e.get("na"), [])) != 1:
            raport.append(f"{on}: odstępy SBL {e['id']} w środku toru (szlak wewnętrzny) – pola pominięte, przypnij tor szlaku"); continue
        nw0 = pref + e["na"]; n_rz = sum(1 for q in pola if not q[4])
        E = (wezly[nw0]["x"], wezly[nw0]["y"]); I = P((Wp[e["na"]][0] + ux * n_rz * dl_pola_sbl(e), Wp[e["na"]][1] + uy * n_rz * dl_pola_sbl(e)))
        dx, dy = I[0] - E[0], I[1] - E[1]; L = (dx * dx + dy * dy) ** 0.5 or 1
        def wzdluz(n): return ((wezly[n]["x"] - E[0]) * dx + (wezly[n]["y"] - E[1]) * dy) / L
        adj = collections.defaultdict(list)
        for i, k in enumerate(krawedzie):
            if not k.get("_usun") and k["a"].startswith(pref): adj[k["a"]].append(i); adj[k["b"]].append(i)
        cur, koniec, usuniete = nw0, None, []
        while koniec is None:
            kr = [i for i in adj[cur] if not krawedzie[i].get("_usun")]
            if len(kr) != 1: koniec = cur; break
            k = krawedzie[kr[0]]; nxt = k["b"] if k["a"] == cur else k["a"]
            if wzdluz(nxt) <= L + 0.5:
                k["_usun"] = True; usuniete.append(k); cur = nxt
                if wzdluz(nxt) >= L - 0.5: koniec = nxt
                continue
            # krawędź przez granicę rzędu – skrócona do niej (nowy węzeł)
            nid = f"{pref}sbl{e['id']}"
            wezly[nid] = {"x": round(I[0], 1), "y": round(I[1], 1), "kind": "", "ref": "", "post": wezly[nxt].get("post")}
            wyciete_w.add(cur)
            if k["a"] == cur: k["a"] = nid; k["pts"][0] = [wezly[nid]["x"], wezly[nid]["y"]]
            else: k["b"] = nid; k["pts"][-1] = [wezly[nid]["x"], wezly[nid]["y"]]
            q0, q1 = k["pts"][0], k["pts"][-1]
            k["len"] = round(max(5.0, ((q1[0] - q0[0]) ** 2 + (q1[1] - q0[1]) ** 2) ** 0.5 / 2), 1)
            koniec = nid
        wyc = {k["a"] for k in usuniete} | {k["b"] for k in usuniete}
        wyciete_w |= wyc - {koniec}
        for nm_, sg in signals.items():
            if sg["node"] in wyc and sg["node"] != koniec: raport.append(f"{on}: sygnalizator {nm_} pod polami odstępów SBL – przesuń go poza rząd pól")
        segi = collections.Counter(k["_seg"] for k in usuniete)
        for sid in segi:
            if sum(1 for k in krawedzie if k["_seg"] == sid and not k.get("_usun")) == 0 and not m["odcinki"].get(sid):
                st_odc[sid] = {"gra": None, "stan": "pola"}
        secs = []
        for i, (ax, ay, bx, by, kol) in enumerate(pola):
            g = pl[i] if i < len(pl) else ""
            if not g or g == BEZ: secs.append(None); continue
            obw = obwod_gry(g); sec = sec_id(obw, PE(e["id"])); mapa_suk.setdefault(obw, sec); uzyte_gry.add(g)
            a_, b_ = f"{pref}sbl{e['id']}_{i}a", f"{pref}sbl{e['id']}_{i}b"
            for nid, q in ((a_, P((ax, ay))), (b_, P((bx, by)))): wezly[nid] = {"x": q[0], "y": q[1], "kind": "", "ref": "", "post": PE(e["id"])}
            pa_, pb_ = [wezly[a_]["x"], wezly[a_]["y"]], [wezly[b_]["x"], wezly[b_]["y"]]
            krawedzie.append({"a": a_, "b": b_, "pts": [pa_, pb_], "sec": sec, "len": round(max(5.0, ((pb_[0] - pa_[0]) ** 2 + (pb_[1] - pa_[1]) ** 2) ** 0.5 / 2), 1),
                              "track": "", "line": "", "id": f"e{len(krawedzie)}", "_seg": None, "_pole": True, "_kier": (pb_[0] - pa_[0], pb_[1] - pa_[1])})
            secs.append(sec)
        pola_sbl_szlak.append({"el": e["id"], "obraz": on, "koniec": koniec, "secs": secs})
        raport.append(f"{on}: odstępy SBL {e['id']} – {sum(1 for x in secs if x)} z {len(pola)} pól z izolacją gry, tor pod rzędem pól wycięty")
    szer = max([w["p"][0] for w in o["wezly"]] + [o.get("szer", 1920)]) * SKALA_X
    posty_strony = [k for k, _ in POSTY if k == POST_O or k in {PO(s["id"]) for s in o["odcinki"]} | {PE(x) for x in post_el}]
    # wycinki obrazu (jak w EbiScreen, edytor zobrazowania – zakładka Obraz): kilka zakładek pulpitu z jednego rysunku,
    # ta sama geometria i te same obiekty, każda zakładka – inny zakres w poziomie; tory na granicy są na obu
    wycinki = [w for w in (o.get("wycinki") or []) if w.get("x1", 0) > w.get("x0", 0)]
    # napis nazwy stacji ustawiony w edytorze zobrazowania (środek [j.]); brak – pulpit rysuje go na środku u góry strony
    ns = o.get("napisStacji") if isinstance(o.get("napisStacji"), list) and len(o["napisStacji"]) == 2 else None
    if not wycinki:
        strona = {"id": f"{POST}{oi + 1}", "name": o.get("nazwa") or NAZWA, "x0": round(x_off - 40), "x1": round(x_off + szer + 40), "posts": posty_strony}
        if ns: strona["title"] = [round(x_off + ns[0] * SKALA_X, 1), ns[1]]
        pages.append(strona)
    for wi, w in enumerate(sorted(wycinki, key=lambda w: w["x0"])):
        x0w = x_off + max(0, w["x0"]) * SKALA_X - (40 if w["x0"] <= 0 else 0)
        x1w = x_off + min(o.get("szer", 1920), w["x1"]) * SKALA_X + (40 if w["x1"] >= o.get("szer", 1920) else 0)
        strona = {"id": f"{POST}{oi + 1}.{wi + 1}", "name": w.get("nazwa") or f"{o.get('nazwa') or NAZWA} {wi + 1}",
                  "x0": round(x0w), "x1": round(x1w), "posts": posty_strony}
        if ns:   # wycinek bez napisu w swoim zakresie – napis na jego środku, ta sama wysokość
            strona["title"] = [round(x_off + ns[0] * SKALA_X, 1) if w["x0"] < ns[0] < w["x1"] else round((x0w + x1w) / 2, 1), ns[1]]
        pages.append(strona)
    x_obrazu[o["id"]] = x_off
    x_off += szer + ODSTEP

# ------------------------------------------------ stan przypięć do edytora zobrazowania (zakładka Gra)
if WIELE:
    lp = collections.Counter(v.get("post") for o in przypiecia_gry.values() for d_ in o.values() for v in d_.values() if v.get("post"))
    raport.append("posterunki elementów i odcinków: " + ", ".join(f"{k} {lp[k]}" for k, _ in POSTY))
    for st, n in spoza_ukladu.most_common():
        raport.append(f"uwaga: {n} obiektów gry z posterunku „{st}” spoza zobrazowania – dostały posterunek sąsiadów albo główny "
                      f"(dodaj ten posterunek w edytorze, zakładka Gra)")
nieumieszczone -= uzyte_gry
plik_p = zob_plik[:-len(".zob.json")] + ".przypiecia_gry.json" if zob_plik.endswith(".zob.json") else zob_plik + ".przypiecia_gry.json"
licz = collections.Counter(v["stan"] for o in przypiecia_gry.values() for d_ in o.values() for v in d_.values())
json.dump({"opis": "Stan przypięć elementów i odcinków zobrazowania do obiektów SimRail (zob_do_suk.py). Stan: mapa – z mapy, "
                   "numer – po numerze z opisu, polozenie – leży na odcinku z gry, topologia – droga w grze między zwrotnicami (podzial – "
                   "propozycja podziału odcinka: punkty i obwody części, topologia – inny obwód niż w mapie), sasiedzi – obwód sąsiadów, bez – świadomie bez "
                   "obiektu gry, brak / niejednoznaczny – do przypięcia. Plik tylko do odczytu – przypięcia zapisuje się w mapie.",
           "utworzono": datetime.datetime.now().isoformat(timespec="seconds"), "kod": POST, "posterunek": NAZWA,
           **({"posterunki": [{"kod": k, "nazwa": n} for k, n in POSTY]} if WIELE else {}),
           "liczby": dict(sorted(licz.items())), "obrazy": przypiecia_gry, "nieumieszczone": sorted(nieumieszczone)},
          open(plik_p, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
if TYLKO_PRZYP:
    print(f"{NAZWA}: przypięcia {dict(sorted(licz.items()))}, nieumieszczone z gry {len(nieumieszczone)} → {plik_p}")
    sys.exit(0)

# ------------------------------------------------ orientacja torów A→B (jak w pulpit_do_suk.py: strony węzła, naprawa iglic)
if wyciete_w or any(k.get("_usun") for k in krawedzie):
    _nowe = {}
    krawedzie[:] = [k for k in krawedzie if not k.get("_usun")]
    for i, k in enumerate(krawedzie): _nowe[k["id"]] = f"e{i}"; k["id"] = f"e{i}"
    kraw_inne = {_nowe[x] for x in kraw_inne if x in _nowe}
    _uzyte_w = {k["a"] for k in krawedzie} | {k["b"] for k in krawedzie}
    _zajete = {x["node"] for x in list(signals.values()) + list(derailers.values())} | set(bumpers)
    for n in wyciete_w - _uzyte_w - _zajete: wezly.pop(n, None)
przy = collections.defaultdict(list)
for i, e in enumerate(krawedzie): przy[e["a"]].append(i); przy[e["b"]].append(i)
def stycz(i, n):
    e = krawedzie[i]; pts = e["pts"] if e["a"] == n else e["pts"][::-1]
    for q in pts[1:]:
        dx, dy = q[0] - pts[0][0], q[1] - pts[0][1]; l = (dx * dx + dy * dy) ** 0.5
        if l > 1e-6: return (dx / l, dy / l)
    return (1.0, 0.0)
_strony = {}
def strony(n):
    if n in _strony: return _strony[n]
    l = przy[n]; t = {i: stycz(i, n) for i in l}; c = {}
    dot = lambda a, b: t[a][0] * t[b][0] + t[a][1] * t[b][1]
    if len(l) == 2: c[l[0]] = 1; c[l[1]] = 1 if dot(l[0], l[1]) > 0.1 else -1
    elif len(l) == 3:
        i, j, k = max(((0, 1, 2), (0, 2, 1), (1, 2, 0)), key=lambda q: dot(l[q[0]], l[q[1]]))
        c[l[i]] = 1; c[l[j]] = 1; c[l[k]] = -1
    else:
        for i in l: c[i] = 1
    _strony[n] = c; return c
def cur(i, n): return 1 if krawedzie[i]["a"] == n else -1
ciecia = set()   # węzły, przez które orientacja się nie przenosi (szew toru zawracającego na rysunku)
def orientuj(nadp=None):
    nadp = nadp or {}; o = {}; spr = set(); skl = []
    for i0 in range(len(krawedzie)):
        if i0 in o: continue
        s_ = [i0]; o[i0] = 1; kol = collections.deque([i0])
        while kol:
            e = kol.popleft()
            for n in (krawedzie[e]["a"], krawedzie[e]["b"]):
                if n in ciecia: continue
                sd = nadp.get(n) or strony(n); de = o[e] * cur(e, n)
                for f in przy[n]:
                    if f == e: continue
                    of = (de if sd[f] == sd[e] else -de) * cur(f, n)
                    if f not in o: o[f] = of; kol.append(f); s_.append(f)
                    elif o[f] != of: spr.add(n)
        skl.append(s_)
    return o, spr, skl
# Iglica zwrotnicy z rysunku: para torów na wprost (przeciwne kierunki) i odgałęzienie; gdy odgałęzienie schodzi pionowo,
# idziemy wzdłuż niego, aż skręci w bok – iglica jest po przeciwnej stronie. Nogi dostają lekkie odchylenie (4 px), żeby SUK
# odczytał z geometrii to samo (iglica = tor odosobniony).
def bok_galezi(n, i):
    e = krawedzie[i]; x0 = wezly[n]["x"]; m = e["b"] if e["a"] == n else e["a"]; poprz = i
    for _ in range(40):
        if abs(wezly[m]["x"] - x0) > 0.5: return 1 if wezly[m]["x"] > x0 else -1
        dalej = [j for j in przy[m] if j != poprz]
        if len(dalej) != 1: return 0
        poprz = dalej[0]; e = krawedzie[poprz]; m = e["b"] if e["a"] == m else e["a"]
    return 0
ustalone = 0; z_rysunku = set()          # węzły zwrotnic z iglicą odczytaną z rysunku – naprawa orientacji ich nie rusza
for sw in switches.values():
    n = sw["node"]; l = przy[n]
    if len(l) != 3: continue
    t = {i: stycz(i, n) for i in l}
    pary = [(i, j) for i in l for j in l if i < j and t[i][0] * t[j][0] + t[i][1] * t[j][1] < -0.9]
    if len(pary) != 1: continue
    i, j = pary[0]; galaz = next(k for k in l if k not in (i, j))
    bok = bok_galezi(n, galaz)
    if bok == 0: continue
    tip = i if t[i][0] * bok < 0 else j
    for k_, kk in enumerate(k for k in l if k != tip):
        e = krawedzie[kk]; pts = e["pts"] if e["a"] == n else e["pts"][::-1]
        if abs(pts[1][0] - pts[0][0]) < 0.01:   # tylko odcinek pionowy (bez kierunku w bok) dostaje odchylenie
            # odchylenie niewidoczne na pulpicie (1 j. w bok na 2 j. – liczy się kierunek, nie wielkość)
            pts.insert(1, [round(pts[0][0] + bok * 1, 1), round(pts[0][1] + (2 if pts[1][1] > pts[0][1] else -2), 1)])
            if e["a"] != n: e["pts"] = pts[::-1]
    _strony.pop(n, None); ustalone += 1; z_rysunku.add(n)
raport.append(f"iglice ustalone z rysunku: {ustalone}")
o_, spr, skl = orientuj()
# Naprawa iglic tylko dla zwrotnic, których iglicy nie odczytano z rysunku. Sprzeczność bywa też prawdziwa – tor złożony
# na pulpicie w „[” (Koluszki: 4s → G4, 3s → P1): zawraca na rysunku, a przestawienie iglicy dowolnej zwrotnicy
# (dawniej 153 i 154) tylko przenosi ją w złe miejsce i psuje rysunek. Taka sprzeczność zostaje na torze (SUK ją znosi).
wezly_zwr = {s["node"] for s in switches.values()} - z_rysunku
nadp = {}; popr = []
while spr:
    best = None
    for n in sorted(wezly_zwr):
        if n in nadp or len(przy[n]) != 3: continue
        for tip in przy[n]:
            alt = {i: (-1 if i == tip else 1) for i in przy[n]}
            if alt == strony(n) or {i: -v for i, v in alt.items()} == strony(n): continue
            _, s2, _ = orientuj({**nadp, n: alt})
            if len(s2) < len(spr) and (best is None or len(s2) < best[0]): best = (len(s2), n, alt)
    if not best: break
    nadp[best[1]] = best[2]; o_, spr, skl = orientuj(nadp); popr.append(wezly[best[1]]["ref"])
for n, alt in nadp.items():
    tip = [i for i, v in alt.items() if v < 0][0]; tx = stycz(tip, n)[0]; sgn = -1 if tx > 0 else 1
    for k, i in enumerate(i for i in przy[n] if i != tip):
        e = krawedzie[i]; pts = e["pts"] if e["a"] == n else e["pts"][::-1]
        pts.insert(1, [round(pts[0][0] + sgn * 1, 1), round(pts[0][1] + (0.5 if k else -0.5), 1)])   # niewidoczne na pulpicie
        if e["a"] != n: e["pts"] = pts[::-1]
    _strony.pop(n, None)
if nadp: o_, spr, skl = orientuj()
# Sprzeczność, która została, wypada tam, gdzie zeszły się fronty przeszukiwania – np. w węźle semafora (Koluszki: ISpG4
# na 4s – SUK liczył mu kierunek z krawędzi i rysował odwrotnie). Szew przenosimy na pusty węzeł tego samego toru, najlepiej
# narożnik „[” (tam tor naprawdę zawraca na rysunku): bez semafora, wykolejnicy, kozła i granicy obwodów.
zajete_w = {v["node"] for d_ in (signals, derailers, bumpers) for v in d_.values() if isinstance(v, dict) and v.get("node")}
zajete_w |= {n for n, w in wezly.items() if w.get("kind")} | przerwy
def szew_dla(n0):
    widziane, kol, najl = {n0}, collections.deque([n0]), None
    while kol:
        n = kol.popleft()
        if len(przy[n]) != 2: continue
        i, j = przy[n]
        if krawedzie[i]["sec"] == krawedzie[j]["sec"] and n not in zajete_w:
            ti, tj = stycz(i, n), stycz(j, n)
            if ti[0] * tj[0] + ti[1] * tj[1] > -0.9: return n          # narożnik
            if najl is None: najl = n
        for k in (i, j):
            m = krawedzie[k]["b"] if krawedzie[k]["a"] == n else krawedzie[k]["a"]
            if m not in widziane and len(widziane) < 400: widziane.add(m); kol.append(m)
    return najl
# SUK przy wczytaniu orientuje tory sam (TrackOrientation) i szew wybiera po swojemu – dlatego tor rozcinamy: narożnik
# dostaje drugi węzeł w tym samym punkcie (rysunek bez zmian), pętla kierunków się otwiera, sprzeczności nie ma nigdzie.
rozciete = []
for n in sorted(spr):
    c = szew_dla(n)
    if not c or c in ciecia: continue
    ciecia.add(c); c2 = c + "_r"; wezly[c2] = dict(wezly[c]); j = przy[c][1]
    if krawedzie[j]["a"] == c: krawedzie[j]["a"] = c2
    else: krawedzie[j]["b"] = c2
    przy[c].remove(j); przy[c2].append(j); _strony.pop(c, None); rozciete.append(krawedzie[j]["sec"])
if ciecia:
    ciecia.clear(); o_, spr2, skl = orientuj()
    raport.append(f"tor zawracający na rysunku rozcięty w narożniku: {sorted(set(rozciete))}, zostało sprzecznych węzłów {len(spr2)}")
    spr = spr2
for s_ in skl:
    if sum(o_[k] * (wezly[krawedzie[k]["b"]]["x"] - wezly[krawedzie[k]["a"]]["x"]) for k in s_) < 0:
        for k in s_: o_[k] = -o_[k]
for i, e in enumerate(krawedzie):
    if o_[i] < 0: e["a"], e["b"] = e["b"], e["a"]; e["pts"] = e["pts"][::-1]
raport.append(f"orientacja: węzłów sprzecznych {len(spr)}" + (f", poprawione iglice {popr}" if popr else "")
              + (f" (tor zawraca na rysunku: {sorted({krawedzie[i]['sec'] for n in spr for i in przy[n]})})" if spr else ""))
raport.append(f"odcinki przepięte z toru fizycznego na obwód gry: {na_obwod}")
# sygnalizator: tor przed nim (ahead) – w stronę wskazaną na rysunku
for s in signals.values():
    n = s["node"]; kier = 1 if s.pop("_w_prawo") else -1
    kand = sorted(przy[n], key=lambda i: -stycz(i, n)[0] * kier)
    if kand: ah = kand[0]; s["ahead"] = krawedzie[ah]["id"]; s["dir"] = 1 if krawedzie[ah]["a"] == n else -1
    else: s["dir"] = kier

# ------------------------------------------------ rodzaj blokady liniowej z pulpitu gry
# EBI300LineBlock.lineBlockType: SHL – SBL (samoczynna, semafory odstępowe), Eac – SBL jednoodstępowa z licznikami osi,
# Eap – PBL (półsamoczynna: blok początkowy / końcowy). Nazwa blokady w grze = ID semafora wjazdowego + „bl” (1803_KO_Abl).
# Źródło: mapa („blokady” – pulpit_do_zob.py), a w starszej mapie – najnowszy zrzut pulpitu gry (pulpit_<posterunek>_*.json
# zapisuje mod SimRailMost) w katalogu zobrazowania lub wyżej; odczytane typy dopisuje się do mapy.
# typ blokady w grze (enum LineBlockType – flagi; z bitem „Samoczynna” = SBL): SHL, Eac, Ea, E, CBL2010 – SBL; Eap, CTz – PBL;
# C – PBL typu C (trzyokienkowa, Ie-104 § 8 pkt 19); TEL – bez blokady.
# W mapie („blokady”) może też stać typ SUK wybrany ręcznie w edytorze (zakładka Gra): sbl, sbl1, pol, pol1, c, c1, tel – bierze się go wprost.
TYPY_BLOKAD = {"shl": "sbl", "eac": "sbl", "ea": "sbl", "e": "sbl", "cbl2010": "sbl", "eap": "pol", "c": "c", "ctz": "pol", "tel": "tel",
               "sbl": "sbl", "sbl1": "sbl1", "pol": "pol", "pol1": "pol1", "c1": "c1",
               # jednokierunkowe „…wj” – pociągi jadą DO tej stacji (blok końcowy tutaj, Łazy 4ŁC/6ŁC – blokada typu C); bez – OD tej stacji
               "sbl1wj": "sbl1", "pol1wj": "pol1", "c1wj": "c1"}
def blokady_gry():
    if mapa.get("blokady"): return {k.lower(): v for k, v in mapa["blokady"].items()}
    for z in zrzuty_pulpitu():
        try: el = json.load(open(z, encoding="utf-8")).get("elementy", [])
        except (OSError, ValueError): continue
        t = {e["pola"]["railNetworkName"]: e["pola"]["lineBlockType"] for e in el
             if e.get("klasa") == "EBI300LineBlock" and e["pola"].get("railNetworkName") and e["pola"].get("lineBlockType")}
        if not t: continue
        raport.append(f"rodzaje blokad liniowych z zrzutu {os.path.basename(z)}: {len(t)}")
        if os.path.exists(mp):
            mapa["blokady"] = dict(sorted(t.items()))
            json.dump(mapa, open(mp, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
        return {k.lower(): v for k, v in t.items()}
    raport.append("rodzaje blokad liniowych: brak w mapie i brak zrzutu pulpitu gry – wszystkie szlaki jako SBL")
    return {}
typ_bl = blokady_gry()
gra_syg = {}
for g, sk in mapa_suk.items(): gra_syg.setdefault(sk, g)       # SUK → ID gry

# ------------------------------------------------ szlaki: semafor wjazdowy → koniec toru (bez zwrotnic)
blocks, boundaries, farends, blk_pkt = {}, {}, {}, {}
# szlak bez semafora z blokadą w grze (Łazy 224ŁA – blokada t13544kbl): od strzałki blokady w stronę stacji do pierwszego
# sygnalizatora na torze (bez zwrotnic po drodze) – ten sygnalizator zaczyna szlak jak wjazdowy
syg_wezla = {s["node"]: nm for nm, s in signals.items()}
z_strzalek = {}                                   # sygnalizator SUK → blokada gry ze strzałki
nazwa_bl = {bl.lower(): opis for _, _, bl, opis in strzalki_bl if bl and opis}   # blokada gry → nazwa z pulpitu (224ŁA)
for pref_, seg, bl_gry, _ in strzalki_bl:
    ks = [i for i, e in enumerate(krawedzie) if e.get("_seg") == seg and e["a"].startswith(pref_)]
    if not ks: continue
    kand_s = []                                   # (sygnalizator, krawędź od strony strzałki, odległość w krawędziach)
    for start in (krawedzie[ks[0]]["a"], krawedzie[ks[0]]["b"]):
        n, i, odw = start, ks[0], {ks[0]}
        while wezly[n]["kind"] != "switch":
            # tarcza ostrzegawcza / powtarzacz przy strzałce (Łazy Łc: WY przy S2, ToS7 przy S7) – idź dalej do semafora
            if n in syg_wezla:
                kand_s.append((syg_wezla[n], i, len(odw)))
                if signals[syg_wezla[n]]["type"] not in ("to", "sp"): break
            dalej = [j for j in przy[n] if j != i and j not in odw]
            if len(dalej) != 1: break
            i = dalej[0]; odw.add(i); e = krawedzie[i]; n = e["b"] if e["a"] == n else e["a"]
    # jedna strzałka – jeden szlak: najbliższy sygnalizator inny niż To / powtarzacz (semafor wjazdowy, PK blokady bez
    # semafora – 224ŁA), bez niego – najbliższy w ogóle
    if kand_s:
        m, i, _ = min(kand_s, key=lambda x: (signals[x[0]]["type"] in ("to", "sp"), x[2]))
        z_strzalek.setdefault(m, (bl_gry, i))
def powtorka(nm):
    """Ten sam obiekt gry drugi raz na rysunku (inny obraz) – „~n” bez własnego ID gry. Inny obiekt o tej samej nazwie
    w posterunku (Gałkówek: A Andrzejowa = GA:A, A Gałkówka = GA:A~2) ma własne ID gry i nie jest powtórką."""
    return "~" in nm and nm not in gra_syg
syg_przy = collections.defaultdict(list)          # węzeł → sygnalizatory (szlak wewnętrzny: semafor wjazdowy drugiej stacji)
for nm, s in signals.items():
    if not powtorka(nm): syg_przy[s["node"]].append(nm)
def lbt_syg(nm):
    return typ_bl.get((gra_syg.get(nm) or "").lower() + "bl") or typ_bl.get(z_strzalek.get(nm, ("",))[0].lower())
def nazwa_szl_syg(nm):
    return nazwa_bl.get((gra_syg.get(nm) or "").lower() + "bl") or nazwa_bl.get(z_strzalek.get(nm, ("",))[0].lower())
def miejsce_syg(nm):
    return miejsce_bl.get((gra_syg.get(nm) or "").lower() + "bl") or miejsce_bl.get(z_strzalek.get(nm, ("",))[0].lower())
def unikalny_szlak(bid):
    if bid not in blocks: return bid
    k = 2
    while f"{bid}~{k}" in blocks: k += 1
    return f"{bid}~{k}"
wewnetrzne = set()                                # pary semaforów wjazdowych szlaków wewnętrznych już zrobionych
for nm, s in signals.items():
    # semafor wjazdowy albo inny sygnalizator z blokadą liniową w grze (Łazy: P3/P7 typu Stop, Q123/Q125 semafory z manewrową)
    # „~n” – dotąd zawsze pomijane; teraz tylko powtórki, a z innych obiektów o tej samej nazwie – semafory wjazdowe
    if powtorka(nm) or "~" in nm and s["type"] != "wjazdowy" or s["type"] != "wjazdowy" and (gra_syg.get(nm) or "").lower() + "bl" not in typ_bl and nm not in z_strzalek: continue
    n0 = s["node"]; poza = [i for i in przy[n0] if krawedzie[i]["id"] != s.get("ahead")]
    if nm in z_strzalek and (s["type"] == "pk" or len(poza) != 1): poza = [z_strzalek[nm][1]]        # PK blokady bez semafora (224ŁA): w stronę strzałki
    if len(poza) != 1: continue
    lan = []; n = n0; i = poza[0]; ok = True; odw = set(); drugi = None
    while True:
        if i in odw: ok = False; break
        odw.add(i); e = krawedzie[i]; lan.append(i); n = e["b"] if e["a"] == n else e["a"]
        # szlak wewnętrzny (obie stacje na jednym obrazie, np. Andrzejów – Gałkówek): tor dochodzi do semafora wjazdowego
        # drugiej stacji zwróconego w stronę szlaku (jego tor „przed nim” prowadzi w głąb stacji, nie na tę krawędź)
        # Z blokadą w grze tego posterunku przy obu końcach (semafor wjazdowy sąsiada spoza posterunku – szlak zwykły)
        drugi = next((m for m in syg_przy.get(n, ()) if m != nm and s["type"] == "wjazdowy" and signals[m]["type"] == "wjazdowy"
                      and signals[m].get("ahead") != e["id"] and (not typ_bl or lbt_syg(nm) and lbt_syg(m))), None)
        if drugi: break
        if wezly[n]["kind"] == "switch": ok = False; break
        dalej = [j for j in przy[n] if j != i]
        if not dalej:
            # przerwa na rysunku tuż za semaforem (Rogów 2P/A: kikut pod strzałką, dalej 946 osobno) – tor szlaku
            # ciągnie się dalej w tej samej linii: mostek do najbliższego wolnego końca w kierunku od semafora
            kx = 1 if wezly[n]["x"] >= wezly[n0]["x"] else -1
            kand = [(abs(w["x"] - wezly[n]["x"]), m) for m, w in wezly.items()
                    if m != n and len(przy.get(m, ())) == 1 and abs(w["y"] - wezly[n]["y"]) <= 1
                    and 0 < (w["x"] - wezly[n]["x"]) * kx <= 120 and not krawedzie[przy[m][0]].get("szlak") and not krawedzie[przy[m][0]].get("_pole") and przy[m][0] not in odw]
            if not kand: break
            m = min(kand)[1]; dalsza = krawedzie[przy[m][0]]
            for j in lan:          # kikut bez obwodu gry przed przerwą należy do pierwszego odstępu za nią
                if bez_obwodu(krawedzie[j]["sec"]): krawedzie[j]["sec"] = dalsza["sec"]
            pn, pm = [wezly[n]["x"], wezly[n]["y"]], [wezly[m]["x"], wezly[m]["y"]]
            krawedzie.append({"a": n, "b": m, "pts": [pn, pm], "sec": dalsza["sec"], "len": round(max(5.0, abs(pm[0] - pn[0]) / 2), 1),
                              "track": "", "line": "", "id": f"e{len(krawedzie)}", "_seg": dalsza.get("_seg"), "_kier": (pm[0] - pn[0], 0.0)})
            j = len(krawedzie) - 1; przy[n].append(j); przy[m].append(j)
            raport.append(f"szlak sz{s['label']}: mostek przez przerwę na rysunku {pn} → {pm} ({dalsza['sec']})")
            dalej = [j]
        if len(dalej) > 1: ok = False; break
        i = dalej[0]
    if not ok: continue
    secs = []
    for i in lan:
        if not secs or secs[-1] != krawedzie[i]["sec"]: secs.append(krawedzie[i]["sec"])
    w_lewo = wezly[n]["x"] < wezly[n0]["x"]
    if drugi:
        if frozenset((nm, drugi)) in wewnetrzne: continue
        wewnetrzne.add(frozenset((nm, drugi)))
        # koniec 0 – stacja na zachodzie (tor szlaku od niej na wschód), koniec 1 – na wschodzie; odstępy z zachodu na wschód
        konce = [(nm, n0, lan[0]), (drugi, n, lan[-1])]
        if w_lewo: konce.reverse(); secs = secs[::-1]
        ends = []
        for sn, wz, kr in konce:
            en = {"boundary": wz, "outward": 1 if krawedzie[kr]["a"] == wz else -1, "entrySig": sn, "post": signals[sn]["post"]}
            if (ns := nazwa_szl_syg(sn)): en["label"] = ns
            if (mb := miejsce_syg(sn)):
                en["markX"], en["markY"] = mb[0], mb[1]
                if mb[2]: en["lbl"] = mb[2]
            ends.append(en)
        # nazwa szlaku z oznaczeń obu końców na pulpicie gry (1G – 1A), bez nich – z semaforów
        ozn = [e_.get("label") or signals[e_["entrySig"]]["label"] or e_["entrySig"].split(":")[-1] for e_ in ends]
        bid = unikalny_szlak(f"sz{ozn[0]}-{ozn[1]}")
        lbts = [lbt_syg(e_["entrySig"]) for e_ in ends]
        lbt = next((t for t in lbts if t), None)
        typ = TYPY_BLOKAD.get((lbt or "").lower(), "sbl")
        if typ_bl and not all(lbts): raport.append(f"szlak {bid}: brak blokady w grze przy " + ", ".join(gra_syg.get(e_["entrySig"]) or e_["entrySig"] for e_, t in zip(ends, lbts) if not t))
        if len({(t or "").lower() for t in lbts if t}) > 1: raport.append(f"szlak {bid}: różne rodzaje blokady na końcach {lbts} – przyjęto {typ}")
        po = [signals[e_["entrySig"]]["post"] for e_ in ends]
        nazwy_p = [dict(POSTY).get(p) or p for p in po]
        blocks[bid] = {"id": bid, "type": typ, "nbr": nazwy_p[1] if po[0] == POST else nazwy_p[0], "internal": True, "ends": ends, "far": None,
                       "secsWE": secs, "defDir": ends[0]["outward"], "tor": "1", "line": "", "label": bid}
        for e_ in ends: boundaries[e_["boundary"]] = {"szlak": bid}
        for i in lan: krawedzie[i]["szlak"] = True
        s["szlak"] = bid; signals[drugi]["szlak"] = bid
        blk_pkt[bid] = [p for i in lan for p in krawedzie[i]["pts"]]
        raport.append(f"szlak wewnętrzny {bid}: {ends[0]['entrySig']} ({gra_syg.get(ends[0]['entrySig'])}) – {ends[1]['entrySig']} "
                      f"({gra_syg.get(ends[1]['entrySig'])}), {typ}, odstępy {secs}")
        continue
    # PK blokady bez nazwy (224): szlak nazwany jak blokada w grze – „sz224ŁA”
    bid = f"sz{s['label'] or (nazwa_bl.get((gra_syg.get(nm) or '').lower()) or nm).split(':')[-1]}"
    if WIELE and bid in blocks: bid = f"{bid}~{s['post']}"        # ta sama nazwa szlaku na dwóch posterunkach
    bid = unikalny_szlak(bid)
    lbt = typ_bl.get((gra_syg.get(nm) or "").lower() + "bl") or typ_bl.get(z_strzalek.get(nm, ("",))[0].lower())
    typ = TYPY_BLOKAD.get((lbt or "").lower(), "sbl")
    if typ_bl and not lbt: raport.append(f"szlak {bid}: brak blokady {gra_syg.get(nm)}bl w grze – SBL")
    elif lbt and lbt.lower() not in TYPY_BLOKAD: raport.append(f"szlak {bid}: nieznany rodzaj blokady {lbt} – SBL")
    nazwa_szl = nazwa_bl.get((gra_syg.get(nm) or "").lower() + "bl") or nazwa_bl.get(z_strzalek.get(nm, ("",))[0].lower())
    blocks[bid] = {"id": bid, "type": typ, "nbr": "sąsiad", "internal": False,
                   "ends": [{"boundary": n0, "outward": 1 if krawedzie[lan[0]]["a"] == n0 else -1, "entrySig": nm, "post": s["post"],
                             **({"label": nazwa_szl} if nazwa_szl else {})}],
                   "far": n, "secsWE": secs[::-1] if w_lewo else secs, "defDir": (-1 if w_lewo else 1) * (-1 if (lbt or "").lower().endswith("wj") else 1),
                   "tor": "1", "line": "", "label": bid}
    boundaries[n0] = {"szlak": bid}; farends[n] = {"szlak": bid, "nbr": "sąsiad"}
    for i in lan: krawedzie[i]["szlak"] = True
    s["szlak"] = bid
    # strzałka i nazwa szlaku tam, gdzie postawiono je w edytorze (blokada gry: semafor + „bl” albo ze strzałki bez semafora)
    mb = miejsce_bl.get((gra_syg.get(nm) or "").lower() + "bl") or miejsce_bl.get(z_strzalek.get(nm, ("",))[0].lower())
    if mb:
        en0 = blocks[bid]["ends"][0]; en0["markX"], en0["markY"] = mb[0], mb[1]
        if mb[2]: en0["lbl"] = mb[2]
    blk_pkt[bid] = [p for i in lan for p in krawedzie[i]["pts"]]

# kierunek zasadniczy szlaku dwutorowego (jak pulpit_do_suk.py): dwa szlaki po tej samej stronie stacji, wzajemnie najbliższe
# w pionie (do 120 j.) – ruch prawostronny: górny tor w lewo (-1), dolny w prawo (+1). Wcześniej każdy szlak miał kierunek
# zasadniczy WYJAZD, więc wyjazd na tor przyjazdowy nie był „pod prąd” i SZ nie przechodził w NSZ (Będzin K8 → szS, 2026-12-15).
# Szlak jednokierunkowy wjazdowy („wj”) i pojedynczy tor – bez zmian.
def _strona_y(b):
    bn = b["ends"][0]["boundary"]
    return wezly[b["far"]]["x"] < wezly[bn]["x"], wezly[bn]["y"]
_zewn = {bid: _strona_y(b) for bid, b in blocks.items() if not b.get("internal") and b.get("far") in wezly
         and b["defDir"] == (-1 if _strona_y(b)[0] else 1)}
def _najblizszy(bid):
    wl, y = _zewn[bid]
    kand = [(abs(y2 - y), b2) for b2, (wl2, y2) in _zewn.items() if b2 != bid and wl2 == wl and abs(y2 - y) > 1]
    return min(kand)[1] if kand and min(kand)[0] <= 120 else None
for bid in _zewn:
    para = _najblizszy(bid)
    if para and _najblizszy(para) == bid:
        nowy = -1 if _zewn[bid][1] < _zewn[para][1] else 1
        if blocks[bid]["defDir"] != nowy:
            blocks[bid]["defDir"] = nowy
            raport.append(f"szlak {bid}: kierunek zasadniczy PRZYJAZD (para z {para}, ruch prawostronny)")

# dalsze odstępy szlaku: pulpit EBI w grze rysuje je jako osobne kreski w kolumnie przy końcu szlaku (Koluszki: x 12–60, nad A i pod B),
# niepołączone z torem. Kreska (tor bez sąsiadów) należy do szlaku o najbliższym końcu (far) – jej obwód dochodzi do odstępów szlaku
# (zajętość szlaku, okno numeru pociągu PIP); najbliższa końcowi toru = pierwszy odstęp za nim
kreski = collections.defaultdict(list)
for e in krawedzie:
    if len(przy[e["a"]]) != 1 or len(przy[e["b"]]) != 1 or e.get("szlak") or e.get("_pole"): continue
    sx, sy = (e["pts"][0][0] + e["pts"][-1][0]) / 2, (e["pts"][0][1] + e["pts"][-1][1]) / 2
    odl = [((wezly[b["far"]]["x"] - sx) ** 2 + (wezly[b["far"]]["y"] - sy) ** 2, bid) for bid, b in blocks.items() if b["far"]]
    if odl and min(odl)[0] <= 200 ** 2: kreski[min(odl)[1]].append((min(odl)[0], e["sec"]))
for bid, kk in kreski.items():
    dalej = [s for _, s in sorted(kk) if s not in blocks[bid]["secsWE"]]
    b = blocks[bid]; w_lewo_b = wezly[b["far"]]["x"] < wezly[b["ends"][0]["boundary"]]["x"]    # geometria, nie defDir (jednokier. „wj”)
    b["secsWE"] = (dalej[::-1] + b["secsWE"]) if w_lewo_b else (b["secsWE"] + dalej)
    raport.append(f"szlak {bid}: dalsze odstępy z kresek pulpitu gry {dalej}")
# pola odstępów SBL z edytora: szlak z końcem w miejscu wycięcia (albo najbliższym, do 200 j.), izolacje pól po kolei od stacji
for ps in pola_sbl_szlak:
    kn = ps["koniec"]
    bid = next((b_ for b_, b in blocks.items() if b.get("far") == kn), None)
    if not bid and kn in wezly:
        odl = [((wezly[b["far"]]["x"] - wezly[kn]["x"]) ** 2 + (wezly[b["far"]]["y"] - wezly[kn]["y"]) ** 2, b_) for b_, b in blocks.items() if b.get("far")]
        if odl and min(odl)[0] <= 200 ** 2: bid = min(odl)[1]
    if not bid: raport.append(f"{ps['obraz']}: odstępy SBL {ps['el']} – nie ma szlaku przy końcu toru (strzałka blokady / semafor wjazdowy?), pola tylko narysowane"); continue
    b = blocks[bid]; w_lewo_b = wezly[b["far"]]["x"] < wezly[b["ends"][0]["boundary"]]["x"]
    dalej = [s_ for s_ in dict.fromkeys(x for x in ps["secs"] if x) if s_ not in b["secsWE"]]
    b["secsWE"] = (dalej[::-1] + b["secsWE"]) if w_lewo_b else (b["secsWE"] + dalej)
    raport.append(f"szlak {bid}: odstępy z pól SBL edytora {dalej}")

# granice odstępów SBL na szlaku: przerwa w torze tam, gdzie zmienia się obwód (jak w EBI gry), także bez przerw z edytora.
# Na stacji przerwy nadal tylko z edytora (uwaga właściciela 2026-11-21: odstępy szlaku do Rokicin i Gałkówka zlewały się w jeden).
przerwy_szlak = set()
for n, l in przy.items():
    sz = [krawedzie[i] for i in l if krawedzie[i].get("szlak")]
    if len(l) == 2 and len(sz) >= 1 and len({krawedzie[i]["sec"] for i in l}) == 2 and not wezly[n].get("kind"): przerwy_szlak.add(n)
przerwy |= przerwy_szlak
raport.append(f"granice odstępów na szlakach (przerwy automatyczne): {len(przerwy_szlak)}")

# okna numeru pociągu (PIP): szlak najbliższy środkowi okna na rysunku (jak przypinanie w edytorze – do szlaku obok)
train_fields = []
for ok in okna_pip:
    cx, cy = ok["x"] + ok["w"] / 2, ok["y"] + ok["h"] / 2
    odl = [(min((p[0] - cx) ** 2 + (p[1] - cy) ** 2 for p in pk), bid) for bid, pk in blk_pkt.items() if pk]
    if not odl: nieprzypisane.append(f"okno numeru pociągu ({ok['x']:.0f}, {ok['y']:.0f}) – brak szlaku na pulpicie"); continue
    train_fields.append({"block": min(odl)[1], **ok})
raport.append(f"przerwy z edytora: {len(przerwy - przerwy_szlak)}, okna numeru pociągu: {len(train_fields)} z {len(okna_pip)}")

# ------------------------------------------------ katalog przebiegów gry obok wyniku
# Przebiegi, których SUK sam nie wyliczy (tor złożony na rysunku w „[” jest rozcięty w narożniku: R1 → S3, U1 → P1 przez tor 3s),
# pulpit zdalny dopisuje z katalogu gry (przebiegi_gry.json – mod SimRailMost, polecenie RouteCatalog). Ostatni katalog z katalogu
# zobrazowania lub do 3 poziomów wyżej kopiujemy jako <wynik>.przebiegi_gry.json – pulpit ma te przebiegi od razu, także gdy gra jest w menu.
def katalog_gry():
    for k in katalogi_szukania():
        p = os.path.join(k, "przebiegi_gry.json")
        if os.path.exists(p): return p
    return None
kg = katalog_gry(); plik_kg = re.sub(r"\.json$", "", wyj) + ".przebiegi_gry.json"
if kg and (not os.path.exists(plik_kg) or os.path.getmtime(kg) > os.path.getmtime(plik_kg)):
    shutil.copyfile(kg, plik_kg)
    raport.append(f"katalog przebiegów gry skopiowany: {kg} → {plik_kg}")
elif not kg: raport.append("katalog przebiegów gry (przebiegi_gry.json): brak – pulpit zdalny pobierze go z gry")

# ------------------------------------------------ blokada stacyjna (Ie-104 § 8 pkt 20) z edytora zobrazowania
# Bloki projektuje człowiek w edytorze (zakładka „Blokada stacyjna”): przy zobrazowaniu bez posterunków w UT nastawnie to posterunki
# gry (kod SUK), semafory i zwrotnice – elementy obrazów (id elementu → sygnalizator / zwrotnica SUK). Format jak „blokadaStacyjna”
# z DoSymulatora: klucz „KOD:oznaczenie”, ramki w tej samej sekcji (x – jak węzły strony).
def blokada_stacyjna():
    bloki = zob.get("blokiStacyjne") or []
    if not bloki: return None
    klucze, sek, ramki = {}, {}, []
    for b in bloki:
        baza = f"{b.get('dysp') or 'BS'}:{b.get('label') or 'blok'}"; k = baza; i = 2
        while k in klucze.values(): k = f"{baza}_{i}"; i += 1
        klucze[b["id"]] = k
    for b in bloki:
        nazwa = b.get("label") or "(bez oznaczenia)"; dysp, wyk = b.get("dysp"), b.get("wyk")
        if dysp not in KODY or wyk not in KODY:
            raport.append(f"blok stacyjny {nazwa}: nastawnia {dysp} / {wyk} spoza posterunków zobrazowania {sorted(KODY)} – pominięty"); continue
        def suk(ids, co):
            w = []
            for x in ids or []:
                if x in el_suk: w.append(el_suk[x])
                else: raport.append(f"blok stacyjny {nazwa}: {co} (element {x}) nie trafił na pulpit")
            return w
        zwr = []
        for z in b.get("zwrotnice") or []:
            if len(z) > 1 and z[-1] in "+-" and z[:-1] in el_suk: zwr.append(el_suk[z[:-1]] + z[-1])
            else: raport.append(f"blok stacyjny {nazwa}: zwrotnica (element {z}) nie trafiła na pulpit")
        syg = suk(b.get("sygnaly"), "semafor")
        if not syg: raport.append(f"blok stacyjny {nazwa}: brak semaforów – blok niczego nie uzależnia")
        uzal = dysp if b.get("rodzaj") == "zgoda" else wyk
        for x in syg:
            if signals[x]["post"] != uzal: raport.append(f"blok stacyjny {nazwa}: semafor {x} należy do {signals[x]['post']}, blok uzależnia przebiegi {uzal}")
        sek[klucze[b["id"]]] = {"rodzaj": b.get("rodzaj") or "nakaz", "label": b.get("label") or "", "dysp": dysp, "wyk": wyk, "sygnaly": syg,
                                "konce": suk(b.get("konce"), "koniec przebiegu"), "zwrotnice": zwr,
                                "wymagaZgody": [klucze[z] for z in b.get("wymagaZgody") or [] if z in klucze],
                                "przeciwne": [klucze[z] for z in b.get("przeciwne") or [] if z in klucze],
                                "zwrot": "reczny" if b.get("zwrot") == "reczny" else "samoczynny"}
    for o in zob.get("obrazy", []):
        if o["id"] not in x_obrazu: continue
        for r in o.get("ramkiBs") or []:
            w = [[klucze[x] for x in row if klucze.get(x) in sek] for row in r.get("wiersze") or []]
            w = [row for row in w if row]
            if not w: continue
            p = r.get("p") or [0, 0]
            rj = {"x": round(p[0] * SKALA_X + x_obrazu[o["id"]], 1), "y": float(p[1]), "kier": -1 if (r.get("kier") or 1) < 0 else 1, "bloki": w}
            if r.get("h"): rj["h"] = r["h"]
            if r.get("post") in KODY: rj["post"] = r["post"]
            ramki.append(rj)
    raport.append(f"blokada stacyjna: bloków {len(sek)} z {len(bloki)}, ramek {len(ramki)}")
    return {"bloki": sek, "ramki": ramki} if sek else None
bs_sekcja = blokada_stacyjna()

# zwrotnice sprzężone z edytora zobrazowania (projekt: „sprzezenia”, klucz „nr:numer” – zobrazowanie bez UT): „sprz” – druga zwrotnica
# pary, „sprzOdwr” – położenia przeciwne. Pulpit wysyła wtedy polecenie zwrotnicy do gry dla obu. Para w obrębie posterunku; ta sama
# zwrotnica na kilku obrazach („~2”) – para z tą samą powtórką.
def sprzezenia():
    po_nr = collections.defaultdict(list)
    for num, s in switches.items(): po_nr[(s["post"], s["label"])].append(num)
    ile = 0
    for sp in zob.get("sprzezenia") or []:
        a, b = (str(sp.get(k) or "") for k in ("a", "b"))
        if not (a.startswith("nr:") and b.startswith("nr:")): raport.append(f"sprzężenie {a} i {b}: zwrotnica z UT, nie z numeru – pominięte"); continue
        a, b = a[3:], b[3:]
        pary = [(pa, pb) for (pa, la), na in po_nr.items() if la == a for (pb, lb), nb in po_nr.items() if lb == b and pb == pa]
        if not pary: raport.append(f"sprzężenie {a} i {b}: brak obu zwrotnic na jednym posterunku – pominięte"); continue
        for pa, pb in pary:
            for x, y in zip(po_nr[(pa, a)], po_nr[(pb, b)]):
                if switches[x].get("sprz") or switches[y].get("sprz"): raport.append(f"sprzężenie {x} i {y}: zwrotnica już sprzężona – pominięte"); continue
                switches[x]["sprz"] = y; switches[y]["sprz"] = x; ile += 1
                if sp.get("odwrotne"): switches[x]["sprzOdwr"] = switches[y]["sprzOdwr"] = True
    if ile: raport.append(f"zwrotnice sprzężone: par {ile}")
sprzezenia()

for e in krawedzie: e.pop("_seg", None); e.pop("_kier", None)
maxx = max(w["x"] for w in wezly.values()) + 40; maxy = max(w["y"] for w in wezly.values()) + 60
wynik = {"name": f"{' + '.join(n for _, n in POSTY)} (zobrazowanie z SimRail – pulpit zdalny)", "code": POST, "orient": "ab", "sections": sekcje,
         "width": round(maxx), "height": round(maxy), "pages": pages, "posts": {k: n for k, n in POSTY},
         "source": f"zob_do_suk.py z {os.path.basename(zob_plik)} – rysunek z edytora zobrazowania, topologia i zależności w grze",
         "nodes": wezly, "edges": krawedzie, "switches": switches, "signals": signals, "derailers": derailers,
         "blocks": blocks, "boundaries": boundaries, "farEnds": farends, "trackEnds": {}, "platforms": platforms, "labels": labels,
         "crossings": crossings, "dashed": [], "ports": {}, "routeRules": [], "bumpers": bumpers,
         # jak na obrazie z edytora: przerwy w torze tylko w tych węzłach (i pod sygnalizatorami), okna PIP, wjazdowe bez trójkąta końca
         "gaps": sorted(przerwy & set(wezly)), "trainFields": train_fields, "noEndMark": bez_konca, "trackLabels": track_labels}
if powtorzenia: wynik["repeaters"] = powtorzenia
if linie: wynik["lines"] = linie
if chlebki: wynik["domes"] = chlebki
if wskazniki: wynik["indicators"] = wskazniki
if opisy_odc: wynik["secLabels"] = opisy_odc; wynik["secLabelsMode"] = tryb_opisow
if WYGLAD: wynik["wyglad"] = WYGLAD                  # styl rysowania pulpitu (PulpitStyl.Dla) – układ bez sekcji „display”
if bs_sekcja: wynik["blokadaStacyjna"] = bs_sekcja
# tor bez obwodu w grze – linia przerywana tylko przy mapie z pulpitu gry (MAPA_Z_EDYTORA, wyżej); obraz dołączony – jego źródło
for e in krawedzie:
    z_edytora = MAPA_Z_EDYTORA != (e["id"] in kraw_inne)
    if bez_obwodu(e["sec"]) and not z_edytora: e["noDetect"] = True
json.dump(wynik, open(wyj, "w", encoding="utf-8"), ensure_ascii=False, indent=1)
plik_m = re.sub(r"\.json$", "", wyj) + ".simrail.json"
# posterunki gry przypisane do układu (okno „SimRail” w SUK): zachować z poprzedniej mapy, inaczej – posterunek ze zrzutu pulpitu
posterunki = [NAZWA] if mapa.get("posterunek") else []
if WIELE: posterunki = list(dict.fromkeys(POSTERUNKI_REJ + [n for _, n in POSTY if n]))   # wszystkie posterunki zobrazowania
elif POSTERUNKI_REJ: posterunki = POSTERUNKI_REJ      # rejestr posterunków ma pierwszeństwo
elif os.path.exists(plik_m):
    try: posterunki = json.load(open(plik_m, encoding="utf-8")).get("posterunki") or posterunki
    except (OSError, ValueError): pass
# pulpit gry, na który pulpit SUK jest nakładką (edytor, zakładka Gra): „komputer” (EBI) albo „domino”
PULPIT_GRY = "domino" if str(mapa.get("pulpitGry") or "").lower() == "domino" else "komputer"
json.dump({"opis": f"Mapa ID gry → SUK z zobrazowania {os.path.basename(zob_plik)}.", "posterunki": posterunki, "pulpit": PULPIT_GRY,
           "mapa": dict(sorted(mapa_suk.items())), **({"dodatkowe": dict(sorted(mapa_dod.items()))} if mapa_dod else {})},
          open(plik_m, "w", encoding="utf-8"), ensure_ascii=False, indent=2)
print(f"{NAZWA} (nakładka na pulpit {'Domino' if PULPIT_GRY == 'domino' else 'komputerowy'}): obrazów {len(pages)}, węzłów {len(wezly)}, torów {len(krawedzie)}, zwrotnic {len(switches)}, sygnalizatorów {len(signals)}, "
      f"szlaków {len(blocks)}, mapa {len(mapa_suk)} ID gry (+{sum(map(len, mapa_dod.values()))} dalszych wystąpień) → {plik_m}")
raport.append(f"przypisane po numerze: {len(przyp_numer)}, obwód z położenia/sąsiadów: {przyp_obwod}, nieprzypisane: {len(nieprzypisane)}")
for r in przyp_numer: raport.append("  po numerze: " + r)
raport.append(f"strzałki blokady przypięte od semafora: {len(przyp_blokady)}")
for r in przyp_blokady: raport.append("  " + r)
plik_n = re.sub(r"\.json$", "", wyj) + ".nieprzypisane.txt"
open(plik_n, "w", encoding="utf-8").write(
    "Elementy zobrazowania bez obiektu gry (nie będą sterowane/pokazywane z SimRail):\n" + "".join(f"{x}\n" for x in nieprzypisane))
for r in raport: print(" -", r)
if nieprzypisane: print(f" - lista nieprzypisanych: {plik_n}")
