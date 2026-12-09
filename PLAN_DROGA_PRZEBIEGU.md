# Plan: jedna droga przebiegu – tablica, zaznaczanie i automapowanie (SimRail)

Stan (2026-12-09): **D1–D4 zrobione** (kod w `app/LcsWidzew/SimRail/DrogaPrzebiegu.cs`, `SrkKlient`, `SimRailSession`, `PanelView`),
z grą nie sprawdzone. D5–D7 – do zrobienia. Szczegóły i pomiar – `ROZWOJ.md` (wpis z 2026-12-09).

Ustalenia z wykonania:
- obwody drogi wariantu są w polu **`includedIsolateds`** (uporządkowane); `activeIsolateds` jest w danych prawie zawsze puste – SUK bierze
  `includedIsolateds`, a przy pustym `activeIsolateds`;
- id wariantów moda i SRK się **nie** pokrywają (pytanie 3) – tryb moda uzupełnia drogę z `srk_stacje/*.yaml` po początku, końcu, rodzaju
  i zestawie zwrotnic;
- `routeStatus` na żywo (pytanie 2) – nie sprawdzone, potrzebna próba z grą;
- pamięć podręczna `drogi_gry.json` (A5) zbędna – kładzenie 2600 wariantów trwa ułamek sekundy; raport `<układ>.drogi_gry.txt` jest.

Dotyczy pulpitu zdalnego SimRail (`app/LcsWidzew/SimRail`), konwertera (`tools/simrail`) i zakładki „Gra” w edytorze
zobrazowania. Tryb „SUK z UT” (własny komputer zależności) ma ten problem w mniejszym stopniu – § 7.

---

## 1. Diagnoza: trzy objawy, jedna przyczyna

SUK **nie przechowuje drogi przebiegu jako danych**. Za każdym razem odtwarza ją od nowa, z innych, niepełnych
informacji i za pomocą heurystyk. Każda poprawka naprawia jedną stację i psuje inną.

### 1a. Tablica przebiegów (zależności)

- Przebiegi SUK są liczone przeszukiwaniem rysunku: `KomputerZaleznosci.RawRoutes`
  ([KomputerZaleznosci.cs:124](app/LcsWidzew/Sim/Kz/KomputerZaleznosci.cs:124)). Ma limity: głębokość 80, 800 kandydatów
  i 6 wariantów na koniec (linie 139 i 203). Na dużych stacjach (WZ, Koluszki, Kutno) wyniki **po cichu się urywają**.
- `SimRailSession.ScalKatalog` ([SimRailSession.cs:909](app/LcsWidzew/SimRail/SimRailSession.cs:909)) łączy przebieg SUK
  z wariantem gry **tylko po zestawie położeń zwrotnic** (`Kanon(sw)`). Dwa warianty o tych samych zwrotnicach na rysunku
  mogą w grze biec różnie, np. przez zwrotnice nienarysowane. Wtedy SUK nie zauważy, że łączy złą parę.
- Przebiegi dopisane z gry (`gra:…`) **nie mają drogi**: `Edges`, `Secs`, `Flank` i `Overlap` są puste. Nie da się ich więc
  narysować, policzyć prędkości ani sprawdzić.
- Szlak przy końcu „…kps” jest odgadywany przez `SzlakZDrogi` (od 2026-12-08), bo semafor X bywa przypięty tylko do kopii
  na obrazie sąsiada.

### 1b. Zaznaczanie drogi na pulpicie

Gra melduje przebieg **per obwód**, a nie per tor rysunku. Drogę odtwarzają **dwie niezależne heurystyki**:

