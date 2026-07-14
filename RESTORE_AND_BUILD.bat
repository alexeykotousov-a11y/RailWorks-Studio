@echo off
setlocal
cd /d "%~dp0"
echo ============================================================
echo RailWorks Studio RC34.8.1 - Clean, Restore and Build
echo ============================================================

for /d /r %%D in (bin,obj) do if exist "%%D" rd /s /q "%%D"

dotnet --info >nul 2>&1
if errorlevel 1 (
  echo ERROR: .NET SDK was not found in PATH.
  echo Open the solution in Visual Studio Installer and install .NET 8 SDK.
  pause
  exit /b 1
)

echo [1/2] Restoring solution...
dotnet restore "RailWorksStudio.sln" --ignore-failed-sources --force --nologo
if errorlevel 1 goto :failed

echo [2/2] Building solution...
dotnet build "RailWorksStudio.sln" -c Debug --no-restore --nologo
if errorlevel 1 goto :failed

echo.
echo BUILD SUCCEEDED.
pause
exit /b 0

:failed
echo.
echo BUILD FAILED. Copy the first error shown above.
pause
exit /b 1
