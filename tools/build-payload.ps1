param(
    [string]$Source = "",
    [string]$Output = ""
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
if ([string]::IsNullOrEmpty($Source)) { $Source = Join-Path $root "payload\Foxhound" }
if ([string]::IsNullOrEmpty($Output)) { $Output = Join-Path $root "build\payload.zip" }

if (-not (Test-Path (Join-Path $Source "Foxhound.exe"))) {
    throw "No encuentro Foxhound.exe en '$Source'. Copia la carpeta Foxhound (Foxhound.exe, victory.exe, profile.toml, bcpack-tables.bin, streamline y D3D12) en payload\Foxhound."
}
if (-not (Test-Path (Join-Path $Source "profile.toml"))) {
    throw "Falta profile.toml en '$Source'."
}
if (-not (Test-Path (Join-Path $Source "bcpack-tables.bin"))) {
    throw "Falta bcpack-tables.bin en '$Source'."
}
if (-not (Test-Path (Join-Path $Source "streamline\bin\x64\sl.interposer.dll"))) {
    throw "Falta streamline\bin\x64\sl.interposer.dll en '$Source'."
}

$stage = Join-Path $root "build\payload"
$payloadRoot = Join-Path $stage "Foxhound"
$zip = $Output
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $zip) | Out-Null

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Force -Path $payloadRoot | Out-Null

Write-Host "Preparando paquete desde $Source"
& robocopy $Source $payloadRoot /E /XD development /XF *.pdb /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) { throw "robocopy falló con código $LASTEXITCODE" }

if (Test-Path $zip) { Remove-Item $zip -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory($stage, $zip, [System.IO.Compression.CompressionLevel]::Optimal, $false)
Remove-Item $stage -Recurse -Force

$size = (Get-Item $zip).Length
Write-Host ("Paquete listo: {0} ({1:N1} MB)" -f $zip, ($size / 1MB))
