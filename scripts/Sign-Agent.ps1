param(
    [string]$Exe = 'web\download\GostCheck.Agent.exe',
    [string]$Cer = 'web\download\GostCheck.Agent.cer',
    [string]$Subject = 'CN=GostCheck Agent, O=GostCheck, C=RU',
    [string]$TimestampUrl = 'http://timestamp.digicert.com',
    [switch]$NoTimestamp
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot

function Resolve-RepoPath([string]$path) {
    if ([System.IO.Path]::IsPathRooted($path)) { return $path }
    return Join-Path $repo $path
}

$exePath = Resolve-RepoPath $Exe
$cerPath = Resolve-RepoPath $Cer
if (-not (Test-Path $exePath)) { throw "File not found: $exePath" }

$signtool = Get-Command signtool.exe -ErrorAction SilentlyContinue |
    Select-Object -First 1 -ExpandProperty Source
if (-not $signtool) {
    $kits = Join-Path ${env:ProgramFiles(x86)} 'Windows Kits\10\bin'
    if (Test-Path $kits) {
        $signtool = Get-ChildItem $kits -Recurse -Filter signtool.exe -ErrorAction SilentlyContinue |
            Where-Object { $_.FullName -match '\\x64\\' } |
            Sort-Object FullName -Descending |
            Select-Object -First 1 -ExpandProperty FullName
    }
}
if (-not $signtool) { throw 'signtool.exe not found. Install the Windows SDK.' }

$cert = Get-ChildItem Cert:\CurrentUser\My -ErrorAction SilentlyContinue |
    Where-Object {
        $_.Subject -eq $Subject -and
        $_.HasPrivateKey -and
        $_.NotAfter -gt (Get-Date) -and
        ($_.EnhancedKeyUsageList.ObjectId -contains '1.3.6.1.5.5.7.3.3')
    } |
    Sort-Object NotAfter -Descending |
    Select-Object -First 1

if (-not $cert) {
    $cert = New-SelfSignedCertificate -Type CodeSigningCert -Subject $Subject `
        -KeyAlgorithm RSA -KeyLength 3072 -HashAlgorithm SHA256 -KeyExportPolicy Exportable `
        -CertStoreLocation Cert:\CurrentUser\My -NotAfter (Get-Date).AddYears(3)
    Write-Host "Created self-signed code-signing certificate: $($cert.Thumbprint)"
} else {
    Write-Host "Using code-signing certificate: $($cert.Thumbprint)"
}

New-Item -ItemType Directory -Force (Split-Path -Parent $cerPath) | Out-Null
Export-Certificate -Cert $cert -FilePath $cerPath -Type CERT -Force | Out-Null

$signArgs = @('sign', '/fd', 'SHA256')
if (-not $NoTimestamp) {
    $signArgs += @('/td', 'SHA256', '/tr', $TimestampUrl)
}
$signArgs += @('/sha1', $cert.Thumbprint, '/v', $exePath)

& $signtool @signArgs
if ($LASTEXITCODE -ne 0) { throw "signtool failed with exit code $LASTEXITCODE" }

$signature = Get-AuthenticodeSignature $exePath
if (-not $signature.SignerCertificate -or
    $signature.SignerCertificate.Thumbprint -ne $cert.Thumbprint) {
    throw 'Signature check failed: the signer certificate does not match.'
}

$hash = (Get-FileHash $exePath -Algorithm SHA256).Hash.ToLowerInvariant()
$shaPath = [System.IO.Path]::ChangeExtension($exePath, '.sha256')
"$hash  $([System.IO.Path]::GetFileName($exePath))" |
    Set-Content $shaPath -Encoding ascii

Write-Host "Signed: $exePath"
Write-Host "SHA-256: $hash"
