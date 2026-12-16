# Downloads the PawnIO driver setup that the HW Dash installer bundles.
# Run from the repo root (or anywhere) before `iscc installer\HWDash.iss`:
#   powershell -ExecutionPolicy Bypass -File installer\get-pawnio.ps1

$ErrorActionPreference = 'Stop'
$redist = Join-Path $PSScriptRoot 'redist'
$out    = Join-Path $redist 'PawnIO_setup.exe'
$url    = 'https://github.com/namazso/PawnIO.Setup/releases/latest/download/PawnIO_setup.exe'

New-Item -ItemType Directory -Force -Path $redist | Out-Null
Write-Host "Downloading PawnIO setup from $url"
Invoke-WebRequest -Uri $url -OutFile $out -UseBasicParsing

$sig = Get-AuthenticodeSignature $out
if ($sig.Status -ne 'Valid') {
    Remove-Item $out
    throw "PawnIO_setup.exe is not validly signed (status: $($sig.Status)). Not using it."
}

$hash = (Get-FileHash $out -Algorithm SHA256).Hash
Write-Host "Saved $out"
Write-Host "Signed by: $($sig.SignerCertificate.Subject)"
Write-Host "SHA-256:   $hash"
