# Pulpit JZH-111 (IZH-111) – edytor zobrazowania i pulpit

Stan: pierwsza wersja demonstracyjna, 2026-12-11. Właściciel: „osobny program zobrazowania i do uruchamiania pulpitu” na podstawie opisu urządzeń JZH-111 z Beskidzkiej Strony Kolejowej (srk_izh111).

## 1. Zakres

JZH-111 to przekaźnikowe urządzenia stacyjne z gotowych bloków, wprowadzane na PKP na licencji LM Ericsson (prototyp: Olesno Śląskie 1975, największa stacja: Zawiercie 1984–2024). SUK dostaje dla nich osobną gałąź, niezależną od pulpitu komputerowego (EbiScreen):

| Program | Projekt | Co robi |
|---|---|---|
| **EdytorJZH** | `app/Lcs.EdytorJzh` | zobrazowanie pulpitu kostkowego: siatka kostek, paleta, właściwości, pędzel odcinka, kontrola, próba na pulpicie |
| **PulpitJZH** | `app/Lcs.PulpitJzh` | uruchamianie pulpitu: przyciski adresowe i rozkazu, dziennik, instruktor (zajętości, usterki, pociąg) |
| biblioteka | `app/Lcs.Jzh` | model kostek (`*.jzh.json`), połączenia (schemat geograficzny), zależności (logika modułów), rysowanie, okno pulpitu, test logiki |

Gałąź nie korzysta z `station.json`, UT ani komputera zależności LCS – zobrazowanie samo jest „schematem geograficznym” (tak jak w JZH-111 moduły łączy się zgodnie z rozmieszczeniem obiektów na stacji). Połączenie z UT / PUWG 1992 – sprawa otwarta (§ 5).

## 2. Źródła

- Beskidzka Strona Kolejowa, „Urządzenia typu JZH-111” – https://www.bsk.isdr.pl/srk_izh111.php (budowa, moduły, pulpit, obsługa, sygnalizacja).
- **BN-79/3506-33**, norma branżowa „Geograficzny zblokowany system stacyjnych urządzeń zrk typu JZH-111. Wymagania i badania”, 1979 – https://www.dbc.wroc.pl/dlibra/publication/194314/edition/154774 (wskazał właściciel 2026-12-13; przebiegi, zwalnianie, obwody zwrotnic, obsługa i sygnalizacja na pulpicie).
- SPTTiŁ, „Przekazanie urządzeń typu JZH 111” – https://spttil.org.pl/wpisy/urzadzenia-jzh/ (historia, Zawiercie).
- Ie-10 (E18), instrukcja obsługi przekaźnikowych urządzeń srk, 2005 – `ebis/Ie-10.pdf` (kolory przycisków Sz).
- Lewiński, Perzyński, Problemy Kolejnictwa 153 – zasada bloków powtarzalnych i bezpieczeństwa (fail-safe).

Brak instrukcji obsługi ani dokumentacji fabrycznej – wszystko poniżej oznaczone **DOMYSŁ** wymaga potwierdzenia przez właściciela.

## 3. Model

