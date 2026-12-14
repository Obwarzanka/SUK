# SPE – z czego się składa i jak działa (notatki do wyglądu MOR-1)

SPE – Symulator Pulpitów Elektronicznych do Train Driver 2, autor Dawid Muszyński, wersja 0.3.8986. Odczyt 2026-12-14 z pliku programu u właściciela (budowa, nazwy, reguły barw); programu nie zmieniano ani nie klikano.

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