| gdzie | co robi | ograniczenia „na oko” |
|---|---|---|
| `SimRailSession.DrogaZGry` + `Polaczone` ([:285](app/LcsWidzew/SimRail/SimRailSession.cs:285), [:413](app/LcsWidzew/SimRail/SimRailSession.cs:413)) | Union-find po utwierdzonych torach, cięcia przy semaforach, kotwice, mosty, tory „martwe”, pamięć poprzedniej drogi, reguła „co najmniej 2 odcinki”, podział na posterunki | kotwica do 6 torów, `semPoWjezdzie`, `poprzDroga` |
| `PanelView.ZnaczoneTory` / `DrogaZnaczona` / `ZnaczoneCzesci` ([PanelView.cs:1042](app/LcsWidzew/UI/PanelView.cs:1042)) | Przeszukiwanie od semafora z bitem `Setting`, wybór kontynuacji z największą liczbą zaznaczonych torów | do 8 torów przerwy, 20 000 kroków, kąt stycznej < −0,5 |

Tylko 2026-12-08 do `PanelView` trafiło pięć kolejnych łatek: `7db8570`, `96b4ad9`, `6734168`, `4209741` i `d34436a`.
Wcześniej łatano `DrogaZGry` przypadkami Będzin K1, Koluszki J3, 67b, iz9/13, iz20/23, Słotwiny B oraz łącznikiem
41–40. To typowy objaw: **brakuje danych, a heurystyka próbuje je zastąpić**.

### 1c. Automapowanie (rysunek ↔ obiekty gry)

- `topologia_gry.py` łączy dwie kotwice (zwrotnice) **najkrótszą drogą w grze** (`Topologia.droga`, Dijkstra). Przy torach
  równoległych i drogach objazdowych to bywa inna droga niż na rysunku.
- Granice obwodów są rzutowane **proporcjonalnie do długości**, a potem dosuwane do symboli (`_dosun`,
  programowanie dynamiczne). Rysunek z pulpitu gry nie zachowuje proporcji długości. Stąd siedem wpisów „autopodział”
  z 2026-12-07 w `ROZWOJ.md` i zakaz używania „Przelicz podział odcinków” na stronach WZ.
- Poprawności mapy nikt nie sprawdza systematycznie. Były tylko jednorazowe skrypty, np. Będzin: „122 przebiegi przechodzą
  od semafora do semafora”.

### 1d. Czego nie używamy, choć już to mamy

Dane stacji z serwera SRK (`%LOCALAPPDATA%\SUK\LcsWidzew\srk_stacje\*.yaml`, zapisywane przez `SrkKlient`) zawierają dla
**każdego wariantu przebiegu** te pola:

| pole SRK | znaczenie | czy SUK czyta |
|---|---|---|
| `switches` | zwrotnice i położenia | tak |
| `includedElements` | **uporządkowana droga**: semafory, tory fizyczne `tNNNN`, zwrotnice, koniec `…kps` | parsowane, ale `KatalogDoPliku` ich nie eksportuje |
| `activeIsolateds` | **uporządkowane obwody drogi** (np. `l1_kol_iz105`, `iz107/110`, …) | nie |
| `overlap` | obwody drogi ochronnej | nie |
| `flankProtection` | ochrona boczna (np. `l1_kol_iz153: SkipProtection`) | nie |
| `routeLength`, `trackLength`, `speed` | długości, prędkość | nie |

Ponadto w tych danych są:

- obiekty `!switch` z polami `inNeighbourName`, `straightNeighbourName` i `sideNeighbourName`, czyli topologia zwrotnic;
- `!signal` z `sceneryCircuit` (obwód przy semaforze);
- `!circuit` z długością;
- `!endpoint` (`…kps`) i `!lineblock` (szlaki i semafory SBL);
- sekcja **`routeStatus`**: id wariantu → stan na posterunku. SUK jej dziś nie czyta. Nie wiadomo jeszcze, czy SRK wysyła
  jej zmiany na żywo (§ 9, pytanie 2).

Katalog z moda (`*.przebiegi_gry.json`) ma dziś tylko `id`, `typ`, `start`, `koniec` i `zw`.

---

## 2. Zasada rozwiązania

**Jeden obiekt „droga przebiegu”** liczony raz, przy wczytaniu układu i katalogu, a nie w każdej klatce. Przechowywany przy
przebiegu i używany przez wszystkich trzech odbiorców:

