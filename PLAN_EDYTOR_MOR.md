# Edytor zobrazowania dla MOR – plan

Stan: **EM1 i EM2 zrobione 2026-12-14** (§ 7); **EM3 zrobiony 2026-12-14**, symbole do zatwierdzenia przez właściciela (`zrzuty/em3_mor1_wzor_i_wynik.png`); **EM4 zrobiony 2026-12-15** (przejazdy w trzech odmianach, strzałka blokady nad torem, wskaźniki stacji, ikona nastawni, klocki: głowica trzytorowa i komplet wskaźników), **zatwierdzony przez właściciela 2026-12-15** (`zrzuty/em4_mor1_wzor_i_wynik.png`); **odstępy SBL w MOR-1 zrobione 2026-12-15** (§ 7, do oceny właściciela, `zrzuty/mor1_odstepy_sbl_wzor_i_ez.png`); EM5 czeka na zgodę. Właściciel: „plan edytora zobrazowania dla MOR” (z pięcioma zrzutami SPE, stacja LCS Ozorków). Wygląd i obsługę pulpitu opisuje `PLAN_ZOBRAZOWANIE_MOR.md`, stany i barwy – `Zrodla/SPE_notatki.md`. Ten plan dotyczy tylko **rysowania obrazu**. Pytania – § 9.

## 0. Propozycja w skrócie

1. **W obecnym edytorze, `EdytorZobrazowania2`** (decyzja właściciela 2026-12-14: „w obecnym edytorze, ale musisz dobrze przemyśleć, aby nie mieszały się style”). Styl wybiera się przy tworzeniu pliku; jeden plik ma jeden styl – § 2a.
2. **Dlaczego:** przypinanie do UT, tablica przebiegów, blokady, obiekty SimRail i eksport do symulatora nie zależą od wyglądu. Osobny edytor powieliłby ok. 10 tys. wierszy. JZH dostał własny, bo tam rysuje się kostki, a nie tory.
3. **Największa zmiana: skosy.** Nasz edytor zna tylko 45°, a MOR rysuje rozjazdy stromo, 1 : 2 (8 j. w poziomie na 16 j. w pionie).
4. Zaczynamy od **MOR-1**. MOR-2zs dostanie własny zestaw symboli, gdy będzie wzór. MOR-3 nie ma osobnego stylu (decyzja właściciela 2026-12-16) – rysuje się stylem MOR-1.
5. Obraz rysuje człowiek. Edytor niczego sam nie generuje.

## 1. Wzór ze zrzutów

Pliki w `zrzuty/wzory/`:

| Plik | Co pokazuje |
|---|---|
| `MOR_SPE_Ozorkow_1_menu_zwrotnicy.webp` | stan zasadniczy, menu zwrotnicy, puste okno alarmów |
| `MOR_SPE_Ozorkow_2_przestawianie.webp` | zwrotnica w trakcie przestawiania, `A max` |
| `MOR_SPE_Ozorkow_3_wybor_przebiegu.webp` | planowana droga (turkusowe linie), menu `Pociąg` / `oKOOP` |
| `MOR_SPE_Ozorkow_4_przebieg_i_SZ.webp` | przebieg utwierdzony, ochrona boczna, szare tło przy `SZ` |
| `MOR_SPE_Ozorkow_5_przeszkody_SZ.webp` | okno przeszkód przed podaniem `SZ` |

Wymiary w j. (1 j. = 1 piksel przy powiększeniu 1; zrzuty są pomniejszone z 2560 na 2000):

| Element | Wymiar |
|---|---|
| Komórka siatki | 8 × 8; opisy w rzędach co 16 |
| Odstęp torów | 64 (na zrzutach), na bocznych 32 lub 48 |
| Tor | linia 3; bez kontroli – cienka przerywana |
| Skos | 1 : 2 stromo, a także 45° |
| Rozjazd | w osi dwie przerwy po 1 j.: w węźle i 16 dalej na ramieniu poziomym; ramię, do którego zwrotnica nie prowadzi, odsunięte o 16 (zmierzone 2026-12-14, zastępuje „pole 24”) |
| Tor bez kontroli | linia ok. 1, kreska 3, przerwa 1 |
| Opis nad albo pod torem | wysokość 16, litery 8 × 16 |
| Strzałka blokady | 24 × 32 razem z lampką, nad torem |
| Nastawnia | 32 × 32 |
| `A` `V`, `StZal` | po 48 × 32 |
| Licznik | 56 × 32 |

