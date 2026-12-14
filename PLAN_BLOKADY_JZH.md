# Blokady liniowe na pulpicie JZH-111 – plan wdrożenia

Stan 2026-12-12: właściciel „WDRAZAMY” – **etapy 1–4 zrobione**, z etapu 5 przyciski i lampki z gry (§ 3.5, na żywej grze niesprawdzone), z etapu 6 `Sbl1`. Blokady Zawiercia (`Zawiercie_plan`) wstawione 2026-12-12 na polecenie właściciela (§ 9). Nie zrobione: blokady Rzeszowa, SKP, NO / NP, JZB-111. Szczegóły w § 8. Uzupełnia `PLAN_JZH111.md`.

Oznaczenia: **[Ź]** – ze źródła, **[PLAN]** – odczytane z planu pulpitu (Rzeszów, Zawiercie), **[DOMYSŁ]** – do potwierdzenia przez właściciela.

## 1. Typy blokad – co jest w źródłach

### 1.1. Podział [Ź: BSK, Ie-10 § 15 i 28]

- **Półsamoczynna (PBL)** – jeden sygnał wyjazdowy na jedno zwolnienie blokady; przyjazd w całości potwierdza obsługa (Ko).
- **Samoczynna (SBL)** – zajętość odstępów kontrolują obwody torowe albo liczniki osi; przejazd pociągu nie wymaga obsługi, obsługuje się tylko kierunek.
- Jedna i druga może być **jednokierunkowa** albo **dwukierunkowa**.

### 1.2. Przegląd typów

| Typ | Rodzaj | Obsługa na pulpicie kostkowym | W JZH |
|---|---|---|---|
| Przekaźnikowa jednokierunkowa („dwuokienkowa”) | PBL | Po, Ko, dPo, dKo, lampka Pwl | **tak** – `C1` |
| **Typ C** („trzyokienkowa”, dwukierunkowa) | PBL | Po, Ko, Poz, dPo, dKo, lampka Pwl | **tak** – `C`; moduł **MBL** |
| **Eap** (Eap-94; Eap05, Eap2000 – mało danych) | PBL dwukierunkowa | Wbl (wyciągnięcie = odwołanie), Poz, Ko, dPo, dKo, dwie strzałki, Pwl. Bez Po – blokuje się samoczynnie | **tak** – `Eap` |
| **Eac** (odmiany 95, 98) | SBL dwukierunkowa, 3- / 4-stawna | Wbl, Pzk, Zwbl, opcjonalnie STOP i A; dwie strzałki, szczeliny odstępów, kTor | **tak** – `Eac` |
| Typ E | SBL | źródła nie opisują obsługi; jednokierunkowa wg Ie-10 § 28: plombowany przycisk z licznikiem do stanu zasadniczego | **tak**, jako `Sbl1` [DOMYSŁ] |
| SHL-12, CBL2010, ESBL-2000 | SBL komputerowe | obsługi na pulpicie kostkowym nie znalazłem | jak `Eac` [DOMYSŁ]; nazwa typu tylko w opisie |
| **JZB-111 (IZB-111)** | SBL modułowa, projektowana razem z JZH-111 | kierunek zmienia się **samoczynnie przy nastawieniu przebiegu**; semafory odstępowe zasadniczo „Stój” | etap 6; moduł **LBL** |
| Typy A, N, B, kodowa COB-58, zintegrowane ESTW / ZSB-2000 | różne | – | nie – historyczne albo bez pulpitu kostkowego |
| Telefoniczne zapowiadanie | – | brak przycisków | **tak** – `Brak`, tak działa dziś każdy szlak |

JZH-111 miał moduły do dwóch blokad: **LBL** (JZB-111) i **MBL** (typ C). Przy innych typach stosowano „dodatkowe przyciski rozkazu odpowiednie do danego typu blokady” [Ź: BSK, srk_izh111].

### 1.3. Działanie typów

