# Prompt dla AI: blokada liniowa typu C (jednokierunkowa i dwukierunkowa) w SUK

> Skopiuj całość poniżej linii do rozmowy z AI (agent z dostępem do repozytorium SUK).

---

## Rola i cel

Jesteś programistą repozytorium **SUK** (C#/.NET 10, WPF, `C:\Users\micha\Documents\symulator\SUK`). Odpowiadasz i piszesz komentarze **po polsku**. Przed zmianami przeczytaj `CLAUDE.md`, `AGENTS.md` i `ROZWOJ.md`.

Zadanie: dodać do pulpitu LCS (SUK) poprawną obsługę **blokady liniowej półsamoczynnej typu C** w dwóch odmianach:

1. **jednokierunkowej**: kierunek stały, bez bloku pozwolenia. Posterunek wyprawiający daje blok początkowy, a posterunek przyjmujący blok końcowy.
2. **dwukierunkowej**: jak wyżej, plus blok pozwolenia (oddanie kierunku sąsiadowi).

Obsługa ma działać w obu trybach SUK:
- **symulacja własna** (komputer zależności SUK, `app/LcsWidzew/Sim/Kz`),
- **pulpit zdalny SimRail** (`app/LcsWidzew/SimRail`). Tu stan i decyzje należą do gry, a SUK tylko pokazuje stan gry i wysyła polecenia.

Przypadek z życia: na stacji **Łazy** (posterunek gry „Łazy”, kod SUK `LB`) tory szlakowe **4 i 6 do Łazów Łc** mają blokadę typu C jednokierunkową. Pociągi jadą **do Łazów**, a **blok końcowy daje dyżurny Łazów**.

## Zasady merytoryczne

- Opieraj się na przepisach PKP PLK (Ie-1, Ie-4, Ie-12 i instrukcja obsługi urządzeń blokady typu C, jeśli jest w `Zrodla/`). Najpierw przeszukaj `Zrodla/` i dokumenty w repo.
- **Niczego nie zmyślaj.** Każdą regułę, której nie potwierdzisz w źródle, oznacz w kodzie i w podsumowaniu jako „do potwierdzenia” i zapytaj użytkownika. Dotyczy to zwłaszcza: kolejności Pwl → Po → Ko, warunków bloku końcowego (przybycie pociągu w całości, sygnał końca pociągu, wjazd na sygnał zezwalający), działania dPo/dKo, roli przycisku Poz w odmianie dwukierunkowej i tego, czy typ C ma kontrolę niezajętości szlaku.
- Zachowanie musi się różnić od SBL (Eac/SHL). Typ C nie ma semaforów odstępowych ani kTor.

## Co już jest (nie dubluj)

**Model** (`app/LcsWidzew/Model/Station.cs`, `BlockDef`):
- typy: `sbl`, `sbl1`, `pol` (PBL dwukierunkowa), `pol1` (PBL jednokierunkowa), `tel`,
- `SemiAuto => Type is "pol" or "pol1"`, `OneWay => Type is "sbl1" or "pol1"`, `Permission => !OneWay && !NoBlock`,
- `DefDir` – stały kierunek dla jednokierunkowej (±1 w poziomie rysunku; ustawia go `zob_do_suk.py`).

**Komputer zależności** (`app/LcsWidzew/Sim/Kz/Blocks.cs`):
- półsamoczynna: `Pwl`, `PoReady`, `AwaitEnd`, `EntryOk`, `DKo`, `FreeSince`,
- polecenia `PO`, `BKON` (Ko), `POZ`, `DPO`, `DKO` w `BlockCmd`,
- alarm „brak bloku końcowego”,
- sąsiad spoza LCS: `BlokPoczatkowySasiada`, `BlokKoncowySasiada`.

Sprawdź, czy to odpowiada typowi C. Jeśli typ C różni się od ogólnej PBL, dodaj osobny typ (np. `c` / `c1`) zamiast psuć `pol`/`pol1`.

**Słownik poleceń** (`app/LcsWidzew/Sim/Pulpit/SystemNadrzedny.cs`): `BKON` (Ko), `PO` (Po), `POZ` (Poz), `DPO` (dPo), `DKO` (dKo).

**Pulpit zdalny SimRail** (`app/LcsWidzew/SimRail/SimRailSession.cs`, metoda `Blokada`). Mapowanie kodów SUK na polecenia gry (enum `Il2Cpp.Order`):

| SUK | Order gry |
|---|---|
| WBL | ChooseBlockDirection (przy kierunku PRZYJAZD: ChangeBlockDirection) |
| OWBL | RevokeChooseBlockDirection / RevokeChangeBlockDirection |
| PZK | BlockDirectionApproval |
| ZWBL | ReleaseBlockDirection |
| AZK | EmergencyBlockDirectionChangeInit + Confirm |
| **BKON (Ko)** | **EndindgBlock** (43; literówka jest w nazwie w grze) |
| **PO** | **StartingBlock** (42) |
| **DKO** | **ManualEndingBlockInit (52) + ManualEndingBlockConfirm (53)** |
| **DPO** | **ManualStartingBlockInit (50) + ManualStartingBlockConfirm (51)** |

Pozostałe polecenia blokady w grze, jeszcze niemapowane: `OppositeDirectionDeparture` (48) / `Revoke…` (49), `EmergencyChooseBlockDirectionInit/Confirm` (62/63), `EmergencyBlockDirectionApprovalInit/Confirm` (64/65), `EmergencyReleaseBlockDirectionInit/Confirm` (66/67), `EmergencyBlockUnblockInit/Confirm` (68/69), `ResetOneBlock` (70), `LineBlockInExitDir` (84), `LineBlockInEntryDir` (85).

**Mod gry** `C:\Users\micha\Documents\symulator\SimRailMost` (MelonLoader, poza repo SUK). `Polecenia.cs` ma białą listę `DozwoloneOrder`. Od wersji 0.12.6 są na niej StartingBlock, EndindgBlock i Manual…. Każde nowe polecenie trzeba dopisać do tej listy i do `KodHistorii`. Build Release kopiuje DLL do `<SimRail>\Mods` i **nie uda się, gdy gra jest uruchomiona**.

**Stan blokady z gry**: `LineBlockState`, flagi. W SUK są jako stałe `Lb…` w `SimRailSession.cs` (~l. 366):

```
ArrivalRequest=1, DepartureRequest=2, ArrivalApproved=4, DepartureApproved=8, DepartureSignalEnabled=16,
ArrivalConfirmedManually=64, ArrivalSignal=128, TrainArrivalConfirmed=256,
NeighbourhoodDepartureSignal=8192, NeighbourhoodArrivalSignal=16384,
MoreBlocksOccupied=1048576, IncomingBlockOccupied=2097152, OneBlockZeroed=4194304, ReadyToTrainDeparture=33554432
```

Sprawdź, które z nich SUK już tłumaczy na meldunek szlaku (`Pwl`, oczekiwanie na Ko, „Ko możliwy”). Brakujące dorób: np. `TrainArrivalConfirmed` / `ArrivalSignal` mogą oznaczać gotowość do Ko. **To hipoteza do potwierdzenia na żywej grze.**

**Typ blokady w grze** (`EBI300LineBlock.lineBlockType`, enum `LineBlockType`, flagi):

```
TEL=1, C=2, Eap=6, E=20, Ea=28, (bez nazwy)=124, Eac=380, SHL=956, CBL2010=1084, CTz=2050
bity: WybieranieKierunku=4, Samoczynna=16, Stopowalna=32, PrzekazanieStopowaniaDoDrugiejStacji=128,
      AwaryjnaZmianaKierunku=256, ZmianaKierunkuPrzezWybranieKierunku=1024, CzerwoneNaPierwszymSBLKiedyUtwierdzenieWyjazdowego=4096
```

Łazy 4ŁC/6ŁC mają w grze wartość **124**, bez nazwy, z bitem „Samoczynna”. Według użytkownika to typ C jednokierunkowy z Ko w Łazach. Rozbieżność odnotuj, ale **decyduje użytkownik**.

**Konwerter i edytor**:
- `tools/simrail/zob_do_suk.py`: `TYPY_BLOKAD` tłumaczy kod gry albo typ SUK z mapy `<układ>.simrail.json` (pole `"blokady"`). Typy `sbl1wj` / `pol1wj` oznaczają jednokierunkową „wjazd do mnie”: `defDir` jest wtedy skierowany do stacji, a Ko daje ta stacja.
- Edytor zobrazowania (`app/Lcs.EdytorZobrazowania2`, zakładka **Gra**, sekcja „Blokady liniowe”) ustawia typ z listy `ObrMapaGry.TypyBlokadSuk` (`app/Lcs.Model/ObrGra.cs`). Nowy typ (np. `c`, `c1`, `c1wj`) dopisz w obu miejscach.
- Łazy mają dziś w mapie `lb_m4bl` i `lb_m6bl` = `pol1wj`.

## Co zrobić

1. **Ustal reguły typu C** ze źródeł. Wypisz je krótko z odnośnikami (dokument, paragraf):
   - jednokierunkowa i dwukierunkowa: stany, przyciski (Po, Ko, Poz, dPo, dKo, ewentualnie inne), warunki każdego przycisku, kontrolki na pulpicie, przeciwwtórność, zachowanie przy sygnale zastępczym / rozkazie pisemnym, alarmy.
2. **Porównaj z obecną PBL** w `Blocks.cs`. Wypisz różnice i zdecyduj: dopasować `pol`/`pol1` albo dodać osobny typ.
3. **Symulacja własna**: zaimplementuj reguły w `Sim/Kz/Blocks.cs` (i `Commands.cs`, jeśli trzeba). Komunikaty odmowy po polsku, z podaniem warunku.
4. **Pulpit**: wskazania szlaku typu C w `UI/PanelView.cs`: strzałka kierunku stała dla jednokierunkowej, stan „zablokowany blokiem początkowym”, „oczekuje Ko”, „Ko możliwy”. Rysuj według Ie-104 / zobrazowania pulpitu, bez wymyślania symboli.
5. **Pulpit zdalny SimRail**: meldunek szlaku z flag `LineBlockState`, przyciski wysyłające polecenia z tabeli wyżej. Nie zakładaj, że gra przyjmie polecenie. Pokaż wynik i odmowę z gry w Zdarzeniach (jak dziś: `KO → gra: wysłano/odrzucono (…)`).
6. **Konwerter i edytor**: nowe typy, opis w edytorze („PBL typu C jednokier. – wjazd (Ko u mnie)” itp.).
7. **Testy**: self-test w `Sim/SelfTest.cs` (albo tam, gdzie są testy blokad). Scenariusze:
   - jednokierunkowa: wyjazd → Pwl → Po → pociąg na szlaku → przyjazd w całości → Ko → szlak wolny,
   - Ko przed przybyciem pociągu odrzucony,
   - dKo przy wjeździe na sygnał zastępczy,
   - dwukierunkowa: Poz zmienia kierunek tylko przy wolnym, odblokowanym szlaku,
   - jednokierunkowa: Wbl/Pzk/Poz odrzucone.
8. **Zbuduj** `dotnet build -c Release` dla `app/LcsWidzew`, `app/Lcs.EdytorZobrazowania2` i (jeśli zmieniany) mod SimRailMost. Uruchom self-test. Zrzut pulpitu Łazów:
   ```
   $env:LCS_ZRZUT_ROZMIAR='2000x1150'
   LcsWidzew.exe --station "<SimRail>\UserData\SimRailMost\suk\stacje\Lazy\Lazy_zob.json" --screenshot zrzut.png 3
   ```
   Przebudowa układu Łazów: `tools\simrail\posterunek.cmd buduj Lazy`.

## Ograniczenia

- Inne sesje mogą równocześnie zmieniać pliki w repo (`git status` przed zmianą). Nie nadpisuj cudzych niezatwierdzonych zmian i **nie commituj bez polecenia użytkownika**.
- Nie zmieniaj zachowania SBL ani istniejących stacji (Koluszki, Bełchów, Płyćwia, Rogów), chyba że to konieczne. Zmianę wtedy opisz.
- Czego nie sprawdzisz na żywej grze, opisz jako „niesprawdzone w grze”.

## Na koniec podaj

- listę reguł typu C ze źródłami i z pozycjami „do potwierdzenia”,
- zmienione pliki i co w nich zrobiono,
- wynik buildów i testów,
- co trzeba sprawdzić w grze na posterunku Łazy (tory 4 i 6) i jak.
