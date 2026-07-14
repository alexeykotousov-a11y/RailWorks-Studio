@echo off
setlocal
cd /d "%~dp0"
if not exist "RailWorksStudio.sln" (
  echo ERROR: RailWorksStudio.sln was not found.
  pause
  exit /b 1
)
start "" "RailWorksStudio.sln"
endlocal