**Typ C** [Ź: BSK, Ie-10 § 28 ust. 4–6]
1. Wyjazd: białe Po i Poz, Pwl zgaszona.
2. Sygnał zezwalający na wyjazd → Pwl czerwona. Drugiego sygnału nie ma, pozwolenia nie da się oddać.
3. Sygnał zgaszony → **Po**: u nas blok czerwony, Pwl gaśnie, u sąsiada odblokowuje się Ko. Ie-10 dopuszcza też Po samoczynne po zwolnieniu przebiegu wyjazdowego.
4. Przyjazd: sygnał na wjazdowym, wjazd stwierdzony (zajęcie i zwolnienie odcinka za semaforem, „Stój”) → biała lampka przy Ko → **Ko** → szlak wolny.
5. **Poz** oddaje tylko stacja, która ma pozwolenie, przy wolnym szlaku i bez Pwl.
6. Wyjazd na Sz / rozkaz: **dPo**, potem Po. Wjazd na Sz / rozkaz: **dKo przed wjazdem**, potem Ko. Oba z licznikiem.

**Eap** [Ź: BSK, automatyka.ndl.pl]: stan zasadniczy neutralny.

| Krok | Strzałka u wyprawiającej | Strzałka u przyjmującej |
|---|---|---|
| Wbl | biała miga | biała miga + dzwonek |
| Poz u sąsiada | biała stała | biała stała, dzwonek cichnie |
| sygnał wyjazdowy | biała, Pwl czerwona | **czerwona miga** |
| „Stój” na wyjazdowym | czerwona stała | czerwona stała |
| Ko po wjeździe | biała miga, potem ciemna | biała miga, potem ciemna |

Niewykorzystany kierunek: wyciągnięcie Wbl kolejno na obu stacjach.

**Eac** [Ź: BSK]: stan neutralny albo jeden z dwóch kierunków.
- Wbl (szlak wolny) → strzałki migają → Pzk u sąsiada → strzałki stałe. Przed Pzk można odwołać.
- Wyjazd: kierunek ustawiony i pierwszy odstęp wolny. Następny pociąg – po zwolnieniu pierwszego odstępu.
- Zwbl – stacja **przyjmująca**; warunek: szlak wolny, brak utwierdzonego wyjazdu.
- Bez kierunku szczeliny wolnych odstępów migają biało. **kTor** czerwona: zajęty dowolny odstęp albo semafor odstępowy bez sygnału zezwalającego.
- A (plombowany, licznik) – awaryjna zmiana kierunku, strzałki migają czerwono; potem tor zamknięty (czerwona strzałka), odwołanie – Wbl. STOP – ręczne zamknięcie toru.

**Dodatki** [Ź: BSK]: SKP / dSKP (stwierdzenie końca pociągu, licznik); NO / NP (tor lewy na szlaku dwutorowym).

### 1.4. Co jest na naszych planach [PLAN]

| Stacja | Szlak | Elementy na planie | Wniosek |
|---|---|---|---|
| Rzeszów | 1K (Głogów) | Po1K, Poz1K / Pwl1K, KoA, dPo1K i dKoA z licznikami, trzy szczeliny bloków, SkpG, ZKL, wBl, Bocz. | typ C |
| Rzeszów | 1R, 2R, 1S, 2S | przycisk adresowy **między strzałkami**, po 3 odstępy (it…), licznik Zwb przy torze; w grupie ZP, DZB, PZK | SBL dwukierunkowa, model do ustalenia |
| Zawiercie | Siewierz | PoT, Poz, KoU, dPoT, dKoU, PwlT, PmSKpP, licznik SKpP, Kl, Zw.KlPor, wBl | typ C ze stwierdzeniem końca pociągu |
| Zawiercie | 1GW, 2GW, 1M, 2M | przycisk między strzałkami, 5 odstępów po dwa w kostce, kTor; wspólne Pzk, Zwbl, Aw; liczniki Zwbl i Aw tylko dla 1GW i 2GW | SBL; 1M / 2M mogą być inne niż 1GW / 2GW |
| Zawiercie | 1Ł, 2Ł | strzałki; wspólne Nsbl, Wsbl, Zwbl, Pzk, oWbl, Aw; Zer1Ł, Zer2Ł; liczniki Zer, Zw, Aw | SBL (dopisane w 2007) |
| Zawiercie | 3Ł, 4Ł | tylko przycisk i lampka Poz3Ł / Poz4Ł, powtarzacze | nieustalone |
| Zawiercie / Rzeszów | Przędzalnia, ZZPB / St33, St35 | brak przycisków blokady / Dzg33, Dzg35 | `Brak` |

