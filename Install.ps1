param([string]$Destination=(Join-Path $env:LOCALAPPDATA "DotWake"),[switch]$Autostart,[switch]$CopyOnly,[switch]$Wizard)
$ErrorActionPreference="Stop"
$ProgressPreference="SilentlyContinue"
[Console]::OutputEncoding=[Text.Encoding]::UTF8
$Destination=[IO.Path]::GetFullPath($Destination)
if((Test-Path -LiteralPath $Destination) -and @(Get-ChildItem -LiteralPath $Destination -Force).Count){throw "Choose an empty installation directory."}
if(!$CopyOnly){
$py=Get-Command py.exe -ErrorAction SilentlyContinue
$prefix=@("-3.12")
if(!$py){$py=Get-Command python.exe -ErrorAction SilentlyContinue;$prefix=@()}
if(!$py){throw "Install Python 3.12 x64 from python.org first."}
& $py.Source @prefix -c "import sys; assert sys.version_info[:2]==(3,12)"
if($LASTEXITCODE){throw "Python 3.12 required."}
}
Write-Output "STAGE|1"
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$files=@("BackgroundCall.py","CallControlActionV7.py","CallButton.ps1","dotwake.py","wake_loop.py","WakeBackground.pyw","ReconnectBackground.py","RecoverCallWindow.py","requirements.txt","Panel.cmd","PanelPreview.cmd","PanelStart.cmd","WakeLoop.cmd","StopWake.cmd","Calibrate.cmd","Settings.cmd","CallPanelV38.exe","HiddenCallControl.exe","ParkChatWindow.exe","WakeRefreshTransparentV2.exe","WakeState.exe","README.md")
foreach($file in $files){Copy-Item -LiteralPath (Join-Path $PSScriptRoot $file) -Destination (Join-Path $Destination $file)}
foreach($name in "runtime-state","diagnostics"){New-Item -ItemType Directory -Path (Join-Path $Destination $name) -Force | Out-Null}
Copy-Item -LiteralPath (Join-Path $PSScriptRoot "runtime-state\SetActivity.ps1") -Destination (Join-Path $Destination "runtime-state\SetActivity.ps1")
if($CopyOnly){Write-Host "Copy test completed";return}
Set-Location -LiteralPath $Destination
Write-Output "STAGE|2"
& $py.Source @prefix -m venv .venv
if($LASTEXITCODE){throw "Virtual environment failed."}
Write-Output "STAGE|3"
& ".\.venv\Scripts\python.exe" -m pip install -r requirements.txt
if($LASTEXITCODE){throw "Dependency installation failed."}
$archive=Join-Path $env:TEMP ("DotWake-model-"+[Guid]::NewGuid()+".zip")
try{
    Write-Output "STAGE|4"
    Invoke-WebRequest -UseBasicParsing -Uri "https://alphacephei.com/vosk/models/vosk-model-small-ru-0.22.zip" -OutFile $archive
    Expand-Archive -LiteralPath $archive -DestinationPath $Destination
}finally{if(Test-Path -LiteralPath $archive){Remove-Item -LiteralPath $archive}}
Write-Output "STAGE|5"
& ".\.venv\Scripts\python.exe" wake_loop.py --self-test
if($LASTEXITCODE){throw "Model self-test failed."}
Write-Output "STAGE|6"
$wsh=New-Object -ComObject WScript.Shell
function Make-Shortcut($file,$exe,$arguments){
    $lnk=$wsh.CreateShortcut($file);$lnk.TargetPath=$exe;$lnk.Arguments=$arguments;$lnk.WorkingDirectory=$Destination;$lnk.Save()
}
$menu=Join-Path ([Environment]::GetFolderPath("Programs")) "DotWake"
New-Item -ItemType Directory -Path $menu -Force | Out-Null
Make-Shortcut (Join-Path $menu "Settings.lnk") "$Destination\CallPanelV38.exe" "--settings"
Make-Shortcut (Join-Path $menu "Panel.lnk") "$Destination\CallPanelV38.exe" "--initiated"
Make-Shortcut (Join-Path $menu "Calibrate.lnk") "$env:WINDIR\System32\cmd.exe" ("/c "+[char]34+"$Destination\Calibrate.cmd"+[char]34)
Make-Shortcut (Join-Path $menu "Start listener.lnk") "$Destination\.venv\Scripts\pythonw.exe" ([char]34+"$Destination\WakeBackground.pyw"+[char]34)
Make-Shortcut (Join-Path $menu "Stop listener.lnk") "$env:WINDIR\System32\cmd.exe" ("/c "+[char]34+"$Destination\StopWake.cmd"+[char]34)
if($Wizard){
    $initialSettings=Join-Path $PSScriptRoot "setup-settings.txt"
    if(Test-Path -LiteralPath $initialSettings){Copy-Item -LiteralPath $initialSettings -Destination "$Destination\settings.txt"}
    if($Autostart){[IO.File]::WriteAllText("$Destination\autostart-requested","yes")}
    Write-Output "STAGE|7";return
}
Start-Process -FilePath "$Destination\CallPanelV38.exe" -ArgumentList "--settings" -Wait
Write-Host "Open ChatGPT and the appropriate Dot chat without an active call."
if((Read-Host "Calibrate now? (y/n)") -eq "y"){
    & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File "$Destination\CallButton.ps1" -Mode Calibrate
}
if($Autostart -and (Test-Path -LiteralPath "$Destination\call-button.json")){
    Make-Shortcut (Join-Path ([Environment]::GetFolderPath("Startup")) "DotWake.lnk") "$Destination\.venv\Scripts\pythonw.exe" ([char]34+"$Destination\WakeBackground.pyw"+[char]34)
}
Write-Host "Installation complete. Start menu -> DotWake."
if(!(Test-Path -LiteralPath "$Destination\call-button.json")){Write-Host "Calibrate before starting the listener. Autostart was not enabled."}