```
DrogaPrzebiegu
  wariant gry:   id, start, koniec (nazwy gry), zwrotnice z położeniami
  na rysunku:    tory (Edges) po kolei, odcinki (Secs) po kolei, węzeł końca
  w grze:        obwody po kolei (activeIsolateds), elementy (includedElements), droga ochronna, ochrona boczna
  kontrola:      zgodna / niezgodna (pierwsze miejsce rozbieżności) / nie da się położyć (powód)
```

- **Tablica przebiegów**: każdy przebieg, także `gra:`, ma `Edges`, `Secs`, `Overlap` i `Flank`.
- **Pulpit**: zaznacza tory aktywnego wariantu. Nic nie odtwarza z obwodów.
- **Edytor i konwerter**: mapa jest dobra, gdy każdy wariant gry da się położyć na rysunku i przechodzi przez te same
  obwody co w grze. Ta sama kontrola podpowiada poprawki przypięć.

Kierunek jest zgodny z zasadami w `CLAUDE.md`. Przebiegi i zależności w trybie SimRail projektuje gra (źródło prawdy).
SUK tylko je kładzie na rysunek. Przypięcia dalej zatwierdza człowiek, a program **proponuje**.

---

## 3. Część A – tablica przebiegów z drogą

**A1. Dane.**
- `SrkKlient.CzytajKatalog` ([SrkKlient.cs:906](app/LcsWidzew/SimRail/SrkKlient.cs:906)) czyta dodatkowo pola
  `activeIsolateds`, `overlap`, `flankProtection`, `routeLength` i `speed`.
- `KatalogDoPliku` ([:974](app/LcsWidzew/SimRail/SrkKlient.cs:974)) eksportuje je razem z `includedElements` jako nowe pola
  `obwody`, `elementy`, `ochronna`, `boczna` i `dlugosc`. Stary format zostaje poprawny, bo pola są opcjonalne.
- Tryb moda: katalog uzupełniany z zapisanych `srk_stacje/*.yaml` po `id` wariantu. Wymaga sprawdzenia, czy id z moda
  i z SRK to ta sama liczba – § 9, pytanie 3. Druga droga: rozszerzenie `RouteCatalog` w modzie o te same pola.

**A2. `DrogaNaRysunku(start, położenia zwrotnic, koniec)` – przejście deterministyczne, bez przeszukiwania.**

Algorytm:
- Start w węźle semafora początkowego, w jego kierunku.
- Zwrotnica od ostrza – gałąź wg położenia z wariantu.
- Zwrotnica od strony gałęzi – na ostrze, ale tylko gdy gałąź jest czynna przy położeniu z wariantu. Inaczej błąd:
  „przejazd przez nieczynną gałąź”.
- Węzeł bez zwrotnicy – tylko na wprost (`Station.Straight`), jak w `SzlakZDrogi`.
- Koniec: semafor końcowy w kierunku jazdy, granica szlaku (dla `…kps` – szlak z `!endpoint` / `!lineblock`) albo koniec
  toru.

Wynik to droga albo konkretny błąd:
- „zwrotnica 23 na drodze, a wariant nie podaje jej położenia”;
- „droga doszła do G4 zamiast J2”;
- „koniec toru za 116”.

Nie ma limitu wariantów ani kandydatów. Jeden wariant to jedno przejście. Funkcja będzie w `Lcs.Model`, żeby korzystały
z niej pulpit, edytor i test.

**A3. Kontrola z grą.** Odcinki drogi z A2, przetłumaczone mapą na obwody gry, muszą dać **ten sam ciąg co
`activeIsolateds`**. Dopuszczalne różnice:
- odcinek rysunku bez obwodu gry (dzisiejsze „mosty” – pomijany);
- obwód gry oznaczony w mapie jako „bez rysunku” (pomijany).

Każda inna różnica ustawia wariantowi status „niezgodny – od obwodu X”. Do raportu trafia pierwsze rozbieżne miejsce
z nazwą po stronie rysunku i po stronie gry.