**Wniosek dla projektu:** są dwa sposoby obsługi i program musi mieć oba:
- **A. przycisk własny toru** (Po1K, KoA…) – wciska się sam;
- **B. adres + rozkaz** (przycisk między strzałkami + wspólne Pzk, Zwbl…) – jak reszta JZH-111.

## 2. Stan obecny

- `Szlak` to przycisk końca przebiegu wyjazdowego. Przebieg na szlak nie sprawdza żadnej blokady.
- W trybie gry stan `lb` jest w pasku stanu, a polecenia Wbl, oWbl, Poz, Zwbl, Po, Ko w menu prawego przycisku (`PolaczenieGry.cs`). Lampek i przycisków na pulpicie nie ma. dPo i dKo brak.
- Pociąg instruktora po wyjeździe znika, a wjeżdżający staje od razu przed semaforem – nie ma jazdy po szlaku.
- W LCS reguły PBL, typu C i SBL są gotowe (`app/LcsWidzew/Sim/Kz/Blocks.cs`). Służą za **wzór reguł i testów**; gałąź JZH jest niezależna i nie dostaje odwołania do LcsWidzew.

## 3. Projekt rozwiązania

### 3.1. Model (`Projekt.cs`)

Nowa lista `Blokady` w pliku `*.jzh.json`; stare pliki bez niej działają bez zmian (typ `Brak`).

```
BlokadaSzlaku
  Szlak            nazwa kostki Szlak (1K, 1GW…)
  Typ              Brak | C1 | C | Eap | Eac | Sbl1 | Jzb111
  Kierunek         C1, Sbl1: Wyjazd | Przyjazd
  PozwoleniePocz   C: czy pozwolenie jest na początku u nas
  SemaforWjazdowy  A
  OdcinekZaWjazdem stwierdzenie wjazdu
  Odstepy          odcinki od stacji w stronę sąsiada (PBL: pusta lista albo jeden z kontrolą niezajętości)
  Stawnosc         3 | 4 (SBL)
  Skp              czy wymagane stwierdzenie końca pociągu
  PoSamoczynne     C, C1: blok początkowy po zwolnieniu przebiegu
  Sasiad           nazwa posterunku, do komunikatów
```

Nowe kostki:

| Kostka | Pola | Przykład |
|---|---|---|
| `PrzyciskBlokady` | szlak, funkcja, kolor, lampka tak/nie | Po1K, KoA, Poz3Ł |
| `LampkaBlokady` | szlak, funkcja, lampka albo szczelina | Pwl, kTor, blok Po / Poz / Ko |
| `StrzalkiBlokady` | szlak, tor W-E; przycisk adresowy w środku | 1GW, 2R |

- Przyciski grupowe (sposób B) – nowe kody w `Rozkazy`: Wbl, oWbl, Pzk, Zwbl, Aw, STOP blokady.
- Liczniki – istniejąca kostka `Licznik` i `KluczLicznika` (rozkaz + nazwa szlaku): dPo, dKo, dSKP, Zwbl, Aw.
- Podpis kostki wpisuje projektant, bo plany nazywają funkcje różnie (PoT, KoA, KoU).
- Odstępy to zwykłe odcinki izolowane. Dziś cały szlak 1GW jest jednym odcinkiem – trzeba go podzielić. Zawiercie ma dwa odstępy w kostce: kostka toru musi umieć pokazać dwie szczeliny.

