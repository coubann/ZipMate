@echo off
setlocal
"%~dp0ZipMate.exe" --install-shell --notify
exit /b %errorlevel%
