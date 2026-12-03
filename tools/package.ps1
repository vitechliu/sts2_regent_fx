param(
 [Parameter(Mandatory)][string]$GodotPath,
 [Parameter(Mandatory)][string]$GameDir,
 [switch]$NoRestore,
 [switch]$SkipImport
)
$ErrorActionPreference='Stop'
$project=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..'))
$game=(Resolve-Path -LiteralPath $GameDir).Path
$godot=(Resolve-Path -LiteralPath $GodotPath).Path
$out=Join-Path $project 'dist/RegentFX'
$stage=Join-Path $project 'dist/build-stage'
$pack=Join-Path $stage 'RegentFX.pck'
$data=Join-Path $game 'data_sts2_windows_x86_64'
foreach($file in @('sts2.dll','0Harmony.dll')){
 if(-not(Test-Path -LiteralPath (Join-Path $data $file))){throw "Missing game assembly: $file"}
}
New-Item -ItemType Directory -Force -Path $out,$stage | Out-Null
[IO.File]::WriteAllText((Join-Path $stage '.gdignore'),'')
# Earlier versions wrote intermediate scenes into the distributable directory.
$legacyText=Join-Path $out 'pack-text'
if(Test-Path -LiteralPath $legacyText -PathType Container){
 [IO.Directory]::Move($legacyText,(Join-Path $stage ('previous-pack-text-'+[guid]::NewGuid())))
}
$buildArgs=@('build',(Join-Path $project 'RegentFX.csproj'),'-c','Debug','-p:UseSharedCompilation=false',"-p:Sts2Dir=$stage","-p:Sts2ModDir=$stage/mods","-p:Sts2DataDir=$data","-p:Sts2DllDir=$data")
if($NoRestore){$buildArgs+='--no-restore'}
& dotnet @buildArgs
if($LASTEXITCODE -ne 0){throw 'Managed build failed'}
if(-not $SkipImport){
 & $godot --headless --path $project --editor --import
 if($LASTEXITCODE -ne 0){throw 'Resource import failed'}
}
& $godot --headless --path $project --script (Join-Path $PSScriptRoot 'pack.gd') -- $pack
if($LASTEXITCODE -ne 0){throw 'Resource pack failed'}
Copy-Item -LiteralPath $pack,(Join-Path $project '.godot/mono/temp/bin/Debug/RegentFX.dll'),(Join-Path $project 'RegentFX.json') -Destination $out -Force
Get-Item -LiteralPath (Join-Path $out 'RegentFX.dll'),(Join-Path $out 'RegentFX.pck'),(Join-Path $out 'RegentFX.json') | Select-Object Name,Length
