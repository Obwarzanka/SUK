@echo off
setlocal
set "SUK_PROJECT=Lcs.Manipulator"
set "SUK_EXE=Manipulator"
call "%~dp0tools\uruchom_program.cmd" %*
exit /b %errorlevel%