### 3.2. Logika – nowy plik `Blokady.cs`

- Jeden automat stanów na szlak, osobna klasa na rodzinę: `BlokadaC` (C, C1), `BlokadaEap`, `BlokadaSbl` (Eac, Sbl1). Wspólny interfejs: `Polecenie(funkcja)`, `Tick(dt)`, `WyjazdMozliwy(out powód)`, `Lampka(funkcja)`.
- Odmowa zawsze komunikatem po polsku, z warunkiem.

Powiązanie z przebiegami – miejsca, w których łatwo o błąd:

1. **Warunek w obwodzie sygnału, nie w wyborze drogi** [Ź: BSK – zestyki bloków są w obwodzie sygnałowym]. Przebieg się utwierdza, sygnał się nie pojawia, komunikat podaje powód. Sprawdzenie w `Otworz`.
2. **Nie w `Warunki`.** Ta metoda co krok cofa sygnał na stałe (D3), a Pwl odpada właśnie po podaniu sygnału – semafor sam by się gasił.
3. **STOP i Zw semafora** przywracają dziś sygnał. Przy PBL po odpadnięciu Pwl nie mogą.
4. **Samoczynność (S)** na szlak z PBL – odrzucona (jeden sygnał na zwolnienie). Przy SBL dozwolona.
5. **Sz / NSz** nie sprawdza blokady i nie wzbudza Pwl – stąd dPo.
6. **Zcz / Zw** niewykorzystanego wyjazdu: Pwl zostaje, dalej Po i Ko u sąsiada [DOMYSŁ].
7. **Przebieg złożony** (przez stację na szlak): warunek dotyczy ostatniego semafora przed szlakiem, pozostałe otwierają się normalnie [DOMYSŁ].
8. Wjazd przy typie C: czy semafor wjazdowy wymaga wcześniejszego Po sąsiada. W LCS przyjęto, że tak, i też czeka to na potwierdzenie.

### 3.3. Sąsiad i pociągi

- **Sąsiad samoczynny** (domyślnie): daje Poz / Pzk po kilku sekundach, Po po wyprawieniu, Ko po czasie przejazdu. Może też odmówić albo sam poprosić o kierunek.
- **Sąsiad ręczny**: okno instruktora z tymi samymi przyciskami po drugiej stronie.
- **Pociąg**: po wyjeździe jedzie po odstępach (SBL) albo przez czas przejazdu (PBL). Nowe polecenie „Pociąg ze szlaku” prowadzi go od sąsiada do semafora wjazdowego, tylko przy kierunku PRZYJAZD.
- Usterki instruktora: fałszywa zajętość odstępu, brak Ko od sąsiada, nie stwierdzony wjazd.

### 3.4. Rysowanie i obsługa

- `Rysownik`: trójkątne strzałki z przyciskiem w środku, szczeliny bloków, lampki przy przyciskach – wg planu Rzeszowa.
- **Pulpit ciemny**: na planie Rzeszowa szczeliny odstępów i strzałki są jasne. Czy to stan zasadniczy, czy tylko sposób rysowania – pytanie 5.
- Wciśnięcie – lewy przycisk myszy. Wyciągnięcie (Wbl, dPo, dKo, A) – osobna pozycja w menu prawego przycisku.
- Przyciski plombowane (A) – potwierdzenie przed użyciem.
- Dzwonek przy żądaniu i zmianie stanu bloków, z wyłącznikiem.
- Kolory: domyślnie brak narzuconych. Na rysunkach BSK przyciski Po, Poz, Ko, Wbl, Pzk i Zwbl są czerwone, dPo i dKo czarne; ustawia je projektant.

### 3.5. Gra SimRail

