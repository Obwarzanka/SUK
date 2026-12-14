# Plan: SUK dla SimRail – osobna wersja (edycja) tylko pod SimRail

Stan na 2026-12-11: **plan do akceptacji właściciela – nic z niego nie jest jeszcze zrobione.**
Decyzje do podjęcia są w § 6. Plan opiera się na przeglądzie kodu i dokumentacji z 2026-12-11 (§ 7: czego nie sprawdzono).

## 0. Cel

Wydanie SUK, w którym program jest **wyłącznie pulpitem zdalnym posterunków SimRail** i zestawem narzędzi do budowania
takich posterunków z pulpitów gry. Zależności, stany i ruch pochodzą z gry. SUK nie uruchamia własnej gry jednoosobowej,
scenariuszy, instruktora ani sieci Radmin.

Założenie robocze: **to samo repozytorium i wspólny kod**, bez rozwidlenia (forka). Pełny SUK (własny komputer zależności,
Łódź Widzew, UT, tabor) rozwija się dalej. Edycja SimRail to osobny sposób budowania i osobna paczka.
Zasady z `CLAUDE.md` obowiązują bez zmian: bez nazw stacji w kodzie, zobrazowania i przypięcia projektuje człowiek.

## 1. Jak jest dziś

- Paczka wydania 0.1.x (`tools/release/zbuduj_release.ps1`, `pakiet/CZYTAJ.md`) nazywa się już „SUK … dla SimRail”, ale zawiera
  **pełny** `LcsWidzew.exe` (Product: „Symulator LCS Łódź Widzew”), Edytor UT, Edytor zobrazowania, Łączność, mod `SimRailMost.dll`,
  skrypty stacji i gotowe stacje (Koluszki, LCS_Koluszki, Będzin).
- Tryb SimRail w pulpicie: `--simrail` albo okno wyboru (`UI/LayoutChooser.cs`, część „SimRail – pulpit zdalny”).
  `MainWindow` **najpierw** uruchamia grę jednoosobową na własnym KZ (`Start(scenario)`), dopiero potem `JoinSimRail()`.
  Przy błędzie połączenia zostaje gra jednoosobowa z komunikatem.
- `SimRail/SimRailSession.cs` (127 KB) implementuje `ILcsSession`. Własny `Simulator` tworzy tylko po to, żeby mieć tablicę
  przebiegów (`simTablicy`). EDR, plan ruchu, ocena, telefon i obszary sterowania są w tej sesji zaślepkami
  (np. „EDR niedostępny w trybie pulpitu zdalnego SimRail”).
- Menu pulpitu ma pozycje, które w trybie SimRail nie działają albo nie mają sensu: Instruktor, Komputer zależności,
  Stanowiska / sieć, Plan ruchu, Ocena, Książka E-1758, EDR, Plan stacji.
- Dwie drogi do gry: mod SimRailMost (UDP 47130 stany, 47131 polecenia i czat – także oficjalny serwer, także Domino)
  oraz bezpośrednio serwer SRK gry (`SimRail/SrkKlient.cs`, NetMQ).
- Stacje powstają łańcuchem: zrzut pulpitu z moda → `pulpit_do_zob.py` → Edytor zobrazowania (zakładka Gra, mapa torów)
  → `zob_do_suk.py` (83 KB, z `topologia_gry.py`) → `<układ>_zob.json`. Sterowanie: `posterunek.cmd`. Wymaga Pythona 3.
- Mod SimRailMost leży **poza repozytorium** (`…\symulator\SimRailMost`), skrypt wydania bierze z niego gotowy `dll`.

## 2. Co wchodzi do edycji SimRail

| Część | Edycja SimRail | Uwagi |
|---|---|---|
| Pulpit: `PanelView`, panel Polecenia / Historia, ZDARZENIA / ALARMY, okna pomocnicze, „Obraz”, „Opisy” | **tak** | wspólny kod z pełnym SUK |
| `SimRail/*` (sesja, odbiornik moda, klient SRK, droga przebiegu, mapa, okno „SimRail”) | **tak** | rdzeń edycji |
| Tablica przebiegów (podgląd, przebiegi z gry) | **tak** | |
| Edytor zobrazowania 2 (zakładka Gra, mapa torów, pola SBL, sprzężenia, powtórzenia) | **tak** | |
| Łączność (EZP, czat dyżurnych) | **tak** | |
| Mod SimRailMost + `zainstaluj_mod.cmd` | **tak** | |
| `tools/simrail` (`posterunek`, konwertery, mapa torów) | **tak** | |
| Edytor UT | do decyzji (D3) | do pulpitu zdalnego niepotrzebny (`tools/simrail/README.md`), przydaje się do F8 |
| EDR | do decyzji (D4) | dziś wyłączony w trybie SimRail |
| Powtarzacz UZK, Plan stacji | do decyzji (D4) | nie sprawdzono, czy działają z danymi z gry |
| Gra jednoosobowa na własnym KZ, scenariusze, instruktor, ocena | **nie** | |
| Plan ruchu z GTFS, rozkład `rj.json`, tabor i fizyka jazdy, Edytor taboru, Przechyłka | **nie** | |
| Sieć Radmin (serwer / stanowiska), Komputerownia, Host świata | **nie** | |
| `Data/station.json` (Łódź Widzew), `Data/projekty` | **nie** | |

