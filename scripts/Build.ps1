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
$metadata="src\windows\DotWakeAssemblyInfo.cs"
$version=(Get-Content -LiteralPath version.txt -Raw).Trim()
if($version -notmatch '^(\d+\.\d+\.\d+)(-beta)?$'){throw "Invalid version"}
$versionSource=Join-Path (Get-Location) "dist\DotWakeVersion.cs"
[IO.File]::WriteAllText($versionSource,'using System.Reflection; [assembly: AssemblyFileVersion("'+$Matches[1]+'.0")] [assembly: AssemblyInformationalVersion("'+$version+'")]')
$base=@("/nologo","/codepage:65001","/platform:x64","/optimize+","/r:System.dll","/r:System.Core.dll")
& $csc @base @uia /target:winexe /win32icon:src\windows\DotWake.ico /define:DOTWAKE_PANEL "/out:$stage\CallPanelV39.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll src\windows\SpeechDebugWindow.cs src\windows\UpdateClient.cs src\windows\CallPanel.cs src\windows\CompanionArt.cs src\windows\WakeSettings.cs src\windows\AudioInput.cs src\windows\StartupOptions.cs src\windows\VoicePhrases.cs src\windows\CallAudioState.cs $metadata $versionSource
if($LASTEXITCODE){throw "Panel build failed"}
foreach($helper in "HiddenCallControl","ParkChatWindow","WakeRefreshTransparentV2","WakeState"){
    $role=@{HiddenCallControl="CONTROL";ParkChatWindow="PARK";WakeRefreshTransparentV2="REFRESH";WakeState="STATE"}[$helper]
    & $csc @base @uia /target:exe /win32icon:src\windows\DotWake.ico "/define:DOTWAKE_$role" "/out:$stage\$helper.exe" "src\windows\$helper.cs" $metadata $versionSource
    if($LASTEXITCODE){throw "$helper build failed"}
}
& $csc @base /target:winexe /win32icon:src\windows\DotWake.ico /define:DOTWAKE_TRAY "/out:$stage\DotWakeTray.exe" /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:System.Web.Extensions.dll src\windows\SpeechDebugWindow.cs src\windows\UpdateClient.cs src\windows\DotWakeTray.cs src\windows\WakeSettings.cs src\windows\AudioInput.cs src\windows\StartupOptions.cs src\windows\VoicePhrases.cs $metadata $versionSource
if($LASTEXITCODE){throw "Tray build failed"}

& $csc @base /target:winexe /win32icon:src\windows\DotWake.ico "/out:$stage\DotWake.exe" /r:System.Windows.Forms.dll src\windows\DotWakeLauncher.cs src\windows\StartupOptions.cs $metadata $versionSource
if($LASTEXITCODE){throw "Launcher build failed"}

& $csc @base /target:exe /win32icon:src\windows\DotWake.ico /define:DOTWAKE_LISTENER "/out:$stage\DotWakeListener.exe" src\windows\DotWakeListener.cs $metadata $versionSource
if($LASTEXITCODE){throw "Listener host build failed"}