**Położenie zwrotnicy widać po przerwie:** odgałęzienie, do którego zwrotnica *nie* prowadzi, jest odsunięte od osi. Przy `Minus` dochodzi odgałęzienie, a przerwa jest na wprost. W trakcie przestawiania odsunięte są oba (zrzuty 1–3).

## 2. Co zostaje bez zmian

Przypinanie do UT (F8), „Do wyjaśnienia”, tablica przebiegów, blokada stacyjna, zwrotnice sprzężone, obiekty gry, cofanie, klocki własne, prowadnice rzędów, wycinki, PNG i druk. Pliki EbiScreen zostają bez zmian w wersji 2. Plik MOR ma wersję 3 i pole `Wyglad` – § 2a.

## 2a. Rozdzielenie stylów (wymaganie właściciela)

**Zasada: jeden plik zobrazowania = jeden styl.** Stylu nie ma przy obrazie ani przy symbolu, więc mieszanki nie da się zapisać. Dwie stacje na jednym obrazie MOR są w porządku, obraz MOR i obraz EbiScreen w jednym pliku – nie.

**Plik mówi, co to jest, a styl – jak wygląda.** W pliku zostaje „semafor A z sygnałem manewrowym, na torze 1”. Kształt, barwę, grubość, czcionkę i miejsce opisu daje wyłącznie styl.

### Gdzie style mogłyby się pomieszać

Miejsca sprawdzone w dzisiejszym kodzie:

| Miejsce | Dziś | Zabezpieczenie |
|---|---|---|
| Barwy, grubości i czcionki | stałe w trzech plikach: `PulpitSymbole`, `PanelView`, `ObrView`; szary w edytorze jest inny niż na pulpicie | wszystko z obiektu stylu; rysowanie nie ma własnych stałych wyglądu |
| Paleta i klawisze 1–9 | jedna lista | osobna lista w każdym stylu; widać tylko symbole bieżącego |
| Kąty pióra, przesuwania i skali | 45° na stałe | zestaw kierunków ze stylu |
| Domyślne opisy, strefy, rozmiary | stałe | ze stylu |
| **Własne klocki** | jeden plik `klocki_zobrazowania.json` | klocek ma zapisany styl; na liście tylko klocki bieżącego. Dotychczasowe klocki to EbiScreen |
| **Kopiuj / wklej** | schowek zostaje po otwarciu innego pliku | schowek pamięta styl; wklejenie do innego – odmowa z wyjaśnieniem |
| **Dołącz zobrazowanie** | przyjmuje każdy plik | inny styl – odmowa |
| Szkic z UT, obrazy z gry | układ EbiScreen | w MOR wyłączone, dopóki nie powstaną dla MOR |
| **Starsza wersja edytora** | pominęłaby nieznane pole i przy zapisie skasowała styl | plik MOR ma **wersję 3**; starszy edytor już dziś odmawia otwarcia nieznanej wersji. Pliki EbiScreen zostają w wersji 2 |
| Nieznany styl w pliku | – | błąd i odmowa, **nigdy** cichy powrót do EbiScreen |
| Podgląd, PNG, druk, pulpit | podgląd i pulpit mają wspólny kod, edytor rysuje tory osobno | wszystkie biorą ten sam obiekt stylu |
| Pulpit SUK | jeden rysunek `display` | `display` niesie nazwę stylu; pasek, menu i komunikaty wybiera ten sam styl |

### Budowa

- **`Styl`** ma dwie części: zasady bez rysowania (kierunki, siatka, paleta, opisy, strefy, kontrole F7) w `Lcs.Model` oraz rysowanie (symbole, barwy, czcionki) wspólne dla edytora i pulpitu.
- **Każdy styl w osobnym pliku**: EbiScreen, MOR-1, później MOR-2zs. Wspólna jest tylko geometria bez wyglądu. MOR-2zs nie dziedziczy po MOR-1; jeśli coś ma być takie samo, oba wołają wspólną funkcję. MOR-3 to system pod MOR-1, nie styl (2026-12-16).
- **Brak domyślnego stylu w rysowaniu.** Symbol, którego styl nie zna, daje widoczny znak błędu i uwagę F7, a nie kształt z innego stylu.
- **Styl wybiera jedno miejsce** – przy otwarciu pliku. Reszta programu nie pyta „czy to MOR”, tylko prosi styl o kształt albo zasadę.
- **Na pasku tytułu i w palecie** stale widać nazwę stylu, np. `MOR-1`.

