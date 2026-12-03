@echo off
rem Pulpit LCS z kilku stacji SUK (stacje obok siebie, od lewej w podanej kolejnosci) - do pulpitu zdalnego SimRail.
rem   lcs.cmd <NazwaLCS> <stacja1> <stacja2> ...     np.  lcs.cmd LCS_CMK Gora_W... Psary Knap... Wloszczowa_P... (nazwy folderow w stacje\)
rem   lcs.cmd <NazwaLCS>                             - ponownie, z lista stacji zapamietana w stacje\<NazwaLCS>\lcs.txt
rem Kazda stacja musi juz byc zrobiona (nowa_stacja.cmd albo z_ebis.cmd). Pulpit kazdej stacji jest budowany od nowa
rem z jej edytor\<stacja>.zob.json (poprawki z edytora zobrazowania widac od razu), potem stacje sa laczone w jeden uklad.
rem W SUK: okno "SimRail" -> serwer SRK (np. tcp://127.0.0.1:51528 na hoscie SimRailLAN) -> "Polacz z SRK" -> "Pulpit zdalny SimRail".
setlocal EnableExtensions EnableDelayedExpansion
chcp 65001 >nul
call "%~dp0ustawienia.cmd" || ( pause & exit /b 1 )

set "L=%~1"
if not defined L (
  echo Uzycie: lcs.cmd ^<NazwaLCS^> ^<stacja1^> ^<stacja2^> ...
  echo Twoje stacje:
  for /d %%d in ("%SUK_STACJE%\*") do if exist "%%d\edytor" echo    %%~nxd
  echo Zapisane LCS:
  for /d %%d in ("%SUK_STACJE%\*") do if exist "%%d\lcs.txt" echo    %%~nxd
  pause & exit /b 1
)
set "L=%L: =_%"
set "LD=%SUK_STACJE%\%L%"
if not exist "%LD%" mkdir "%LD%"

rem lista stacji: z argumentow (zapisywana) albo z lcs.txt
shift
if "%~1"=="" goto po_arg
if exist "%LD%\lcs.txt" del "%LD%\lcs.txt"
:arg
if "%~1"=="" goto po_arg
set "S=%~1"
set "S=!S: =_!"
set "S=!S:-=_!"
set "S=!S:.=_!"
>>"%LD%\lcs.txt" echo !S!
shift
goto arg
:po_arg
if not exist "%LD%\lcs.txt" ( echo Brak listy stacji LCS %L% - podaj stacje: lcs.cmd %L% stacja1 stacja2 ... & pause & exit /b 1 )

set "PLIKI="
for /f "usebackq delims=" %%s in ("%LD%\lcs.txt") do (
  set "ST=%SUK_STACJE%\%%s"
  if not exist "!ST!\edytor\%%s.zob.json" ( echo Brak stacji %%s - najpierw nowa_stacja.cmd "%%s" & pause & exit /b 1 )
  %SUK_PY% -I "%SUK_NARZEDZIA%\zob_do_suk.py" "!ST!\edytor\%%s.zob.json" "!ST!\%%s_zob.json" >nul
  if errorlevel 1 ( echo Blad budowania pulpitu stacji %%s & pause & exit /b 1 )
  set PLIKI=!PLIKI! "!ST!\%%s_zob.json"
)
%SUK_PY% -I "%SUK_NARZEDZIA%\lcs_polacz.py" "%LD%\%L%_zob.json" "%L:_= %" %PLIKI%
if errorlevel 1 ( echo Blad laczenia stacji w LCS & pause & exit /b 1 )
if defined SUK_BEZ_STARTU exit /b 0
start "" "%SUK_PROGRAMY%\SUK\LcsWidzew.exe" --station "%LD%\%L%_zob.json"