- **Kostka** – komórka siatki: tor (pary punktów na brzegu: środki boków i narożniki; skrzyżowanie = dwie pary), zwrotnica (ostrze, plus, minus), sygnalizator (HSLF semafor wjazdowy, HSL wyjazdowy / drogowskazowy, DSL tarcza; kierunek jazdy, której dotyczy; sygnał manewrowy, W24), szlak, kozioł (opcjonalnie z przyciskiem), przycisk rozkazu, lampka (Uziemienie), licznik (Sz, NSz, Zcz), napis.
- **Każdy przycisk ma własny kolor** (`KolorPrzycisku`, #RRGGBB) – przyciski adresowe (zwrotnica, sygnalizator, szlak, kozioł) i rozkazu; ustawia go projektant w edytorze. Zgodność z wytycznymi: Ie-10 (E18) § 21 ust. 7 pkt 3 – przycisk sygnału zastępczego dla jazdy w kierunku zasadniczym czarny (Sz), w kierunku przeciwnym czerwony (NSz, z W24); bez ustawienia tak się rysują, a inny kolor „Sprawdź” zgłasza jako błąd. Dla pozostałych przycisków JZH-111 wytyczne ani BSK (srk_izh111, srk_przek), ani transportszynowy.pl koloru nie podają – ustala właściciel; puste – czarny. (Typ E wg BSK: przyciski sygnałowe zielone dla przebiegów pociągowych, białe dla manewrowych – nie przeniesione na JZH-111 bez potwierdzenia.)
- Kostki łączą się, gdy ich punkty leżą naprzeciw siebie. Każdy tor należy do **odcinka izolowanego**. Sygnalizator należy do odcinka po stronie dojazdu.
- „Programowanie w gniazdach” modułów: wariant zasadniczy zwrotnicy (plus / minus), sygnał manewrowy semafora, W24.
- **Tablica przebiegów pociągowych** (2026-12-12, `TablicaPrzebiegow.cs`, okno `PrzebiegiOkno`): drogi wyznacza program z układu torów, wariant zasadniczy zaznacza projektant. Zapis w projekcie: `WariantyZasadnicze` (początek, koniec, położenia zwrotnic drogi). Kolejność wyboru drogi: zwrotnice zamknięte STOP i w obsłudze lokalnej → wpis całego przebiegu → wpisy odcinków przebiegu złożonego → wariant zasadniczy zwrotnic → najkrótsza. Manewrowe – bez tablicy.

## 4. Logika (Zaleznosci.cs) – co jest zrobione

Wg BSK:
- przebieg: adres sygnalizatora początkowego + adres końcowego + P / M; przebieg złożony (kilka elementarnych) zadaje się od początku do końca, sygnalizatory pośrednie otwierają się same (tarcza po drodze – Ms2; przy przebiegu pociągowym jej lampka na pulpicie zostaje ciemna – decyzja właściciela 2026-12-12);
- szukanie drogi od modułu początkowego do końcowego, wariant zasadniczy, inny wariant – zwrotnicą zamkniętą STOP;
- sprawdzenie zajętości i utwierdzeń (przebiegi sprzeczne), samoczynne przestawienie zwrotnic, ochrona boczna – bez niej nastawianie się przerywa;
- każda zwrotnica i każdy odcinek – osobna sekcja; zwalnianie kolejne po zajęciu i zwolnieniu odcinka, przy sygnale Stój i zwolnionej poprzedniej sekcji;
- Zcz na sygnalizatorze końcowym – 120 s, lampka miga na biało; manewr – Zw (od razu). Przy dwóch wciśniętych adresach (początek i koniec) rozkaz dotyczy przebiegu między nimi; przy samym początku – komunikat, którego przycisku użyć (2026-12-12);
- STOP / Zw sygnalizatora (sygnał wraca), STOP / Zw zwrotnicy, Ln / Zw, IZ (adres + IZ + „+” / „−”), RZ po doprowadzeniu iglic;
- Sz / NSz (W24) dopóki trzymany przycisk, licznik; S – samoczynność (przebieg zostaje, sygnał wraca), Zw wyłącza;
- pulpit ciemny: powtarzacz bez lampki Stój (zielona / biała, miga przy przepalonej żarówce Stój), szczeliny zwrotnic ciemne – położenie po wciśnięciu adresu, PZ, przy utwierdzeniu, zajętości, STOP; rozprucie – miga czerwono, brak kontroli – obie szczeliny migają biało; czerwona lampka zwrotnicy: STOP i Ln stale, zwarcie doziemne – miga, lampka zbiorcza Uziemienie.

**DOMYSŁY (do potwierdzenia):**
- D1. Ochrona boczna: od nieużywanej nogi zwrotnicy w drodze na zewnątrz; zwrotnica wjeżdżana od nogi – w drugim położeniu, sygnalizator zwrócony ku przebiegowi – chroni (Stój), od ostrza – obie gałęzie dalej. Brak wariantowej drogi ochronnej (OLL) i dróg ochronnych za sygnalizatorem końcowym.
- D1a. Zwrotnica ochronna, do której ochrona boczna dochodzi od obu nóg (żądana w obu położeniach – np. Zawiercie 53 i 66), nie chroni: w każdym położeniu prowadzi ku drodze. Nie jest utwierdzana, ochrony szuka się dalej za jej ostrzem (zwrotnica, sygnalizator zwrócony ku przebiegowi). Wcześniej nastawianie przerywało się po 20 s.
- D1b (decyzja właściciela 2026-12-16, „Tak, szukaj dalej”). Zwrotnica ochronna utwierdzona już jako ochrona innego przebiegu (także przez sprzężenie) w innym położeniu nie chroni – ochrony szuka się dalej za jej ostrzem, jak w D1a. Dzięki temu przebiegi równoległe nie wykluczają się przez wspólną zwrotnicę ochronną (Idzikowice: Z – K i T9 – 1O przez 125).
- D2. Koniec przebiegu pociągowego zwalnia się 20 s po zajęciu ostatniego odcinka i zwolnieniu poprzedniego (BN-79/3506-33 p. 3.1.5 f, od 2026-12-13); dotyczy też wyjazdu na szlak (norma nie robi wyjątku). **Domysł:** nie czeka na zwolnienie ostatniego odcinka – pociąg stoi na torze; manewrowy – tak samo, ale bez opóźnienia.
- D3. Utrata kontroli zwrotnicy przy sygnale zezwalającym cofa sygnał na stałe – przebieg do zwolnienia Zcz / Zw. STOP i Zw przywracają sygnał.
- D4. Przebieg manewrowy (BN-79/3506-33 p. 3.1.6 a, od 2026-12-13): bez ochrony bocznej i bez kontroli zajętości. Zwrotnicy na zajętym odcinku nie da się przestawić (3.1.7 c), więc musi już leżeć właściwie.
- D5. Czas przekładania zwrotnicy 4 s, czas na nastawienie przebiegu 20 s – od 2026-12-13 liczony od ostatniej ułożonej zwrotnicy (D12), ważność IZ 10 s.
- D6. Liczniki: Sz, NSz, Zcz (źródło wspomina tylko licznik sygnału zastępczego).
- D13. Zerowanie liczników osi i amperomierz – § 4h.
- D7. Pomocnicze zwolnienie przebiegu – źródła go nie opisują; nie zrobione.
- D8. Obsługa myszą: przycisk adresowy zostaje „wciśnięty” (zamiast trzymania), kolejny – drugi adres, potem rozkaz; Sz trzyma się przyciskiem myszy.
- D10. Gra bez zajętości odcinka (2026-12-12): odcinek, którego zajętości gra nie podaje, uznaje się za przejechany, gdy pociąg zajął dalszy odcinek, a poprzedni jest zwolniony; na końcu przebiegu – gdy poprzedni jest zwolniony. Gdy gra nie zna żadnego odcinka przebiegu (Zawiercie: Tm71 – K, T21 – Przędzalnia), zostaje Zcz / Zw.
- D11. Sygnał manewrowy gaśnie po zjechaniu taboru z pierwszego odcinka za sygnalizatorem (BN-79/3506-33 p. 3.1.6 c, od 2026-12-13). **Domysł:** gdy ten odcinek jest ostatnim w przebiegu, sygnał gaśnie po zwolnieniu odcinka przed sygnalizatorem.
- D12. Nastawianie przebiegowe (2026-12-13): zwrotnice ruszają kolejno, od końca przebiegu do początku (potwierdził właściciel), po zwrotnicy drogi jej zwrotnice ochronne (**domysł**). Następna rusza, gdy pozwala prąd nastawczy całej stacji: suma prądów z jej rozruchem do 10 A (`GranicaPradu`), czyli najwyżej dwa napędy naraz, drugi ok. 0,4 s po pierwszym – decyzja właściciela „2 na raz”. Limit obejmuje wszystkie przebiegi, + / − i obsługę lokalną; rozkaz ponad limit jest odrzucany z komunikatem, przebieg czeka. Wartości prądów są przyjęte (§ 4h). BN-79/3506-33 p. 3.1.2 b i 4.2.2 wymaga przestawiania „kolejno, a nie jednocześnie”, o prądzie i nakładaniu się ruchów nie mówi – praca dwóch napędów naraz w jednym przebiegu to świadome odstępstwo od ścisłego odczytania.

**Zgodność z BN-79/3506-33 (2026-12-13, właściciel: „Tak, dostosuj”):** zrobione 3.1.2 b (zwrotnice kolejno), 3.1.5 c (sekcja przebiegu pociągowego zwalnia się dopiero przy zajęciu następnej), 3.1.5 f (koniec przebiegu 20 s), 3.1.6 a (manewr bez ochrony bocznej i kontroli zajętości), 3.1.6 c (gaszenie sygnału manewrowego). Próby: `TestLogiki.TestNormy`.

Nadal inaczej niż norma:
- 3.1.5 f, 3.2.1 a – dróg ochronnych za sygnalizatorem końcowym (OLL) nie ma.
- 3.1.4 b – przebiegi manewrowe na ten sam długi tor z przeciwnych kierunków powinny być niesprzeczne; w programie są sprzeczne (wspólny odcinek).

## 4a. Zawiercie (2026-12-11)

`projekty_jzh/Zawiercie.jzh.json` – przerysowanie pulpitu Zawiercia (obraz od właściciela, siatka 72 × 25 jak na obrazie): 105 zwrotnic, 101 sygnalizatorów, 11 szlaków (Łazy t1–t4, Siewierz, Przędzalnia, ZZPB, Myszków 1–2, Góra Wł. 1–2), tory bez zależności (144–152, 124, podstacja) jako zwykłe tory. Zrzuty: `zrzuty/PulpitJZH_Zawiercie.png`, `zrzuty/PulpitJZH_Zawiercie_na_oryginale.png` (nałożenie na oryginał). Kontrola zobrazowania: 0 błędów, 0 uwag.

Uproszczenia (do sprawdzenia przez właściciela):
- Model ma jedną zwrotnicę na kostkę i kąty 45°, więc rozjazdy z połowy kostki przesunięto o pół kostki, a przekątne o innym nachyleniu wyprostowano do 45°.
- Rozjazdy krzyżowe (np. 111, 108, 123, 65, 74, 83, 85, 86, 52, 701) – dwie zwrotnice „ab” i „cd” w sąsiednich kostkach (te same drogi jazdy), wspólny odcinek.
- Wykolejnice (Wk…) pominięte. Tory 12 i 14 (szare, przy koźle na wschodzie) zakończone osobnymi kozłami.
- Numery źle odczytane z obrazu poprawiono 2026-12-12 wg mapy gry i oryginału (§ 4b). Nadane zostały tylko r1, r2, r3 (zwrotnice ręczne). Nałożenie `PulpitJZH_Zawiercie_na_oryginale.png` pokazuje stan sprzed tej poprawki. Odcinki: tory główne i towarowe nazwane numerem toru, pozostałe automatycznie (`o…`).
- Logika: sprawdzone przebiegi (wjazdy A–D, M, N, R, U, W, K, L, wyjazdy E/H/G, H13/H15 → Łazy, T21/T25/S23, manewrowe) nastawiają się. H13/H15 wymagały poprawki D1a (niżej).

## 4b. Gra SimRail (2026-12-12)

- Łącze: `MostGry` (mod SimRailMost, UDP 47130 / 47131), `PolaczenieGry` – zależności liczy pulpit JZH, gra jest „polem”. Odbiór stanów sprawdzony na uruchomionej grze 2026-12-12 (posterunek Zawiercie, 440 obiektów); pierwsza próba poleceń: 2026-12-12 16:49, gra odrzuciła oba przebiegi pociągowe.
- **Przebiegi do gry – poprawione 2026-12-12** (właściciel: „nie działa kompletnie”; przyczyna z dziennika moda: „nie ma przycisku przebiegu pociągowego Zw_Tm43”, „…Zw_Tm7”). Zawiercie w grze ma pulpit Domino: przebieg = przycisk początku, po 1 s przycisk końca, zwrotnic gra sama nie przekłada.
  - Przebieg pociągowy dzielą tylko semafory; wcześniej kończył się na pierwszej tarczy manewrowej po drodze.
  - Przebiegi idą po kolei co 2,5 s (wcześniej odcinki przebiegu złożonego razem – przyciski się mieszały) i nie wcześniej niż 4 s po rozkazie przestawienia i 2 s po meldunku położenia (Domino podaje położenie zadane przed końcem przekładania).
  - Blokady liniowe: stan z `lb` moda w pasku stanu (→ wyjazd, ← przyjazd, ● pociąg, ? żądanie), polecenia Wbl, oWbl, Poz, Zwbl, Po, Ko w menu prawego przycisku na szlaku; nazwa = semafor wjazdowy + `bl`. Przycisków blokady na rysunku nie ma – układ ma ustalić właściciel.
  - Sprawdzone na stanie Zawiercia z tej gry (zrzut z 16:49) i atrapie moda z regułami Domino: 462 z 494 przebiegów pociągowych ma w grze oba przyciski (reszta: ZZPB i Przędzalnia). **Na uruchomionej grze jeszcze nie.**
  - Ograniczenia: koniec manewru na koźle toru bocznego nie ma przycisku w grze (855 z 1240 manewrów ma); Tm54 i Tm55 też nie; przebiegów nastawionych w samej grze pulpit nie pokazuje.
- **Zwrotnice utwierdzone w grze (2026-12-12):** właściciel: „droga przebiegu nie nastawia się przebiegowo”. Dziennik moda z 17:35: 110 leżała w przebiegu nastawionym w grze, więc gra przestawiła 104, 103, 101 i 111cd, a 110 i 108ab nie – przebieg utknął. Pulpit czyta teraz utwierdzenie zwrotnic z gry (`pn`) i odrzuca taki przebieg od razu (także gdy zwrotnica ma dać ochronę boczną w innym położeniu), z numerem zwrotnicy, bez ruszania pozostałych; pojedyncze + / − też. Sprawdzone na odtworzonym stanie, na uruchomionej grze jeszcze nie.
- **Podświetlenie drogi przebiegu (2026-12-12):** właściciel (zrzut pulpitu i gry, R → tor 112): świecił cały odcinek izolowany, więc też gałęzie poza drogą (110 → P4, pion do P114). Teraz w odcinku ze zwrotnicą świeci tylko droga przebiegu, biało i przy zajęciu czerwono; zajęty odcinek bez przebiegu – w całości. Zwrotnice samej ochrony bocznej nie pokazują położenia (widać po PZ, po wciśnięciu adresu i w oknie „Moduły”). `Rysownik.KolorToru`, wszystkie stacje JZH.
- **Przebiegi po ponownym uruchomieniu (2026-12-12;** właściciel: „przebiegi znikają co jakiś czas”**):** pulpit po uruchomieniu, „Od nowa” i ponownym włączeniu „Gra” zaczynał pusty, choć gra dalej trzymała przebiegi. Teraz `PamiecPrzebiegow` zapisuje przebiegi wysłane do gry (`przebiegi_gry.json` obok programu, ważne 30 min), a `PolaczenieGry.OdtworzPrzebiegi` po 5 s od pierwszych danych odtwarza te, których zwrotnice gra trzyma utwierdzone w tym samym położeniu (bez zwrotnic – wg sygnału); nic nie wysyła ponownie, sekcje już przejechane nadrabia. Przebiegów nastawionych w samej grze nie pokazuje.
  - Przyczyna ustalona z dziennika moda (polecenia, zajętości 17:41–17:49), nie wprost: w odtworzonej sesji zależności same nie zwalniały żadnego przebiegu przed przejazdem. Jeden przypadek bez wyjaśnienia: 17:42:25 sygnał Stój na S3, 20 s po nastawieniu.
  - Komunikaty pulpitu połączonego z grą zapisuje `dziennik_pulpitu.log` obok programu – przy następnym zgłoszeniu zacząć od niego.
- **Niechciane przebiegi w grze (2026-12-12):** gra na Domino nastawia przebieg jednym naciśnięciem – od sygnalizatora początkowego, po leżących zwrotnicach. Mod do 0.12.13 naciskał po 1 s także koniec, więc od semafora końcowego nastawiał się drugi przebieg.
  - Dowody: 18:06:18 przycisk E4 jako koniec O120 → E4, o 18:06:21 blokada `zw_bbl` dostała bit 0x10 (tak samo po każdym zamierzonym wyjeździe), zgasł 18:06:56 po ręcznym Stój na E4; to samo po E2 jako końcu (17:37, 17:46, 17:50). Ręcznie właściciel naciska tylko początek. C → G1 o 17:46 i ręczne zwolnienie G1 pasują do tego samego.
  - Mod 0.12.14 naciska tylko początek; koniec – wyłącznie, gdy polecenie ma `zwlokaKonca`. Zainstalowany 2026-12-12 (stary: `SimRailMost/SimRailMost.dll.0.12.13.bak`), działanie w grze nie sprawdzone.
  - W pulpicie: przebieg wraca po restarcie tylko, gdy utwierdzona jest cała pozostała droga, a przed wjazdem pociągu także sygnalizator początkowy; sygnał w grze bez przebiegu na pulpicie dłużej niż 5 s – ostrzeżenie (raz).
- **„Teraz nie nastawiają się” (2026-12-12, przyczyna nieustalona):** w sesji 18:18–18:21 do gry nie wyszedł żaden przebieg, w dzienniku nie ma rozkazu P; właściciel: „Gra” była włączona. Znaleziona luka: przebieg nastawiony przed włączeniem „Gra” nie szedł do gry i nikt tego nie zgłaszał – teraz ostrzeżenie (pulpit go nie dosyła). Bez połączenia pasek stanu pokazuje „NIEPOŁĄCZONA”, a dziennik zapisuje też rozkazy spoza połączenia („[bez gry]”).
- **Zwalnianie sekcyjne na grze (2026-12-14):** o zwalnianiu decyduje pulpit (norma 3.1.5 c, f) na podstawie zajętości z gry; gra zwalnia swoje zwrotnice sama. Wcześniej zwrotnicę zwolnioną na pulpicie, a jeszcze trzymaną przez grę, pulpit brał za „przebieg nastawiony poza pulpitem” i odrzucał następny przebieg. Teraz przyjmuje go od razu, a ze zwrotnicą i wysłaniem przebiegu czeka na grę; alarm, gdy gra nie zwolni jej 30 s po rozwiązaniu całego przebiegu na pulpicie. Opóźnienie gry od 5 s zapisuje dziennik. Próba: `TestLogiki.TestZwalnianiaWGrze`. Na uruchomionej grze nie sprawdzone.
  - **Dlaczego gra trzyma całość** (pseudokod serwera SRK, `srmaszynow/Serwer-dll`): sposób zwalniania zależy od typu nastawnicy. `LogicalSemaphor` przy cesze `RozwiązywaniePrzebiegowe` (bit 1) tworzy kontroler `Przebiegowy` (cały przebieg), bez niej – `Blokowy` (odcinek po odcinku za pociągiem). Pulpit Domino wysyła typ `PulpitKostkowy`, który ten bit ma.
  - **Zwalnianie odcinkowe w grze:** wpis `Zawiercie = 13995180295700` w `<gra>/UserData/SimRailMost/typy_nastawnic.txt` (`PulpitKostkowy` z `RozwiązywanieBlokowe` zamiast `RozwiązywaniePrzebiegowe`; serwer czyta typ przez `Enum.TryParse`, więc liczba też jest dopuszczalna). Podstawia go mod SimRailMost ≥ 0.12.15, ale tylko na komputerze, który liczy SRK (gra jednoosobowa, host). W sesjach 12–13.12 w Zawierciu SRK liczył inny komputer. Nie ustawione i nie sprawdzone w grze.
  - Polecenia `ManualReleaseSection` (109) i `ManualReleaseSectionWhenInTimeRelease` (108) są w wyliczeniu gry, ale w pseudokodzie serwera nie znaleziono ich obsługi.
  - **Przycisk „Sekcje w grze…”** (`TypSrk.cs`, 2026-12-14): pulpit sam ustawia ten typ w SRK własnego serwera (TCP 51528), ramką jak `SrkKlient` pulpitu LCS. Domino przy wejściu na posterunek wysyła `PulpitKostkowy` od nowa, więc trzeba włączać po wejściu. Próba tylko na udawanym serwerze; w grze niesprawdzone, także to, czy SRK przyjmie typ podany liczbą.
  - **Oficjalny serwer – zwalniania odcinkowego nie robimy** (2026-12-14). Typ nastawnicy ustawia serwer dla całego posterunku, więc podmiana u klienta zmieniałaby cudzy serwer. `ForceReleaseTrainRoute` (ZD) nie zwalnia pojedynczych odcinków, tylko cały przebieg, ze zwłoką.
  - Jedyna obsługa sekcji w pseudokodzie: `ForceReleaseRestOfRouteConfirm` (34, po inicjacji 33) na końcu przebiegu z nazwą odcinka w dodatkowej ramce → `KontrolerPrzebiegu.RozwiążSekcję`. Przyjmuje tylko odcinki z pola `Sections` przebiegu, zwalnia też wszystkie wcześniejsze, a w samej metodzie nie widać sprawdzenia zajętości. Znane nam wysyłanie z gry (`SendRPCCall`, `SendDevideOrder`) nie ma miejsca na tę ramkę – trzeba by podrabiać komunikaty. Czy przebiegi Zawiercia mają `Sections`, nie wiadomo.
- Zwalnianie w grze (poprawione 2026-12-12): po Zw od razu, po Zcz po 120 s – ForceRelease / ForceReleaseShuntingRoute. Wcześniej po Zcz polecenie nie wychodziło i przebieg zostawał utwierdzony w grze. Po przejeździe pociągu gra zwalnia sama.
- Przypisania robi projektant w EdytorJZH („Gra…” albo właściwości kostki): zwrotnica, sygnalizator, szlak – `ObiektGry`; odcinek – `OdcinkiGry`. Program tylko proponuje: po numerze w wybranym posterunku, szlak – semafor wjazdowy toru + `kps`, odcinek toru – obwód `it` + nazwa. Odcinek ze zwrotnicą obwodu nie potrzebuje (zajętość podaje zwrotnica).
- Mod podaje nazwy małymi literami, semafory jako „inny”, obiekty sąsiadów też z posterunkiem Zawiercie, a końców szlaków („…kps”) nie podaje wcale – okno łączy listę z pliku z listą z gry.
- **Układ torów gry (2026-12-12):** „Układ torów gry” w oknie „Gra…” czyta zrzut logiki moda (`ToryGry`: ostrze, wprost, bok, `plus_iglicy`, sąsiedzi, obwody; `DopasowanieTorow`). Zasady:
  - zwrotnica po numerze, potem porównanie najbliższych przypisanych sąsiadów za każdym ramieniem – „tory zgodne”, „tory częściowo”, „SPRZECZNE”; bez numeru w grze – jedyna wolna zwrotnica z co najmniej dwoma zgodnymi sąsiadami (Zawiercie: 53 = `z1004`), przy jednym sąsiedzie tylko podpowiedź w uwagach;
  - odcinek toru – obwody na drodze między tymi samymi zwrotnicami w grze; po kolei, gdy liczba się zgadza, inaczej z podziałem po numerach; niejednoznaczne zostają bez propozycji. Odcinek szlaku – pierwszy obwód za stacją. Odcinek zwrotnicy – bez obwodu, chyba że zwrotnica leży w obwodzie toru (100 – `it122`);
  - „+” na innej gałęzi niż w grze – uwaga, program nie zamienia sam;
  - sygnalizatory i końce szlaków – tylko po nazwie, bo zrzut nie podaje, na którym torze stoi sygnalizator.
- Nowe propozycje w Zawierciu do decyzji właściciela (nieprzyjęte): zwrotnice 100 = `z_Zw_100` (mod jej nie zgłasza), r3 = `z623`; odcinki 21 i o14_22 = `l1_zw_itk`, o5_10 = `l1_zw_it104b`.
- **Zawiercie przypisane 2026-12-12** (właściciel dał mapę gry i polecił przypisać): zwrotnice 92 ze 105, sygnalizatory 101 ze 101, szlaki 8 z 11, obwody 50 odcinków. Dopasowanie po sąsiedztwie, nie po numerach: graf pulpitu i graf gry (`mapa.json`, topologia ze zrzutu logiki) zgadzają się przy każdej przypisanej zwrotnicy. Bez obiektu: 121, 122, 151–155, 701ab/cd, r1–r3 (gra ich nie zgłasza), 100 (gra nie zgłasza zwrotnicy – jest obwód `it122`), szlaki Siewierz, Przędzalnia, ZZPB.
- Położenie „+” zwrotnicy gry: `plus_iglicy` (Wprost / Bok) w zrzucie logiki. W 20 zwrotnicach pulpitu zamieniono „+” z „−”, więc `GraOdwrotnie` nie jest potrzebne. Rozjazd krzyżowy: połówka „ab” wybiera tor po stronie „cd” i odwrotnie. Przebiegi R–O116, B–G2, N–E4, O4–E2 dają te same położenia co nastawione w grze (zrzuty moda z 11 i 12.12).
- Poprawiony rysunek: rozjazd 72 (połączenie z 74) leżał za 69 zamiast przed nim, więc przebieg O4–E2 nie obejmował zwrotnicy 69. Blok torów towarowych z 74–91 przesunięty o 3 kostki w lewo. Odcinki pomocnicze przy rozjazdach należą teraz do odcinka zwrotnicy (w grze ten sam obwód). Kontrola: 0 błędów, 0 uwag, 26 z 26 przebiegów próbnych nastawionych.
- **Błąd w Zawierciu (naprawiony 2026-12-12, zgoda właściciela):** 17 odcinków łączyło zwrotnicę i oddalony tor o tym samym numerze (1–5, 7, 13, 15, 21, 23, 25, 104, 106, 108, 110, 114, 122), więc zajęcie toru zajmowało też zwrotnicę. Odcinki tych zwrotnic nazywają się teraz „Z…” (Z1, Z104…), tory zachowały numer; pozostałe odcinki bez zmian. 22 przebiegi pociągowe na próbę nastawiają się jak przed zmianą.

## 4c. Rzeszów Główny (2026-12-12)

`projekty_jzh/Rzeszow_Glowny.jzh.json` – przerysowanie planu pulpitu stacji Rzeszów Główny z BSK (https://www.bsk.isdr.pl/srk_izh111.php, plan „pulpit stacji Rzeszów Główny”; właściciel wskazał go jako wzór). Siatka 60 × 22 jak na planie: 98 zwrotnic (w tym wykolejnice i r1), 92 sygnalizatory, szlaki 1K (Głogów), 1R / 2R (Rudna Wielka), 1S / 2S (Strażów), St33 / St35 (Staroniwa), perony 1–3, rejony Rm1–Rm6, trzy grupy przycisków rozkazu. Numery, położenie zasadnicze „+” i **kolory przycisków odczytane z planu**. Samego obrazu z BSK nie ma w repozytorium (strona zastrzega zgodę autora).

Kontrola: 0 błędów, 0 uwag. Wszystkie 1215 par początek – koniec, dla których istnieje droga, nastawiają się na pustej stacji (pojedynczo); przebiegi pociągowe zwalniają się po przejeździe. Zrzuty: `zrzuty/PulpitJZH_Rzeszow_Glowny.png`, `zrzuty/PulpitJZH_Rzeszow_Glowny_okno.png`.

Różnice względem planu i domysły (do sprawdzenia przez właściciela):
- Skrzyżowania w przejściach 56–59 i 83–86 leżą na planie na granicy kostek; model wymaga kostki, więc 56, 57, 53 / 44, 83, 84, 82, 81 i sąsiednie sygnalizatory (Tm24, Tm25, Tm26, N3, Tm88, Tm89) przesunięto o jedną kostkę, Tm26 na tor pionowy.
- Wykolejnice Wk3, Wk4, Wk9–Wk13 – jako zwrotnice; „+” = położenie ochronne (krótki tor ż… z kozłem).
- Zwrotnice rejonów Rm i ich granice – **domysł** z układu torów (plan podaje tylko przyciski): Rm1: 27, 19, Wk3 (31+); Rm2: 20 (21+); Rm3: 76, 77 (Wk11+); Rm4: 52 (Wk10+); Rm5: 91–94 (95+); Rm6: 97, 99 (98+, 100+).
- W24 na semaforach E… i N… – **domysł**; sygnał manewrowy wg litery „m” na planie (K10 go nie ma).
- Przycisk „JZ” z planu przyjęto jako IZ (tekst BSK: „IZ”). Przyciski S, PZ dołożone – na planie ich nie widać; kolor domyślny.
- Kozły torów bocznych mają przyciski adresowe (koniec manewru), na planie ich nie ma. Tarcza przy Wk9 nie ma na planie nazwy („Tm b.n.”), numer toru ucięty („t3a”). r1 – zwrotnica bez numeru na planie.
- Pominięte, bo modelu jeszcze nie ma: przyciski dróg ochronnych 1D, 2D, DO2–DO4 i oznaczenia Do (moduł OLL), blokady liniowe (Po1K, Poz1K, KoA, ZKL, zmiana kierunku, Dzg33 / Dzg35), tarcze ostrzegawcze, SpK3, przejazdy (O / Z), liczniki osobne dla semaforów, PZK, DZB, ZP, W, oN, przetwornice.

Rysownik (wszystkie stacje): tor łączący sąsiednie boki kostki i odgałęzienie zwrotnicy do sąsiedniego boku idą wprost pod 45°, nie przez środek kostki (w Zawierciu zmienia to dwa łuki). Kostka toru ma podpis nad torem (`Tekst`, pole we właściwościach EdytorJZH).

## 4f. Zawiercie wg planu pulpitu (2026-12-12)

Właściciel dał PDF „Pulpit nastawczy Zawiercie” (`ebis/`, Kolprojekt, rys. 900; dokumentacja powykonawcza 1990, zmiany 2001 i 2007) i polecił przerysować. `projekty_jzh/Zawiercie_plan.jzh.json` – osobny plik, siatka 65 × 25 jak na planie; `Zawiercie.jzh.json` (dopasowane do SimRail) bez zmian. To plan pulpitu JZH-111 – układ kostek zgodny z planem Rzeszowa.

- 119 zwrotnic (w tym 11 wykolejnic Wk), 101 sygnalizatorów, 11 szlaków, 51 liczników semaforów, trzy grupy przycisków, rejony I RLn i II RLn. Kontrola: 0 błędów, 0 uwag, nastawia się 494 z 494 przebiegów pociągowych i 1240 z 1240 manewrowych (każdy osobno, pusta stacja). Zrzuty: `zrzuty/PulpitJZH_Zawiercie_plan.png`, `…_plan_na_oryginale.png` (nałożenie na skan).
- **Kolory** z kreskowania na planie (legendy nie ma; odczyt porównany z Rzeszowem): pełne – czarny, kreska pionowa – czerwony, pozioma – zielony, puste – biały. Ukośna (Ln, RLn) – przyjęto żółty, **domysł**. Przycisk T25 na planie jest bez kreski – przyjęto zielony jak u pozostałych. Przyciski szlaków czerwone jak przycisk kierunku na planie.
- Soczewki powtarzacza: kreska pozioma na zewnątrz, pusta przy maszcie – zgodne z przyjętą kolejnością zielona / biała.
- Model rozszerzony (stare pliki bez zmian): `KoniecToru` – wolny koniec toru (wykolejnica, żeberko), `Odcinek2` – osobny odcinek drugiego łuku w kostce, licznik Sz jednego semafora (`Nazwa` licznika; liczy Sz i NSz), liczniki IZ i RZ, rozkaz `ZwS`. Nowe wywołanie: `PulpitJZH.exe --kontrola plik wynik.txt [zrzut.png]`.

- **Rozjazdy spoza planu (2026-12-12):** właściciel wskazał brak 20/21 (tory 3 i 1). Plan ich nie ma – doszły później. Dorysowane 20/21 (semafor E3 przesunięty na zachód, przed 20) i 75/76 (tory 1 i 2 za M / N; M, N, Tm49, Tm50 o kostkę w lewo) – według nowszego obrazu i gry.
- **Przypisanie do SimRail (2026-12-12, polecenie właściciela):** najpierw zwrotnice 92, sygnalizatory 101 ze 101, szlaki 8 z 11, obwody 49 odcinków. Przeniesione z `Zawiercie.jzh.json`, sprawdzone z układem torów gry (zrzut logiki z 2026-12-12): wszystkie 92 zwrotnice zgodne, bez uwag do „+”. Numery planu i gry różnią się: 107/108 = 108ab/cd, 111/112 = 111ab/cd, 123/124 = 123ab/cd, 46/47 = 47ab/cd, 25/26 = 25ab/cd, 64/65 = 65ab/cd, 73/74 = 74ab/cd, 82/83 = 83ab/cd, 84/85 = 85ab/cd, 86/87 = 86ab/cd, 52a = 56, 51 = 52ab, 52b = 52cd, H1 / H2 = G1 / G2. „+” zostaje wg planu; 18 zwrotnic ma `GraOdwrotnie`: 123, 124, 19, 60, 16, 66, 48, 27, 46, 26, 113, 103, 89, 101, 93, 95, 92, 94. Bez obiektu w grze: Wk52b, Wk100, Wk156, Wk157, 121, 122, 151–156, 70x, r1, r2, 56, szlaki Przędzalnia, ZZPB. Na polecenie właściciela dopisane 100 = `z_Zw_100` i 17 = `z_zw_17` (odwrotnie w grze) – są w torach gry, ale mod nie podaje ich stanu, więc pulpit przestawia je według czasu. Dopisane też wykolejnice Wk42, Wk55, Wk82, Wk94, Wk106, Wk113, Wk52a = `l1_zw_wk56` i szlak Siewierz = `Zw_Ukps`. Razem zwrotnice 101 ze 119, szlaki 9 z 11.

Domysły i odstępstwa (do sprawdzenia przez właściciela):
- Rejony RLn: zwrotnice wg przerywanej granicy na planie, położenia ochronne 114+, 110+ / 73+ – domysł.
- Odcinki przy rozjazdach nazwane „Z…” – plan ich nie podaje. Numer zwrotnicy 156 (przy podstacji) i nazwy r1, r2 nadane. Na planie dwie zwrotnice mają numer 52 – nazwane 52a (zachodnia) i 52b (też Wk52a, Wk52b).
- „+” wg planu różni się od pliku dopasowanego do gry przy: 19, 48, 60, 62, 66, 89, 91, 92, 101, 102, 105, 106, 157. Przy 56 plan „+” nie podaje.
- Przycisk 43 na planie nie ma odgałęzienia – tylko podpis. Rozjazd 702 przesunięty o kostkę w lewo (na planie dwa rozjazdy w jednej kostce).
- „Podśw. pulp.” przyjęto jako PZ. W24: plan nie mówi, które semafory go mają, więc NSz jest wszędzie odrzucany.
- Kozły i tory nieizolowane (na planie kreskowane) mają przyciski, odcinki i przyciski zwrotnic ręcznych, których na planie nie ma. Przycisk szlaku leży na końcu szlaku, a nie w kostce kierunku.
- Wykolejnice nie są sprzężone ze swoimi zwrotnicami – przestawiają się osobno.
- Pominięte (brak w modelu): blokady liniowe i ich przyciski / liczniki (Po…, Ko…, Zwbl, oWbl, Wsbl, Nsbl, Aw, Pzk, wA), Sp… i tarcze ostrzegawcze (tylko podpis), drogi ochronne DO… (podpis), lampki SH1 / SN / SC / SE2, oN, Przetw. blok., licznik Sz F (semafora F na planie nie ma), Asbl, powtarzacze bez nazwy przy szlakach 1M / 2M i kreskowane To / 2757 / 2764. Powtarzacze Łaz – zrobione, § 4g.

## 4g. Powtarzacze sygnalizatorów stacji sąsiednich (2026-12-12)

Właściciel (zdjęcie pulpitu z gry: C1, E1, C2, E2, „Łazy ŁA”): „dodaj powtarzacze sygnalizatorów stacji sąsiednich”.
- Model: `Kostka.Powtarzacze` (`PowtarzaczSasiada`: nazwa, kierunek jazdy, obiekt gry) – dodatek do kostki toru albo stanu blokady, najwyżej jeden na kierunek. Bez przycisku i bez wpływu na zależności.
- Wygląd wg planu Zawiercia i zdjęcia: jedna zielona soczewka po prawej stronie toru w kierunku jazdy, nazwa za stopą.
- Świeci przy sygnale zezwalającym sąsiada (bit `Signal` z moda), przy Stój ciemny. Bez bieżących danych z gry gaśnie. Bez gry stan zmienia instruktor (menu prawego przycisku).
- `Zawiercie_plan`: D, E3 (tor 3Ł), C1, E1, C2, E2, B, E4 – nazwy i strony toru z planu; E3 i E4 o jedną kostkę w prawo, bo w kostce szlaku jest już jego podpis. Kopia sprzed zmiany: `Zawiercie_plan_przed_powtarzaczami.jzh.json`.
- Gra: mod podaje przy Zawierciu `la_b`, `la_c1`, `la_c2`, `la_d3` (zrzuty z 12.12; `la_d3` z sygnałem o 19:29). Semaforów wyjazdowych `la_e1`, `la_e2`, `la_e4` nie podaje – E1, E2, E4 zostają ciemne i pulpit to zgłasza; obiektu dla E3 na liście gry nie ma. Na uruchomionej grze nie sprawdzone.
- Domysły: D na planie = `LA_D3` w grze; sygnał zastępczy sąsiada nie zapala powtarzacza.

## 4h. Amperomierz, zerowanie liczników osi, liczniki Sz (2026-12-13)

Właściciel: „dodaj amperomierz i Zerowanie licznikow osi, i liczniki Sz dla kazdego semafora”. Kod: `PradILiczniki.cs`, `Blokady.cs` (`Zeruj`), test `TestLicznikow.cs`.

- **Amperomierz** (kostka `Amperomierz`, bok w kostkach): prąd nastawczy zwrotnic. Źródła: pole „A” na planie Zawiercia (kolumny 30–32, wiersze 23–25), Ie-10 (wskazówka wychyla się, gdy prąd płynie do silnika napędu). Kilka napędów naraz – prądy się sumują. **Domysł:** 6 A przy rozruchu, 2,5 A w czasie pracy, skala 0–10 A.
- **Zer** – przycisk własny szlaku albo szlak + Zer, tylko blokady samoczynne (Eac, SBL jednokierunkowa), z licznikiem. Źródła: przyciski i liczniki Zer1Ł, Zer2Ł na planie Zawiercia; Poradnik TOM I, s. 217: zerowanie się rejestruje, a odcinek nie staje się od razu wolny, tylko po następnym przejeździe.
  - Błąd licznika osi wywołuje instruktor. Odstęp jest zajęty bez taboru → Zer → czeka na pierwszy przejazd (nadal czerwony) → po przejeździe wolny.
  - **Domysły D13:** odstępu z taborem Zer nie zeruje; licznik liczy tylko skuteczne zerowania; lampka przy Zer miga przy błędzie, świeci stale przy oczekiwaniu na przejazd; pociąg przed odstępem zajętym tylko wg licznika osi czeka 8 s i jedzie na widoczność; sąsiad może wyprawić pociąg na taki odstęp. Na planie przy Zer są dwie lampki (pusta i z kreską poziomą) – w programie jest jedna.
  - Pulpit nie nastawi przebiegu wyjazdowego na odstęp oczekujący na przejazd (jak przy każdym zajętym odcinku). Przejazd wykonuje wtedy pociąg ze szlaku albo instruktor („Pierwszy przejazd po zerowaniu”).
  - Gra: Zer wysyła ZeroLO (`AxleCounterResetInit` / `Confirm`, 6 s) do obwodów odstępów szlaku. Na uruchomionej grze nie sprawdzone.
- **Licznik Sz każdego semafora** – przycisk „Liczniki Sz” w EdytorJZH wstawia brakujące; „Sprawdź” zgłasza semafor bez licznika. Liczy Sz i NSz, jak dotąd.
- **Stacje:** `Zawiercie_plan` – amperomierz, Zer1Ł i Zer2Ł w miejscach z planu, liczniki SzE13 i SzE15 (na planie ich nie ma) w wolnych polach obok pozostałych. `Rzeszow_Glowny` (38 liczników) i `Zawiercie` (53) – miejsca liczników i amperomierza to **propozycja**. Kopie sprzed zmiany: `…_przed_licznikami.jzh.json`.

## 4d. Wygląd kostek – wzór Rzeszów, nie Zawiercie (2026-12-12)

**Właściciel: przekazany obraz pulpitu Zawiercia pokazuje urządzenia typu E.** Układ torów Zawiercia zostaje, ale wygląd kostek z tego obrazu nie jest wzorem dla JZH-111. Wzór: plan Rzeszowa z BSK. `Rysownik` (wszystkie stacje JZH):
- przycisk sygnalizatora na torze, na środku kostki; przyciski zwrotnic obok toru, od strony ostrza, po drugiej stronie lampka, między nimi numer;
- powtarzacz w szarej obudowie w kształcie sygnalizatora: semafor – **dwie** soczewki (zielona z przodu, biała), tarcza – jedna (biała); bez soczewek czerwonej i niebieskiej; zgaszone ciemne;
- za sygnalizatorem osobna lampka: samoczynność (S), Zcz – miga. Że to jedna lampka do obu funkcji, i kolejność zielona / biała – **domysł**;
- „m” przy nazwie semafora z sygnałem manewrowym, znak „+” przy nodze zasadniczej zwrotnicy, tor szary z ciemnymi szczelinami.

Zapisy w § 5 o beżowym torze, powtarzaczu z trzema soczewkami i dwóch przyciskach (P4 / P4*) przy semaforze pochodzą z obrazu typu E i są nieaktualne.

**Kolory kostek (2026-12-12, polecenie właściciela):** płaskie tło – `KolorPulpitu` (całość) i `KoloryKostek` (pojedyncze pola siatki). Odcienie próbek dobrane na oko ze zdjęć pulpitów. Na kolorowej kostce obudowa powtarzacza ma cienki ciemny kontur, bo szara zlewała się z tłem. Kolorów w gotowych stacjach nie ustawiano – decyduje właściciel. Realistyczne tekstury (cienie, faktury, bryły) właściciel odrzucił: wygląd ma być płaski.

**Szczeliny (2026-12-12, pytanie właściciela):** kolory trzech stanów i zabrudzenie w projekcie. Zabrudzenie jest stałe dla kostki (nie miga między klatkami): biel żółknie, czerwień ciemnieje, zgaszona szybka szarzeje, do tego krótka smuga. Zakres ograniczony, żeby biel i czerwień się nie myliły; przy własnych kolorach #RRGGBB pilnuje tego projektant. Siła poziomów – **domysł**. Lampki i powtarzacze bez zabrudzenia. Zrzut stanu z innymi kolorami: `PulpitJZH.exe --test wynik.txt zrzut.png wygląd.jzh.json` (kopia stacji testowej).

**Ukosy (2026-12-13, uwaga właściciela „krzywo”):** odgałęzienie do narożnika od środka kostki pod 45°, w jednej linii z ukośną kostką obok. Skutek w starym obrazie `Zawiercie` (wszystkie 105 zwrotnic z narożnikami): długie łagodne skosy przez kilka torów (np. 74–72–69–68–67–65) są teraz osobnymi odcinkami pod 45° między sąsiednimi torami.

## 4e. Podgląd modułów (2026-12-12)

Właściciel: „wizualizacja działania modułów”, „Tak, dodaj” (do programu). PulpitJZH, przycisk „Moduły” (także w „Próbie na pulpicie” z EdytorJZH): osobne okno ze schematem połączenia modułów bieżącej stacji – `ModulyOkno` (okno, rysowanie), `ModulyStan` (opis stanu). Tylko odczyt, niczego nie nastawia.
- Wciśnięty początek – moduły, do których dochodzi sygnał, i możliwe końce; wciśnięty też koniec – droga, którą program wybierze; po P / M – nastawianie, utwierdzenie, ochrona boczna, zajętość, zwalnianie sekcji. Z boku etapy każdego przebiegu i stan klikniętego modułu.
- Różnica względem BSK: źródło opisuje utwierdzanie kolejno od końca do początku, w programie wszystkie moduły utwierdzają się naraz (tak też pokazuje okno).
- Sygnalizatory ochronne (`PrzebiegStan.OchrSyg`) są zapisywane tylko do podglądu – zależności ich nie utwierdzają. Zwolnienie ochrony razem z chronioną zwrotnicą – tak robi program, źródło o tym nie mówi (do potwierdzenia).
- Skrzyżowanie jest pokazane jako SKL, ale własnej logiki nadal nie ma (§ 5). Szlak i kozioł nie mają symbolu modułu.

## 4i. Idzikowice (2026-12-16)

`projekty_jzh/Idzikowice.jzh.json` – właściciel: „IZH 111 odwzoruj Idzikowice”, potem „masz wzorzec ale to jest inny rodzaj urządzeń”. Planu pulpitu JZH Idzikowic nie mamy. Wzór układu torów to pulpit Domino z gry (`<SimRail>/edytor/pliki/Id.ebis`, siatka 70 × 22), przerysowany jednorazowym skryptem z kontrolą połączeń kostek. Domino to inne urządzenia, więc z niego są tylko tory, położenie obiektów i nazwy. Kostki, przyciski adresowe, liczniki Sz i grupy rozkazów są ułożone wg JZH-111 (Rzeszów).

- 67 zwrotnic (w tym 13 rozjazdów krzyżowych jako pary ab / cd), 70 sygnalizatorów, 6 szlaków (1O / 2O – Opoczno Płd., 1R / 2R – Radzice, 1S / 2S – Strzałki), 4 kozły, 30 liczników Sz, dwie grupy przycisków rozkazu (kolory tylko Sz i NSz, reszta do ustalenia).
- Przypisanie do gry: `ObiektGry` wszystkich zwrotnic, sygnalizatorów i szlaków (`Id_…kps`), 91 obwodów w `OdcinkiGry` (z odstępami szlaków). „+” = `plus_iglicy` z zrzutu logiki (15.12); ramię „wprost” ustalone po torach gry (w 13 zwrotnicach wprost w grze to łuk na rysunku). Rozjazdy krzyżowe: „+” po rysunku (prosto przy „Wprost”) – **domysł**.
- Pominięte: wykolejnice Wk23, Wk38, Wk60, Wk140, Wk157 (jak w Zawierciu), przejazd. Powtarzacze sąsiadów są tylko tam, gdzie są na Domino.
- **Blokady (2026-12-16, „dodaj blokady”):** wszystkie sześć szlaków to Eac, bo gra podaje `TypBlokady` = Eac dla `Id_Abl`, `Id_Bbl`, `Id_Cbl`, `Id_Ebl`, `Id_Wbl` i `Id_Zbl`. Odstępy są wzięte z obwodów na torach szlaku w Domino, od semafora wjazdowego. Pierwszy jest odcinek przed semaforem, jak 1Ł w Zawierciu (**domysł**). 1O: JTW, it827, it839, it855; 2O: JTZ, it840, it854, it868; 1R: JTE, it27, it15, it03; 2R: JTA, it07, it21, it33; 1S i 2S: po 7 odstępów do Strzałek. Obsługa jak 1GW w Zawierciu: strzałki z przyciskiem adresowym tam, gdzie w Domino są strzałki; wspólne Wbl, oWbl, Pzk, Zwbl, Aw, STOPbl po obu stronach; liczniki Zwbl i Aw oraz kTor dla każdego szlaku. Liczników NO / NP z Domino nie ma, bo program nie ma tej logiki. Kolory przycisków blokady ustala właściciel.
- **Zwrotnice sprzężone (2026-12-16, „zobacz co się dzieje z rozjazdami”):** na grze pulpit i gra przestawiały na zmianę 113 / 111ab i 114 / 112ab. Dziennik moda pokazał, że pary z jednym przyciskiem na Domino („Jz a|b”, 18 par) są w grze sprzężone w tym samym położeniu. „+” połówek rozjazdów krzyżowych to teraz jazda prosta, także przy `plus_iglicy` = Bok. Wcześniej przy Bok „+” był na odgałęzieniu, przez co przebieg chciał 113 „+” i 111ab „−”. Teraz obie zwrotnice każdej pary mają „+” w tę samą stronę. Numery wg obwodów: `z294` = 124 (iz118/124), `z_Id_124` = 114 (iz113/114). Sprzężenia dodane do modelu (2026-12-16, „Tak, dodaj sprzężenia”): pole zwrotnicy `Sprzezona` (numer drugiej) i `SprzezonaOdwrotnie`, w edytorze „Sprzężona ze zwrotnicą”. Para przestawia się razem (+ / −, IZ, STOP / Zw, obsługa lokalna), warunki sprawdza się dla obu. Przebieg wymaga drugiej zwrotnicy w położeniu pary i utwierdza ją jak ochronną (nie należy do drogi, nie świeci białym; poprawka po próbie na grze – „utwierdzają się dziwne zwrotnice”), zwalnia ją razem z pierwszą. Droga, która wymagałaby pary w niezgodnych położeniach, jest niedopuszczalna. Ochrona boczna: zwrotnica ochronna ustawia i utwierdza też sprzężoną; zwrotnica spoza drogi, którą przebieg ustawia przez sprzężenie w położeniu prowadzącym ku drodze, nie chroni – ochrony szuka się dalej za jej ostrzem (domysł, jak D1a; tak wychodzi przy 55 / 56). Kontrola: druga zwrotnica musi istnieć, a para być wzajemna. W Idzikowicach wpisane 18 par. Sygnalizatory: 51 z 70 miało po przerysowaniu odcinek za sobą (z obiektu gry) – poprawione na odcinek dojazdu (2026-12-16, R stał na 1b).
- Do decyzji właściciela: nazwy kozłów (`k…`), kolory przycisków.
- Kontrola: 0 błędów, 0 uwag; przebiegi pociągowe 160 z 160, manewrowe 400 z 400 (pusta stacja). Na grze nie sprawdzone. Zrzut: `zrzuty/PulpitJZH_Idzikowice.png`.

## 5. Otwarte sprawy

- Wygląd wg wzoru pulpitu stacji na JZH-111 od właściciela (2026-12-11): jasne kostki z cienką siatką, rama z numeracją kolumn (01… u góry i u dołu) i wierszy (01… od dołu), tory – wąski beżowy pas z ciemnymi szczelinami i cienką linią obok (2026-12-12), przyciski adresowe i powtarzacze obok toru, zwrotnica ma dwie szczeliny: jedną przez całą kostkę na wprost i osobną krótką na odgałęzieniu, które biegnie pod 45°: do boku wprost od ostrza, do narożnika od środka kostki (2026-12-13); „+” przy torze poziomym po stronie przycisku; obie szczeliny pokazują położenie i zajętość (wzór od właściciela 2026-12-12), przyciski rozkazu okrągłe z podpisem nad nimi, liczniki w ciemnej obudowie z okienkiem. Kolory dobrane z obrazu na oko.
- Powtarzacz (2026-12-12): soczewki wg obrazu Zawiercia – semafor zielona / czerwona / biała, tarcza biała / niebieska. Czerwona soczewka semafora zostaje ciemna przy sygnale Stój – decyzja właściciela 2026-12-12 (zgodnie z BSK: powtarzacz bez lampki Stój). Niebieska na tarczy też się nie zapala – przyjęte tak samo, właściciel osobno nie potwierdzał.
- Na obrazie Zawiercia semafor ma dwa przyciski: zielony (np. P4) i biały (P4*), a w modelu jest jeden, domyślnie czarny – znaczenie i kolory do ustalenia z właścicielem.
- Z obrazu Zawiercia niezrobione: pola przycisków i liczników po bokach (Sz…, zp…, Jz…, Kr…, blokady), napisy rozjazdów krzyżowych.
- Ze wzoru zrobione (2026-12-11): rejony manewrowe Rm (kostka `Rejon`: przycisk adresowy, lampka żółta, nazwa), perony (kostka `Peron`, prostokąt z podpisem na `Szerokosc` kostek), przełącznik Dzień / Noc (przycisk `DN`, w położeniu Noc lampki i szczeliny przyciemnione), podpis kierunku przy szlaku (`Tekst` kostki szlaku).
- Rejon manewrowy (domysł D9 – do potwierdzenia): Rm + Ln przekazuje razem zwrotnice z `RejonZwrotnice` do obsługi lokalnej, jeśli żadna nie jest utwierdzona ani przekładana, a zwrotnice graniczne z `RejonOchrona` (zapis „5+”, „1-”) stoją w położeniu ochronnym; te zostają utwierdzone (nie przestawisz ich, przebieg przez nie w innym położeniu odrzucony). Rm + Zw odwołuje rejon, jeśli zwrotnice mają kontrolę. Zw na pojedynczej zwrotnicy rejonu – odrzucone. Lampka żółta świeci, gdy rejon jest w obsłudze lokalnej. Przestawienie na miejscu – menu instruktora.
- Ze wzoru jeszcze nie zrobione: przycisk JZ, przyciski i lampki blokad przy szlakach (wBl, dPo1K, ZKL, KoA, ToA) – znaczenie JZ, oN, W do wyjaśnienia z właścicielem.
- Skrzyżowanie jako moduł SKL z własną logiką, powiązanie z blokadą JZB-111 (LBL), tastatura – nie zrobione. Blokady liniowe (C1, C, Eap, Eac, SBL jednokierunkowa) – zrobione 2026-12-12, stan i otwarte pytania w `PLAN_BLOKADY_JZH.md`; w Zawierciu (`Zawiercie_plan`) wstawione 2026-12-12, w Rzeszowie jeszcze nie.
- Gra SimRail – § 4b. Powiązanie z UT i ruchem pociągów symulatora – nie zrobione (pociąg instruktora tylko zajmuje kolejne odcinki).
- Stacja testowa `app/Lcs.Jzh/Testy/stacja_testowa.jzh.json` to propozycja do testów, nie układ rzeczywisty.

## 6. Testy

- `PulpitJZH.exe --test wynik.txt zrzut.png` – logika na stacji testowej (w tym zwalnianie z atrapą gry i podgląd modułów; `błędów: 0`), zrzut okna modułów (`…_moduly.png`) i zrzut okna z przebiegami, Sz, STOP, usterką żarówki.
- `EdytorJZH.exe --test wynik.txt zrzut.png` – operacje edytora (wstawianie, numer zwrotnicy, obrót, cofnij / ponów, gumka, kontrola, zapis / odczyt), przypisania do gry po numerach i po układzie torów (sztuczny zrzut logiki), `błędów: 0`.
- Zrzuty: `zrzuty/EdytorJZH_stacja_testowa.png`, `zrzuty/PulpitJZH_stacja_testowa.png`.
