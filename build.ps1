# Builds the mod and creates the two release zips in dist.
param(
    [Parameter(Mandatory)] [string] $BepInExZip,
    [string] $GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\Database Detective'
)
$ErrorActionPreference = 'Stop'
$bepInExHash = '82F9878551030F54657792C0740D9D51A09500EEAE1FBA21106B0C441E6732C4'
if ((Get-FileHash $BepInExZip -Algorithm SHA256).Hash -ne $bepInExHash) {
    throw 'BepInExZip is not the official BepInEx_win_x64_5.4.23.5.zip.'
}

$dist = Join-Path $PSScriptRoot 'dist'
if (Test-Path $dist) { Remove-Item $dist -Recurse -Force }
$full = Join-Path $dist 'full'
$plugin = Join-Path $dist 'plugin-only'
New-Item -ItemType Directory -Force "$full\BepInEx\config", "$full\BepInEx\plugins", "$plugin\BepInEx\plugins" | Out-Null

$tar = Join-Path $env:SystemRoot 'System32\tar.exe'
& $tar -xf $BepInExZip -C $full
if ($LASTEXITCODE) { throw 'Could not extract BepInEx.' }
Remove-Item "$full\changelog.txt"

$project = Join-Path $PSScriptRoot 'src\Autocomplete.csproj'
dotnet build $project -c Release -v q "-p:GameDir=$GameDir" "-p:BepInExDir=$full\BepInEx"
if ($LASTEXITCODE) { throw 'Build failed.' }

$dll = Join-Path $PSScriptRoot 'src\bin\Release\netstandard2.1\DatabaseDetective.Autocomplete.dll'
Copy-Item $dll "$full\BepInEx\plugins"
Copy-Item $dll "$plugin\BepInEx\plugins"
Copy-Item "$PSScriptRoot\config\BepInEx.cfg" "$full\BepInEx\config"
New-Item -ItemType Directory "$full\BepInEx\licenses" | Out-Null
Copy-Item "$PSScriptRoot\THIRD_PARTY.md", "$PSScriptRoot\licenses\*.txt" "$full\BepInEx\licenses"

$version = ([xml](Get-Content $project)).Project.PropertyGroup.Version
$name = "DatabaseDetective-Autocomplete-$version"
& $tar -a -cf "$dist\$name.zip" -C $full BepInEx winhttp.dll doorstop_config.ini .doorstop_version
if ($LASTEXITCODE) { throw 'Could not create the full zip.' }
& $tar -a -cf "$dist\$name-plugin-only.zip" -C $plugin BepInEx
if ($LASTEXITCODE) { throw 'Could not create the plugin-only zip.' }
Remove-Item $full, $plugin -Recurse -Force
Get-ChildItem $dist | Select-Object Name, Length
