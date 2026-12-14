param(
    [string]$GamePath=$env:STARDEW_GAME_PATH,
    [Parameter(Mandatory)][string]$Fixture,
    [string[]]$Cases=@('parcelCursorClose','recycleTabs'),
    [string]$PackageZip
)
$ErrorActionPreference='Stop'
if(!$IsWindows){throw 'This isolated launch script currently targets Windows.'}
function GameRunning {
    @(Get-Process -Name 'StardewModdingAPI','Stardew Valley' -ErrorAction SilentlyContinue |
        Where-Object {$_.Threads.Count -gt 0}).Count -gt 0
}
if(GameRunning){throw 'Close the game before running isolated tests. This script never closes it for you.'}
$repo=Split-Path $PSScriptRoot -Parent
$GamePath=(Resolve-Path -LiteralPath $GamePath).Path
$Fixture=(Resolve-Path -LiteralPath $Fixture).Path
$official=[IO.Path]::GetFullPath((Join-Path $env:APPDATA 'StardewValley/Saves'))
if($Fixture.Equals($official,[StringComparison]::OrdinalIgnoreCase) -or
   $Fixture.StartsWith($official+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){
    throw 'Copy a disposable fixture outside the live game Saves directory first.'
}
$record=Get-Item -LiteralPath $Fixture
if(!$record.PSIsContainer -or ($record.Attributes -band [IO.FileAttributes]::ReparsePoint)){throw 'Expected a normal disposable save directory.'}
if(@(Get-ChildItem -LiteralPath $Fixture -Recurse -Force | Where-Object {$_.Attributes -band [IO.FileAttributes]::ReparsePoint}).Count){throw 'Linked fixtures are not supported.'}
$main=Join-Path $Fixture $record.Name
if(!(Test-Path -LiteralPath $main -PathType Leaf)){throw 'Fixture must contain the save file named the same as its containing folder.'}
$startHash=(Get-FileHash -LiteralPath $main).Hash
$probeDll=Join-Path $repo 'probe/bin/Release/PainProbe.dll'
$modDll=Join-Path $repo 'bin/Release/FishCatchCount.dll'
$launcher=Join-Path $GamePath 'StardewModdingAPI.exe'
if(!(Test-Path -LiteralPath $probeDll -PathType Leaf)){throw 'Build the Release probe first with scripts/Build.ps1 -WithProbe.'}
if(!(Test-Path -LiteralPath $launcher -PathType Leaf)){throw 'SMAPI launcher not present in GamePath.'}
if($PackageZip){$PackageZip=(Resolve-Path -LiteralPath $PackageZip).Path}
elseif(!(Test-Path -LiteralPath $modDll -PathType Leaf)){throw 'Build the Release Mod first.'}
$original=@($env:TEMP,$env:TMP,$env:PAIN112_TEST,$env:SDL_VIDEO_MINIMIZE_ON_FOCUS_LOSS)
$previousChest=$null
$previousWithdrawal=$null
try{
 foreach($name in $Cases){
    if($name -notmatch '^[A-Za-z][A-Za-z0-9]*$'){throw 'Unexpected case name.'}
    if(GameRunning){throw 'Another game instance was detected; skipping remaining suites.'}
    if($name -eq 'chestParcelReload'){
        if(!$previousChest){throw 'chestParcelReload requires chestParcel first in the same command.'}
        $lab=$previousChest
    }elseif($name -eq 'chestWithdrawReload'){
        if(!$previousWithdrawal){throw 'chestWithdrawReload requires chestWithdraw first in the same command.'}
        $lab=$previousWithdrawal
    }else{
        $lab=Join-Path ([IO.Path]::GetTempPath()) ('ValleyToolboxProbe-'+[guid]::NewGuid().ToString('N'))
        if($name -eq 'chestParcel'){$previousChest=$lab}
        if($name -eq 'chestWithdraw'){$previousWithdrawal=$lab}
        $sandbox=Join-Path $lab 'Blackhole-121'
        $mods=Join-Path $sandbox 'Mods'
        New-Item -ItemType Directory -Path (Join-Path $sandbox 'Saves'),$mods -Force|Out-Null
        Copy-Item -LiteralPath $Fixture -Destination (Join-Path $sandbox 'Saves') -Recurse
        if($PackageZip){Expand-Archive -LiteralPath $PackageZip -DestinationPath $mods}
        else{
            $mod=Join-Path $mods 'ValleyToolbox'; New-Item -ItemType Directory -Path (Join-Path $mod 'i18n') -Force|Out-Null
            Copy-Item -LiteralPath (Join-Path $repo 'manifest.template.json') -Destination (Join-Path $mod 'manifest.json')
            Copy-Item -LiteralPath $modDll -Destination $mod
            Get-ChildItem -LiteralPath (Join-Path $repo 'i18n') -File -Filter '*.json' | Copy-Item -Destination (Join-Path $mod 'i18n')
        }
        $probe=Join-Path $mods 'ProbeOnly'; New-Item -ItemType Directory -Path $probe|Out-Null
        Copy-Item -LiteralPath (Join-Path $repo 'probe/manifest.template.json') -Destination (Join-Path $probe 'manifest.json')
        Copy-Item -LiteralPath $probeDll -Destination $probe
    }
    $sandbox=Join-Path $lab 'Blackhole-121'; $mods=Join-Path $sandbox 'Mods'
    $env:TEMP=$lab;$env:TMP=$lab;$env:PAIN112_TEST=$name;$env:SDL_VIDEO_MINIMIZE_ON_FOCUS_LOSS='0'
    if(GameRunning){throw 'Another game appeared before launch.'}
    $out=Join-Path $lab ($name+'-stdout.log');$err=Join-Path $lab ($name+'-stderr.log')
    $process=Start-Process -FilePath $launcher -WorkingDirectory $GamePath -ArgumentList ('--mods-path "'+$mods+'"') -WindowStyle Hidden -PassThru -RedirectStandardOutput $out -RedirectStandardError $err
    if(!$process.WaitForExit(110000)){throw 'Isolated test timed out. The process was not forced closed.'}
    $result=Join-Path $sandbox ($name+'.txt')
    Write-Output ("CASE "+$name+" exit="+$process.ExitCode)
    if(Test-Path -LiteralPath $result){Get-Content -LiteralPath $result}
    if((Get-FileHash -LiteralPath $main).Hash -ne $startHash){throw 'The input fixture changed independently during tests.'}
    if($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $result) -or (Get-Content -LiteralPath $result -Tail 1) -ne 'PASS'){
        throw ('Case failed. Diagnostic files remain in the isolated folder: '+$lab)
    }
 }
}finally{
 $env:TEMP=$original[0];$env:TMP=$original[1];$env:PAIN112_TEST=$original[2];$env:SDL_VIDEO_MINIMIZE_ON_FOCUS_LOSS=$original[3]
}
'ISOLATED_RUN_PASS_FIXTURE_UNCHANGED'
