#!/usr/bin/env python3
# SUK – symulator LCS
# © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
# Zakaz edycji bez zgody autora.

"""Pomocnik pracy nad SUK: co przebudować, build, testy, zrzuty, szukanie w dokumentach, wpis do ROZWOJ.md.

Użycie: python .claude/skills/suk/scripts/suk.py <polecenie> [...]   (--help przy każdym poleceniu)
Nic nie zamyka i nic nie commituje. Układ stacji zawsze idzie do testu i zrzutu jako kopia.
"""
import argparse, datetime, fnmatch, json, os, re, shutil, subprocess, sys, tempfile, unicodedata
import xml.etree.ElementTree as ET
from pathlib import Path

for s in (sys.stdout, sys.stderr):
    s.reconfigure(encoding="utf-8", errors="replace")

REPO = Path(__file__).resolve().parents[4]
APP = REPO / "app"
UKLAD_TESTOWY = APP / "LcsWidzew" / "Testy" / "station_test.json"

# skrót -> projekt. Test: "selftest" (pulpit), "test" (--test wynik.txt zrzut.png, ostatnia linia „błędów: 0”) albo None
PROGRAMY = {
    "pulpit": ("LcsWidzew", "selftest"),
    "ut": ("Lcs.EdytorUT", "test"),
    "ez": ("Lcs.EdytorZobrazowania2", "test"),
    "jzh": ("Lcs.PulpitJzh", "test"),
    "ejzh": ("Lcs.EdytorJzh", "test"),
    "manipulator": ("Lcs.Manipulator", "test"),
    "przechylka": ("Lcs.Przechylka", "test"),
    "tabor": ("Lcs.EdytorTaboru", "test"),
    "powtarzacz": ("Lcs.Powtarzacz", None),
    "lacznosc": ("Lcs.Lacznosc", None),
    "komputerownia": ("Lcs.Komputerownia", None),
    "host": ("Lcs.WorldHost", None),
}


def blad(tekst, kod=2):
    print("BŁĄD: " + tekst)
    sys.exit(kod)


def uruchom(cmd, **kw):
    return subprocess.run([str(c) for c in cmd], capture_output=True, text=True, encoding="utf-8", errors="replace", **kw)


# ---------- projekty i zależności ----------

def projekty():
    """nazwa -> {refs, linki (wzorce ścieżek względem app), exe, tfm}"""
    wynik = {}
    for p in sorted(APP.glob("*/*.csproj")):
        x = ET.parse(p).getroot()
        pole = lambda n, d=None: next((e.text.strip() for e in x.iter(n) if e.text), d)
        refs, linki = set(), []
        for e in x.iter():
            inc = (e.get("Include") or "").replace("\\", "/")
            if e.tag == "ProjectReference":
                refs.add(Path(inc).stem)
            elif e.tag in ("Compile", "None", "Content", "Resource", "EmbeddedResource") and inc.startswith("../"):
                linki.append(os.path.normpath(p.parent.name + "/" + inc).replace("\\", "/"))
        wynik[p.parent.name] = dict(csproj=p, refs=refs, linki=linki, exe=pole("AssemblyName", p.stem), tfm=pole("TargetFramework", "net10.0-windows"))
    return wynik


def zmienione_pliki(od=None):
    pliki = set()
    r = uruchom(["git", "-C", REPO, "-c", "core.quotepath=off", "status", "--porcelain", "-uall", "-z"])
    czesci = r.stdout.split("\0")
    i = 0
    while i < len(czesci):
        c = czesci[i]
        if len(c) > 3:
            pliki.add(c[3:])
            if c[0] in "RC":
                i += 1
                pliki.add(czesci[i])
        i += 1
    if od:
        r = uruchom(["git", "-C", REPO, "-c", "core.quotepath=off", "diff", "--name-only", "-z", f"{od}...HEAD"])
        if r.returncode:
            blad(f"git diff {od}: {r.stderr.strip()}")
        pliki |= {x for x in r.stdout.split("\0") if x}
    return sorted(pliki)


