Polecenia specjalne do gry, blokada typu C, Łazy.

## Zmiany
- Pulpit zdalny SimRail – polecenia specjalne zwrotnic i liczników osi: PlusBZ, MinBZ, KSR, ZeroLO (inicjacja, potwierdzenie
  po 6 s). SZ i NSZ potwierdzane po 6 s – gra odrzucała potwierdzenie wcześniejsze niż 5 s po inicjacji.
- ZMK / oZMK / ZeroLO na zwrotnicy trafiają do zwrotnicy w grze (wcześniej do odcinka – gra odrzucała).
- Zastopowana zwrotnica rysowana jak w grze – różowy odcinek na ułożonej gałęzi.
- Mod SimRailMost 0.12.8: zastopowana / zamknięta zwrotnica nie blokuje przebiegu, gdy leży we właściwym położeniu;
  napisy historii jak w pulpicie gry (SZP, NSZP, PLUSBZ, MINBZ, KSR/KSRP, ZLO/ZLOP); KO z SUK bez wyjątku w SendRPCCall.
- Blokada liniowa typu C (dwukierunkowa `c`, jednokierunkowa `c1` / `c1wj`): bloki Po, Ko, Pzk, dPo, dKo, symbol trzyokienkowy.
- Konwertery stacji: tory kreskowe (bez kontroli niezajętości), opisy torów, zwrotnic, sygnalizatorów i szlaków z edytora zobrazowania.

## Uwagi
- Potwierdzenie PlusBZ / MinBZ ustalone z wyliczenia poleceń gry, bez podsłuchu pulpitu gry – może wymagać poprawki.
- Zmiany niesprawdzone jeszcze w grze na żywo.

## Wymagania
Windows 10/11 x64, .NET Desktop Runtime 10.0 (≥ 10.0.13), Python 3 (skrypty stacji), SimRail + MelonLoader 0.7.x.

Instrukcja: `INSTRUKCJA.md` w paczce. Wersja rozwojowa.

Rysunek Koluszek pochodzi z gry SimRail – tylko do własnego użytku.
