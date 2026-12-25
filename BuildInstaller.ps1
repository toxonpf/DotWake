$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
& .\Build.ps1
New-Item -ItemType Directory -Force -Path dist | Out-Null
Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
$payload=Join-Path $PSScriptRoot ("dist\payload-"+[Guid]::NewGuid()+".zip")
$zip=[IO.Compression.ZipFile]::Open($payload,[IO.Compression.ZipArchiveMode]::Create)
try{
 $files=@("Install.ps1","BackgroundCall.py","CallControlActionV7.py","CallButton.ps1","dotwake.py","wake_loop.py","WakeBackground.pyw","ReconnectBackground.py","RecoverCallWindow.py","requirements.txt","Panel.cmd","PanelPreview.cmd","PanelStart.cmd","WakeLoop.cmd","StopWake.cmd","Calibrate.cmd","Settings.cmd","CallPanelV38.exe","HiddenCallControl.exe","ParkChatWindow.exe","WakeRefreshTransparentV2.exe","WakeState.exe","README.md","runtime-state\SetActivity.ps1")
 foreach($name in $files){[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $PSScriptRoot $name),$name.Replace("\","/"))|Out-Null}
}finally{$zip.Dispose()}
$csc="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
& $csc /nologo /codepage:65001 /target:winexe /win32icon:src\DotWake.ico /platform:x64 /optimize+ /out:dist\DotWake-Setup.exe /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.IO.Compression.dll /r:System.IO.Compression.FileSystem.dll "/resource:$payload,DotWake.Payload" src\Installer.cs
if($LASTEXITCODE){throw "Installer build failed"}
$test=Start-Process -FilePath "$PSScriptRoot\dist\DotWake-Setup.exe" -ArgumentList "--verify" -Wait -PassThru -WindowStyle Hidden
if($test.ExitCode){throw "Installer payload verification failed"}