def dotkniete(pliki, proj):
    """Projekty, których kod się zmienił: bezpośrednio, przez pliki linkowane i przez ProjectReference."""
    trafione = set()
    for f in pliki:
        if not f.startswith("app/"):
            continue
        w = f[4:]
        if "/" not in w:
            if w in ("Directory.Build.props", "Directory.Packages.props", "global.json", "nuget.config"):
                return set(proj)
            continue
        katalog = w.split("/")[0]
        if katalog in proj and w.endswith((".cs", ".xaml", ".csproj", ".json", ".ico", ".png")) \
                and not w.startswith(("LcsWidzew/Data/projekty/", "LcsWidzew/Data/kopie/")):
            trafione.add(katalog)
        for n, p in proj.items():
            if any(fnmatch.fnmatch(w, l.replace("**/", "*")) for l in p["linki"]):
                trafione.add(n)
    while True:
        dalsze = {n for n, p in proj.items() if n not in trafione and p["refs"] & trafione}
        if not dalsze:
            return trafione
        trafione |= dalsze


def wybierz(nazwy, proj, od=None):
    if nazwy == ["wszystkie"]:
        return list(PROGRAMY)
    if nazwy:
        zle = [n for n in nazwy if n not in PROGRAMY]
        if zle:
            blad(f"nieznany program: {', '.join(zle)}. Dostępne: {', '.join(PROGRAMY)}, wszystkie")
        return nazwy
    t = dotkniete(zmienione_pliki(od), proj)
    return [k for k, (p, _) in PROGRAMY.items() if p in t]


# ---------- działające programy ----------

def dzialajace():
    """[(pid, polecenie)] procesów z plikami z tego repozytorium – także `dotnet X.dll` z uruchom*.bat."""
    ps = ("[Console]::OutputEncoding=[Text.Encoding]::UTF8; Get-CimInstance Win32_Process | "
          "Where-Object { $_.ExecutablePath -or $_.CommandLine } | "
          "Select-Object ProcessId,Name,ExecutablePath,CommandLine | ConvertTo-Json -Compress")
    r = uruchom(["powershell", "-NoProfile", "-Command", ps])
    try:
        lista = json.loads(r.stdout)
    except ValueError:
        print("UWAGA: nie udało się odczytać listy procesów – nie wiem, czy program jest otwarty.")
        return []
    wynik = []
    for p in lista if isinstance(lista, list) else [lista]:
        sciezka = p.get("ExecutablePath") or ""
        if (p.get("Name") or "").lower() == "dotnet.exe":
            m = re.search(r'"?([A-Za-z]:[^"]*?\.dll)', p.get("CommandLine") or "")
            sciezka = m.group(1) if m else sciezka
        wynik.append((p["ProcessId"], os.path.normcase(os.path.normpath(sciezka))))
    return wynik


def blokujace(nazwa_proj, procesy):
    k = os.path.normcase(str(APP / nazwa_proj / "bin" / "Release")) + os.sep
    return [pid for pid, s in procesy if s.startswith(k)]


# ---------- build ----------

def dotnet():
    lokalny = REPO / ".tools" / "dotnet" / "dotnet.exe"
    return lokalny if lokalny.exists() else "dotnet"


def buduj(p, wyjscie=None):
    cmd = [dotnet(), "build", p["csproj"], "-c", "Release", "--nologo", "-v", "q", "-clp:NoSummary"]
    if wyjscie:
        cmd += ["-o", wyjscie]
    r = uruchom(cmd, cwd=APP)
    if r.returncode == 0:
        return True
    linie = [l.strip() for l in (r.stdout + r.stderr).splitlines() if re.search(r"\berror\b|błąd", l, re.I)]
    for l in list(dict.fromkeys(linie))[:25] or (r.stdout + r.stderr).splitlines()[-15:]:
        print("   " + l.replace(str(REPO) + "\\", ""))
    return False


def bin_probny(p):
    """Katalog builda do prób na tej samej głębokości co bin/Release/<tfm> – część testów szuka danych repo względem programu."""
    return p["csproj"].parent / "bin" / f"suk-{os.getpid()}" / p["tfm"]


def usun_probny(p):
    shutil.rmtree(bin_probny(p).parent, ignore_errors=True)


