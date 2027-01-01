@echo off
setlocal
title Alpha X Personal AI - Temporary AI session
cd /d "%~dp0" || goto failed
set "DESK_PROVIDERS="
if not exist "frontend\app.js" goto failed
if not exist "frontend\pair.html" goto failed
if not exist "frontend\pair.js" goto failed
if not exist "frontend\index.html" goto failed
if not exist "frontend\style.css" goto failed
if not exist "backend\bin\Desk-AI.exe" call build.cmd private-ai
if not exist "backend\bin\Desk-AI.exe" goto failed
".\backend\bin\Desk-AI.exe" session-ai
if errorlevel 1 goto failed
exit /b 0
:failed
echo Private AI session unavailable. See md\LIVE-SETUP.md. Never enter a key at a command prompt.
pause
exit /b 1

