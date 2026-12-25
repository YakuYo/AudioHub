@echo off
chcp 65001 >nul
setlocal
set "ADB=%~dp0AudioHubData\tools\scrcpy-win64-v4.1\adb.exe"
set "LOG=%~dp0AudioHubData\boot.log"
rem AudioHub now uses its own temp dir; use the same one here so the test
rem does not hit a stale/blocked C:\Users\...\AppData\Local\Temp\adb.log
set "TEMP=%~dp0AudioHubData\tmp"
set "TMP=%TEMP%"
if not exist "%TEMP%" mkdir "%TEMP%"

echo ==========================================
echo   AudioHub - ADB diagnostic
echo ==========================================
echo TEMP=%TEMP%
if not exist "%ADB%" (
  echo [X] adb.exe not found:
  echo     %ADB%
  pause
  exit /b 1
)

echo.
echo [1/3] adb version
"%ADB%" version

echo.
echo [2/3] adb devices -l   (first call may take 5-10 s)
powershell -NoProfile -Command "$sw=[Diagnostics.Stopwatch]::StartNew(); & '%ADB%' devices -l; $rc=$LASTEXITCODE; Write-Host ('elapsed: ' + $sw.ElapsedMilliseconds + ' ms, exit=' + $rc); exit $rc"
set "RC=%ERRORLEVEL%"
echo exit code: %RC%

echo.
echo [3/3] last 20 lines of boot.log
if exist "%LOG%" (
  powershell -NoProfile -Command "Get-Content '%LOG%' -Tail 20 -Encoding UTF8"
) else (
  echo no boot.log yet
)

echo.
echo Expected: a line containing "device" plus a serial, for example:
echo   FY2411510117    device product:NX769J model:NX769J device:NX769J ...
echo.
echo If adb lists the device here but AudioHub shows none, send this output.
pause
