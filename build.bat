@echo off
setlocal
set "shell=powershell.exe"
where pwsh.exe >nul 2>&1 && set "shell=pwsh.exe"
%shell% -NoProfile -ExecutionPolicy Bypass -File "%~dp0build.ps1" %*
exit /b %errorlevel%