### Zmiana stylu

Nie ma przełącznika w otwartym pliku. Jest polecenie „Utwórz kopię w innym stylu…”: nowy plik obok, oryginał bez zmian. Przypięcia i przebiegi przechodzą, a edytor wypisuje skosy do poprawienia i symbole, których nowy styl nie ma.

### Dowody, że style się nie mieszają

Sprawdzane automatycznie w teście edytora:

1. Obrazy EbiScreen kilku stacji są identyczne co do piksela z obrazami sprzed zmian, po **każdym** etapie.
2. Plik EbiScreen otwarty i zapisany ma tę samą treść co przedtem.
3. Otwarcie MOR, potem EbiScreen i znowu MOR daje te same obrazy – nic nie zostaje w pamięci.
4. Wklejenie, klocek i dołączenie między stylami – odmowa.
5. Plik w wersji 3 otwierany dzisiejszym odczytem – odmowa; nieznany styl – odmowa.
6. Każdy styl rysuje każdy symbol ze swojej palety, bez znaku błędu.
7. W kodzie poza plikami stylów nie ma nazw stylów (wyjątek: miejsce wyboru).

## 3. Rysowanie torów

1. **Pióro (T)** w wyglądzie MOR ma kierunki: poziomo, pionowo, 1 : 2 i 45°. Domyślnie wybiera 1 : 2, a 45° dopiero przy wyraźnie płaskim ruchu myszy.
2. **Skos 1 : 2 zmienia wysokość co 16 j.** Rzędy torów muszą więc leżeć w odstępach podzielnych przez 16. Prowadnice rzędów ustawiają się same co 64 j., do zmiany.
3. **Rozjazd powstaje sam**, jak dziś, gdy pióro zacznie się na torze. Edytor pilnuje, żeby pole 16 j. nie nachodziło na sąsiedni rozjazd albo sygnalizator.
4. **Końce skosów są ucięte prosto**, bez stopek i fazek EbiScreen.
5. **Przesuwanie** zachowuje pochylenie skosów tak samo, jak dziś zachowuje 45°.
6. **Skala obrazu:** w MOR tylko taka, po której rzędy dalej są co 16 j.

W kodzie kąt 45° jest zapisany w `ObrGraf`, `ObrSkala`, `ObrPrzypinanie`, `ObrSzkic`, `ObrKlocki`, `ZobTory`, `ObrView` i w wycinaniu rozjazdów pulpitu. Zmiana polega na podaniu tym miejscom **zestawu dozwolonych kierunków** z wyglądu. Dla EbiScreen zestaw jest dzisiejszy, więc wynik się nie zmienia.

## 4. Paleta MOR

| Symbol | W SUK dziś | Zmiana |
|---|---|---|
| Semafor wjazdowy | semafor, odmiana wjazdowy | sam trójkąt |
| Semafor (tylko pociągowy) | jest | trójkąt; ten sam kształt co wjazdowy |
| Semafor z sygnałem manewrowym | jest | trójkąt z grotem |
| Tarcza manewrowa | jest | grot |
| Koniec przebiegu manewrowego | PK, mały trójkąt | **chlebek nad albo pod torem**, nazwa `1k`, przypięty do PK w UT |
| Sygnalizator końcowy (prostokąt; z grotem) | **brak, także w UT** | nowy symbol i nowy rodzaj w edytorze UT – § 9 pyt. 2 |
| Zwrotnica | powstaje sama | numer nad albo pod torem, podwójna jako `22ab` / `22cd` |
| Wykolejnica | jest | pionowa kreska w przerwie toru |
| Koniec toru | kozioł | klamra `[` / `]` |
| Peron | jest | trzy odmiany: krawędź u góry, u dołu, z obu stron; napis w środku |
| Przejazd stacyjny | jest | linia z „Y”, w miejscu toru przerwa; nad nią kilometr i `LX1` |
| Przejazd bez zależności | jest jako przejazd | ten sam kształt cienką linią przerywaną |
| Przejazd SSP | wg Ie-104 | słupki z sygnalizatorami nad i pod torem, czujniki jako dwa kwadraty |
| Strzałka blokady | w osi toru | **nad torem**, z lampką |
| Opis odcinka | na żądanie | stale widoczny, np. `JT1` |
| Numer toru | jest | w przerwie toru, np. `3a` |
| Nazwa sąsiada, napis | jest | czcionka znakowa; także rozstrzelony, np. „Plac ładunkowy” |
| Nastawnia | jest | podwójna ramka z kreską i kropką |

