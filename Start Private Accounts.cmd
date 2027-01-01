@echo off
setlocal
title Alpha X Personal AI - Private account setup
cd /d "%~dp0" || goto failed
if not exist "backend\bin\Desk-Accounts.exe" call build.cmd private-accounts
if not exist "backend\bin\Desk-Accounts.exe" goto failed
".\backend\bin\Desk-Accounts.exe" private-setup
if errorlevel 1 goto failed
exit /b 0
:failed
echo Private account setup unavailable. See md\CONNECTIONS.md.
pause
exit /b 1

