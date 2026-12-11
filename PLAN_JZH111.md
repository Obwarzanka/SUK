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
- SPTTiŁ, „Przekazanie urządzeń typu JZH 111” – https://spttil.org.pl/wpisy/urzadzenia-jzh/ (historia, Zawiercie).
- Lewiński, Perzyński, Problemy Kolejnictwa 153 – zasada bloków powtarzalnych i bezpieczeństwa (fail-safe).

Brak instrukcji obsługi ani dokumentacji fabrycznej – wszystko poniżej oznaczone **DOMYSŁ** wymaga potwierdzenia przez właściciela.

## 3. Model

- **Kostka** – komórka siatki: tor (pary punktów na brzegu: środki boków i narożniki; skrzyżowanie = dwie pary), zwrotnica (ostrze, plus, minus), sygnalizator (HSLF semafor wjazdowy, HSL wyjazdowy / drogowskazowy, DSL tarcza; kierunek jazdy, której dotyczy; sygnał manewrowy, W24), szlak, kozioł (opcjonalnie z przyciskiem), przycisk rozkazu, lampka (Uziemienie), licznik (Sz, NSz, Zcz), napis.
- Kostki łączą się, gdy ich punkty leżą naprzeciw siebie. Każdy tor należy do **odcinka izolowanego**. Sygnalizator należy do odcinka po stronie dojazdu.
- „Programowanie w gniazdach” modułów: wariant zasadniczy zwrotnicy (plus / minus), sygnał manewrowy semafora, W24.

## 4. Logika (Zaleznosci.cs) – co jest zrobione

Wg BSK:
- przebieg: adres sygnalizatora początkowego + adres końcowego + P / M; przebieg złożony (kilka elementarnych) zadaje się od początku do końca, sygnalizatory pośrednie otwierają się same (tarcza po drodze – Ms2);
- szukanie drogi od modułu początkowego do końcowego, wariant zasadniczy, inny wariant – zwrotnicą zamkniętą STOP;
- sprawdzenie zajętości i utwierdzeń (przebiegi sprzeczne), samoczynne przestawienie zwrotnic, ochrona boczna – bez niej nastawianie się przerywa;
- każda zwrotnica i każdy odcinek – osobna sekcja; zwalnianie kolejne po zajęciu i zwolnieniu odcinka, przy sygnale Stój i zwolnionej poprzedniej sekcji;
- Zcz na sygnalizatorze końcowym – 120 s, lampka miga na biało; manewr – Zw (od razu);
- STOP / Zw sygnalizatora (sygnał wraca), STOP / Zw zwrotnicy, Ln / Zw, IZ (adres + IZ + „+” / „−”), RZ po doprowadzeniu iglic;
- Sz / NSz (W24) dopóki trzymany przycisk, licznik; S – samoczynność (przebieg zostaje, sygnał wraca), Zw wyłącza;
- pulpit ciemny: powtarzacz bez lampki Stój (zielona / biała, miga przy przepalonej żarówce Stój), szczeliny zwrotnic ciemne – położenie po wciśnięciu adresu, PZ, przy utwierdzeniu, zajętości, STOP; rozprucie – miga czerwono, brak kontroli – obie szczeliny migają biało; czerwona lampka zwrotnicy: STOP i Ln stale, zwarcie doziemne – miga, lampka zbiorcza Uziemienie.

**DOMYSŁY (do potwierdzenia):**
- D1. Ochrona boczna: od nieużywanej nogi zwrotnicy w drodze na zewnątrz; zwrotnica wjeżdżana od nogi – w drugim położeniu, sygnalizator zwrócony ku przebiegowi – chroni (Stój), od ostrza – obie gałęzie dalej. Brak wariantowej drogi ochronnej (OLL) i dróg ochronnych za sygnalizatorem końcowym.
- D2. Ostatni odcinek przebiegu zwalnia się po zajęciu, gdy poprzedni jest zwolniony (pociąg stoi na torze).
- D3. Utrata kontroli zwrotnicy przy sygnale zezwalającym cofa sygnał na stałe – przebieg do zwolnienia Zcz / Zw. STOP i Zw przywracają sygnał.
- D4. Przebieg manewrowy: wolne muszą być odcinki zwrotnic w drodze, tor docelowy może być zajęty.
- D5. Czas przekładania zwrotnicy 4 s, czas na nastawienie przebiegu 20 s, ważność IZ 10 s.
- D6. Liczniki: Sz, NSz, Zcz (źródło wspomina tylko licznik sygnału zastępczego).
- D7. Pomocnicze zwolnienie przebiegu – źródła go nie opisują; nie zrobione.
- D8. Obsługa myszą: przycisk adresowy zostaje „wciśnięty” (zamiast trzymania), kolejny – drugi adres, potem rozkaz; Sz trzyma się przyciskiem myszy.

## 5. Otwarte sprawy

- Kolory kostek i szczelin, wygląd przycisków (środek kostki „zmienionej konstrukcji”) – przybliżone, bez zdjęcia pulpitu w `Zrodla/`.
- Rejony manewrowe (Rm, moduł obsługi lokalnej rejonu), skrzyżowanie jako moduł SKL z własną logiką, powiązanie z blokadą JZB-111 (LBL) i typu C (MBL), tastatura – nie zrobione.
- Powiązanie z UT / SimRail i ruchem pociągów symulatora – nie zrobione (pociąg instruktora tylko zajmuje kolejne odcinki).
- Stacja testowa `app/Lcs.Jzh/Testy/stacja_testowa.jzh.json` to propozycja do testów, nie układ rzeczywisty.

## 6. Testy

- `PulpitJZH.exe --test wynik.txt zrzut.png` – logika na stacji testowej (37 sprawdzeń, `błędów: 0`) i zrzut okna z przebiegami, Sz, STOP, usterką żarówki.
- `EdytorJZH.exe --test wynik.txt zrzut.png` – operacje edytora (wstawianie, numer zwrotnicy, obrót, cofnij / ponów, gumka, kontrola, zapis / odczyt), `błędów: 0`.
- Zrzuty: `zrzuty/EdytorJZH_stacja_testowa.png`, `zrzuty/PulpitJZH_stacja_testowa.png`.