**Nowe: wskaźniki stacji.** Wstawia się je na obraz i przypisuje do posterunku. Na jednym obrazie może być kilka stacji, każda z własnym kompletem:

- **nazwa z kreską życia** (żółta);
- **`A` / `V`** – napięcie nastawcze;
- **`StZal`** – tylko gdy stacja ma komputer zależności;
- **licznik poleceń specjalnych**;
- **wzorzec RGB** – jeden na obraz.

Na zrzutach Chociszew nie ma `StZal`, a Ozorków ma. Każda stacja może więc mieć inny system, dlatego o `StZal` decyduje posterunek, nie cały obraz.

**Klocki:** koniec szlaku (strzałka nad torem, semafor wjazdowy, opis odcinka, nazwa sąsiada), skos między rzędami, głowica trzytorowa, komplet wskaźników stacji. Odstępy SBL i pole numeru pociągu zostają, w prostszym kształcie.

## 5. Opisy

- Miejsce domyślne: 16 j. nad albo pod osią toru, środkiem przy symbolu. Spacja przerzuca na drugą stronę.
- Barwy ustawia rodzaj opisu: semafor żółty, tarcza i chlebek turkusowe, reszta srebrna.
- Opisy trzymają się kolumn co 8 j., więc litery stoją równo jak na wzorze.
- **Czcionka:** SPE używa Fixedsys Excelsior. Przed dołączeniem trzeba sprawdzić licencję. Do tego czasu systemowa o podobnych wymiarach.

## 6. Okno, Sprawdź, podgląd

- **Nowe zobrazowanie** pyta o styl: EbiScreen albo MOR-1. Pozycja MOR-2zs dojdzie z wzorem; MOR-3 to nie styl, tylko system pod MOR-1. Kolejne obrazy w pliku mają ten sam styl.
- **Inny styl dla istniejącej stacji:** kopia pliku – § 2a.
- **Sprawdź (F7)**, dodatkowo w MOR: skos inny niż 1 : 2 lub 45°, rząd poza wielokrotnością 16, rozjazdy za blisko siebie, nachodzące opisy, posterunek bez kompletu wskaźników, chlebek bez PK.
- **Podgląd (F9)** z przełącznikiem stanu: zasadniczy, przestawianie zwrotnicy, planowana droga, przebieg pociągowy, manewrowy, ochrona boczna, zajętość, tło przy `SZ`, brak danych. Podgląd i pulpit rysuje **ten sam kod**.
- **Strefy zarezerwowane:** pasek u góry i okno komunikatów u dołu zamiast panelu Polecenia / Historia.

## 7. Etapy

Wymaga etapu **M1** z `PLAN_ZOBRAZOWANIE_MOR.md` (wydzielenie wyglądu bez zmian na pulpicie).

| Etap | Zakres | Gotowe, gdy |
|---|---|---|
| **EM1** | rozdzielenie stylów (§ 2a): obiekt stylu, EbiScreen jako pierwszy i jedyny styl, wersja 3, klocki, schowek, dołączanie, kierunki ze stylu | dowody 1, 2, 4, 5 i 7 z § 2a; **żadnej widocznej zmiany** w edytorze |
| **EM2** | styl MOR-1: tory, skosy 1 : 2 i rozjazdy MOR (trzy położenia) | próbny układ zgodny ze wzorem; dowody 1–7 |
| **EM3** | sygnalizatory, chlebek, opisy, perony, wykolejnica, koniec toru | właściciel zatwierdza zrzut symboli obok wzoru |
| **EM4** | przejazdy, strzałka blokady, wskaźniki stacji, klocki | jak wyżej |
| **EM5** | Sprawdź, podgląd stanów, zmiana wyglądu na kopii, README | właściciel rysuje w całości jedną stację |
| **EM6** | sygnalizator końcowy: UT, edytor, zależności | po odpowiedzi na § 9 pyt. 2 |

Po EM2 można już próbować rysowania. Symbole próbne pokazuje sztuczny układ testowy ze wszystkimi elementami, a nie kopia stacji z SPE. Po każdym etapie: dowody z § 2a, testy edytora, zrzut i obejrzenie przez właściciela.

**EM1 zrobiony 2026-12-14** (zgoda właściciela „Tak, zacznij”). EbiScreen jest pierwszym i jedynym stylem; w edytorze i na pulpicie nic się nie zmieniło.

