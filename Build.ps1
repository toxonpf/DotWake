$ErrorActionPreference="Stop"
Set-Location -LiteralPath $PSScriptRoot
$net="$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$csc="$net\csc.exe"
if(!(Test-Path -LiteralPath $csc)){throw "Windows x64 .NET Framework compiler not found."}
$uia=@("/r:$net\WPF\UIAutomationClient.dll","/r:$net\WPF\UIAutomationTypes.dll","/r:$net\WPF\WindowsBase.dll")
$base=@("/nologo","/codepage:65001","/platform:x64","/optimize+","/r:System.dll","/r:System.Core.dll")
& $csc @base @uia /target:winexe /out:CallPanelV38.exe /r:System.Drawing.dll /r:System.Windows.Forms.dll src\CallPanel.cs src\CompanionArt.cs src\WakeSettings.cs src\CallAudioState.cs
if($LASTEXITCODE){throw "Panel build failed"}
foreach($helper in "HiddenCallControl","ParkChatWindow","WakeRefreshTransparentV2","WakeState"){
    & $csc @base @uia /target:exe "/out:$helper.exe" "src\$helper.cs"
    if($LASTEXITCODE){throw "$helper build failed"}
}