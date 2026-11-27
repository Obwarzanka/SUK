@echo off
rem Nowa stacja SUK z pliku pulpitu SimRail .ebis - bez gry i bez moda SimRailMost.
rem   z_ebis.cmd "D:\pulpity\WP_PIP.ebis" [KOD]     (albo przeciagnij plik .ebis na ten skrypt)
rem Plik .ebis zamieniany jest na zrzut pulpitu w formacie moda (UserData\SimRailMost\pulpit_*.json),
rem a dalej wszystko robi zwykly nowa_stacja.cmd. Nazwa posterunku - jak w SRK (ScreenStatus pulpitu, np. "Wloszczowa Polnoc").
rem Tylko pulpity komputerowe (EBIScreen300, pliki *_PIP.ebis). Rysunek pochodzi z gry SimRail - tylko do wlasnego uzytku.
setlocal EnableExtensions
chcp 65001 >nul
call "%~dp0ustawienia.cmd" || goto koniec

set "EBIS=%~1"
if not defined EBIS set /p "EBIS=Sciezka pliku .ebis: "
if not defined EBIS goto koniec
set "EBIS=%EBIS:"=%"
if not exist "%EBIS%" ( echo Nie ma pliku: %EBIS% & goto koniec )

set "POST="
set "WYNIK=%TEMP%\z_ebis_%RANDOM%.txt"
%SUK_PY% -I "%SUK_NARZEDZIA%\ebis_do_pulpitu.py" "%EBIS%" "%SUK_ZRZUTY%" > "%WYNIK%" || ( del "%WYNIK%" 2>nul & goto blad )
type "%WYNIK%"
rem pierwsza kolumna (do tabulatora) = posterunek pierwszego ekranu
for /f "usebackq tokens=1 delims=	" %%a in ("%WYNIK%") do if not defined POST set "POST=%%a"
del "%WYNIK%" 2>nul
if not defined POST goto blad

call "%~dp0nowa_stacja.cmd" "%POST%" %2
goto koniec

:blad
echo Nie udalo sie zamienic pliku .ebis na zrzut pulpitu.
:koniec
if "%~1"=="" pause
endlocal
