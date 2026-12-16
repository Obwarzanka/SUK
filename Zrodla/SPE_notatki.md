# SPE – z czego się składa i jak działa (notatki do wyglądu MOR-1)

SPE – Symulator Pulpitów Elektronicznych do Train Driver 2, autor Dawid Muszyński, wersja 0.3.8986. Odczyt 2026-12-14 z pliku programu u właściciela (budowa, nazwy, reguły barw); programu nie zmieniano. Tego samego dnia właściciel uruchomił LCS Ozorków (MOR-3) i kazał go przeklikać – wynik w § 8.

**Zasady korzystania:** to fakty opisane własnymi słowami. Nie kopiować kodu, grafik ani plików stacji SPE. To program hobbystyczny, a nie dokument Kombudu – o zależnościach i poleceniach decydują Ie-20, Ie-104 i właściciel.

## 1. Części programu

| Część | Co robi |
|---|---|
| Edytor | siatka znakowa, kładzenie torów i symboli, edycja przebiegów, samoczynne wyszukiwanie dróg |
| Pulpit | obraz, pasek, okno komunikatów i alarmów, menu obiektów, okna potwierdzeń |
| Obiekty stacji | odcinki, zwrotnice, wykolejnice, sygnalizatory, przejazdy, licznik przestawianych zwrotnic |
| Warstwa zależności | trzy rodzaje: MOR-3, MOR-3E, E (§ 2) |
| Blokady | Eap94, Eap05, Eac, Eac95, SHL-12, typ C, samo `Poz` |
| Polecenia | zwykłe, z potwierdzeniem, specjalne, przebiegowe, na sygnał zastępczy |
| Łącze | wymiana danych z Train Driver 2 |

## 2. Trzy systemy pod jednym pulpitem

Rysowanie jest wspólne. Różnice to siedem przełączników:

| | MOR-3 | MOR-3E | E |
|---|---|---|---|
| Przebiegi manewrowe | tak | **nie** | tak |
| `SZ` | tak | **nie** | tak |
| `NSZ` (sygnalizator ze wskaźnikiem W24) | tak | nie | nie |
| `ZD` | tak | tak | nie |
| Sygnały | wszystkie | tylko podstawowe (bez prędkości pośrednich) | wszystkie |
| Odróżnia brak kontroli od rozprucia (i ma `KSUK`) | tak | tak | **nie** – wolna zwrotnica bez kontroli to „Rozprucie” |
| Dokładniejsze alarmy o przepalonych żarówkach | tak | tak | nie |
| Wskaźnik `StZal` | jest | jest | nie ma |

Siódmy przełącznik (`RequireNO`, włączony tylko w E) jest zapisany, ale program nigdzie go nie używa.

## 3. Barwy

| Barwa | RGB |
|---|---|
| szary (spoczynek) | 128/128/128 |
| srebrny (opisy, zaznaczenie) | 191/191/191 |
| zielony | 0/255/0 |
| żółty | 255/220/0 |
| czerwony | 255/0/0 |
| ciemnoczerwony | 128/0/0 |
| różowy | 255/0/255 |
| turkusowy | 0/255/255 |
| pomarańczowy (podświetlenie obiektu polecenia) | 192/128/0 |
| licznik: tło / cyfry | 0/80/160 / 255/191/0 |
| tło obrazu | czarne; **32/32/32, gdy program czeka na cel jazdy na `SZ`** |

Opisy: semafory żółte, tarcze i koniec przebiegu manewrowego turkusowe, odcinki i zwrotnice srebrne.

### 3.1. Odcinek (pierwszy pasujący wiersz wygrywa)

| Stan | Barwa |
|---|---|
| nieznany | biały |
| usterka | miga biały / czerwony |
| zajęty | czerwony |
| po zerowaniu licznika osi | ciemnoczerwony |
| w trakcie zwalniania | różowy |
| w przebiegu pociągowym | zielony |
| w przebiegu manewrowym | żółty |
| droga ochronna | żółty; na rozjeździe szary |
| wolny | szary |

### 3.2. Zwrotnica

| Stan | Barwa |
|---|---|
| nieznany | biały |
| rozpruta | miga czerwony / tło |
| brak kontroli | miga biały / tło |
| zamknięta (w przebiegu, w ochronie) | barwa odcinka; wolny fragment w ochronie – żółty |
| zatrzymana (`Stop`) | barwa odcinka albo różowy |

### 3.3. Sygnalizator (kolejność jak w programie)

