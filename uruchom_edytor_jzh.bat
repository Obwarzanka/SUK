@echo off
setlocal
set "SUK_PROJECT=Lcs.EdytorJzh"
set "SUK_EXE=EdytorJZH"
call "%~dp0tools\uruchom_program.cmd" %*
exit /b %errorlevel%