- Dla szlaku z przypisanym obiektem `…bl` **stan prowadzi gra**: lampki z `lb`, przyciski wysyłają polecenia, własna logika tego szlaku jest wyłączona.
- Przyciski używają istniejącej tabeli `PoleceniaBlokady`. Dochodzą dPo i dKo (`ManualStartingBlock…`, `ManualEndingBlock…`, dwuetapowe – `MostGry.Pojedyncze` już to umie).
- Znaczenie flag dla Pwl i „Ko możliwy” przejąć z LCS – tam są to **hipotezy niesprawdzone w grze**.
- Typ z gry (C, Eap, E, Ea, Eac, SHL, CBL2010) – tylko podpowiedź w EdytorJZH, wybiera projektant.
- Gra może mieć na danym szlaku inny typ niż plan. Wtedy pulpit pokazuje układ z planu, a przycisk, którego gra nie zna, daje komunikat odmowy.

### 3.6. Edytor i kontrola

- EdytorJZH: okno „Blokady…” (lista szlaków, typ, semafor, odstępy), nowe kostki w palecie, zmiana nazwy szlaku poprawia odwołania.
- Przycisk „Wstaw zestaw” układa kostki wybranego typu obok szlaku; projektant je przesuwa i przyjmuje.
- „Sprawdź”: brak szlaku, semafora lub odstępu; funkcja niepasująca do typu (np. Po przy Eac); typ wymagający przycisku, którego nie ma; przycisk doraźny bez licznika.
- „Moduły”: symbole MBL (typ C) i LBL (JZB-111) przy szlaku.

## 4. Etapy

| Etap | Zakres | Gotowe, gdy |
|---|---|---|
| **1. Model i rysunek** | lista `Blokady`, trzy kostki, rozkazy, rysowanie, edytor, „Sprawdź” | stare pliki wczytują się bez zmian; zrzut zestawów C, Eap, Eac |
| **2. Typ C i C1** | `BlokadaC`, powiązanie z sygnałem (§ 3.2), sąsiad samoczynny i ręczny, pociąg ze szlaku | testy z § 5 dla typu C; działa na stacji testowej |
| **3. Eac** | kierunek, odstępy, kTor, STOP, A, jazda po odstępach, sposób obsługi B | testy SBL; drugi pociąg po zwolnieniu pierwszego odstępu |
| **4. Eap** | automat z tabeli § 1.3, dzwonek | testy Eap |
| **5. Stacje i gra** | Rzeszów 1K, Zawiercie Siewierz i SBL; lampki i przyciski z gry | zrzuty obu pulpitów; próba na uruchomionej grze razem z właścicielem |
| **6. Dodatki** | SKP / dSKP, NO / NP, JZB-111 (LBL), Sbl1 | po uzyskaniu źródeł i odpowiedzi |

Kolejność: typ C pierwszy, bo ma najlepsze źródła, własny moduł JZH-111 (MBL) i jest na obu planach. Każdy etap kończy się działającym programem.

Plików stacji (`projekty_jzh/*.json`) nie zmieniam przed etapem 5 i bez zgody właściciela; wcześniej testy na kopii stacji testowej.

## 5. Testy (`TestLogiki`, nowy plik `TestBlokad.cs`)

- **Typ C:** pełny wyjazd i przyjazd; drugi sygnał przy Pwl odrzucony; Po przed zgaszeniem sygnału odrzucone; Ko przed wjazdem odrzucone; Ko przy podanym semaforze wjazdowym odrzucone; Poz przy pociągu na szlaku i przy Pwl odrzucone; Poz bez pozwolenia odrzucone; Sz + dPo + Po; dKo + Sz + Ko; liczniki.
- **C1:** Poz odrzucone, kierunek stały.
- **Eap:** każdy wiersz tabeli § 1.3; odwołanie żądania; zwrot niewykorzystanego kierunku.
- **Eac:** Wbl przy zajętym odstępie odrzucone; Pzk bez żądania odrzucone; Zwbl przy utwierdzonym wyjeździe odrzucone; dwa pociągi po sobie; A przy fałszywej zajętości i odwołanie zamknięcia; kTor.
- **Powiązania:** sygnał wyjazdowy nie gaśnie sam po odpadnięciu Pwl; STOP / Zw nie przywraca go drugi raz; S na PBL odrzucone.
- **Regresja:** stacje bez blokad – `PulpitJZH --test` i `EdytorJZH --test` `błędów: 0`; `--kontrola` Zawiercia (494 + 1240 przebiegów) i Rzeszowa (1215 par) bez zmian.