def katalog_wynikow(a):
    k = Path(a.wyniki).resolve() if a.wyniki else Path(tempfile.mkdtemp(prefix="suk_"))
    k.mkdir(parents=True, exist_ok=True)
    return k


def cmd_stan(a):
    proj = projekty()
    print("Gałąź: " + uruchom(["git", "-C", REPO, "branch", "--show-current"]).stdout.strip())
    pliki = zmienione_pliki(a.od)
    print(f"Zmienione pliki ({len(pliki)}):")
    for f in pliki[:60]:
        print("  " + f)
    if len(pliki) > 60:
        print(f"  … i {len(pliki) - 60} dalszych")
    t = dotkniete(pliki, proj)
    procesy = dzialajace()
    print("Programy do przebudowania i sprawdzenia:" + ("" if t else " żadne"))
    for k, (p, test) in PROGRAMY.items():
        b = blokujace(p, procesy)
        if p in t or b:
            print(f"  {k:14}{proj[p]['exe']}.exe  {'zmieniony' if p in t else 'bez zmian'}, "
                  f"{'test: ' + test if test else 'bez testu automatycznego'}{'  OTWARTY (PID ' + ', '.join(map(str, b)) + ')' if b else ''}")
    testy = sorted(n for n in t if n.endswith((".Testy", ".TestHost")))
    if testy:
        print("Projekty testowe objęte zmianą: " + ", ".join(testy))


def cmd_zbuduj(a):
    proj = projekty()
    lista = wybierz(a.programy, proj, a.od)
    if not lista:
        print("Brak zmian w programach – nie ma czego budować.")
        return 0
    procesy, zle, otwarte = dzialajace(), [], []
    for k in lista:
        p = PROGRAMY[k][0]
        b = blokujace(p, procesy)
        if b:
            otwarte.append(k)
            print(f"{k}: POMINIĘTY – program jest otwarty (PID {', '.join(map(str, b))}). Właściciel musi go zamknąć.")
            continue
        ok = buduj(proj[p])
        print(f"{k}: {'zbudowany' if ok else 'BŁĄD BUDOWANIA'}  app/{p}/bin/Release/{proj[p]['tfm']}/{proj[p]['exe']}.exe")
        if not ok:
            zle.append(k)
    return 1 if zle else 3 if otwarte else 0


# ---------- testy ----------

def kopia_ukladu(uklad, katalog):
    """Układ z plikami towarzyszącymi (ten sam początek nazwy, rozkłady) do katalogu tymczasowego."""
    uklad = Path(uklad).resolve()
    if not uklad.is_file():
        blad(f"nie ma pliku {uklad}")
    k = katalog / "uklad"
    k.mkdir(exist_ok=True)
    rdzen = uklad.name.split(".")[0]
    for f in uklad.parent.iterdir():
        if f.is_file() and (f.name.startswith(rdzen + ".") or re.fullmatch(r"rozklad.*\.json", f.name)) \
                and not f.name.endswith((".postep", ".zdarzenia", ".bak")):
            shutil.copy2(f, k / f.name)
    return k / uklad.name


def ocen_selftest(t):
    uwagi = []
    m = re.search(r"nastawione (\d+) z (\d+)", t)
    if not m:
        return ["brak linii WYNIK – test nie doszedł do końca"], "—"
    if m.groups() != ("25", "26"):
        uwagi.append(f"nastawione {m[1]} z {m[2]} (oczekiwane 25 z 26)")
    kontrole = 0
    for l in t.splitlines():
        for x, y in re.findall(r"(?:kontrola(?: zależności)?|celowych naruszeń:?) (\d+) z (\d+)", l):
            kontrole += 1
            if x != y:
                uwagi.append(l.strip()[:200])
        if (n := re.search(r"KONTROLA KZ NA ŻYWO.*naruszeń: (\d+)", l)) and n[1] != "0":
            uwagi.append(l.strip()[:200])
    if not re.search(r"kontrola zależności 5 z 5", t):
        uwagi.append("brak „kontrola zależności 5 z 5”")
    return uwagi, f"nastawione {m[1]} z {m[2]}, kontroli w raporcie: {kontrole}"


