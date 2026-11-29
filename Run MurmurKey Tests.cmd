@echo off
setlocal DisableDelayedExpansion
chcp 65001 >nul
title tools/windows-ptt - Run MurmurKey Tests
pushd "%~dp0"
if errorlevel 1 goto failed
where dotnet >nul 2>&1
if errorlevel 1 (
  echo Missing required tool: dotnet. See README.md for setup.
  goto failed
)
if /i "%~1"=="--check" goto checked
echo Runs the MurmurKey unit and Windows-targeted cancellation/recovery tests.
echo.
dotnet test tests\WindowsPtt.Tests\WindowsPtt.Tests.csproj
if errorlevel 1 goto failed
set "result=0"
goto finish
:failed
set "result=%errorlevel%"
if "%result%"=="0" set "result=1"
echo.
echo The command failed. Review the error above.
goto finish
:checked
echo Working directory and required tools found. No project commands were run.
set "result=0"
:finish
popd
if /i not "%~1"=="--check" if not defined PROJECT_LAUNCHER_NO_PAUSE pause
exit /b %result%
