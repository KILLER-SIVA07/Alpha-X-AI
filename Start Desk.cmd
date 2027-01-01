@echo off
setlocal
title Alpha X Personal AI
cd /d "%~dp0" || goto failed
set "DESK_PROVIDERS="
if not exist "frontend\index.html" goto incomplete
if not exist "frontend\style.css" goto incomplete
if not exist "frontend\app.js" goto incomplete
if not exist "frontend\pair.html" goto incomplete
if not exist "frontend\pair.js" goto incomplete
echo Preparing Alpha X Personal AI with the Windows compiler...
call build.cmd
if errorlevel 1 goto failed
if /i "%~1"=="no-browser" (
    ".\backend\bin\Desk.exe" desktop no-browser
) else (
    ".\backend\bin\Desk.exe" desktop
)
if errorlevel 1 goto failed
exit /b 0
:incomplete
echo Alpha X Personal AI is missing a website file. Keep the whole project folder together.
:failed
echo Alpha X Personal AI did not start normally. See START-HERE.txt for help.
pause
exit /b 1


