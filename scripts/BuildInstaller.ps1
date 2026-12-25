param([string]$OutputPath="dist\DotWake-Setup.exe")
$ErrorActionPreference="Stop"
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
Set-Location -LiteralPath $root
$output=[IO.Path]::GetFullPath((Join-Path $root $OutputPath))
New-Item -ItemType Directory -Force -Path (Split-Path -Parent $output) | Out-Null
& "$PSScriptRoot\Build.ps1"
if(!(Test-Path -LiteralPath dist\offline-model-ja.zip) -or !(Test-Path -LiteralPath dist\offline-model-en.zip) -or !(Test-Path -LiteralPath dist\offline-model.zip) -or !(Test-Path -LiteralPath dist\offline-model-license.txt) -or !(Test-Path -LiteralPath dist\offline-wheelhouse) -or !(Get-ChildItem -LiteralPath dist\offline-wheelhouse -Filter "Janome-0.5.0*.whl" -ErrorAction SilentlyContinue)){& "$PSScriptRoot\PrepareOffline.ps1"}
if(@(Get-ChildItem -LiteralPath dist\offline-wheelhouse -Filter "*.whl").Count -lt 3){throw "Offline wheels are incomplete."}
& "$PSScriptRoot\PrepareRuntime.ps1"
New-Item -ItemType Directory -Force -Path dist | Out-Null
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$payload=Join-Path $root ("dist\payload-"+[Guid]::NewGuid()+".zip")
$zip=[IO.Compression.ZipFile]::Open($payload,[IO.Compression.ZipArchiveMode]::Create)
try{
 $files=@("version.txt","Install.ps1","InstallRuntime.ps1","Uninstall.ps1","DotWake.exe","DotWakeListener.exe","BackgroundCall.py","CallControlActionV7.py","CallButton.ps1","dotwake.py","wake_loop.py","WakeBackground.pyw","ReconnectBackground.py","RecoverCallWindow.py","requirements.txt","Panel.cmd","PanelPreview.cmd","PanelStart.cmd","WakeLoop.cmd","StopWake.cmd","Calibrate.cmd","Settings.cmd","CallPanelV39.exe","DotWakeTray.exe","HiddenCallControl.exe","ParkChatWindow.exe","WakeRefreshTransparentV2.exe","WakeState.exe","README.md","THIRD-PARTY-NOTICES.md","runtime-state\SetActivity.ps1")
 foreach($name in $files){$source=if($name -in @("Install.ps1","InstallRuntime.ps1","Uninstall.ps1")){Join-Path $root ("src\installer\"+$name)}elseif($name -in @("README.md","THIRD-PARTY-NOTICES.md")){Join-Path $root $name}else{Join-Path $root ("dist\runtime\"+$name)};[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$source,$name.Replace("\","/"))|Out-Null}
 [IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $root "dist\offline-python-runtime.zip"),"offline-python-runtime.zip",[IO.Compression.CompressionLevel]::NoCompression)|Out-Null
 foreach($n in "offline-model.zip","offline-model-en.zip","offline-model-ja.zip","offline-model-license.txt"){[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $root "dist\$n"),$n,[IO.Compression.CompressionLevel]::NoCompression)|Out-Null}
}finally{$zip.Dispose()}
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /codepage:65001 /target:winexe /win32icon:src\windows\DotWake.ico /define:DOTWAKE_SETUP /platform:x64 /optimize+ "/out:$output" /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/resource:$payload,DotWake.Payload" src\installer\Installer.cs src\windows\CompanionArt.cs src\windows\VoicePhrases.cs src\windows\DotWakeAssemblyInfo.cs dist\DotWakeVersion.cs
if($LASTEXITCODE){throw "Installer build failed"}
$test=Start-Process -FilePath $output -ArgumentList "--verify" -Wait -PassThru -WindowStyle Hidden
if($test.ExitCode){throw "Installer payload verification failed"}