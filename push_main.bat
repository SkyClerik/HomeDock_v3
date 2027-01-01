@echo off
chcp 65001 > nul
title HomeDock — Отправка main в GitHub

set "ROOT_DIR=%~dp0"
if "%ROOT_DIR:~-1%"=="\" set "ROOT_DIR=%ROOT_DIR:~0,-1%"

powershell -NoProfile -ExecutionPolicy Bypass -Command ^
  "$ErrorActionPreference = 'Stop'; " ^
  "$root = $env:ROOT_DIR; " ^
  "$remoteUrl = git -C $root config --get remote.origin.url; " ^
  "if ([string]::IsNullOrWhiteSpace($remoteUrl)) { throw 'Не настроен remote origin в репозитории' }; " ^
  "Write-Host '>>> git add .' -ForegroundColor Cyan; " ^
  "git -C $root add .; " ^
  "Write-Host '>>> git commit' -ForegroundColor Cyan; " ^
  "git -C $root commit -m 'Release update' -q; " ^
  "if ($LASTEXITCODE -ne 0) { Write-Host 'Нечего коммитить или ошибка коммита (продолжаю)' -ForegroundColor Yellow }; " ^
  "Write-Host '>>> git push origin main' -ForegroundColor Cyan; " ^
  "git -C $root push origin main; " ^
  "Write-Host 'ГОТОВО! main обновлён.' -ForegroundColor Green"

echo.
pause