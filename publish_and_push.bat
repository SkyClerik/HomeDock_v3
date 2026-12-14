@echo off
chcp 65001 > nul
title HomeDock — Сборка и отправка релиза

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$ErrorActionPreference = 'Stop'; " ^
  "$root = $env:ROOT_DIR; " ^
  "Write-Host '1/4 Сборка HomeDock.exe...' -ForegroundColor Cyan; " ^
  "dotnet publish \"$root\HomeDock\HomeDock\HomeDock.csproj\" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o \"$root\HomeDock\HomeDock\publish_light\"; " ^
  "Write-Host '2/4 Сборка BrowserBridge.exe...' -ForegroundColor Cyan; " ^
  "dotnet publish \"$root\BrowserBridge\BrowserBridge\BrowserBridge.csproj\" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o \"$root\BrowserBridge\BrowserBridge\publish_light\"; " ^
  "Write-Host '3/4 Сборка локального релиза в Release_Build\...' -ForegroundColor Cyan; " ^
  "$releaseDir = Join-Path $root 'Release_Build'; " ^
  "if (Test-Path $releaseDir) { Remove-Item $releaseDir -Recurse -Force }; " ^
  "$targetApp = Join-Path $releaseDir 'Main\HomeDock'; " ^
  "$targetSave = Join-Path $releaseDir 'Main\Save'; " ^
  "New-Item -ItemType Directory -Force -Path $targetApp, $targetSave | Out-Null; " ^
  "Copy-Item \"$root\HomeDock\HomeDock\publish_light\HomeDock.exe\" \"$releaseDir\HomeDock.exe\" -Force; " ^
  "Copy-Item \"$root\src\*\" \"$targetApp\\\" -Recurse -Force -Exclude 'Scripts.csproj','backups','tabs','settings.json'; " ^
  "Copy-Item \"$root\BrowserBridge\BrowserBridge\publish_light\BrowserBridge.exe\" \"$targetApp\BrowserBridge.exe\" -Force; " ^
  "Write-Host '4/4 Отправка в GitHub (main + release)...' -ForegroundColor Cyan; " ^
  "$remoteUrl = git -C $root config --get remote.origin.url; " ^
  "git -C $root add .; " ^
  "git -C $root commit -m 'Release update' -q 2>$null; " ^
  "git -C $root push origin main; " ^
  "$tempGit = Join-Path $env:TEMP 'HomeDock_Release_Git'; " ^
  "if (Test-Path $tempGit) { Remove-Item $tempGit -Recurse -Force }; " ^
  "Copy-Item $releaseDir $tempGit -Recurse -Force; " ^
  "Push-Location $tempGit; " ^
  "try { " ^
  "  git init -q; " ^
  "  git checkout -b release -q; " ^
  "  git add .; " ^
  "  git commit -m 'Build release' -q; " ^
  "  git remote add origin $remoteUrl; " ^
  "  git push -f origin release; " ^
  "} finally { Pop-Location; Remove-Item $tempGit -Recurse -Force; } " ^
  "Write-Host 'ГОТОВО! Билд собран в Release_Build\, обе ветки отправлены на GitHub.' -ForegroundColor Green"

echo.
pause