| Stan | Barwa |
|---|---|
| nieznany | biały |
| zastępczy | miga biały / tło |
| sygnał na jazdę pociągową | zielony |
| sygnał manewrowy | żółty |
| usterka | miga czerwony / szary |
| zastopowany | różowy |
| utwierdzony w przebiegu (stój) | czerwony |
| ochrona boczna | ciemnoczerwony |
| stój | szary |

### 3.4. Strzałka blokady

| Stan | Samoczynna | Półsamoczynna (Eap05) |
|---|---|---|
| brak kierunku | szara | szara |
| żądanie, ustawianie | miga żółta | miga sam grot, żółty |
| kierunek ustawiony | żółta | żółta |
| podany sygnał na szlak | SHL-12: grot zielony | grot żółty, trzon czerwony |
| szlak zajęty | lampka czerwona | czerwona |
| zatrzymana (`Stop`) | różowa | – |
| usterka | miga biała / czerwona | miga biała / czerwona |
| nieznany | biała | biała |

**Lampka przy strzałce**
- Blokada samoczynna: zielona – szlak wolny i można zwolnić albo zmienić kierunek; czerwona – szlak niewolny; ciemnoczerwona – odcinek po zerowaniu; przy ustawianiu zgaszona.
- Blokada półsamoczynna (Eap05): zielona po stronie przyjmującej, gdy pociąg wjechał w całości (jest `Ko`).

### 3.5. Wskaźniki na obrazie

- **`A` / `V` – napięcie nastawcze:** oba szare – wyłączone; `V` zielone – załączone; `A` ciemnoczerwone – przestawia się zwrotnica; `A max` jasnoczerwone – przestawia się najwięcej zwrotnic naraz, ile stacja dopuszcza. Menu: `NN` (z potwierdzeniem), `oNN`.
- **`StZal`:** w SPE stale szary, żadnych stanów. Kliknięcie daje jedno polecenie `Stój` – **wszystkie sygnalizatory stacji na „stój”**. Jak wygląda awaria komputera w prawdziwym MOR – nie wiadomo.
- **Licznik:** rośnie o 1 po każdym poleceniu specjalnym, osobny dla stacji.

### 3.6. Przejazdy

- Obsługiwany: **otwarty różowy, w ruchu miga różowy, zamknięty szary**, nieznany biały.
- SSP: ostrzeganie wyłączone szary, włączone żółty, usterka miga biały / czerwony, nieznany biały.

### 3.7. Okno komunikatów

Czas bordowy, treść czarna; rodzaj `INFO` zielony, `POL` turkusowy, `DIAG` żółty, `TEST` czarny. Alarmy: sprzętowe – biały tekst na czerwonym, obsługowe – żółty tekst.

## 4. Sygnalizatory i końce przebiegów

Osobne symbole: semafor, semafor z sygnałem manewrowym, semafor wjazdowy, tarcza manewrowa, koniec przebiegu manewrowego („chlebek”), koniec przebiegu pociągowego oraz **„sygnalizator końcowy” – prostokąt zamiast trójkąta**:
- sam prostokąt: kończy przebieg pociągowy i manewrowy, żadnego nie zaczyna;
- prostokąt z grotem: to samo, ale **zaczyna przebiegi manewrowe** (sygnały „stój” i manewrowy).

Nazwany jak semafor (`sem…`), nie ma `SZ`. Takie działanie pasuje do tarczy zaporowej.

## 5. Polecenia

Rodzaj: **z** – zwykłe, **p** – z potwierdzeniem, **s** – specjalne (osobne okno i licznik).

| Obiekt | Polecenia |
|---|---|
| Sygnalizator | z: `Stój`, `Stop`, `ZCZ`, `oZCZ` · p: `oStop` · s: `ZD` · `SZ`, `NSZ` – własna procedura (§ 6) |
| Zwrotnica, wykolejnica | z: `Plus`, `Minus`, `Stop`, `Zmk`, `KSUK` · p: `oStop`, `oZmk` · s: `KSR`, `PlusBZ`, `MinBZ`, `ZeroLO` |
| Odcinek | z: `Zmk` · p: `oZmk` · s: `ZeroLO` |
| Przejazd obsługiwany | z: `Otwórz`, `Zamknij` · s: `AOP` |
| Przejazd SSP | s: `OsMan`, `oOsMan`; strefa: `AZP`, `AZN`, `Zero` |
| Eac | z: `Wbl`, `oWbl`, `Pzk`, `Zwbl` · s: `Stop`, `AZK` |
| Eac95 | jak Eac, do tego s: `oStop` |
| SHL-12 | z: `Wbl`, `oWbl`, `Pzk`, `Zwbl`, `ZKB`, `oZKB`, `Poz` · s: `PZZ`, `ZeroLO`, `ZerS`, `Stop`, `oStop`, `AZK` |
| Eap94 | z: `Wbl`, `oWbl`, `Poz`, `Ko` · s: `dKo`, `dPo` |
| Eap05 | z: `Wbl`, `oWbl`, `Poz` · s: `dZK`, `AWbl`, `AZWbl` |
| Typ C | z: `Poz`, `Ko`, `Po` · s: `dKo`, `dPo` |
| Samo `Poz` | z: `Poz` · s: `dPoz` |
| Menu przebiegu | `Pociąg`, `Manewr`, `oKOOP` |

