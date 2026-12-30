@echo off
REM Runs the backend and frontend test suites.
setlocal
cd /d "%~dp0"
echo === Backend tests ===
pushd backend
call dotnet test
set BACKEND=%ERRORLEVEL%
popd
echo === Frontend tests ===
pushd frontend
call npm test -- --watch=false
set FRONTEND=%ERRORLEVEL%
popd
echo.
echo Backend exit code: %BACKEND%   Frontend exit code: %FRONTEND%
