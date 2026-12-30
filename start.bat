@echo off
REM Starts the API (port 5276) and the Angular UI (port 4200) in two windows, then opens the browser.
setlocal
cd /d "%~dp0"

if not exist "frontend\node_modules" (
  echo Installing frontend packages, first run only...
  pushd frontend
  call npm install
  popd
)

start "Claims API (close to stop)" cmd /k "cd /d %~dp0backend\src\ClaimsWorkbench.Api && dotnet run --urls http://localhost:5276"
start "Claims UI (close to stop)" cmd /k "cd /d %~dp0frontend && npm start"

echo Waiting for the servers to start...
timeout /t 20 /nobreak >nul
start http://localhost:4200
echo Done. Close the two server windows to stop the app.