**A4. Dopasowanie SUK ↔ gra.** `ScalKatalog` łączy przebieg SUK z wariantem gry po trzech warunkach: początek, koniec
i położenia zwrotnic **oraz** ten sam ciąg obwodów (A3). Sam zestaw zwrotnic już nie wystarczy. Wariant `gra:` dostaje drogę
z A2, więc ma wszystkie pola jak przebieg SUK. Zasada z 2026-12-08 („tablica SUK + brakujące z gry, numeracja z gry”)
zostaje bez zmian.

**A5. Pamięć podręczna i raport.**
- Plik `<układ>_zob.drogi_gry.json` (drogi i statusy) obok układu. Odtwarzany, gdy zmieni się wersja katalogu albo plik
  zobrazowania.
- Raport `<układ>_zob.drogi_gry.txt` z liczbą wariantów zgodnych, niezgodnych i niekładalnych, a dla każdego problemu –
  miejsce.
- Zastępuje dzisiejsze `*.dodane.txt` i jednorazowe skrypty kontrolne.

---

## 4. Część B – zaznaczanie z drogi wariantu

**B1. Który wariant jest aktywny.** Kolejność źródeł:
1. **SRK `routeStatus`**, jeśli serwer wysyła zmiany na żywo. Wtedy id wariantu daje drogę wprost, bez zgadywania.
2. **Przebieg nastawiony z SUK** – wiemy, który wariant wysłaliśmy (`WariantGry`, `nastawioneZSuk`). Droga jest znana od
   chwili wysłania, także w fazie `ChoosedRoute` / `BuildingRoute`, gdy zwrotnice jeszcze się przekładają (Żabieniec 33/34).
3. **Rozpoznanie** (przebieg nastawiony w grze albo przez innego gracza):
   - kandydaci to warianty od semafora z bitem przebiegu (`wPrzebiegu`) albo `Setting`;
   - pasuje wariant, którego wszystkie obwody `activeIsolateds` są utwierdzone (`Lock == "simrail"`), a położenia zwrotnic
     (cel przekładania albo położenie) zgadzają się z wariantem;
   - kilka pasujących wariantów o **tej samej drodze na rysunku** – obojętnie który;
   - kilka o różnych drogach – rysowana część wspólna, a wpis trafia do dziennika diagnostycznego.

**B2. Życie drogi.** Wariant pozostaje aktywny, dopóki którykolwiek z jego obwodów jest utwierdzony. Tak zachowuje się gra:
gasi bit semafora po wjeździe (Koluszki J3), ale zwalnia obwody po kolei. Rysowane są tory drogi, których odcinek jest
jeszcze utwierdzony. W ten sposób rozwiązanie odcinkowe wychodzi samo. Znikają `semPoWjezdzie`, `poprzDroga`, kotwice
i cięcia.

**B3. Droga ochronna i ochrona boczna** wynikają z pól `overlap` i `flankProtection` wariantu. Obwód utwierdzony tylko
w ochronie bocznej nie jest drogą, nawet gdy gra go zaznacza (Koluszki, łącznik 67a → 67b). Drogę ochronną pulpit rysuje
wg Ie-104 z listy obwodów, a nie z `LockType == "overlap"`, którym gra oznacza cały obwód.

**B4. Jedno miejsce rysowania.**
- `SimRailSession` daje w `Indication.Routes` **osobny `RouteInd` dla każdego aktywnego wariantu**, z jego `Edges`
  (zamiast jednego wspólnego „simrail”).
- `PanelView` rysuje tylko te tory. Funkcje `ZnaczoneTory`, `DrogaZnaczona` i `ZnaczoneCzesci` zostają usunięte. Pulpit
  nie wie wtedy nic o grze, tak jak w trybie UT.

**B5. Rezerwa.** Wariant nierozpoznany, np. przy błędzie mapy, przechodzi do dzisiejszego `Polaczone`. Taka droga dostaje
oznaczenie w dzienniku diagnostycznym (licznik „drogi odtworzone heurystyką”). Cel to licznik 0 na wszystkich stacjach,
a potem usunięcie heurystyki.

**B6. Zajętość** (osobna sprawa, ten sam pomysł) – reguła lokalna zamiast union-find:
- w odcinku zwrotnicowym zajęte są ostrze i czynne odgałęzienie wg położenia zwrotnic;
- odcinek bez zwrotnic – cały.