- **Trzy pary plików, po jednym na styl:** `Lcs.Model/Style/**/ObrStyl*.cs` (kierunki, siatka, paleta, klocki, opisy, strefy), `LcsWidzew/UI/Style/**/PulpitStyl*.cs` (barwy, czcionki, symbole – pulpit i edytor), `Lcs.EdytorZobrazowania2/Style/**/StylRysunku*.cs` (różnice edytora: odcień toru, rozmiary opisów, ikony). `PulpitSymbole` już nie ma; geometria bez wyglądu – `PulpitGeometria`. Wspólna klasa leży w `Style/`, każdy styl w swoim podfolderze (`Style/EbiScreen/`, `Style/Mor1/`, tam też obudowa `ObudowaMor1`). Nowy styl = nowy podfolder w każdym z trzech projektów, trzy nowe pliki i wpis na listach `wszystkie`.
- **Plik:** `wyglad` + wersja 3; EbiScreen zostaje w wersji 2 bez wpisu. Nieznany styl – odmowa w edytorze, na pulpicie i w `zob_do_suk.py` / `zob_strony.py`.
- **Dowody:** PNG 8 stacji i 47 zrzutów testu edytora – te same piksele co przed zmianą, poza miejscami, w których dwa uruchomienia starej wersji też się różnią; 4 zrzuty pulpitu – różni się tylko miganie symbolu kontrolnego; 91 plików z `projekty_ut` zapisuje się bajt w bajt jak w starej wersji; 2 mln losowych prób kierunków – bez różnic; test edytora `błędów: 0` (nowy `Test.Style.cs`), selftest 25 z 26, zależności 5 z 5.
- **Zostało na EM2:** `ObrSkala` (przeskalowanie), `ObrSzkic` i wybór punktu dzielenia toru w `ObrPrzypinanie` nadal liczą tylko 45°; w `PanelView` są jeszcze grubości i kształty rysowane wprost (strzałka blokady, zamknięcia, ramki) – etap pulpitu M2. Dowodu 3 (MOR → EbiScreen → MOR) nie da się sprawdzić przed drugim stylem. Nazwa stylu na pasku i w palecie pokaże się, gdy style będą dwa.

**EM2 zrobiony 2026-12-14** (zgoda właściciela „Tak, zacznij MOR-1”). Styl MOR-1: tory, skosy 1 : 2 i 45°, rozjazdy (także na załamaniu toru) w trzech położeniach, numery zwrotnic i torów, opisy odcinków, napisy.

- Zasady – `ObrStyl.Mor1.cs`, rysowanie – `PulpitStyl.Mor1.cs`, edytor – `StylRysunku.Mor1.cs`. Przeskalowanie, szkic i dzielenie toru liczą już kierunki ze stylu.
- „Nowy…” pyta o styl. MOR-1 ma osobny plik `<układ>.mor1.zob.json`, zobrazowanie EbiScreen tej samej stacji zostaje.
- Porównanie ze wzorem: `zrzuty/em2_mor1_wzor_i_wynik.png`; okno edytora `em2_mor1_edytor.png`, pulpit `em2_mor1_pulpit.png`.
- Dowody: 8 stacji EbiScreen co do piksela jak przed zmianą, pliki `.zob.json` bez zmian, pulpit różni się tylko migającą kropką, MOR → EbiScreen → MOR te same piksele (`Test.Mor1.cs`).
- Czego nie ma: rozjazd krzyżowy i skrzyżowanie w rysunku MOR; sygnalizatory, kozły, perony, przejazdy i blokady (EM3, EM4) – nie ma ich na palecie, na pulpicie w ich miejscu jest czerwony znak. Okno pulpitu (pasek, komunikaty, menu obiektu) ma własną obudowę MOR-1 od 2026-12-14 – `PLAN_ZOBRAZOWANIE_MOR.md` § 5. Litery to Consolas, a nie krój z SPE.
- Niepewne, do sprawdzenia przez właściciela: wygląd rozprucia i braku kontroli zwrotnicy (u nas miga 16 j. toru przy rozjeździe) – na zrzutach SPE tego stanu nie ma.

**EM3 zrobiony 2026-12-14** (zgoda właściciela „Tak, zacznij EM3”). Symbole zmierzone na zrzutach SPE.

