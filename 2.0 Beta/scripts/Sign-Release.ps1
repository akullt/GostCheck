<#
.SYNOPSIS
    Подпись релизных артефактов GostCheck через Authenticode (SHA-256 + метка времени).

.DESCRIPTION
    Подписывает единый .exe и MSI. Требуется установленный сертификат Code Signing
    с закрытым ключом и signtool.exe из Windows SDK (PATH).

.EXAMPLE
    .\scripts\Sign-Release.ps1 -Thumbprint "XXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXXX" `
        -TimestampUrl "http://timestamp.digicert.com"
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$Thumbprint,

    [string]$TimestampUrl = 'http://timestamp.digicert.com',

    [string]$Exe = 'publish\app-win-x64\GostCheck.App.exe',

    [string]$Msi = 'installer\GostCheck.Installer\bin\Release\ru-ru\GostCheck.Setup.msi'
)

$ErrorActionPreference = 'Stop'

$cert = @(Get-ChildItem Cert:\CurrentUser\My, Cert:\LocalMachine\My -ErrorAction SilentlyContinue |
    Where-Object { $_.Thumbprint -eq $Thumbprint.Replace(' ', '').ToUpperInvariant() })
if ($cert.Count -eq 0) {
    throw "Сертификат с отпечатком $Thumbprint не найден в хранилищах CurrentUser\My или LocalMachine\My"
}

foreach ($file in @($Exe, $Msi)) {
    if (-not (Test-Path $file)) { throw "Файл не найден: $file" }
}

signtool sign /fd SHA256 /tr $TimestampUrl /td SHA256 /sha1 $cert[0].Thumbprint $Exe
if (Test-Path $Msi) {
    signtool sign /fd SHA256 /tr $TimestampUrl /td SHA256 /sha1 $cert[0].Thumbprint $Msi
}

signtool verify /pa $Exe
if (Test-Path $Msi) { signtool verify /pa $Msi }
