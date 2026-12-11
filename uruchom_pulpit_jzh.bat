@echo off
setlocal
set "SUK_PROJECT=Lcs.PulpitJzh"
set "SUK_EXE=PulpitJZH"
call "%~dp0tools\uruchom_program.cmd" %*
exit /b %errorlevel%