`KSR` kasuje rozprucie, `KSUK` – sygnalizację utraty kontroli; oba działają dopiero po powrocie kontroli.

**Nie ma w kodzie SUK:** `OsMan`, `oOsMan`, `AZP`, `AZN`, `Zero`, `ZerS`, `PZZ`, `dZK`, `AWbl`, `AZWbl`, `oKOOP`, `KSUK`, `dPoz`. Sprawdzono tylko, czy występują skróty, a nie czy działają pod inną nazwą. Przed dodaniem każdego trzeba ustalić znaczenie w Ie-104 albo z właścicielem.

## 6. Droga polecenia

1. Wybór w menu. Przycisk jest nieczynny, gdy warunek nie jest spełniony, dyżurny nie jest zalogowany albo stacja nie ma uprawnienia do obsługi.
2. `p` i `s` – okno potwierdzenia; przy `s` obiekt jest podświetlony na pomarańczowo.
3. Ponowne sprawdzenie warunku. Niespełniony – alarm „Polecenie odrzucone – SS…”; rezygnacja też zostawia wpis.
4. Wykonanie i komunikat `POL` o przyjęciu; odrzucenie przez komputer zależności ma w treści `StZal` zamiast `SS`.

**`SZ` i `NSZ`:** wybór w menu → tło obrazu szarzeje i pojawia się prośba o cel → kliknięcie sygnalizatora docelowego → komunikat „Deklarowana jazda na SZ do…” → okno z przeszkodami na drodze i potwierdzeniem → tło wraca do czerni.

## 7. Czego SPE nie wyjaśnia

- wyglądu MOR-2zs i osobnego wyglądu MOR-3;
- znaczenia `01` w rogu ekranu;
- stanów `StZal` przy awarii.

## 8. Przeklikane na żywo (LCS Ozorków, 2026-12-14)

**Pasek**
- Wysokość 28, przyciski: `Menu` 44, `Sem`…`Odc` po 36, `Komunikaty` i `Alarmy` po 70, obraz 75 punktów. Wklęsłe są tylko w chwili kliknięcia – po niczym nie widać, które opisy są schowane ani które okno jest otwarte.
- `Tm` chowa także opisy końców przebiegów manewrowych (`1k`), `Zwr` także wykolejnic (`Wk11`). Numerów torów i km przejazdów nic nie chowa.
- `Menu`: `Plik`, `Widok`, `Połączenie` (z podmenu), `Usterki`, `Ustawienia`; tło jak pasek.

**Menu obiektu**
- Otwiera się ok. 14 punktów w prawo i w dół od obiektu, na torze – od miejsca kliknięcia. Kolumna szerokości ok. 62, wiersze po 23, nagłówek 29 z czerwonym `x`. **Nazwy obiektu w nagłówku nie ma**; obiekt wskazuje różowa ramka 255/0/255 grubości 1: przy zwrotnicy pionowa 17 × 25 od punktu rozjazdu w stronę odgałęzienia (16 nad torem po stronie skosu, 8 pod), menu przylega do jej prawego dolnego rogu (8 w prawo, 2 w dół), na torze pozioma 33 × 17 na osi toru (zrzuty właściciela 2026-12-15).
- Esc i klik w puste miejsce menu nie zamykają; zamyka `x`, polecenie albo klik w inny obiekt.
- Wykolejnica sprzężona z rozjazdem otwiera jego menu; ramki są na obu.
- Przy poleceniu niedostępnym napis jest szary, niepogrubiony. Dostępne specjalne – czerwone 255/0/0.
- `A`/`V`: menu `NN`, `oNN` otwiera się prawym przyciskiem; lewy nic nie robi.
- Licznik (niebieskie pole, żółte cyfry, np. `00312`) liczy polecenia specjalne (właściciel 2026-12-15). Menu blokady: `Wbl`, `oWbl`, `Poz`, `Ko`, `dKo`, `dPo`, `A…` (dalej ucięte na zrzucie).

