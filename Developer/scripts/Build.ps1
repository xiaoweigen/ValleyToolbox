param(
    [string]$GamePath=$env:STARDEW_GAME_PATH,
    [ValidateSet('Release','Debug')][string]$Configuration='Release',
    [switch]$WithProbe,
    [switch]$Pack
)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
if([string]::IsNullOrWhiteSpace($GamePath)){throw 'Specify -GamePath (the game folder containing StardewModdingAPI.dll).'}
$GamePath=(Resolve-Path -LiteralPath $GamePath).Path
foreach($file in 'Stardew Valley.dll','StardewModdingAPI.dll','StardewValley.GameData.dll','MonoGame.Framework.dll','xTile.dll','smapi-internal/0Harmony.dll','smapi-internal/Newtonsoft.Json.dll','smapi-internal/SMAPI.Toolkit.CoreInterfaces.dll'){
    if(!(Test-Path -LiteralPath (Join-Path $GamePath $file) -PathType Leaf)){throw ("Required local game dependency not found: "+$file)}
}
function BuildOne([string]$Project){
    & dotnet build $Project -c $Configuration "-p:GamePath=$GamePath" --nologo
    if($LASTEXITCODE -ne 0){throw ("Build failed: "+(Split-Path $Project -Leaf))}
}
BuildOne (Join-Path $root 'FishCatchCount.csproj')
if($WithProbe){BuildOne (Join-Path $root 'probe/PainProbe.csproj')}
if($Pack){
    if($Configuration -ne 'Release'){throw 'Packages must use Release.'}
    $artifacts=Join-Path $root '.artifacts'
    New-Item -ItemType Directory -Path $artifacts -Force|Out-Null
    $version=(Get-Content -LiteralPath (Join-Path $root 'manifest.template.json') -Raw|ConvertFrom-Json).Version
    & (Join-Path $PSScriptRoot 'Package.ps1') -Output (Join-Path $artifacts ("ValleyToolbox-$version.zip"))
}