def ocen_test(t):
    linie = [l for l in t.splitlines() if l.strip()]
    uwagi = [l.strip()[:220] for l in linie if re.match(r"\s*(BŁĄD|WYJĄTEK)", l)]
    ost = linie[-1] if linie else ""
    if not re.search(r"błędów: 0\b", ost):
        uwagi.append("ostatnia linia: " + (ost[:200] or "(pusty wynik)"))
    return uwagi, f"OK: {sum(l.lstrip().startswith('OK') for l in linie)}, {ost.strip()[:80]}"


def cmd_test(a):
    proj = projekty()
    lista = wybierz(a.programy, proj, a.od)
    if not lista:
        print("Brak zmian w programach – nie ma czego testować.")
        return 0
    kat, zle = katalog_wynikow(a), []
    print(f"Wyniki: {kat}")
    for k in lista:
        p, rodzaj = PROGRAMY[k]
        bin_ = bin_probny(proj[p])
        if not buduj(proj[p], bin_):
            print(f"{k}: BŁĄD BUDOWANIA")
            usun_probny(proj[p])
            zle.append(k)
            continue
        if not rodzaj:
            print(f"{k}: buduje się; testu automatycznego nie ma – sprawdź na zrzucie")
            usun_probny(proj[p])
            continue
        wynik, zrzut = kat / f"{k}.txt", kat / f"{k}.png"
        wynik.unlink(missing_ok=True)
        args = ["--station", kopia_ukladu(UKLAD_TESTOWY, kat), "--selftest", wynik] if rodzaj == "selftest" else ["--test", wynik, zrzut]
        start = datetime.datetime.now()
        try:
            r = uruchom([bin_ / f"{proj[p]['exe']}.exe", *args], cwd=bin_, timeout=a.limit)
            kod = r.returncode
        except subprocess.TimeoutExpired:
            kod = None
        t = wynik.read_text(encoding="utf-8-sig", errors="replace") if wynik.exists() else ""
        uwagi, opis = (ocen_selftest if rodzaj == "selftest" else ocen_test)(t)
        if kod is None:
            uwagi.insert(0, f"przekroczony limit {a.limit} s")
        elif kod:
            uwagi.insert(0, f"kod wyjścia {kod}")
        czas = (datetime.datetime.now() - start).seconds
        print(f"{k}: {'ŹLE' if uwagi else 'DOBRZE'} ({opis}, {czas} s)  {wynik}")
        for u in uwagi[:20]:
            print("   " + u)
        if uwagi:
            zle.append(k)
        usun_probny(proj[p])
    print("RAZEM: " + ("źle – " + ", ".join(zle) if zle else "wszystko dobrze"))
    return 1 if zle else 0


# ---------- zrzuty ----------

def cmd_zrzut(a):
    proj = projekty()
    p = proj[PROGRAMY[a.program][0]]
    kat = Path(tempfile.mkdtemp(prefix="suk_zrzut_"))
    try:
        if not buduj(p, bin_probny(p)):
            return 1
        cel = Path(a.png).resolve()
        cel.parent.mkdir(parents=True, exist_ok=True)
        cel.unlink(missing_ok=True)
        plik = kopia_ukladu(a.uklad, kat) if a.uklad else None
        if a.program == "pulpit":
            args = ["--station", plik or kopia_ukladu(UKLAD_TESTOWY, kat), "--screenshot", cel, a.sek, *a.polecenia]
        elif a.program == "ut":
            args = ["--shot", cel, *([plik] if plik else []), *a.polecenia]
        elif a.program == "ez":
            if not plik:
                blad("dla ez podaj --uklad plik.zob.json")
            args = ["--png" if a.sam_obraz else "--shot", cel, plik, *a.polecenia]
        elif a.program == "jzh":
            args = ["--test", kat / "wynik.txt", cel, *([plik] if plik else [])]
        else:
            args = ["--shot", cel, *a.polecenia]
        srod = dict(os.environ)
        if a.rozmiar:
            srod["LCS_ZRZUT_ROZMIAR"] = a.rozmiar
        try:
            uruchom([bin_probny(p) / f"{p['exe']}.exe", *args], cwd=bin_probny(p), timeout=a.limit, env=srod)
        except subprocess.TimeoutExpired:
            print(f"Przekroczony limit {a.limit} s")
        if not cel.exists():
            print("Zrzut nie powstał.")
            return 1
        print(f"Zrzut: {cel}")
        opis = Path(str(cel) + ".txt")
        if opis.exists():
            print(f"Opis: {opis}")
        return 0
    finally:
        usun_probny(p)
        shutil.rmtree(kat, ignore_errors=True)