**Przebieg**
- Początek: ramka i menu sygnalizatora. Klik w koniec: to menu znika, przy końcu pojawia się `Pociąg` / `Manewr` (tylko rodzaje możliwe dla tej pary) i `oKOOP`, a drogę pokazują turkusowe linie przerywane po obu stronach toru.
- **Przeklikane 2026-12-15 (A → N, Ozorków):**
  - Menu semafora wjazdowego bez przebiegu: `Stój`, `Stop` czynne; `oStop`, `ZCZ`, `oZCZ`, `ZD` szare; `SZ` czerwone. (Na Chociszewie kolejność inna: `Stój`, `Stop`, `oStop`, `SZ`, `ZCZ`, `oZCZ`, bez `ZD`.)
  - Gdy menu sygnalizatora jest otwarte, **każdy następny klik** (sygnalizator, odcinek) jest traktowany jako wskazanie końca. Para bez zdefiniowanego przebiegu (np. A → D1 Chociszew) – menu po prostu przeskakuje na kliknięty sygnalizator jako nowy początek, bez komunikatu.
  - Przy otwartych przejazdach na drodze `Pociąg` jest widoczny, ale szary; klik w niego nic nie robi, alarmu brak. Po zamknięciu przejazdów `Pociąg` czarny, pogrubiony.
  - Po `Pociąg`: brak okna potwierdzenia, licznik się nie zmienia, komunikatów brak. Turkusowa przerywana droga zostaje do ułożenia, potem: tory w przebiegu ciągła zieleń (bez osobnej barwy „ustawiania”), semafor początkowy zielony, końcowy czerwony, semafory przeciwne na drodze i w ochronie (E, F, D) jednolicie ciemnoczerwone ok. 128/0/0 (zmierzone na pikselach; „jaśniejszy środek” był złudzeniem zmniejszonego zrzutu), stale (nie migają). Tarcza `Tm1` wewnątrz drogi bez zmian.
  - Z ułożonym przebiegiem: menu A – `Stój`, `ZCZ` czynne, `Stop` szare. Menu odcinka w przebiegu – `Zmk` czynne, `oZmk`, `ZeroLO` szare (zwolnienia z odcinka nie ma). Menu zwrotnicy w przebiegu – `Plus`/`Minus` szare, czynne `Stop` i `Zmk`; dalej `oStop`, `oZmk`, `KSR`, `KSUK`, `PlusBZ`, `MinBZ`… szare.
  - `Stój` na A: semafor czerwony, droga dalej zielona (utwierdzona); w menu A `Stop` znowu czynny (czarny – czerwień na pierwszym zrzucie to złudzenie zmniejszenia). `Stop` wykonuje się od razu, bez okna i bez zmiany licznika; semafor różowy. **`oStop` jest fioletowy i wymaga potwierdzenia**: okno „Oz_A : oStop” z przyciskiem `Potwierdź`.
  - `ZCZ` (bez okna potwierdzenia, licznik bez zmian): **cała droga różowa 255/0/255** na czas odliczania, potem tory szare, semafory przeciwne wracają do zwykłego wyglądu. Zwolnienie po ok. 2 min (między 100 a 142 s – pewnie 120 s).

**Potwierdzenia**
- Małe okno w miejscu menu z tytułem „stacja_obiekt : polecenie”. Przy `oStop` przycisk `Potwierdź` czynny od razu, przy `ZD` – `Wykonaj`, nieczynny tuż po otwarciu (jak długo, nie zmierzono). Adresu nie wpisuje się ponownie. Przy `SZ` pod symbolem sygnalizatora jest małe pomarańczowe pole; przy `ZD` sygnalizator ma tylko barwę swojego stanu. Torów nic nie podświetla.
- `SZ`: tło szarzeje, prośba „Wskaż sygnalizator docelowy”, potem okno z listą przeszkód z polami do zaznaczenia i `Wykonaj`.
- Rezygnacja z `SZ` daje alarm „Polecenie odrzucone – SS: polecenie anulowane przez operatora” i wpis `ALRO` (czerwony) w komunikatach.

**Alarmy:** wiersz pogrubiony, czerwone tło tylko pod tekstem; obsługowy żółty. Potwierdzony alarm bez trwającej przyczyny **znika** z okna.
