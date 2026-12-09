# Сборка и публикация переносимого агента и страницы в локальный сайт Open Server Panel.

param(
    [string]$SiteRoot = 'C:\OSPanel\home\october-art.local',
    [bool]$Sign = $true
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot
$project = Join-Path $repo 'src\GostCheck.Agent\GostCheck.Agent.csproj'
$profile = Join-Path $repo 'src\GostCheck.Agent\Properties\PublishProfiles\PortableWinX64.pubxml'
$page = Join-Path $repo 'web\index.html'
$feedback = Join-Path $repo 'web\feedback.php'
$download = Join-Path $repo 'web\download'
$assets = Join-Path $repo 'web\assets'
$v2portable = Join-Path $repo '2.0 Beta\publish\relis\GUI_Portable_WinX64\GostCheck.App.exe'
$v2msi = Join-Path $repo '2.0 Beta\publish\relis\Installer_MSI\GostCheck.Setup.msi'

Write-Host 'Публикация GostCheck.Agent (win-x64, self-contained, single-file)...'
dotnet publish $project -p:PublishProfile=$profile --nologo
if ($LASTEXITCODE -ne 0) { throw 'dotnet publish завершился с ошибкой' }

$published = Join-Path $repo 'publish\web-agent\GostCheck.Agent.exe'
if (-not (Test-Path $published)) { throw "Не найден опубликованный агент: $published" }

New-Item -ItemType Directory -Force $download | Out-Null
Copy-Item $published (Join-Path $download 'GostCheck.Agent.exe') -Force

if (Test-Path $v2portable) {
    Copy-Item $v2portable (Join-Path $download 'GostCheck-2.0-beta-portable.exe') -Force
    Write-Host 'Скопирована портативная версия 2.0 Beta.'
}
if (Test-Path $v2msi) {
    Copy-Item $v2msi (Join-Path $download 'GostCheck-2.0-beta-setup.msi') -Force
    Write-Host 'Скопирован MSI 2.0 Beta.'
}

if ($Sign) {
    Write-Host 'Подпись агента самоподписанным сертификатом...'
    & (Join-Path $PSScriptRoot 'Sign-Agent.ps1') -Exe (Join-Path $download 'GostCheck.Agent.exe')
}

$hash = (Get-FileHash (Join-Path $download 'GostCheck.Agent.exe') -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  GostCheck.Agent.exe" | Set-Content (Join-Path $download 'GostCheck.Agent.sha256') -Encoding ascii

# Архив GostCheck.Agent.zip намеренно не создаётся: он дублировал .exe на 42 МБ,
# а нужен был только ради отдельного .cer. Сертификат и SHA-256 публикуются
# самостоятельными файлами.

Write-Host "Агент: $([math]::Round((Get-Item (Join-Path $download 'GostCheck.Agent.exe')).Length / 1MB, 1)) МБ"
Write-Host "SHA-256: $hash"

if (Test-Path $SiteRoot) {
    $siteDownload = Join-Path $SiteRoot 'download'
    New-Item -ItemType Directory -Force $siteDownload | Out-Null
    Copy-Item $page (Join-Path $SiteRoot 'index.html') -Force
    if (Test-Path $feedback) {
        Copy-Item $feedback (Join-Path $SiteRoot 'feedback.php') -Force
    }
    if (Test-Path $assets) {
        $siteAssets = Join-Path $SiteRoot 'assets'
        New-Item -ItemType Directory -Force $siteAssets | Out-Null
        Copy-Item (Join-Path $assets '*') $siteAssets -Recurse -Force
    }
    Copy-Item (Join-Path $download 'GostCheck.Agent.exe') $siteDownload -Force
    Copy-Item (Join-Path $download 'GostCheck.Agent.sha256') $siteDownload -Force
    if (Test-Path (Join-Path $download 'GostCheck.Agent.cer')) {
        Copy-Item (Join-Path $download 'GostCheck.Agent.cer') $siteDownload -Force
    }
    foreach ($name in 'GostCheck-2.0-beta-portable.exe', 'GostCheck-2.0-beta-setup.msi') {
        if (Test-Path (Join-Path $download $name)) {
            Copy-Item (Join-Path $download $name) $siteDownload -Force
        }
    }
    Write-Host "Сайт обновлён: $SiteRoot"
} else {
    Write-Warning "Каталог локального сайта не найден: $SiteRoot"
}