Nie zależy od przebiegów ani od posterunków.

---

## 5. Część C – automapowanie z przebiegów gry

Pomysł: **każdy wariant gry to opisana droga po obu grafach jednocześnie**. Kilkaset wariantów na stacji daje wielokrotne,
niezależne potwierdzenie każdego przypięcia. Zastępuje to zgadywanie z długości i najkrótszej drogi.

**C1. Kotwice pewne** (jak dziś):
- semafory i tarcze po nazwie;
- zwrotnice po numerze i prefiksie nastawni;
- końce `…kps` i `!lineblock` – szlaki.

**C2. Wyrównanie wariantów.** Dla każdego wariantu powstają dwa ciągi:
- ciąg gry `G` = `includedElements` z obwodami z `activeIsolateds`, np. semafor, obwód, zwrotnica±, obwód, semafor, …;
- ciąg rysunku `R` = droga z A2 (odcinki, zwrotnice, symbole: semafory, tarcze, przerwy izolacyjne).

Ciągi są wyrównywane programowaniem dynamicznym. Kolejność musi się zgadzać, a kotwice muszą trafić na siebie. Wynik to
głosy:
- „odcinek `s` rysunku ↔ obwód `c`”;
- „granica `c1 | c2` leży przy symbolu `x` między kotwicami A i B”.

Liczy się **kolejność**, nie długość. Proporcja długości jest używana co najwyżej do rozstrzygnięcia remisu.

**C3. Zgoda wielu wariantów.**
- Głosy ze wszystkich wariantów są sumowane.
- Przypięcie jest proponowane jako pewne, gdy wszystkie warianty przechodzące przez dany odcinek się zgadzają.
- Przy konflikcie lista pokazuje **warianty, które się nie zgadzają, i z czym** – właśnie tej informacji człowiek
  potrzebuje do poprawki.
- Odcinek rysunku, który we wszystkich wariantach dostaje po kolei 2 obwody, staje się propozycją podziału przy symbolu
  między nimi.

**C4. Zwrotnice nieprzypięte i nienarysowane.**
- Zwrotnica rysunku bez obiektu gry – próba każdego kandydata (i obu orientacji plus / minus). Wygrywa ten, przy którym
  najwięcej wariantów staje się zgodnych (A3).
- Zwrotnica gry, której nie ma na rysunku (Będzin 17, 18, 35, 43–45, 201), dostaje w mapie wpis „bez rysunku” z
  położeniem, przy którym droga biegnie po narysowanym torze. A2 i A3 ją wtedy pomijają.

**C5. Edytor – zakładka „Gra” → lista „Przebiegi gry”:**
- ✓ zgodny / ✗ niezgodny / ⊘ nie da się położyć, z licznikiem na górze, np. „Koluszki: 512 z 577 zgodnych”;
- klik na wariancie: droga z rysunku na zielono, na czerwono miejsce, od którego gra oczekuje czego innego, oraz nazwy
  obwodów obu stron;
- przycisk „Propozycje z przebiegów” (C2–C4) – lista do przyjęcia jak dziś „Przyjmij podziały i izolacje”, nic nie zmienia
  się samo.

**C6. Strony i skala (WZ).** Mapowanie korzysta z grafu i kolejności, a nie z geometrii. Podział na strony i przeskalowanie
go więc nie psują, a zakaz „Przelicz podział odcinków” po `zob_strony.py` przestaje być potrzebny.

**C7. Źródło topologii.** Najpierw YAML SRK (`!switch` z sąsiadami, tory i obwody z `includedElements` /
`activeIsolateds`). Zrzut moda (`zrzut_*.json`, ok. 190 MB) zostaje tylko do torów, przez które nie biegnie żaden
przebieg (tory boczne, kozły).

---

## 6. Testy i pomiar

- **Test bez gry:** `LcsWidzew.exe --test-drogi <układ_zob.json> <srk_stacje>`. Dla każdego wariantu: A2 + A3 i podsumowanie
  na stację. Najpierw pomiar stanu dzisiejszego (Koluszki, Będzin, Kutno, WZ, Łazy), potem po każdym etapie.