## 3. Architektura – warianty

**A. Jeden program, tryb edycji (rekomendacja na start).** `LcsWidzew` czyta edycję z pliku obok exe (np. `edycja.json`
z `"edycja": "simrail"`) albo z opcji `--edycja simrail`; skrypt wydania kładzie ten plik do paczki. W edycji SimRail:
start bez gry jednoosobowej, menu tylko z działającymi pozycjami, okno wyboru tylko z posterunkami SimRail.
Mało pracy, łatwo sprawdzić, nic nie psuje pełnego SUK. Wada: exe dalej zawiera cały kod KZ (potrzebny i tak – § 5, ryzyko 2).

**B. Ten sam projekt budowany dwa razy** (`-p:Edycja=SimRail` → `DefineConstants=SIMRAIL`, inny `AssemblyName` / `Product` /
ikona, np. `SUK-SimRail.exe`). Fragmenty pełnego SUK pod `#if !SIMRAIL`. Czystsza paczka, ale `#if` w `MainWindow.xaml.cs`
(110 KB) utrudnia utrzymanie.

**C. Osobny projekt startowy `Lcs.SimRail`** z wydzieloną biblioteką pulpitu (`Lcs.Pulpit`: `PanelView`, `PulpitSymbole`,
dzienniki, panel poleceń) i `SimRail/*`. Najczystszy podział, ale duża przebudowa okna pulpitu – osobny etap, gdy edycja się
sprawdzi.

Rekomendacja: **A teraz** (etapy W1–W7), C rozważyć później. B tylko, jeśli zależy Panu na osobnej nazwie exe już w pierwszej wersji.

## 4. Etapy

### W1. Start bez własnego komputera zależności

- `App.Edycja` (pełna / simrail) z `edycja.json` obok exe albo `--edycja`; tryb SimRail nie zależy już tylko od `--simrail`.
- W edycji SimRail `MainWindow` **nie** wywołuje `Start(scenario)`: od razu `SimRailSession`. Bez połączenia z grą obiekty
  w stanie „brak danych” (biały, jak przy utracie łączności) i pasek stanu „czekam na grę (mod / serwer SRK)” z ponawianiem –
  zamiast powrotu do gry jednoosobowej.
- `Leave()` w edycji SimRail wraca do okna wyboru posterunku, nie do gry jednoosobowej.
- Gotowe, gdy: start bez gry nie tworzy `Simulator` poza tablicą przebiegów, pokazuje „brak danych” i stan połączenia;
  po odtworzeniu migawek (atrapa moda) stany przychodzą jak dziś; pełny SUK bez zmian (selftest `25 z 26`, `5 z 5`).

### W2. Interfejs edycji

- Menu: tylko pozycje działające z grą (SimRail, Tablica przebiegów, Nowe okno pulpitu, Pomoc, ewentualnie Łączność
  i pozycje z D4). Ukryte: Instruktor, Komputer zależności, Stanowiska / sieć, Plan ruchu, Ocena, Książka, EDR (wg D4), Plan stacji.
- Tytuł okna, `Product`, ikona: „SUK dla SimRail” (nazwa – D1). Bez „Łódź Widzew” w edycji.
- Okno wyboru: tylko część „SimRail – pulpit zdalny” i wykrycie posterunku z gry; bez części „SUK – układ torowy”.
- Logowanie: zostaje (rola dyżurnego), bez wyboru scenariusza.
- Gotowe, gdy: zrzut pulpitu w edycji SimRail (`--screenshot` z migawką) bez martwych pozycji menu; zrzut pełnego SUK bez zmian.

### W3. Droga do gry – jedno ustawienie

- Wybór: mod SimRailMost / serwer SRK / automatycznie (najpierw mod, potem SRK). Zapamiętany w ustawieniach użytkownika.
- Sprawdzenie wersji protokołu moda przy połączeniu (dziś „simrail-most” v1) i czytelny komunikat, gdy mod jest starszy
  niż paczka.
- Gotowe, gdy: oba tryby łączą się z jednego miejsca, a komunikaty o braku gry / moda / serwera są po polsku i jednoznaczne.

### W4. Stacje bez wiersza poleceń (do decyzji – D5)

- Okno „Stacje” w pulpicie (albo w Edytorze zobrazowania): lista z `posterunki.json` i stan (`posterunek lista`),
  Nowa z gry, Odśwież z gry, Edytuj zobrazowanie, Buduj, Uruchom – wywołują to samo co `posterunek.cmd`.
- Python: albo wymaganie jak dziś, albo osadzony Python (pakiet „embeddable” x64) w paczce (D6).
- Gotowe, gdy: nowa stacja od zrzutu do uruchomionego pulpitu bez otwierania konsoli; `posterunek.cmd` działa jak dotąd.

