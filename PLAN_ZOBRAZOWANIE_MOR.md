# Nowe rodzaje zobrazowania – najpierw MOR (Kombud)

Stan: **propozycja, 2026-12-14. Kod nieruszany.** Właściciel: „przygotuj plan dla SUK dla nowych rodzajów zobrazowań (`Zrodla/KOMPUTERY.pdf`), najpierw MOR 1, 2, 3”. Decyzja właściciela 2026-12-14: MOR-1, MOR-2zs i MOR-3 to trzy osobne wyglądy – **zmieniona 2026-12-16**. **Decyzja właściciela 2026-12-16: MOR-3 nie ma osobnego wyglądu** – to komputer zależności pod pulpitem MOR-1 (lub MOR-2zs); w MOR-1 wybiera się system pod spodem: MOR-3 / MOR-3E / E. Pytania – § 7.

## 0. Propozycja w skrócie

1. **Wyglądy MOR działają w tym samym pulpicie, nie w nowym programie.** Znaczenie barw na zrzutach zgadza się z Ie-104, a stany (utwierdzenie, ochrona boczna, zajętość, blokada) SUK już liczy. Inne są kształty, rozmieszczenie, pasek, okna i sposób wydawania poleceń. Osobna gałąź, jak przy JZH-111, powieliłaby 1600 wierszy `PanelView` i całą obsługę SimRail.
2. **Dwa osobne wyglądy: MOR-1 i MOR-2zs** (decyzja właściciela 2026-12-16; wcześniej trzy, z MOR-3). MOR-3 to system pod pulpitem MOR-1, wybierany w ustawieniach stacji (MOR-3 / MOR-3E / E). Każdy wygląd ma własne symbole, obudowę ekranu, stację próbną i zatwierdzenie. Kod, który okaże się taki sam, jest wspólny, ale zmiana jednego wyglądu nie może zmienić pozostałych.
3. **Wybór wyglądu zapisuje się w pliku zobrazowania** (`*.zob.json`), domyślnie dzisiejszy EbiScreen. Istniejące stacje nie zmieniają się o piksel.
4. **Stacja wzorcowa: Będzin** – jest na dwóch zrzutach MOR i jest już w SUK (nakładka na Domino w SimRail; pliku Będzina nie ma w `projekty_ut`, leży przy stacjach gry – `ROZWOJ.md`, 2026-12-07). Obraz MOR rysuje właściciel w edytorze; program go nie generuje.
5. Następne w kolejce: Thales L90 5 / Command 900 (§ 6). Po etapie M1 to kolejny zestaw symboli, nie kolejna przebudowa.

## 1. Źródła i ich pewność