# ---------- dokumenty ----------

def bez_ogonkow(s):
    s = unicodedata.normalize("NFD", s.lower().replace("ł", "l"))
    return "".join(c for c in s if not unicodedata.combining(c))


def dokumenty():
    d = [REPO / "ROZWOJ.md", REPO / "README.md"]
    d += sorted(f for f in REPO.glob("*.md") if f not in d and f.name not in ("CLAUDE.md", "AGENTS.md"))
    return d + sorted((REPO / "Zrodla").glob("*.md")) + [REPO / "tools" / "simrail" / "README.md"]


def cmd_szukaj(a):
    slowa = [bez_ogonkow(s) for s in a.slowa]
    ile = 0
    for f in dokumenty():
        if not f.is_file() or (a.plik and a.plik.lower() not in f.name.lower()):
            continue
        naglowek, trafienia = "", []
        for nr, l in enumerate(f.read_text(encoding="utf-8-sig", errors="replace").splitlines(), 1):
            if l.startswith("#"):
                naglowek = l.strip("# ")
            b = bez_ogonkow(l)
            if all(s in b for s in slowa):
                i = b.find(slowa[0])
                tytul = m[1] if (m := re.match(r"[-*\s]*\*\*(.+?)\*\*", l)) else naglowek
                od = max(0, i - 70)
                trafienia.append(f"  {nr}: [{tytul[:110]}] …{l[od:od + 200].strip()}…")
        if trafienia:
            print(f"{f.relative_to(REPO).as_posix()} ({len(trafienia)})")
            print("\n".join(trafienia[:a.ile]))
            if len(trafienia) > a.ile:
                print(f"  … dalszych: {len(trafienia) - a.ile} (--ile)")
            ile += len(trafienia)
    print(f"Trafień: {ile}")
    return 0 if ile else 1


def cmd_sekcja(a):
    f = REPO / a.plik
    if not f.is_file():
        blad(f"nie ma pliku {f}")
    linie = f.read_text(encoding="utf-8-sig").splitlines()
    naglowki = [(i, len(m[1]), m[2]) for i, l in enumerate(linie) if (m := re.match(r"(#+) (.+)", l))]
    if not a.nr:
        for i, poz, t in naglowki:
            print(f"{i + 1}: {'  ' * (poz - 1)}{t}")
        return 0
    for n, (i, poz, t) in enumerate(naglowki):
        if t.lower().startswith(a.nr.lower() + ".") or a.nr.lower() == t.split()[0].lower().rstrip(".") or t.lower().startswith(a.nr.lower() + " "):
            kon = next((j for j, p2, _ in naglowki[n + 1:] if p2 <= poz), len(linie))
            print("\n".join(linie[i:kon]))
            return 0
    blad(f"nie ma sekcji „{a.nr}” w {a.plik}; bez numeru wypiszę nagłówki")


def cmd_wpisy(a):
    n = 0
    for nr, l in enumerate((REPO / "ROZWOJ.md").read_text(encoding="utf-8-sig").splitlines(), 1):
        if m := re.match(r"\*\*(.+?, \d{4}-\d\d-\d\d):?\*\*", l):
            print(f"{nr}: {m[1]}")
            n += 1
            if n >= a.ile:
                break


