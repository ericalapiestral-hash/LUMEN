@echo off
setlocal
cd /d "%~dp0"
where git >nul 2>&1 || (echo Install Git for Windows first. & pause & exit /b 1)
where gh >nul 2>&1 || (echo Install GitHub CLI from https://cli.github.com/ first. & pause & exit /b 1)
gh auth status --hostname github.com
if errorlevel 1 (echo Run gh auth login first. & pause & exit /b 1)
for /f "delims=" %%i in ('gh api user --jq .login') do set "OWNER=%%i"
if /i not "%OWNER%"=="ericalapiestral-hash" (echo Unexpected GitHub account. Switch account first. & pause & exit /b 1)
if exist .git (echo Existing Git repository. Use normal Git commands instead. & pause & exit /b 1)
echo This publishes LUMEN source publicly to ericalapiestral-hash/LUMEN.
choice /M "Publish v4.1.0 to a new or empty public LUMEN repository"
if errorlevel 2 exit /b 0
gh repo view ericalapiestral-hash/LUMEN >nul 2>&1
if errorlevel 1 (
 gh repo create ericalapiestral-hash/LUMEN --public || goto fail
)
for /f "delims=" %%i in ('gh repo view ericalapiestral-hash/LUMEN --json visibility --jq .visibility') do set "VIS=%%i"
if /i not "%VIS%"=="PUBLIC" (echo Public releases are required for this updater. No changes made. & pause & exit /b 1)
gh auth setup-git || goto fail
git ls-remote --exit-code https://github.com/ericalapiestral-hash/LUMEN.git >nul 2>&1
if "%errorlevel%"=="0" (echo Repository already contains refs. No overwrite. & pause & exit /b 1)
if not "%errorlevel%"=="2" goto fail
git init -b main || goto fail
git add -- Lumen.cs Updater.cs SelfTest.cs Performance.cs Build_LUMEN.cmd Start_LUMEN.cmd Publish_GitHub.cmd README.md .gitignore .github optional-reshade || goto fail
git commit -m "Initial LUMEN 4.1.0" || goto fail
git remote add origin https://github.com/ericalapiestral-hash/LUMEN.git || goto fail
git push -u origin main || goto fail
git tag v4.1.0 || goto fail
git push origin v4.1.0 || goto fail
echo Source and release tag pushed. Check the Actions tab for the build result.
start "" "https://github.com/ericalapiestral-hash/LUMEN/actions"
pause
exit /b 0
:fail
echo Publication stopped. Review the command output. No existing repository is overwritten.
pause
exit /b 1