## 6. Pytania do właściciela

Etap 1 można zacząć bez odpowiedzi. Przed etapem 2 potrzebne są 1 i 2, przed etapem 3 – 3–5, pozostałe przed etapem 5.

1. **Po samoczynne czy ręczne** na JZH-111? Ie-10 dopuszcza oba. Propozycja: ręczne, z opcją w projekcie.
2. **Typ C: czy semafor wjazdowy ma czekać na Po sąsiada?** Propozycja: tak, jak w LCS.
3. **SBL w Rzeszowie:** co znaczą **ZP**, **DZB**, **PZK**? Na planie nie ma Wbl. Czy to Eac, czy JZB-111 ze zmianą kierunku przez nastawienie przebiegu?
4. **SBL w Zawierciu:** co znaczą **Nsbl, Wsbl, Asbl, wA(sbl)** (Zer – zerowanie liczników osi, zrobione 2026-12-13, `PLAN_JZH111.md` § 4h) i czemu jest oWbl, a nie ma Wbl (czy włącza Wsbl)?
5. **Stan zasadniczy:** czy szczeliny odstępów i bloków świecą na stałe, mimo że JZH-111 to pulpit ciemny?
6. Co znaczą **wBl, ZKL, Kl, Zw.KlPor, Bocz.** przy szlakach typu C?
7. **Zawiercie 3Ł i 4Ł:** jaka to blokada, skoro na planie jest tylko Poz?

Przydałyby się też instrukcja obsługi JZH-111 (regulamin techniczny Rzeszowa albo Zawiercia), opis blokady IZB-111 (J. Jakimowicz) i norma BN-79/3506-34.

Odpowiedzi: 1 i 2 – wdrożone wg propozycji („WDRAZAMY”, bez osobnej odpowiedzi). 3–7 otwarte.

## 7. Źródła

