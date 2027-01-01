@echo off
cd /d "%~dp0"
setlocal
if not exist "backend\bin" mkdir "backend\bin"
set "ALPHA_BUILD_OUTPUT=backend\bin\Desk.exe"
if /i "%~1"=="private-accounts" set "ALPHA_BUILD_OUTPUT=backend\bin\Desk-Accounts.exe"
if /i "%~1"=="private-ai" set "ALPHA_BUILD_OUTPUT=backend\bin\Desk-AI.exe"
"%SystemRoot%\Microsoft.NET\Framework64\v4.0.30319\csc.exe" /nologo /out:"%ALPHA_BUILD_OUTPUT%" /r:System.Web.Extensions.dll /r:System.Xml.Linq.dll /r:System.Security.dll /r:System.Web.dll /r:System.Drawing.dll backend\*.cs backend\tests\*.cs backend\hosting\AccessPolicy.cs