| Źródło | Co daje | Pewność |
|---|---|---|
| `Zrodla/KOMPUTERY.pdf` str. 8, 9, 13 pliku (podręcznik str. 127, 128, 132) | Będzin × 2, Sosnowiec Główny – zrzuty 1920 px z symulatora MOR | obejrzane, zmierzone |
| Ten sam podręcznik, str. 136–142 | role MOR-1 / 2zs / 3, funkcje MOR-2zs | przeczytane |
| Zdjęcie Wieliczki, 2012 (fot. Paweł Okrzesik, od właściciela) | prawdziwy MOR: pasek, komunikaty, przycisk „Ośw” | obejrzane |
| **SPE** – Symulator Pulpitów Elektronicznych do Train Driver 2 (Dawid Muszyński), wersja 0.3.8986; program u właściciela, zrzut `zrzuty/wzory/MOR_SPE_Blaszki.webp` | pulpit typu MOR-1 działający na żywo: symbole, menu, polecenia, komunikaty | zrzut obejrzany, budowa, barwy stanów i polecenia odczytane z programu → `Zrodla/SPE_notatki.md`; działania sam nie klikałem |
| [Instrukcja SPE](https://wiki.td2.info.pl/index.php?title=Instrukcja_SPE) (wiki TD2) | obsługa krok po kroku, menu, blokady, licznik | przeczytana |
| Ie-104 (2025), Ie-20 | znaczenie barw, polecenia, wskaźnik kontroli kolorów | w `Zrodla/` |
| [Krzysztoszek, Nowakowski, „MOR-3 computer based interlocking system”](https://logistyka.net.pl/wp-content/uploads/2013/01/30161.pdf) | funkcje MOR-3: zwolnienia, rejestracja (ok. 2 tygodnie), diagnostyka, współpraca z pulpitem MOR-1 lub MOR-2zs | przeczytane |
| [Inżynier Budownictwa, 2014](https://inzynierbudownictwa.pl/nowoczesne-systemy-sterowania-ruchem-kolejowym/) | MOR-3: 2 z 2, obsługa miejscowa lub zdalna | przeczytane |
| [Kolejowy Portal, „Zobrazowania w systemach MOR do poprawy”](https://kolejowyportal.pl/zobrazowania-w-systemach-mor-do-poprawy-jest-decyzja-pkp-plk/) | PKP PLK zakwestionowały w MOR **zielone odstępy blokady** (wolny odstęp przy ustawionym kierunku) | **tylko ze streszczenia wyszukiwarki** – strona zwraca błąd 500 |

SPE to program hobbystyczny, nie dokument Kombudu: jest wzorem wyglądu i obsługi, a o zależnościach decydują Ie-20, Ie-104 i właściciel. Bierzemy z niego wiedzę, jak pulpit wygląda i działa. **Nie kopiujemy jego kodu, grafik ani plików stacji.**

Instrukcji Kombudu nie znaleziono. Nie otworzyły się m.in. artykuły Szczygielskiego (MOR-1) i Czubaka (MOR-3 a ZSB 2000) oraz karty MOR w katalogkolejowy.pl.

## 2. Wyglądy i systemy pod spodem

| Wygląd | W rzeczywistości | W SUK | Wzór obrazu |
|---|---|---|---|
| **MOR-1** | komputerowy pulpit; pod nim urządzenia przekaźnikowe albo MOR-3 | nakładka na Domino w SimRail albo komputer zależności SUK | **jest**: SPE, podręcznik, Wieliczka |
| **MOR-2zs** | zdalne sterowanie odcinkiem, jeden obszar obsługi na stację | wiele stacji, przejmowanie obszarów, numery pociągów, podgląd planowanej drogi | **brak** |
| **MOR-3** | komputerowe urządzenia zależnościowe | komputer zależności SUK | **nie ma osobnego wyglądu** (decyzja 2026-12-16) – system pod MOR-1 |

**Nowe ustalenie (SPE, 2026-12-14):** SPE pokazuje **jeden pulpit MOR-1 nad trzema systemami zależności**: MOR-3 (komputerowy), MOR-3E (komputerowy dla stacji mało obciążonych) i E (przekaźnikowy z nakładką). Zgadza się to z podręcznikiem i artykułem o MOR-3. Rysowanie obrazu jest wspólne. Różnią się: wskaźnik `StZal` (nie ma go w E), dostępne polecenia i przebiegi (MOR-3E nie ma manewrowych ani `SZ`; `NSZ` tylko w MOR-3) oraz odróżnianie rozprucia od braku kontroli. Tabela: `Zrodla/SPE_notatki.md` § 2.

Wszystkie zrzuty „MOR” z podręcznika i Wieliczka mają ten sam wygląd co SPE i mają `StZal`, więc według SPE pod spodem jest MOR-3 albo MOR-3E (wniosek, nie podpis źródła).

**Decyzja właściciela 2026-12-16** (po tym ustaleniu): MOR-3 nie dostaje osobnego wyglądu. Pulpit MOR-1 ma przełącznik „system pod spodem” (MOR-3 / MOR-3E / E), który włącza `StZal` i wybiera dostępne polecenia i przebiegi według tabeli w `Zrodla/SPE_notatki.md` § 2. W wyglądzie MOR-3 różni się od E tylko wskaźnikiem `StZal`. Zdjęcia osobnego pulpitu MOR-3 nie znaleziono (szukano też w sieci 2026-12-16).

Zależności są wspólne. Logika typu E pod MOR-1 to osobny temat, poza tym planem.

## 3. Wzór MOR – odczyt ze zrzutów

Odczyt ze zrzutów podręcznika, zdjęcia Wieliczki i SPE – to wygląd MOR-1 (§ 2).

Wymiary w pikselach zrzutu 1920 px (1 px = 1 j. obrazu SUK).

### 3.1. Obraz

| Element | MOR | SUK dziś (EbiScreen) |
|---|---|---|
| Siatka | znakowa, 8 × 16; rzędy torów co 48 lub 64 | siatka 8 – pasuje bez zmian |
| Tor | ok. 3 px, szary 128/128/128 | 5,4 j. |
| Skosy | 1 : 2 stromo (8 na 16), także 45°, równo ucięte | strome, fazki 45° i stopki |
| Tor bez kontroli niezajętości | cienka biała linia przerywana | linia przerywana grubości toru |
| Semafor z sygnałem manewrowym | grot i trójkąt złączone, ok. 14 × 15 | te same części, większe |
| Semafor wjazdowy | sam trójkąt; jako koniec wyjazdu czerwony cały | trójkąt i osobny mały trójkąt końca |
| Prostokąt zamiast trójkąta (K2, E4, H7, H13) | sygnalizator, na którym przebiegi się kończą; z grotem zaczyna też manewrowe, nie ma `SZ`. Działa jak **tarcza zaporowa** – § 7 pyt. 2 | brak |
| Przejazd stacyjny (kat. A) | linia z „Y”, nad nią kilometr i `LX1`; **otwarty różowy**, w ruchu miga, zamknięty szary; klik w koniec – menu `Zamknij` | różowa linia z Y/T i kilometrem |
| Przejazd SSP | szary symbol przerywany, `ssp126` i kilometr | wg Ie-104 |
| Koniec przebiegu manewrowego | „chlebek” z nazwą `2k`, `9k`; czerwony, gdy jest końcem | PK – mały trójkąt; chlebek tylko jako rysunek |
| Wykolejnica | pionowa kreska w przerwie toru, w ochronie żółta | prostokąt w poprzek toru |
| Zwrotnica w ochronie bocznej | krótki żółty odcinek | jest |
| Numery zwrotnic | jasnoszare, `12ab` / `cd`, bez „+” | z „+” |
| Opisy odcinków | stale widoczne: `JT1`, `JTA2`, `it3037` | na żądanie |
| Strzałka blokady | **nad torem**; żółta – kierunek, szara dwustronna – brak, czerwona przy zajętym szlaku (Wieliczka) | w osi toru |
| Lampka nad strzałką | blokada samoczynna: zielona – szlak wolny i można zwolnić lub zmienić kierunek, czerwona – szlak niewolny; półsamoczynna: zielona – pociąg wjechał w całości | zielona kreska |
| Czcionka | znakowa 8 × 16 z polskimi literami (SPE używa Fixedsys Excelsior; licencję trzeba sprawdzić przed dołączeniem do SUK) | Consolas |

Barwy stanów są te same co w Ie-104: zielony – przebieg pociągowy, żółty – manewrowy i droga ochronna, czerwony – zajętość oraz początek / koniec przebiegu, ciemnoczerwony – sygnalizator w ochronie. Pełne tabele stanów, także migania: `Zrodla/SPE_notatki.md` § 3; przed M2 porównać je wiersz po wierszu z Ie-104. Odstępy SBL rysujemy **szare**, jak na zrzutach i w Ie-104; zielone (§ 1) tylko na życzenie właściciela.

### 3.2. Ekran

- **Pasek** szary 191/191/191, od lewej:
  - `01` – znaczenie nieznane, potem `Menu`;
  - `Sem`, `Tm`, `Zwr`, `Odc` – **pokazują i chowają opisy** semaforów, tarcz, zwrotnic i odcinków;
  - `Komunikaty` / `Alarmy` – zmieniają zawartość dolnego okna;
  - dalej przyciski obrazów (np. `Bs i Pr`);
  - po prawej `Exit` oraz godzina z datą.
- **Wskaźniki na obrazie**, osobne dla każdej stacji:
  - obracająca się kreska przy nazwie – wskaźnik życia;
  - niebieskie pole z żółtymi cyframi – **licznik poleceń specjalnych**;
  - `A` / `V` – **napięcie nastawcze**: `V` zielone – załączone, `A` ciemnoczerwone – przestawia się zwrotnica, `A max` – osiągnięta granica zwrotnic naraz;
  - `StZal` – wskaźnik komputera zależności, tylko MOR-3 i MOR-3E; w SPE stale szary, z menu `Stój` dla wszystkich sygnalizatorów stacji;
  - wzorzec RGB i ikona nastawni; w Wieliczce także `Ośw`.
- Na jednym obrazie może być kilka stacji (Blaszki i Prawylas).
- **Komunikaty:** tło 190/191/209; czas bordowy, `INFO` zielone, `POL` turkusowe, obiekt fioletowy, treść czarna.
- **Alarmy:** tło granatowe 0/0/101, alarm niepotwierdzony – wiersz czerwony z żółtym (podręcznik) albo białym (SPE) tekstem, po potwierdzeniu czerwony tekst na granacie; potwierdzenie dwukrotnym kliknięciem; w tytule „Liczba alarmów: 2 w tym niepotwierdzonych: 2”.

### 3.3. Polecenia (wg SPE)

**Przebieg** – dwa sposoby:
1. Lewy przycisk na początku (sygnalizator, tor albo strzałka blokady): fioletowa ramka i małe menu. Zamiast wybierać z menu, klika się koniec – pojawia się menu przebiegu `Pociąg` / `Manewr` (i `oKOOP`).
2. Prawym przyciskiem przeciąga się z początku na koniec; menu to samo.

Planowaną drogę pokazują turkusowe linie przerywane wzdłuż torów.

**Menu obiektu** – kolumna przycisków; niedostępne są wyszarzone, specjalne czerwone, wymagające potwierdzenia fioletowe:

| Obiekt | Polecenia |
|---|---|
| Sygnalizator | `Stój`, `Stop`, `oStop`, `ZCZ`, `oZCZ`, `SZ`, `NSZ`, `ZD` |
| Zwrotnica | `Plus`, `Minus`, `Stop`, `oStop`, `Zmk`, `oZmk`, `KSR`, `PlusBZ`, `MinBZ`, `ZeroLO` |
| Tor | `Zmk`, `oZmk`, `ZeroLO` |
| Blokada Eap94 | `Wbl`, `oWbl`, `Poz`, `Ko`, `dPo`, `dKo` |
| Blokada Eac | `Wbl`, `oWbl`, `Pzk`, `Zwbl`, `Stop`, `AZK` |
| Blokada typu C | `Po`, `Ko`, `Poz`, `dPo`, `dKo` |

- Polecenie specjalne ma osobne okno potwierdzenia i zwiększa licznik.
- W czasie wskazywania celu dla `SZ` tło obrazu zmienia się z czarnego na ciemnoszare.
- Przy `SZ` program prosi o wskazanie **sygnalizatora docelowego** i wypisuje przeszkody na drodze (zajęty odcinek, brak kontroli zwrotnicy, brak ochrony bocznej). To „planowana droga na sygnał zastępczy” z podręcznika.
- Komunikaty: „Wysłano polecenie”, „zostało przyjęte”, „Polecenie odrzucone – SS / StZal: negatywny wynik pre-testu polecenia”.

Pełna lista z rodzajem każdego polecenia: `Zrodla/SPE_notatki.md` § 5. W kodzie SUK nie ma skrótów `oKOOP`, `KSUK`, `OsMan`, `oOsMan`, `AZP`, `AZN`, `Zero`, `ZerS`, `PZZ`, `dZK`, `AWbl`, `AZWbl`, `dPoz`; przed M2 sprawdzić je z Ie-104.

## 4. Zmiany w programie

1. **`StylPulpitu`** (nowy, obok `PulpitSymbole`): barwy opisów, grubość toru, czcionka, rysowanie symboli, miejsce strzałki blokady i opisów. Implementacje: `StylEbiScreen` (dzisiejszy kod przeniesiony bez zmian) oraz `StylMor1`, `StylMor2zs`, `StylMor3`; części takie same we wzorach – we wspólnej klasie bazowej. Znaczenie stanów zostaje w `PanelView` (`SecBrush`, `SigBrush`).
2. **Plik:** pole `Wyglad` (`ebiscreen` / `mor1` / `mor2zs`; system pod MOR-1 – osobne pole `SystemZal`: `mor3` / `mor3e` / `e`) w `ObrProject`; przechodzi do sekcji `display` w `station.json`. Brak pola w pliku wersji 2 – EbiScreen; pliki MOR mają wersję 3, a nieznany wygląd jest błędem. Jeden plik = jeden styl (`PLAN_EDYTOR_MOR.md` § 2a). Nie mylić z polem `pulpit` mapy gry (`domino`), które mówi, na co nakładamy SUK.
3. **Edytor zobrazowania 2** (osobny plan: `PLAN_EDYTOR_MOR.md`): wybór wyglądu w zakładce Obraz; te same symbole co na pulpicie. Nowe elementy: wskaźniki ekranu (licznik, RGB, `A` / `V`, `StZal`), tarcza zaporowa i koniec manewrowy jako chlebek **przypięty do PK** z UT.
4. **Okno pulpitu:** dzisiejszy pasek, panel poleceń i dzienniki wydzielone jako „obudowa EbiScreen”, obok po jednej obudowie dla MOR-1 i MOR-2zs (MOR-3 korzysta z obudowy MOR-1). Wszystkie wołają te same polecenia (`Run(...)`) i czytają te same zdarzenia. W MOR-1 zamiast panelu „Polecenia / Historia” jest menu obiektu (§ 3.3).
5. **Komunikaty MOR:** osobny słownik treści dla istniejących zdarzeń, bez zmian w rejestratorze.

Bez zmian: zależności, UT, tablica przebiegów, łącze z SimRail.

## 5. Etapy

| Etap | Zakres | Gotowe, gdy |
|---|---|---|
| **M0** | Wzór MOR-1 **jest**. Zostaje: zrzuty SPE w kilku stanach (przebieg, menu, potwierdzenie SZ, rozprucie) dla sprawdzenia odczytanych barw, wzory z PDF do `zrzuty/wzory/` | każdy stan do narysowania ma obraz |
| **M1** (zrobiony 2026-12-14 w zakresie symboli, barw i czcionek – `PulpitStyl`; opis: `PLAN_EDYTOR_MOR.md` § 7) | Wydzielenie `StylPulpitu` bez zmiany wyglądu | zrzuty kilku stacji przed i po są **identyczne co do piksela**; selftest i test edytora bez zmian |
| **M2** (w toku: tory i rozjazdy zrobione 2026-12-14, `PLAN_EDYTOR_MOR.md` § 7 EM2) | **MOR-1**: symbole i wybór w edytorze, potem pasek, komunikaty, alarmy i wskaźniki, na końcu polecenia | zrzut zgodny ze wzorem MOR-1, zatwierdza właściciel |
| **M3** (w toku: Będzin narysowany 2026-12-15 na polecenie właściciela – `SUKdriver/stacje/B/B.mor1.zob.json`, pulpit `B.mor1_zob.json`, nakładka na Domino; czeka na próbę w grze. 2026-12-15 także Sosnowiec Główny wg podręcznika s. 128 – nakładka na EBI, `SimRailMost\suk\stacje\Sosnowiec_Glowny\edytor\Sosnowiec_Glowny.mor1.zob.json`, pulpit `Sosnowiec_Glowny.mor1_zob.json`; czeka na próbę w grze) | Próba MOR-1: Będzin, nakładka na Domino w SimRail | właściciel prowadzi ruch na pulpicie MOR-1 |
| **M4** | **MOR-2zs**: własne symbole i obudowa, kilka stacji, numery pociągów, podgląd planowanej drogi | zgodny ze wzorem MOR-2zs; dwie stacje z jednego stanowiska |
| **M5** | ~~MOR-3: własne symbole i obudowa~~ **skreślony 2026-12-16** – zamiast tego w MOR-1 wybór systemu MOR-3 / MOR-3E / E (`StZal`, dostępne polecenia) | MOR-1 na każdym z trzech systemów zgodny z tabelą SPE § 2 |

Każdy etap osobno do obejrzenia i zatwierdzenia. M1 nie zależy od odpowiedzi. M2 też można zrobić – wzór i opis obsługi są. M4 czeka na wzór. M5 skreślony; wybór systemu pod MOR-1 można zrobić razem z M2/M3.

**Obudowa MOR-1 zrobiona 2026-12-14** (część M2, polecenie właściciela). Układ z `wyglad: mor1` dostaje własny ekran, EbiScreen zostaje przy swoim.

- Pasek: `01`, `Menu`, `Sem`, `Tm`, `Zwr`, `Odc`, `Komunikaty`, `Alarmy`, obrazy, `Exit`, godzina z datą. Logowanie, wielkość obrazu, `KW`, wyciszenie i zapis CSV są w `Menu`.
- Okno dolne: komunikaty od najstarszego albo alarmy; dwuklik potwierdza alarm. Przy otwartych komunikatach niepotwierdzony alarm miga na przycisku `Alarmy` (dodane przez nas, na wzorze nie widać).
- Menu obiektu przy symbolu (rozjazd, sygnalizator, wykolejnica, koniec przebiegu), przy odcinku – w miejscu kliknięcia; klik wysyła polecenie od razu. Polecenia specjalne mają dotychczasowe dwa etapy: po `SZI` i `ZDP` menu zostaje, a po 5 s czynne jest wykonanie.
- Użytkownik, pauza i podpowiedzi są na belce okna.
- **Poprawione po przeklikaniu SPE** (`Zrodla/SPE_notatki.md` § 8): wymiary paska, okna i menu; przyciski nie zostają wciśnięte; menu bez nazwy obiektu, w kolejności wzoru; różowa ramka obiektu (zwrotnica 17 × 25 od rozjazdu w stronę skosu, menu przy jej rogu; tor 33 × 17 na osi toru); `Tm` i `Zwr` chowają też końce przebiegów manewrowych i wykolejnice; `ALRO` przy odrzuceniu; potwierdzony alarm, który ustąpił, znika z okna.
- **Potwierdzenie polecenia specjalnego** (2026-12-15, „Tak, zrób”): małe okno przy obiekcie z tytułem „posterunek_obiekt : kod”, `x` i `Wykonaj` czynnym po 5 s (Ie-104 § 11 ust. 13); `x` wycofuje polecenie. Bez uwag komputera i bez wpisywania adresu (poprawka właściciela: „to nie występuje w MORze”); odrzucenie idzie do komunikatów. Wskaźniki (2026-12-15): `A`/`V` prawym przyciskiem – menu `NN` (specjalne, okno potwierdzenia przy wskaźniku), `oNN`; `StZal` – `Stój` dla wszystkich sygnalizatorów (słowo `STW`); licznik pokazuje wykonane polecenia specjalne (`SystemNadrzedny.LicznikSpecjalnych`, nie zapisuje się w stanie symulacji); menu blokady w kolejności wzoru; napisy w ramkach wskaźników bez powiększania opisów. Obiekt polecenia: w MOR-1 tylko pomarańczowe pole pod symbolem (jak przy `SZ` w SPE), bez malowania odcinka i tła numeru jak w EbiScreen (`PulpitStyl.PolecenieNaTorze`). Okno zastępuje menu obiektu. Od 2026-12-15 `SZ` i `ZD` z menu MOR-1 otwierają je od razu (niżej). Zrzut `zrzuty/mor1_potwierdzenie.png`.
- **Różnice, które zostały:** zob. niżej „Podawanie przebiegu jak w SPE”.
- **Podawanie przebiegu jak w SPE** (2026-12-15, właściciel: „Wszystkie 6”; porównanie z SPE przeklikanym tego dnia, `Zrodla/SPE_notatki.md` § 8). Z sześciu różnic dwie już były w kodzie (końce bez oznaczeń – `OznaczaCele`; para bez przebiegu – kliknięty sygnalizator po cichu staje się nowym początkiem), jedna okazała się złudzeniem (semafor w ochronie w SPE jest jednolicie 128/0/0, jak w SUK). Zrobione tylko w MOR-1:
  1. Menu końca: tylko rodzaje możliwe dla pary (`Pociąg`, `Manewr`) i `oKOOP` (zawsze szare – znaczenie nieustalone). Zwolnienia są w menu sygnalizatora (`RouteCmdsMor`).
  2. Rodzaj, którego komputer zależności teraz nie nastawi (np. otwarty przejazd), jest szary z przyczyną w podpowiedzi (`Simulator.WhyNot`; pulpit SimRail i stanowisko sieciowe bez tej próby).
  3. Menu semafora: `Stój`, `Stop`, `oStop`, `ZCZ`, `oZCZ`, `SZ`, `NSZ` (tylko wyjazd pod prąd), `ZD` (`SigCmdsMor`). `Stop` szary przy sygnale zezwalającym. `SZ`, `NSZ` i `ZD` to jedna pozycja: inicjalizacja (`SZI`, `ZDP`) i od razu okno potwierdzenia z tytułem „…: SZ / NSZ / ZD”, `Wykonaj` po 5 s; `ZD` przy przebiegu manewrowym – `ZDM` od razu. Bez `oSZ` (gasi `Stój`). **Domysł:** `ZD` z SPE = `ZDP`/`ZDM` w SUK.
  4. Planowana droga – turkusowe linie przerywane po obu stronach toru od wskazania końca do wydania polecenia (`PulpitStyl.DrogaPlanowana`, `PanelView.Planowana`).
  5. `oStop` – fioletowy w menu, okno „posterunek_obiekt : oStop” z `Potwierdź`, wysłanie dopiero po nim (`ObudowaMor1.Potwierdzane2`).
  6. `SZ` / `NSZ` – szare tło i okno „Wskaż sygnalizator docelowy”; po kliknięciu celu wpis „Deklarowana jazda na SZ do …”, `SZI` i okno z przeszkodami z tablicy przebiegów (`WhyNot`) z polami do zaznaczenia; `Wykonaj` czynne po zaznaczeniu wszystkich i po 5 s; `x` – rezygnacja.
  7. Odrzucenie i rezygnacja – alarm „Polecenie odrzucone - SS: …” (znika po potwierdzeniu) obok wpisu `ALRO`. **Domysł:** zawsze „SS”, SPE pisze „StZal”, gdy odrzuca komputer zależności.
  - Sprawdzone zrzutami na kopii Będzina EbiScreen przełączonej na wygląd MOR-1 (`B.mor1_zob.json` to pulpit nad Domino bez lokalnej tablicy przebiegów, więc menu końca ma tam tylko `oKOOP`): `zrzuty/mor1_przebieg_jak_spe.png`. Polecenia trybu zrzutu: `#sz_cel=`, `#mor_x`, `#mor_wykonaj`. Różnice wobec SPE, które zostały: przy ułożonym przebiegu SPE ma `SZ` czynne, a `ZD` szare (SUK odwrotnie – warunki z Ie-104); selftest na `Testy/station_test.json` przekracza 1500 s (znany problem tego pliku).
- **Nie ma jeszcze:** wskaźników na obrazie (`A` / `V`, `StZal`, licznik, RGB – EM4), więc zasilania nie widać na ekranie MOR-1; wyboru celu dla `SZ`; przeciągania prawym przyciskiem; słownika treści komunikatów MOR; linii poleceń wpisywanych (na wzorze jej nie ma).

**Ryzyka**
- M1 dotyka `PanelView` – pulpitu używanego na co dzień. Stąd porównanie zrzutów i osobny commit, dopiero po zapisaniu obecnych niezatwierdzonych zmian.
- Istniejące obrazy mają pionowe łączniki. Samo przełączenie wyglądu nie da obrazu jak w MOR – stację trzeba narysować od nowa ze skosami. **2026-12-16:** EZ ma przycisk „Z innego stylu…” (`ObrPrzestyl`), który zamienia łączniki na skosy 1 : 2 i układa tory na prowadnicach; zostaje poprawka ręczna (Łódź Kaliska: 8 miejsc z 50 łączników).
- Zrzuty są z symulatorów, a prawdziwe stacje mogą się różnić (Wieliczka: data w zegarze, `Ośw`).

## 6. Co po MOR

Thales **L90 5 / Command 900** (podręcznik str. 129 Poznań, str. 134 Skierniewice): ciemnoszare tło, pole wpisywania `WE` / `KOM` / `XX`, niebieskie przyciski obrazów, przejazdy z kilometrem. Wymaga kolejnego stylu i obudowy oraz własnego planu. Poznań i Skierniewice różnią się między sobą, więc najpierw trzeba wybrać wzór.

## 7. Pytania do właściciela

1. ~~Czy po ustaleniu z § 2 MOR-3 ma mieć **osobny wygląd**?~~ **Odpowiedź 2026-12-16: nie** – wybór systemu pod MOR-1. Propozycja: wygląd MOR-1 z wyborem systemu pod spodem (MOR-3 / MOR-3E / E), a MOR-2zs osobno, gdy będzie wzór. Jeśli MOR-3 ma wyglądać inaczej – potrzebne zdjęcie.
2. Czy prostokąt zamiast trójkąta (K2, E4 w Będzinie, H7, H13 w Sosnowcu) rysować dla tarczy zaporowej? W SPE zachowuje się właśnie tak.
3. Czy masz zdjęcie pulpitu MOR-2zs?
4. Co oznacza `01` w rogu i jak w prawdziwym MOR wygląda `StZal` przy awarii? SPE tego nie pokazuje. (nie blokuje)
