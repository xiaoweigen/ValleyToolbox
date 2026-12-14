param([Parameter(Mandatory)][string]$Output)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
$output=[IO.Path]::GetFullPath($Output)
if(Test-Path -LiteralPath $output){throw 'Output already exists. Pick a new name.'}
$dll=Join-Path $root 'bin/Release/FishCatchCount.dll'
if(!(Test-Path -LiteralPath $dll -PathType Leaf)){throw 'Build Release first.'}
$stage=Join-Path ([IO.Path]::GetTempPath()) ('VT-Pack-'+[guid]::NewGuid().ToString('N'))
$mod=Join-Path $stage 'ValleyToolbox';$dev=Join-Path $mod 'Developer'
New-Item -ItemType Directory -Path (Join-Path $mod 'i18n'),(Join-Path $dev 'src/ResourceCleanup/Rift'),(Join-Path $dev 'i18n'),(Join-Path $dev 'probe/src'),(Join-Path $dev 'scripts'),(Join-Path $dev 'docs') -Force|Out-Null
Copy-Item -LiteralPath $dll -Destination $mod
Copy-Item -LiteralPath (Join-Path $root 'manifest.template.json') -Destination (Join-Path $mod 'manifest.json')
foreach($file in 'README.md','CHANGELOG.md','PERMISSIONS.md'){Copy-Item -LiteralPath (Join-Path $root $file) -Destination $mod}
Copy-Item -LiteralPath (Join-Path $root 'docs/INSTALL.md') -Destination $mod
foreach($file in 'AGENTS.md','README.md','CHANGELOG.md','PERMISSIONS.md','Directory.Build.props','FishCatchCount.csproj','manifest.template.json','.gitignore'){
 Copy-Item -LiteralPath (Join-Path $root $file) -Destination $dev
}
foreach($file in 'PainProbe.csproj','manifest.template.json'){
 Copy-Item -LiteralPath (Join-Path $root ('probe/'+$file)) -Destination (Join-Path $dev 'probe')
}
& (Join-Path $PSScriptRoot 'Check-I18n.ps1')
foreach($lang in (Get-ChildItem -LiteralPath (Join-Path $root 'i18n') -File -Filter '*.json').Name){
 $f=Join-Path $root ('i18n/'+$lang)
 Copy-Item -LiteralPath $f -Destination (Join-Path $mod 'i18n')
 Copy-Item -LiteralPath $f -Destination (Join-Path $dev 'i18n')
}
$codeRoot=Join-Path $root 'src'
foreach($code in (Get-ChildItem -LiteralPath $codeRoot -Recurse -File -Filter '*.cs')){
 $relative=[IO.Path]::GetRelativePath($codeRoot,$code.FullName)
 $destination=Join-Path (Join-Path $dev 'src') $relative
 New-Item -ItemType Directory -Path (Split-Path $destination -Parent) -Force|Out-Null
 Copy-Item -LiteralPath $code.FullName -Destination $destination
}
Get-ChildItem -LiteralPath (Join-Path $root 'src/ResourceCleanup/Rift') -File|Where-Object Extension -in '.frag','.vert','.glsl','.bin','.png','.wav'|Where-Object Name -NotMatch '^(impact|resonance-.+)\.wav$'|Copy-Item -Destination (Join-Path $dev 'src/ResourceCleanup/Rift')
Get-ChildItem -LiteralPath (Join-Path $root 'probe/src') -File -Filter '*.cs'|Copy-Item -Destination (Join-Path $dev 'probe/src')
Get-ChildItem -LiteralPath (Join-Path $root 'scripts') -File | Where-Object Extension -in '.ps1','.py'|Copy-Item -Destination (Join-Path $dev 'scripts')
Get-ChildItem -LiteralPath (Join-Path $root 'docs') -File -Filter '*.md'|Copy-Item -Destination (Join-Path $dev 'docs')
[IO.Compression.ZipFile]::CreateFromDirectory($stage,$output,[IO.Compression.CompressionLevel]::Optimal,$false)
$zip=[IO.Compression.ZipFile]::OpenRead($output)
try {
 $names=@($zip.Entries|ForEach-Object FullName)
 if(@($names | Where-Object {$_ -match '(^|/)manifest\.json$'}).Count -ne 1){throw 'Expected one discoverable runtime manifest.'}
 if(@($names | Where-Object {$_ -match '\.dll$'}).Count -ne 1){throw 'Expected only the player-facing DLL.'}
 foreach($required in 'ValleyToolbox/manifest.json','ValleyToolbox/FishCatchCount.dll','ValleyToolbox/INSTALL.md','ValleyToolbox/PERMISSIONS.md','ValleyToolbox/Developer/AGENTS.md'){
   if($names -notcontains $required){throw ('Missing archive entry: '+$required)}
 }
}finally{$zip.Dispose()}
'ONE_PACKAGE_OK'
