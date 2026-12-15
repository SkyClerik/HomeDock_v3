@echo off
chcp 65001 > nul
title HomeDock — Сборка папки релиза и отправка в Git

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$ErrorActionPreference = 'Stop'; " ^
  "$root = $env:ROOT_DIR; " ^
  "$launcherExe = \"$root\HomeDock\HomeDock\publish_light\HomeDock.exe\"; " ^
  "$bridgeExe = \"$root\BrowserBridge\BrowserBridge\publish_light\BrowserBridge.exe\"; " ^
  "if (!(Test-Path $launcherExe)) { throw \"Не найден $launcherExe\" }; " ^
  "if (!(Test-Path $bridgeExe)) { throw \"Не найден $bridgeExe\" }; " ^
  "Write-Host '1/2 Копирование файлов в Release_Build\...' -ForegroundColor Cyan; " ^
  "$releaseDir = Join-Path $root 'Release_Build'; " ^
  "if (Test-Path $releaseDir) { Remove-Item $releaseDir -Recurse -Force }; " ^
  "$targetApp = Join-Path $releaseDir 'Main\HomeDock'; " ^
  "$targetSave = Join-Path $releaseDir 'Main\Save'; " ^
  "New-Item -ItemType Directory -Force -Path $targetApp, $targetSave | Out-Null; " ^
  "Copy-Item $launcherExe \"$releaseDir\HomeDock.exe\" -Force; " ^
  "Copy-Item \"$root\src\*\" \"$targetApp\\\" -Recurse -Force -Exclude 'backups','settings.json'; " ^
  "Copy-Item $bridgeExe \"$targetApp\BrowserBridge.exe\" -Force; " ^
  "$debugTab = Join-Path $targetApp 'tabs\15_debug'; if (Test-Path $debugTab) { Remove-Item $debugTab -Recurse -Force }; " ^
  "Write-Host '2/2 Отправка в GitHub (main + release)...' -ForegroundColor Cyan; " ^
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
  "Write-Host 'ГОТОВО! Файлы скопированы в Release_Build\, ветки main и release обновлены.' -ForegroundColor Green"

echo.
pause