- **Przypadki z historii jako testy regresji** – zapisane meldunki (`diag_droga.txt`, `srk_klient.log`) odtworzone przez
  B1–B4, z oczekiwanym zbiorem torów:
  - Będzin K1 / E6 / 41–40;
  - Koluszki J3 po wjeździe, 67b, 97 → 127, iz116/119/121;
  - Żabieniec 33/34;
  - iz9/13, iz20/23;
  - Słotwiny B.

  Tak samo jak dziś selftest – przypadki, które raz działały, nie mogą się znowu zepsuć.
- Selftest UT (`25 z 26`, `5 z 5`) bez zmian, bo część A dotyczy tylko trybu SimRail.

---

## 7. Tryb „SUK z UT” (własny komputer zależności)

Tu droga jest już danymi (`RouteDef.Edges` z KZ), więc zaznaczanie działa poprawnie. Do poprawy są tylko:
- **Ciche obcięcie** w `RawRoutes` (6 wariantów, 800 kandydatów, głębokość 80): uwaga w dzienniku i w oknie „Przebiegi…”,
  gdy limit zadziałał. Przy tablicy z projektu limitu i tak nie ma.
- Kontrola A2 dla przebiegów z projektu (`Station.Przebiegi`): ta sama funkcja zamiast przeszukiwania, gdy położenia
  zwrotnic są podane w całości.

Logika zależności (ochrona boczna, droga ochronna, przebiegi sprzeczne) bez zmian. Każda zmiana tutaj wymaga zgodności
z Ie-20 / Ie-104 i decyzji właściciela.

---

## 8. Etapy (każdy kończy się czymś do sprawdzenia)

| etap | zakres | zmiana zachowania pulpitu |
|---|---|---|
| **D1** | A1: pola SRK w katalogu; sprawdzenie `routeStatus` na żywo i zgodności id mod ↔ SRK | brak |
| **D2** | A2 + A3 + A5 oraz test `--test-drogi`: raport zgodności dla wszystkich stacji | brak – sam pomiar |
| **D3** | A4: drogi dla przebiegów `gra:`, dopasowanie po obwodach | tablica: przebiegi `gra:` mają drogę i prędkość |
| **D4** | B1–B5: zaznaczanie z wariantu, rezerwa z licznikiem; usunięcie heurystyk z `PanelView` | zaznaczanie |
| **D5** | C5: lista „Przebiegi gry” w edytorze (sama kontrola) | brak (edytor) |
| **D6** | C2–C4: propozycje przypięć i podziałów z przebiegów | brak (propozycje) |
| **D7** | B6 i usunięcie `Polaczone`, gdy licznik rezerwy = 0 | zajętość |

D2 i D5 pokażą, ile z problemów to błędy mapy, a ile błędy logiki. Od tego zależy, czy ważniejsze jest D4, czy D6.

---

## 9. Pytania do właściciela

1. **Zakres „zależności”**: czy chodzi o pulpit zdalny SimRail (tablica wariantów z gry, ten plan) czy o własny komputer
   zależności w trybie UT (§ 7)? A może o jedno i drugie?
2. **`routeStatus`**: czy możesz w trakcie gry nastawić przebieg przy włączonym dzienniku SRK? Wtedy sprawdzę, czy serwer
   wysyła zmianę stanu wariantu. Jeśli tak, B1 staje się prawie trywialne.
3. **Tryb moda**: czy kontynuować tryb moda na równi z SRK? Jeśli tak, mod musi podawać `obwody` / `elementy` wariantu, albo
   pulpit uzupełnia katalog moda z zapisanych danych SRK po id.
4. **Ochrona boczna i droga ochronna z gry**: czy rysować je z danych wariantu (B3), czy jak dziś z bitów obwodu?
5. **Kolejność**: najpierw zaznaczanie (D4) czy automapowanie (D6)? Proponuję zacząć od D1 i D2. Pomiar wskaże,
   co bardziej boli.
