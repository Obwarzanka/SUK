@echo off
rem Okno z lista wszystkich stacji: otwarcie w Edytorze zobrazowania (EZ) albo uruchomienie pulpitu SUK.
setlocal
set "PS=pwsh"
where pwsh >nul 2>&1 || set "PS=powershell"
%PS% -NoProfile -STA -ExecutionPolicy Bypass -File "%~dp0tools\uruchom_stacje.ps1" %*
set "R=%errorlevel%"
if not "%R%"=="0" if not defined SUK_NO_PAUSE pause
exit /b %R%
