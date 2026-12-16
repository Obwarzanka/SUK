---
name: suk
description: Tok pracy nad SUK (symulator LCS/srk) - od polecenia właściciela do zbudowanego programu. Użyj przy każdej zmianie, poprawce, planie, buildzie, teście, zrzucie lub commicie dotyczącym pulpitu SUK, EbiScreen, MOR, JZH/IZH 111, EZ (edytor zobrazowania), edytora UT, SimRail/SR, blokad, przebiegów, EDR, manipulatora i stacji, także przy krótkich poleceniach typu „tak, zacznij”, „napraw to”, „nie działa”, „zrób build”. Daje skrypt, który sam ustala, co przebudować, buduje, testuje, robi zrzuty i szuka ustaleń w dokumentach.
---

# Praca nad SUK

Skrypt (z katalogu głównego repo): `python .claude/skills/suk/scripts/suk.py <polecenie>`, dalej `suk.py`.

| Polecenie | Po co |
|---|---|
| `stan` | zmienione pliki, które programy trzeba przebudować, które są otwarte |
| `szukaj <słowa>` | ustalenia w ROZWOJ, README, PLAN_*, HISTORIA_*, Zrodla (`--plik`, `--ile`) |
| `sekcja ROZWOJ.md 2a` | jedna sekcja; bez numeru spis nagłówków |
| `wpisy` | tytuły ostatnich prac |
| `test [program…]` | build do osobnego katalogu (działa przy otwartym programie), test i ocena wyniku |
| `zbuduj [program…]` | Release, który uruchamia właściciel |
| `zrzut <program> plik.png …` | zrzut z bieżącego kodu |
| `wpis "Tytuł" tresc.txt` | wpis z datą na początku ROZWOJ.md |

Programy: `pulpit ut ez jzh ejzh manipulator przechylka tabor powtarzacz lacznosc komputerownia host`. Bez nazwy skrypt bierze te, których dotyczą niezacommitowane zmiany. Liczy też pliki linkowane: zmiana `LcsWidzew/UI/PanelView.cs` lub `PulpitStyl*.cs` zmienia także EZ, o czym łatwo zapomnieć.

## Słownik właściciela

- **IZH, IZH 111, JZH11** – pulpit kostkowy JZH-111 (`Lcs.Jzh`, `Lcs.PulpitJzh`, `Lcs.EdytorJzh`, `projekty_jzh/`)
- **EZ** – `Lcs.EdytorZobrazowania2`; **UT** – `Lcs.EdytorUT`; **SUK, pulpit** – `LcsWidzew`
- **SR, gra** – SimRail (`LcsWidzew/SimRail/`, `tools/simrail/`); **EBI** – styl EbiScreen; **MOR** – style Kombud; **SPE** – obcy symulator, z którego bierzemy wzór wyglądu MOR
- **„Tak, zacznij / buduj / dodaj”** – zgoda na ostatnią propozycję, i tylko na nią. Następny etap planu wymaga nowej zgody.

Właściciel pisze krótko i z literówkami. Jeśli polecenie ma dwa różne sensowne znaczenia (JZH czy EbiScreen, z grą czy bez), sprawdź w `wpisy`, nad czym ostatnio trwała praca. Pytaj dopiero, gdy to nie rozstrzyga.

## Tok pracy

### 1. Rozpoznanie
Dokumenty mają łącznie ponad 1 MB, więc nie czytaj ich od deski do deski:
1. `stan` i `wpisy`. Zmiany w drzewie, których nie zrobiłeś, mogą należeć do innej sesji. Nie cofaj ich ani nie commituj.
2. `sekcja ROZWOJ.md 2` (zasady). Przy wyglądzie pulpitu także `2a`, przy budowie kodu i pułapkach `4`.
3. `szukaj <temat>`, a potem przeczytaj trafione akapity i właściwy `PLAN_*.md` (początek pliku podaje stan etapów). Tam są decyzje właściciela, także propozycje już odrzucone.

