# SUK – symulator LCS
# © 2026 Autorzy projektu SUK. Wszelkie prawa zastrzeżone.
# Zakaz edycji bez zgody autora.

"""
Pulpit SimRail z pliku .ebis (bez gry i bez moda SimRailMost) → zrzut pulpitu w formacie moda („simrail-most-pulpit v1”),
z którego dalej korzystają zwykłe skrypty stacji (pulpit_do_suk.py, pulpit_do_zob.py, nowa_stacja.cmd).

Plik .ebis = XML pulpitu przesunięty bajtowo 16-bajtowym kluczem, przed XML 6 bajtów nagłówka (opis formatu: repozytorium
ebis, Format-pliku-ebis.md). Mod SimRailMost zapisuje te same elementy z pamięci gry: klasa = „EBI300” + xsi:type,
pola = atrybuty XML. Pola, które gra wylicza sama, są tu odtworzone jak w zrzutach z gry (porównanie na Bełchowie,
187/187 elementów): railNetworkName = część przed „;” (druga część to obwód izolowany), position = [X, Y],
cells / Start / End / Length z listy komórek, brakujące visibleName = "", virtualTab = 0.
Typy: „true/false” → bool, liczby całkowite → int (X i Y zostają tekstem – tak zapisuje mod).

Obsługiwane pulpity komputerowe (EBIScreen300). Pulpit domino (DominoPanel) – inne elementy, skrypty stacji ich nie znają.
Rysunek pochodzi z gry SimRail – tylko do własnego użytku, nie rozpowszechniać.

Użycie: python -I ebis_do_pulpitu.py plik.ebis katalog_zrzutow [nazwa_posterunku]
Wynik:  katalog_zrzutow\\pulpit_<Posterunek>_<ekran>_<data>.json (po jednym na ekran); nazwę pliku wypisuje na wyjście.
"""
import datetime, json, os, re, sys
import xml.etree.ElementTree as ET

sys.stdout.reconfigure(encoding="utf-8")
KLUCZ = bytes.fromhex("121B121D121F12111213121512171219")
NAGLOWEK = 6
XSI = "{http://www.w3.org/2001/XMLSchema-instance}type"
TEKSTOWE = {"X", "Y", "visibleName", "description", "railNetworkName", "prefix", "screenName", "name", "text"}


def odszyfruj(dane):
    if dane[:1] == b"<" or dane[:4] == b"\xef\xbb\xbf<":   # już jawny XML
        return dane.decode("utf-8-sig")
    jawne = bytes((b + KLUCZ[i % 16]) % 256 for i, b in enumerate(dane))
    tekst = jawne[NAGLOWEK:].decode("utf-8")
    return tekst[tekst.index("<"):]


def wartosc(nazwa, v):
    if nazwa in TEKSTOWE: return v
    if v == "true": return True
    if v == "false": return False
    if re.fullmatch(r"-?\d+", v or ""): return int(v)
    return v


def element(e):
    klasa = e.get(XSI) or e.tag
    p = {k: wartosc(k, v) for k, v in e.attrib.items() if k != XSI}
    cells = [[int(v.findtext("x")), int(v.findtext("y"))] for v in e.iter("Vector2") if v.findtext("x") is not None]
    rn = str(p.get("railNetworkName", "") or "")
    p["railNetworkName"] = rn.split(";")[0]
    p["trimRailNetworkName"] = p["railNetworkName"]
    p.setdefault("visibleName", "")
    p.setdefault("prefix", "")
    p.setdefault("invisible", False)
    p.setdefault("virtualTab", 0)
    try: p["position"] = [int(p.get("X", 0)), int(p.get("Y", 0))]
    except ValueError: p["position"] = [0, 0]
    if cells:
        p["cells"] = cells
        p["Start"], p["End"], p["Length"] = cells[0], cells[-1], len(cells)
    # nazwy klas jak w zrzutach z gry: SRPIP bez przedrostka, nagłówek stanu komputera = EBI300ComputerStatus
    k = {"SRPIP": "SRPIP", "ComputerStatusHeader": "EBI300ComputerStatus"}.get(klasa, "EBI300" + klasa)
    return {"klasa": k, "pola": p}


def bez_znakow(s):
    """Jak mod: w nazwie pliku znaki inne niż litery i cyfry → „_”."""
    return re.sub(r"[^\w]", "_", s, flags=re.UNICODE).replace("__", "_")


def main():
    if len(sys.argv) < 3:
        print(__doc__); sys.exit(2)
    plik, katalog = sys.argv[1], sys.argv[2]
    nazwa_cli = sys.argv[3] if len(sys.argv) > 3 else ""
    root = ET.fromstring(odszyfruj(open(plik, "rb").read()).encode("utf-8"))
    teraz = datetime.datetime.now()
    os.makedirs(katalog, exist_ok=True)
    wyniki = []
    for scr in root:
        typ = scr.get("screenType", "")
        if typ != "EBIScreen300":
            print(f"pomijam ekran „{scr.get('screenName')}” typu {typ} (tylko pulpity komputerowe EBIScreen300)", file=sys.stderr)
            continue
        elementy = [element(e) for e in scr.iter("screenElement")]
        status = next((e["pola"] for e in elementy if e["klasa"] == "EBI300ScreenStatus"), {})
        # posterunek: nazwa jak w SRK (ScreenStatus.railNetworkName, np. „Włoszczowa Północ”), nie skrót z nazwy ekranu
        posterunek = nazwa_cli or status.get("railNetworkName") or status.get("visibleName") or scr.get("screenName") or "Posterunek"
        ekran = scr.get("screenName") or "Ekran"
        zrzut = {
            "format": "simrail-most-pulpit v1",
            "uwaga": "Rysunek pulpitu SimRail z pliku .ebis (ebis_do_pulpitu.py) – tylko do własnego użytku, nie rozpowszechniać.",
            "czasPc": teraz.strftime("%Y-%m-%d %H:%M:%S"),
            "zrodlo": os.path.basename(plik),
            "posterunek": posterunek,
            "ekran": ekran,
            "ekranPola": {k: wartosc(k, v) for k, v in scr.attrib.items()},
            "elementy": elementy,
            "liczbaWgKlasy": {},
        }
        for e in elementy: zrzut["liczbaWgKlasy"][e["klasa"]] = zrzut["liczbaWgKlasy"].get(e["klasa"], 0) + 1
        # ekran bez „_” w nazwie pliku – nowa_stacja.cmd rozpoznaje posterunek wyrażeniem pulpit_(.+)_[^_]+_data
        czesc_post = bez_znakow(posterunek).strip("_")
        czesc_ekr = re.sub(r"[^\w]", "", ekran) or "Ekran"
        nazwa_pliku = f"pulpit_{czesc_post}_{czesc_ekr}_{teraz:%Y%m%d_%H%M%S}.json"
        with open(os.path.join(katalog, nazwa_pliku), "w", encoding="utf-8") as f:
            json.dump(zrzut, f, ensure_ascii=False, indent=1)
        wyniki.append((posterunek, nazwa_pliku, len(elementy)))
        teraz += datetime.timedelta(seconds=1)   # kilka ekranów – różne nazwy plików
    if not wyniki:
        print("Brak pulpitu komputerowego (EBIScreen300) w pliku – nic nie zapisano.", file=sys.stderr); sys.exit(1)
    for post, nazwa, n in wyniki:
        print(f"{post}\t{nazwa}\t{n} elementów")


if __name__ == "__main__":
    main()
