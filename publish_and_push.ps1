$ErrorActionPreference = "Stop"
$root = $PSScriptRoot

# 1. Компилируем оба проекта в PublishSingleFile (в свои папки publish_light)
Write-Host "1/4 Сборка HomeDock.exe..." -ForegroundColor Cyan
dotnet publish "$root\HomeDock\HomeDock\HomeDock.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -o "$root\HomeDock\HomeDock\publish_light"

Write-Host "2/4 Сборка BrowserBridge.exe..." -ForegroundColor Cyan
dotnet publish "$root\BrowserBridge\BrowserBridge\BrowserBridge.csproj" -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o "$root\BrowserBridge\BrowserBridge\publish_light"

# 2. Собираем готовый дистрибутив в локальную папку Release_Build (можно сразу тестить!)
Write-Host "3/4 Сборка локального релиза в Release_Build\..." -ForegroundColor Cyan
$releaseDir = Join-Path $root "Release_Build"
if (Test-Path $releaseDir) { Remove-Item $releaseDir -Recurse -Force }

$targetMain = Join-Path $releaseDir "Main"
$targetApp  = Join-Path $targetMain "HomeDock"
$targetSave = Join-Path $targetMain "Save"

New-Item -ItemType Directory -Force -Path $targetApp, $targetSave | Out-Null

Copy-Item "$root\HomeDock\HomeDock\publish_light\HomeDock.exe" "$releaseDir\HomeDock.exe" -Force
Copy-Item "$root\src\*" "$targetApp\" -Recurse -Force -Exclude "Scripts.csproj","backups","tabs","settings.json"
Copy-Item "$root\BrowserBridge\BrowserBridge\publish_light\BrowserBridge.exe" "$targetApp\BrowserBridge.exe" -Force

# 3. Пушим исходники в main и готовый дистрибутив из Release_Build в ветку release
Write-Host "4/4 Отправка в GitHub (main + release)..." -ForegroundColor Cyan
$remoteUrl = git config --get remote.origin.url

git add .
git commit -m "Release update" -q 2>$null
git push origin main

$tempGit = Join-Path $env:TEMP "HomeDock_Release_Git"
if (Test-Path $tempGit) { Remove-Item $tempGit -Recurse -Force }
Copy-Item $releaseDir $tempGit -Recurse -Force

Push-Location $tempGit
try {
    git init -q
    git checkout -b release -q
    git add .
    git commit -m "Build release" -q
    git remote add origin $remoteUrl
    git push -f origin release
}
finally {
    Pop-Location
    Remove-Item $tempGit -Recurse -Force
}

Write-Host "Готово! Локальный билд лежит в Release_Build\, а ветки main и release обновлены на GitHub." -ForegroundColor Green