- BSK: [JZH-111 i plan Rzeszowa](https://www.bsk.isdr.pl/srk_izh111.php), [blokady liniowe](https://www.bsk.isdr.pl/usrk_blin.php), [przekaźnikowe](https://www.bsk.isdr.pl/srk_blokp.php) (C, Eac, Eap – z rysunkami pulpitu), [elektromechaniczne](https://www.bsk.isdr.pl/srk_blokm.php).
- [Wszystko o blokadzie Eap](http://automatyka.ndl.pl/srk/eap/eap.htm) – strona automatyka, działanie krok po kroku.
- Listy typów z forów (nieoficjalne): [INFO KOLEJ](https://infokolej.pl/printview.php?t=15815&start=0), [ISDR](https://isdr.pl/index.php?topic=1022.0).
- Norma [BN-79/3506-34](https://bc.pollub.pl/dlibra/show-content/publication/edition/8343?id=8343) (JZB-111) – **nieprzeczytana**, serwer nie odpowiadał 2026-12-12.
- Lokalnie: `ebis/Ie-10.pdf` § 15, 28, 33; `Zrodla/KOMPUTERY_notatki.md`; `ebis/Pulpit nastawczy Zawiercie.pdf`; `app/LcsWidzew/Sim/Kz/Blocks.cs`.

## 8. Wykonanie (2026-12-12)

- `app/Lcs.Jzh/Blokady.cs` – `BlokadaC` (C1, C), `BlokadaEap`, `BlokadaSbl` (Eac, Sbl1); `Zaleznosci.cs` – zgoda blokady przy podawaniu sygnału, Zw po STOP, samoczynność S, pociągi na szlaku; `Rysownik.cs`, `PulpitOkno.cs`, `Uklad.cs` (kontrola), `PolaczenieGry.cs` (gra); `app/Lcs.EdytorJzh/BlokadyOkno.cs`.
- Testy `TestBlokad.cs` na kopii stacji testowej w pamięci: wszystkie przypadki z § 5 oraz gra na podstawionym moście. `PulpitJZH --test`, `EdytorJZH --test`: błędów 0. `--kontrola`: Zawiercie_plan 494 + 1240, Zawiercie 494 + 842, Rzeszów 288 + 927 – bez zmian.

Przyjęte w programie, do potwierdzenia **[DOMYSŁ]**:
1. Przebieg na szlak utwierdza się bez zgody blokady, a sygnał pojawia się sam, gdy blokada pozwoli.
2. W przebiegu złożonym na blokadę czeka tylko ostatni semafor.
3. Po Zcz niewykorzystanego wyjazdu Pwl zostaje – trzeba dać Po, a sąsiad Ko.
4. Przy Eap i Eac semafor wjazdowy nie zależy od blokady.
5. Eap: dPo od razu blokuje szlak. Wjazd na Sz wymaga dKo.
6. Eac: bez kierunku szczeliny wolnych odstępów migają biało (pytanie 5). Zwbl trwa 5 s, Aw 10 s.
7. STOP blokady przy podanym sygnale na szlak – odrzucony.
8. Stan bloków typu C: trzy szczeliny (Po nad torem, Poz w torze, Ko pod torem), biała = odblokowany, czerwona = zablokowany.
9. Znaczenie flag z gry dla Pwl i lampki przy Ko – hipotezy z LCS, niesprawdzone w grze.

## 9. Zawiercie – blokady wstawione (2026-12-12)

Plik `projekty_jzh/Zawiercie_plan.jzh.json` (kopia sprzed zmiany: `Zawiercie_plan_przed_blokadami.jzh.json`). `Zawiercie.jzh.json` – bez zmian.

| Szlak | Typ | Podstawa |
|---|---|---|
| Siewierz | C | plan; gra tej blokady nie podaje |
| 3Ł, 4Ł | Eap | gra (`Zw_Wbl`, `Zw_Rbl`: `TypBlokady` = Eap); na planie tylko Poz |
| 1Ł, 2Ł | Eac, jeden odstęp | plan (Wsbl, Pzk, Zwbl, Aw, strzałki); gra: nazwy typu nie widać w zrzucie, stany jak w SBL |
| 1GW, 2GW, 1M, 2M | Eac, po 5 odstępów | gra i plan |
| Przędzalnia, ZZPB | brak | plan i gra |

- Szlaki wschodnie podzielone na odstępy wg numerów z planu, z obwodami gry (2719 = `l1_it219`, 2708 = `l1_it2706` – tak nazywa je gra, kolejność zgodna).
- Spoza planu, bo bez nich blokada nie działa albo przycisk nie ma licznika: Wbl, Ko, dPo, dKo przy 3Ł i 4Ł, oWbl po wschodniej stronie, liczniki Aw2GW, Zwbl1M, Zwbl2M, Aw1M, Aw2M.
- Z planu pominięte (znaczenie nieustalone albo brak logiki): Nsbl, Zer1Ł / Zer2Ł, wA(sbl) z licznikiem Asbl, wBl, Por, Kl, Zw.KlPor, PmSKpP / SKpP. Wsbl przyjęto jako Wbl **[DOMYSŁ]**.
- `--kontrola` ustawia teraz blokadę przed sprawdzanym przebiegiem. Wynik: 494 + 1240, 0 błędów, 0 uwag. Na uruchomionej grze nie sprawdzone.
