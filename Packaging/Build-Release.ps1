# Construit une version de Traduxo (installateur + paquet de mise à jour) dans Releases\<version>. Ne publie rien.
param(
    [Parameter(Mandatory = $true)]
    [ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version
)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'Traduxo'
$toolDirectory = Join-Path $root 'obj/VelopackTools'
$tool = Join-Path $toolDirectory 'vpk.exe'
$publishDirectory = Join-Path $root "obj/VelopackPublish/$Version"
$releaseDirectory = Join-Path $root "Releases/$Version"
# Même version de vpk que le paquet Velopack de l'application.
if (!(Test-Path -LiteralPath $tool)) {
    dotnet tool install vpk --version 1.2.0 --tool-path $toolDirectory
    if ($LASTEXITCODE -ne 0) { throw 'Installation de Velopack impossible.' }
}
New-Item -ItemType Directory -Path $releaseDirectory -Force | Out-Null
dotnet publish (Join-Path $project 'Traduxo.csproj') -c Release -r win-x64 --self-contained true -o $publishDirectory "-p:Version=$Version" -p:NuGetAudit=false
if ($LASTEXITCODE -ne 0) { throw 'Publication de Traduxo impossible.' }
& $tool pack --packId Traduxo --packTitle Traduxo --packVersion $Version --packDir $publishDirectory --mainExe Traduxo.exe --runtime win-x64 --channel win --icon (Join-Path $project 'Assets/Icons/traduxo.ico') --outputDir $releaseDirectory --skip-updates true
if ($LASTEXITCODE -ne 0) { throw 'Création de la version impossible.' }
Write-Host "Version prête dans $releaseDirectory. À publier sur GitHub : Traduxo-win-Setup.exe, Traduxo-$Version-full.nupkg, releases.win.json."
