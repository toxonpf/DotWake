$ErrorActionPreference="Stop"
Set-Location -LiteralPath (Join-Path $PSScriptRoot "..")
$stage=Join-Path (Get-Location) "dist\runtime"
New-Item -ItemType Directory -Force -Path $stage,(Join-Path $stage "runtime-state") | Out-Null
$runtime=@("BackgroundCall.py","CallControlActionV7.py","CallButton.ps1","dotwake.py","wake_loop.py","WakeBackground.pyw","ReconnectBackground.py","RecoverCallWindow.py","requirements.txt","Panel.cmd","PanelPreview.cmd","PanelStart.cmd","WakeLoop.cmd","StopWake.cmd","Calibrate.cmd","Settings.cmd","runtime-state\SetActivity.ps1")
foreach($name in $runtime){Copy-Item -LiteralPath (Join-Path "src\runtime" $name) -Destination (Join-Path $stage $name) -Force}
Copy-Item -LiteralPath version.txt -Destination (Join-Path $stage "version.txt") -Force
$net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc="$net\csc.exe"
if(!(Test-Path -LiteralPath $csc)){throw "Windows x64 .NET Framework compiler not found."}
$uia=@("/r:$net\WPF\UIAutomationClient.dll","/r:$net\WPF\UIAutomationTypes.dll","/r:$net\WPF\WindowsBase.dll")
$base=@("/nologo","/codepage:65001","/platform:x64","/optimize+","/r:System.dll","/r:System.Core.dll")
& $csc @base @uia /target:winexe "/out:$stage\CallPanelV39.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll src\windows\SpeechDebugWindow.cs src\windows\UpdateClient.cs src\windows\CallPanel.cs src\windows\CompanionArt.cs src\windows\WakeSettings.cs src\windows\VoicePhrases.cs src\windows\CallAudioState.cs
if($LASTEXITCODE){throw "Panel build failed"}
foreach($helper in "HiddenCallControl","ParkChatWindow","WakeRefreshTransparentV2","WakeState"){
    & $csc @base @uia /target:exe "/out:$stage\$helper.exe" "src\windows\$helper.cs"
    if($LASTEXITCODE){throw "$helper build failed"}
}
& $csc @base /target:winexe /win32icon:src\windows\DotWake.ico "/out:$stage\DotWakeTray.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll src\windows\SpeechDebugWindow.cs src\windows\UpdateClient.cs src\windows\DotWakeTray.cs src\windows\WakeSettings.cs src\windows\VoicePhrases.cs
if($LASTEXITCODE){throw "Tray build failed"}

& $csc @base /target:winexe /win32icon:src\windows\DotWake.ico "/out:$stage\DotWake.exe" /r:System.Windows.Forms.dll src\windows\DotWakeLauncher.cs
if($LASTEXITCODE){throw "Launcher build failed"}
