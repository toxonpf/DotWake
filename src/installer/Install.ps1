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
    $bundle=Join-Path $PSScriptRoot "offline-python-runtime.zip"
    if(!(Test-Path -LiteralPath $bundle)){throw "The installer is missing its private Python runtime. Download a complete DotWake installer."}
    # Avoid replacing executable files while a call panel from this installation
    # is active. Never end the ChatGPT call as part of setup.
    $panelPath=Join-Path $Destination "CallPanelV39.exe"
    $activePanel=@(Get-Process -Name CallPanelV39 -ErrorAction SilentlyContinue | Where-Object {$_.Path -eq $panelPath})
    if($activePanel.Count){throw "Close the DotWake panel (not the ChatGPT call) and retry the update."}
    $oldPython=Join-Path $Destination ".venv\Scripts\python.exe"
    $oldScript=Join-Path $Destination "wake_loop.py"
    if((Test-Path -LiteralPath $oldPython) -and (Test-Path -LiteralPath $oldScript)){
        $rootPrefix=Join-Path $Destination ".venv\"
        $oldProcesses=@(Get-Process -Name python,pythonw -ErrorAction SilentlyContinue | Where-Object {$_.Path -and $_.Path.StartsWith($rootPrefix,[StringComparison]::OrdinalIgnoreCase)})
        if($oldProcesses.Count){
            & $oldPython $oldScript --stop
            foreach($proc in $oldProcesses){if(!$proc.WaitForExit(12000)){throw "DotWake is still stopping. Retry the update in a moment."}}
        }
    }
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
$runtime=Join-Path $Destination ".venv"
$marker=Join-Path $runtime "dotwake-runtime.sha256"
$python=Join-Path $runtime "Scripts\python.exe"
$hash=(Get-FileHash -LiteralPath $bundle).Hash
$candidateOK=(Test-Path -LiteralPath $marker) -and ([IO.File]::ReadAllText($marker).Trim() -eq $hash) -and (Test-Path -LiteralPath $python) -and (Test-Path -LiteralPath (Join-Path $runtime "Scripts\pythonw.exe"))
function Test-PrivateRuntime([string]$exe){
    & $exe -B -c "import sys,struct,vosk,sounddevice,pywinauto,pythoncom,win32api,comtypes; assert sys.flags.isolated and sys.version_info[:2]==(3,12) and struct.calcsize('P')==8"
    return ($LASTEXITCODE -eq 0)
}
$backup=$null
if($candidateOK){$candidateOK=Test-PrivateRuntime $python}
if(!$candidateOK){
    $next=Join-Path $Destination (".venv-stage-"+[Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Force -Path $next | Out-Null
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    [IO.Compression.ZipFile]::ExtractToDirectory($bundle,$next)
    if(!(Test-Path -LiteralPath "$next\Scripts\python.exe") -or !(Test-Path -LiteralPath "$next\Scripts\pythonw.exe")){throw "Invalid bundled Python runtime."}
    if(Test-Path -LiteralPath $runtime){
        $backup=Join-Path $Destination (".venv-backup-"+[Guid]::NewGuid().ToString("N"))
        Move-Item -LiteralPath $runtime -Destination $backup
    }
    try{
        Move-Item -LiteralPath $next -Destination $runtime
        if(!(Test-PrivateRuntime $python)){throw "Bundled Python dependencies failed their self-test."}
        [IO.File]::WriteAllText($marker,$hash)
    }catch{
        if(Test-Path -LiteralPath $runtime){Move-Item -LiteralPath $runtime -Destination (Join-Path $Destination (".venv-failed-"+[Guid]::NewGuid().ToString("N")))}
        if($backup -and (Test-Path -LiteralPath $backup)){Move-Item -LiteralPath $backup -Destination $runtime}
        throw
    }
}
Write-Output "STAGE|3"
Write-Output "Private Python runtime and libraries verified."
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
