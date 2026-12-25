param([string]$Destination=(Join-Path $env:LOCALAPPDATA "DotWake"),[switch]$Autostart,[switch]$CopyOnly,[switch]$Wizard,[switch]$NoShortcuts,[string]$LocalAppearance)
$ErrorActionPreference="Stop"
$ProgressPreference="SilentlyContinue"
[Console]::OutputEncoding=[Text.Encoding]::UTF8
$Destination=[IO.Path]::GetFullPath($Destination)
if((Test-Path -LiteralPath $Destination) -and @(Get-ChildItem -LiteralPath $Destination -Force).Count){
    $known=(Test-Path -LiteralPath "$Destination\.dotwake-install") -or ((Test-Path -LiteralPath "$Destination\WakeBackground.pyw") -and ((Test-Path -LiteralPath "$Destination\CallPanelV39.exe") -or (Test-Path -LiteralPath "$Destination\CallPanelV38.exe")) -and (Test-Path -LiteralPath "$Destination\requirements.txt"))
    if(!$known){throw "Choose an empty directory or an existing DotWake installation."}
}
if(!$CopyOnly){
$py=Get-Command py.exe -ErrorAction SilentlyContinue
$prefix=@("-3.12")
if(!$py){$py=Get-Command python.exe -ErrorAction SilentlyContinue;$prefix=@()}
if(!$py){throw "Install Python 3.12 x64 from python.org first."}
& $py.Source @prefix -c "import sys,struct; assert sys.version_info[:2]==(3,12) and struct.calcsize('P')==8"
if($LASTEXITCODE){throw "Python 3.12 required."}
}
Write-Output "STAGE|1"
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
[IO.File]::WriteAllText("$Destination\.dotwake-install","incomplete")
$files=@("BackgroundCall.py","CallControlActionV7.py","CallButton.ps1","dotwake.py","wake_loop.py","WakeBackground.pyw","ReconnectBackground.py","RecoverCallWindow.py","requirements.txt","Panel.cmd","PanelPreview.cmd","PanelStart.cmd","WakeLoop.cmd","StopWake.cmd","Calibrate.cmd","Settings.cmd","CallPanelV39.exe","HiddenCallControl.exe","ParkChatWindow.exe","WakeRefreshTransparentV2.exe","WakeState.exe","README.md","THIRD-PARTY-NOTICES.md")
foreach($file in $files){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination (Join-Path $Destination $file) -Force}
foreach($name in "runtime-state","diagnostics"){New-Item -ItemType Directory -Path (Join-Path $Destination $name) -Force | Out-Null}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "runtime-state\SetActivity.ps1") -Destination (Join-Path $Destination "runtime-state\SetActivity.ps1")
if($CopyOnly){Write-Host "Copy test completed";return}
Set-Location -LiteralPath $Destination
Write-Output "STAGE|2"
if(!(Test-Path -LiteralPath ".\.venv\Scripts\python.exe")){& $py.Source @prefix -m venv .venv
if($LASTEXITCODE){throw "Virtual environment failed."}}
if($LASTEXITCODE){throw "Virtual environment failed."}
Write-Output "STAGE|3"
$wheelhouse=Join-Path $PSScriptRoot "wheelhouse"
if(!(Test-Path -LiteralPath $wheelhouse)){$wheelhouse=Join-Path $PSScriptRoot "dist\offline-wheelhouse"}
if(!(Test-Path -LiteralPath $wheelhouse)){throw "Offline dependency bundle is missing. Rebuild the installer with PrepareOffline.ps1."}
& ".\.venv\Scripts\python.exe" -m pip install --no-index --find-links $wheelhouse --disable-pip-version-check -r requirements.txt
if($LASTEXITCODE){throw "Dependency installation failed."}
Write-Output "STAGE|4"
foreach($entry in @(@{name="vosk-model-small-ru-0.22";archive="offline-model.zip"},@{name="vosk-model-small-en-us-0.15";archive="offline-model-en.zip"})){
    $model=Join-Path $Destination $entry.name
    $modelComplete=(Test-Path -LiteralPath "$model\am\final.mdl") -and (Test-Path -LiteralPath "$model\graph\HCLr.fst") -and (Test-Path -LiteralPath "$model\graph\Gr.fst")
    if(!$modelComplete){
        $archive=Join-Path $PSScriptRoot $entry.archive
        if(!(Test-Path -LiteralPath $archive)){$archive=Join-Path $PSScriptRoot ("dist\"+$entry.archive)}
        if(!(Test-Path -LiteralPath $archive)){throw "Offline Vosk model missing: $($entry.name)"}
        Expand-Archive -LiteralPath $archive -DestinationPath $Destination -Force
    }
}
$license=Join-Path $PSScriptRoot "offline-model-license.txt"
if(!(Test-Path -LiteralPath $license)){$license=Join-Path $PSScriptRoot "dist\offline-model-license.txt"}
if(Test-Path -LiteralPath $license){Copy-Item -LiteralPath $license -Destination "$Destination\VOSK-LICENSE.txt" -Force}
if($LocalAppearance -and (Test-Path -LiteralPath $LocalAppearance)){
    foreach($folder in "avatar-v14-loops","avatar-v14-transitions"){ $source=Join-Path $LocalAppearance $folder; $target=Join-Path $Destination $folder; if((Test-Path -LiteralPath $source) -and !(Test-Path -LiteralPath $target)){Copy-Item -LiteralPath $source -Destination $target -Recurse} }
}
Write-Output "STAGE|5"
& ".\.venv\Scripts\python.exe" wake_loop.py --self-test
if($LASTEXITCODE){throw "Model self-test failed."}
Write-Output "STAGE|6"
if(!$NoShortcuts){
$wsh=New-Object -ComObject WScript.Shell
function Make-Shortcut($file,$exe,$arguments){
    $lnk=$wsh.CreateShortcut($file);$lnk.TargetPath=$exe;$lnk.Arguments=$arguments;$lnk.WorkingDirectory=$Destination;$lnk.Save()
}
$menu=Join-Path ([Environment]::GetFolderPath("Programs")) "DotWake"
New-Item -ItemType Directory -Path $menu -Force | Out-Null
Make-Shortcut (Join-Path $menu "Settings.lnk") "$Destination\CallPanelV39.exe" "--settings"
Make-Shortcut (Join-Path $menu "Panel.lnk") "$Destination\CallPanelV39.exe" "--initiated"
Make-Shortcut (Join-Path $menu "Calibrate.lnk") "$env:WINDIR\System32\cmd.exe" ("/c "+[char]34+"$Destination\Calibrate.cmd"+[char]34)
Make-Shortcut (Join-Path $menu "Start listener.lnk") "$Destination\.venv\Scripts\pythonw.exe" ([char]34+"$Destination\WakeBackground.pyw"+[char]34)
Make-Shortcut (Join-Path $menu "Stop listener.lnk") "$env:WINDIR\System32\cmd.exe" ("/c "+[char]34+"$Destination\StopWake.cmd"+[char]34)
}
if($Wizard){
    $initialSettings=Join-Path $PSScriptRoot "setup-settings.txt"
    if((Test-Path -LiteralPath $initialSettings) -and !(Test-Path -LiteralPath "$Destination\settings.txt")){Copy-Item -LiteralPath $initialSettings -Destination "$Destination\settings.txt"}
    if($Autostart){[IO.File]::WriteAllText("$Destination\autostart-requested","yes")}
    [IO.File]::WriteAllText("$Destination\.dotwake-install","installed")
    Write-Output "STAGE|7";return
}
Start-Process -FilePath "$Destination\CallPanelV39.exe" -ArgumentList "--settings" -Wait
Write-Host "Open ChatGPT and the appropriate Dot chat without an active call."
if((Read-Host "Calibrate now? (y/n)") -eq "y"){
    & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File "$Destination\CallButton.ps1" -Mode Calibrate
}
if(!$NoShortcuts -and $Autostart -and (Test-Path -LiteralPath "$Destination\call-button.json")){
    Make-Shortcut (Join-Path ([Environment]::GetFolderPath("Startup")) "DotWake.lnk") "$Destination\.venv\Scripts\pythonw.exe" ([char]34+"$Destination\WakeBackground.pyw"+[char]34)
}
[IO.File]::WriteAllText("$Destination\.dotwake-install","installed")
Write-Host "Installation complete. Start menu -> DotWake."
if(!(Test-Path -LiteralPath "$Destination\call-button.json")){Write-Host "Calibrate before starting the listener. Autostart was not enabled."}
