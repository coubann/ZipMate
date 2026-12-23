@echo off
setlocal
"%~dp0ZipMate.exe" --uninstall-shell --notify
exit /b %errorlevel%
