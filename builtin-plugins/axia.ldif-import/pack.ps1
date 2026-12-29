param(
    [string]$Configuration = "Release",
    [string]$OutputZip = "axia.ldif-import-1.0.0.axia-pkg"
)

$ErrorActionPreference = "Stop"
$root = $PSScriptRoot
$stage = Join-Path $root ".stage"

if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
New-Item -ItemType Directory -Path (Join-Path $stage "backend") | Out-Null
New-Item -ItemType Directory -Path (Join-Path $stage "frontend") | Out-Null

dotnet build (Join-Path $root "backend\AxiaLdifImportPlugin.csproj") -c $Configuration
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$dll = Join-Path $root "backend\bin\$Configuration\net10.0\AxiaLdifImportPlugin.dll"
Copy-Item $dll (Join-Path $root "backend\AxiaLdifImportPlugin.dll") -Force
Copy-Item (Join-Path $root "manifest.json") (Join-Path $stage "manifest.json")
Copy-Item $dll (Join-Path $stage "backend\AxiaLdifImportPlugin.dll")
Copy-Item (Join-Path $root "frontend\index.js") (Join-Path $stage "frontend\index.js")

$dest = Join-Path $root $OutputZip
$tempZip = "$dest.zip"
if (Test-Path $tempZip) { Remove-Item $tempZip -Force }
if (Test-Path $dest) { Remove-Item $dest -Force }
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $tempZip
Move-Item -Path $tempZip -Destination $dest -Force

Remove-Item $stage -Recurse -Force
Write-Host "Created package: $dest"
