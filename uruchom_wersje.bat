@echo off
rem Uruchamia wybrana wersje SUK / Edytora zobrazowania / Edytora UT: biezacy kod, robocza paczka SUKdriver albo wydanie 0.1.x.
rem Bez argumentow - menu. Przyklady: uruchom_wersje.bat -Wersja SUKdriver -Program SUK -Stacja B
rem                                   uruchom_wersje.bat -Lista
setlocal
set "PS=pwsh"
where pwsh >nul 2>&1 || set "PS=powershell"
%PS% -NoProfile -ExecutionPolicy Bypass -File "%~dp0tools\uruchom_wersje.ps1" %*
set "R=%errorlevel%"
if not "%R%"=="0" if not defined SUK_NO_PAUSE pause
exit /b %R%