### 2. Zakres
- **Drobna poprawka:** rób od razu.
- **Nowa funkcja lub nowy wygląd:** najpierw krótka propozycja albo `PLAN_*.md` z etapami. Po zgodzie rób jeden etap i pokaż wynik.
- **„Nie działa”:** najpierw odtwórz objaw albo znajdź go w logach (pulpit: `%LocalAppData%\SUK\LcsWidzew\Logs`, pozostałe: `bledy.log` obok programu w `bin/Release`), potem poprawiaj. Poprawka bez znanej przyczyny zwykle wraca jako kolejne „dalej nie działa”.
- **Zasady srk, symbole i kolory:** z instrukcji w `Zrodla/` (spis w `sekcja ROZWOJ.md 3`). Gdy źródło milczy, zapytaj. Domysł oznacz w planie jako domysł.

### 3. Kod
- Stacje, posterunki i zależności są danymi. W kodzie nie ma ich nazw ani kodów.
- Układy właściciela (`Data/station.json`, `projekty_*`, stacje w `SUKdriver`) zmieniaj tylko na jego polecenie. Próby rób na kopii; `test` i `zrzut` kopiują układ same.
- Style pulpitu się nie mieszają: zmiana w MOR nie może ruszyć EbiScreen. Po zmianie wspólnego rysowania porównaj zrzut EbiScreen sprzed i po.
- Pliki mają różne końce linii (CRLF i LF) i czasem BOM. Używaj Edit. Łatkę w Pythonie zapisz przez Write jako plik i uruchom, bo heredoc w bashu psuje `\n` w literałach C#. Czytaj i pisz wtedy z `newline=""`.
- PDF: `tools/pdfr` (strony do PNG), bo `pdftoppm` nie jest zainstalowany.

### 4. Sprawdzenie
- Zmiana logiki, modelu albo wspólnego rysowania: `test`. Testy trwają, więc uruchom je w tle, a w trakcie pracy podawaj tylko zmieniany program.
- Szybka poprawka albo prośba „build” lub „build z commitem”: bez testów, chyba że właściciel o nie prosi. Napisz wtedy, że testów nie było.
- Zmiana widoczna na ekranie: `zrzut`, obejrzyj go przez Read i porównaj ze wzorem (`zrzuty/`, `Zrodla/`), zanim napiszesz, że jest dobrze.

```
suk.py zrzut pulpit S/a.png "#page=1" "E S1 Pociąg" --sek 5
suk.py zrzut pulpit S/b.png "#lupa=x,y,skala" --uklad plik.json --rozmiar 3200x1200
suk.py zrzut ez S/c.png --uklad projekty_ut/x.zob.json --sam-obraz
suk.py zrzut jzh S/d.png --uklad projekty_jzh/Zawiercie.jzh.json
```
`S` to katalog roboczy sesji. Pozostałe przełączniki pulpitu (`#tablica=`, `#fault=`, `#edr…`): `szukaj screenshot --plik README`.

### 5. Oddanie
1. `zbuduj`. Kod 3 oznacza, że program jest otwarty. Nie zamykaj go, bo właściciel może mieć w nim niezapisaną pracę. Poproś o zamknięcie i dokończ build po odpowiedzi.
2. Zrzut dla właściciela zapisz w `zrzuty/` pod opisową nazwą i pokaż go.
3. Dokumenty (każda rzecz w jednym miejscu, pozostałe tylko odsyłają):
   - `wpis` w ROZWOJ.md: cytat polecenia, co zmienione, wynik testów, czego nie sprawdzono, odsyłacz do planu. Do ok. 1200 znaków;
   - stan etapu w `PLAN_*.md`; szczegóły prac nad UT w `HISTORIA_EDYTOR_UT.md`;
   - `README.md` tylko wtedy, gdy zmieniła się obsługa.
   Przy szybkiej poprawce wystarczy `wpis`.
4. Commit tylko na polecenie: dodawaj pliki po nazwie, własne zmiany, opis po polsku w stylu „Obszar: co się zmieniło”.

Odpowiedź dla właściciela: co działa, jak to uruchomić (nazwa `uruchom_*.bat`), czego nie sprawdzono (zwłaszcza na żywej grze) i co najwyżej jedno pytanie.