- **Paleta:** semafor (1), tarcza (2), chlebek (4), wykolejnica (6), koniec toru (7), peron (9). Odmiany: semafor z sygnałem manewrowym, tylko pociągowy, wjazdowy; peron z krawędzią u góry, u dołu albo z obu stron (PPM lub Właściwości).
- **Chlebek** to PK z układu torowego – koniec przebiegu manewrowego. Stoi po tej stronie toru, po której jest jego opis; przeciągnięcie opisu przenosi go na drugą stronę.
- **Koniec toru** przy torze bez kontroli jest cienki i kropkowany. Poprawiony też sam tor bez kontroli z EM2 – rysował się ciągły.
- **Opisy:** w MOR-1 położenie opisów zwrotnic, sygnalizatorów i wykolejnic z edytora przechodzi na pulpit (`ObrStyl.OpisyNaPulpit`, klucz `lbl`). W EbiScreen pulpit nadal ustawia je sam, jak dotąd.
- **Kod:** nowe składowe `PulpitStyl` (przerwa w torze pod symbolem, pole ramki, opisy, peron, koniec toru) mają w EbiScreen dotychczasowe wartości; odmiany elementów daje `ObrStyl.Odmiany`.
- **Dowody:** 8 stacji EbiScreen co do piksela jak przed zmianą, pulpit różni się tylko miganiem, pliki `.zob.json` bez zmian, testy edytorów `błędów: 0`, selftest 25 z 26, zależności 5 z 5. Zrzuty: `em3_mor1_wzor_i_wynik.png`, `em3_mor1_edytor.png`, `em3_mor1_pulpit.png`.
- **Powtarzacz i tarcza ostrzegawcza** (2026-12-15, wzór ze zrzutu SPE): „·><·” – dwa groty ostrzami do siebie z kropkami, opis żółty; To jak Sp (osobnego wzoru brak).
- **Czego nie ma:** blokady, przejazdy i okna pociągów (EM4). Semafor wjazdowy nie ma znaku końca przebiegu na szlak; pokaże go strzałka blokady (EM4).
- **Przyjęte, do sprawdzenia:** wykolejnica zdjęta z toru jest ciemnoszara jak w EbiScreen – na wzorze tego stanu nie ma.
- **Odstępy SBL (2026-12-15, właściciel: „Szlaki SBL muszę mieć w EZ”, wzór: Będzin i Sosnowiec Główny z KOMPUTERY.pdf):** ten sam element „odstępy SBL” co w EbiScreen, kształt ze stylu (`ObrStyl.Sbl`): pola 80 j. w osi toru, przerwa 2 j., bez kolumny przy krawędzi, nad polem opis 16 j. (nazwa odcinka, np. it3037). Pole najbliżej stacji ciągnie się bez przerwy do semafora wjazdowego; klocek „koniec szlaku” przy odstępach stawia strzałkę 20 j. za polami i semafor 24 j. dalej. Nazwa pola najbliżej stacji stoi nad jego częścią za strzałką blokady (`ObrSymbole.SrodekPolaSbl`, poprawka po zrzucie właściciela). Na obrazie Będzina od B / A do krawędzi jest tylko ok. 180 j. (wzór: ok. 280 j.), więc trzy pola wymagają przesunięcia głowicy albo krótszych pól. Na pulpicie MOR-1 opisy pól są napisami nad polami, numerów semaforów odstępowych nie ma (`PulpitStyl.NumeryOdstepowych`). EbiScreen bez zmian. **Domysł:** przerwa 2 j. (na wzorze ok. 1–2 px) i długość 80 j. dalszych pól – do oceny. Nie sprawdzono na pulpicie z przypiętym szlakiem (zrzut tylko z EZ na kopii Będzina).

## 8. Ryzyka

- **EM1 dotyka rysowania używanego na co dzień.** Najpierw trzeba zapisać w gicie obecne niezatwierdzone zmiany, potem porównywać obrazy kilku stacji przed i po.
- **Szkic z UT i obrazy z gry** układają łączniki pod 45°. W MOR na początku będą wyłączone.
- **Sygnalizator końcowy** to nowy rodzaj w UT i w zależnościach, dlatego jest na końcu i osobno.
- **Licznik poleceń specjalnych** – nie znalazłem go w SUK. Edytor go wstawi, ale działać zacznie dopiero na pulpicie MOR (etap M2).

## 9. Pytania do właściciela

1. ~~W edytorze 2 czy osobny program?~~ **W obecnym edytorze**, style nie mogą się mieszać (2026-12-14) – § 2a.
2. Czy prostokąt zamiast trójkąta to tarcza zaporowa i czy dodać ją do edytora UT?
3. Którą stację narysujesz jako pierwszą? Propozycja: Będzin.