### W5. Paczka wydania edycji

- `zbuduj_release.ps1 -Edycja SimRail`: publikuje tylko pulpit, Edytor zobrazowania, Łączność (i Edytor UT wg D3),
  `edycja.json`, mod, `tools/simrail`, stacje; bez `station.json` Łodzi Widzew, rozkładów, taboru.
- Runtime: zależny od .NET Desktop Runtime jak dziś albo samodzielny (self-contained) – D7
  (`kontrakty/profile/profil_wdrozenia_v1.json` przewiduje docelowo samodzielnego klienta).
- `CZYTAJ.md` i `INSTRUKCJA.md` dla edycji – tylko droga SimRail; notatki wydania z osobnym numerem (D2).
- Mod: wersja zapisana w paczce i w notatkach; skrypt sprawdza, że `dll` jest zbudowany z oczekiwanej wersji.
- Gotowe, gdy: paczka uruchamia się na czystym Windows (bez SDK), pulpit łączy się z grą, edytor otwiera stację z paczki.

### W6. Sprawdzenie

- Bez gry: odtworzenie migawek moda dla każdej stacji z paczki (zajętości, stany, brak „Alarm” dla własnych posterunków),
  `--test-drogi` dla każdej stacji, test Edytora zobrazowania `błędów: 0`, zrzuty pulpitu w edycji SimRail.
- Repozytorium: selftest i test Edytora UT jak w `CLAUDE.md` (wspólny kod – pełny SUK nie może się zepsuć).
- W grze (Pan): na każdej stacji z paczki po jednym przebiegu pociągowym, manewrowym, ZD i zajętości; serwer prywatny
  i oficjalny; pulpit EBI i Domino.

### W7. Dokumentacja

- `README.md` – sekcja „Edycja SimRail” (budowanie, różnice), `ROZWOJ.md` (skrót), `tools/simrail/README.md`,
  `CLAUDE.md` / `AGENTS.md` – jedno zdanie o edycji i o tym, że zmiany pulpitu sprawdza się w obu edycjach.

## 5. Kolejność i ryzyka

```
W1 start bez KZ ─► W2 interfejs ─► W5 paczka ─► W6 sprawdzenie ─► W7 dokumentacja
        └────────► W3 droga do gry ─┘
W4 (stacje w oknie) – niezależnie, po decyzji D5
```

Ryzyka:
1. **Wspólny kod pulpitu** – poprawka pod SimRail może zepsuć pełny SUK i odwrotnie. Dlatego selftest zostaje bramką dla obu.
2. **Tablica przebiegów przez `Simulator`** – `SimRailSession` buduje ją z lokalnego KZ, więc `Lcs.Core` zostaje zależnością
   edycji. Wydzielenie budowy tablicy z `Simulator` to osobny krok (warunek wariantu C).
3. **Mod poza repozytorium** – rozjazd wersji moda i pulpitu; potrzebne sprawdzenie wersji protokołu (W3) i wersji w paczce (W5).
4. **Rysunki z gry** – „tylko do własnego użytku” (notatki 0.1.x). Paczka publiczna z gotowymi stacjami to sprawa licencji gry – D8.
5. Wiele funkcji SimRail jest opisanych w `ROZWOJ.md` jako **niesprawdzone w grze** (Domino, LCS Koluszki, Katowice) – edycja
   nie powinna obiecywać ich jako gotowych.

## 6. Do decyzji właściciela

1. **D1 Nazwa** edycji, exe i okna (np. „SUK dla SimRail”, `SUK-SimRail.exe`).
2. **D2 Numeracja** – wspólna z 0.1.x czy osobna (np. SUK-SimRail 0.2.0).
3. **D3 Edytor UT** w paczce edycji – tak / nie / opcjonalnie.
4. **D4 EDR, Powtarzacz UZK, Plan stacji** – czy mają działać z grą (wtedy osobne prace w `SimRailSession`), czy wypadają.
5. **D5 Stacje** – okno w programie (W4) czy zostaje `posterunek.cmd`.
6. **D6 Python** – wymaganie czy osadzony w paczce.
7. **D7 Runtime** – zależny od .NET Desktop Runtime czy samodzielny (większa paczka, bez instalacji .NET).
8. **D8 Stacje w paczce** – które dołączać i czy paczka będzie publiczna.
9. **Wariant architektury** – A (rekomendacja), B czy od razu C.

## 7. Czego nie sprawdzono przy pisaniu planu

- Nie budowałem programów i nie uruchamiałem testów (sesja bez powłoki na komputerze właściciela).
- Nie czytałem kodu moda SimRailMost ani `Lcs.Lacznosc` i `Lcs.Powtarzacz` w szczegółach – zależności Łączności i UZK od pulpitu
  do potwierdzenia przy W2 / D4.
- Lista martwych pozycji menu w trybie SimRail pochodzi z `MainWindow.xaml` i zaślepek `SimRailSession`, nie z klikania programu.
