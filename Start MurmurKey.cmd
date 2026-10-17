@echo off
setlocal DisableDelayedExpansion
chcp 65001 >nul
title tools/windows-ptt - Start MurmurKey
pushd "%~dp0"
if errorlevel 1 goto failed
where dotnet >nul 2>&1
if errorlevel 1 (
  echo Missing required tool: dotnet. See README.md for setup.
  goto failed
)
if /i "%~1"=="--check" goto checked
echo Starts the tray app; keep it running for push-to-talk use. First launch can download the configured Whisper runtime and model.
echo.
dotnet run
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