def cmd_wpis(a):
    tresc = " ".join(Path(a.tresc).read_text(encoding="utf-8-sig").split())
    if not tresc:
        blad("pusta treść")
    if len(tresc) > 1200:
        blad(f"wpis ma {len(tresc)} znaków – ROZWOJ.md to skrót (do 1200); szczegóły daj do PLAN_… albo HISTORIA_…")
    f = REPO / "ROZWOJ.md"
    surowe = f.read_bytes().decode("utf-8")
    wpis = f"**{a.tytul.rstrip('.:')}, {datetime.date.today():%Y-%m-%d}:** {tresc}"
    if f"**{a.tytul.rstrip('.:')}, {datetime.date.today():%Y-%m-%d}:**" in surowe:
        blad("wpis o tym tytule z dzisiejszą datą już jest – popraw go zamiast dopisywać drugi")
    kl = "\r\n" if "\r\n" in surowe else "\n"
    f.write_bytes((wpis + kl + kl + surowe).encode("utf-8"))
    print(f"Dopisano na początku ROZWOJ.md ({len(wpis)} znaków).")


def main():
    g = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    s = g.add_subparsers(dest="p", required=True)
    skroty = "skróty programów (" + ", ".join(PROGRAMY) + ", wszystkie); bez nich – programy objęte zmianami w git"

    def z_programami(x):
        x.add_argument("programy", nargs="*", help=skroty)
        x.add_argument("--od", help="licz też zmiany zacommitowane od podanej gałęzi lub commitu")

    x = s.add_parser("stan", help="zmienione pliki, programy do przebudowania, otwarte programy")
    x.add_argument("--od")
    x.set_defaults(f=cmd_stan)
    x = s.add_parser("zbuduj", help="Release do uruchamiania przez właściciela (kod 3 – program otwarty)")
    z_programami(x)
    x.set_defaults(f=cmd_zbuduj)
    x = s.add_parser("test", help="build do osobnego katalogu i test z oceną wyniku")
    z_programami(x)
    x.add_argument("--wyniki", help="katalog na wyniki i zrzuty (domyślnie tymczasowy)")
    x.add_argument("--limit", type=int, default=1500, help="limit czasu jednego testu [s]")
    x.set_defaults(f=cmd_test)
    x = s.add_parser("zrzut", help="zrzut programu z bieżącego kodu, układ jako kopia")
    x.add_argument("program", choices=["pulpit", "ut", "ez", "jzh", "powtarzacz", "lacznosc"])
    x.add_argument("png")
    x.add_argument("polecenia", nargs="*", help='pulpit: "#page=1" "E S1 Pociąg"…; ut: punkt i m/px; ez --sam-obraz: skala')
    x.add_argument("--uklad", help="plik układu (station/ut/zob/jzh)")
    x.add_argument("--sek", default="3", help="pulpit: sekundy symulacji przed zrzutem")
    x.add_argument("--rozmiar", help="pulpit: rozmiar okna, np. 3200x1200")
    x.add_argument("--sam-obraz", action="store_true", help="ez: sam obraz jak na pulpicie, bez okna edytora")
    x.add_argument("--limit", type=int, default=300)
    x.set_defaults(f=cmd_zrzut)
    x = s.add_parser("szukaj", help="szukanie w dokumentach (wszystkie słowa w jednym akapicie, bez polskich znaków też)")
    x.add_argument("slowa", nargs="+")
    x.add_argument("--plik", help="tylko dokumenty z tym fragmentem w nazwie")
    x.add_argument("--ile", type=int, default=6, help="trafień na plik")
    x.set_defaults(f=cmd_szukaj)
    x = s.add_parser("sekcja", help="jedna sekcja dokumentu, np. sekcja ROZWOJ.md 2a; bez numeru – spis")
    x.add_argument("plik")
    x.add_argument("nr", nargs="?")
    x.set_defaults(f=cmd_sekcja)
    x = s.add_parser("wpisy", help="tytuły najnowszych wpisów ROZWOJ.md")
    x.add_argument("--ile", type=int, default=15)
    x.set_defaults(f=cmd_wpisy)
    x = s.add_parser("wpis", help="dopisz wpis z dzisiejszą datą na początku ROZWOJ.md")
    x.add_argument("tytul")
    x.add_argument("tresc", help="plik z treścią (UTF-8)")
    x.set_defaults(f=cmd_wpis)
    a = g.parse_args()
    sys.exit(a.f(a) or 0)


if __name__ == "__main__":
    main()
