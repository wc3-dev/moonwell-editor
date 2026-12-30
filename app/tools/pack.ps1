#Requires -Version 7
<#
Makes the zip that a release has, from this folder and the core's and the page's beside it, and its SHA-256:
MoonwellEditor-<version>-win-x64.zip in artifacts/. The page's packages have to be there (npm ci). The .pdb files go into a zip of their own:
nobody needs them to run the program, but its places in the code can be read with them.
#>
param([string] $To = (Join-Path $PSScriptRoot '../artifacts'))

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$app = Resolve-Path (Join-Path $PSScriptRoot '..')
$web = Resolve-Path (Join-Path $app '../moonwell-editor-web')

# Nothing of an older one may get into it.
if (Test-Path $To) { Remove-Item $To -Recurse -Force }
$To = (New-Item $To -ItemType Directory).FullName
$program = Join-Path $To 'MoonwellEditor'

npm --prefix $web run build
dotnet publish (Join-Path $app 'src/MoonwellEditor.App') -c Release -r win-x64 --self-contained false -o $program

$version = (Get-Item (Join-Path $program 'MoonwellEditor.dll')).VersionInfo.FileVersion -replace '\.0$'
$name = "MoonwellEditor-$version-win-x64"
$symbols = New-Item (Join-Path $To 'symbols') -ItemType Directory
Get-ChildItem $program -Filter *.pdb | Move-Item -Destination $symbols
Get-ChildItem $program -Filter *.xml | Remove-Item

# With the folder in it, so that a zip that is unpacked where it lies does not strew its files there.
$zip = Join-Path $To "$name.zip"
[IO.Compression.ZipFile]::CreateFromDirectory($program, $zip, 'SmallestSize', $true)
[IO.Compression.ZipFile]::CreateFromDirectory($symbols, (Join-Path $To "$name-symbols.zip"), 'SmallestSize', $false)
"$((Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant())  $name.zip" | Set-Content "$zip.sha256"
Get-ChildItem $To -File | Select-Object Name, Length
