param([string]$Destination=(Join-Path $env:LOCALAPPDATA "DotWake"),[switch]$Autostart,[switch]$CopyOnly,[switch]$Wizard,[switch]$Update,[switch]$NoShortcuts,[switch]$NoRestart,[string]$LocalAppearance,[ValidateSet("en","ru")][string]$Language="en")
$ErrorActionPreference="Stop"
$ProgressPreference="SilentlyContinue"
[Console]::OutputEncoding=[Text.Encoding]::UTF8
$Destination=[IO.Path]::GetFullPath($Destination)
$version=[IO.File]::ReadAllText((Join-Path $PSScriptRoot "version.txt")).Trim()
if($version -notmatch '^\d+\.\d+\.\d+(-beta)?$'){throw "Invalid installer version."}
$restartListener=$false
$rollback=$null
$rollbackSafe=$false
$backup=$null
if($Update -and (!(Test-Path -LiteralPath "$Destination\.dotwake-install") -or ([IO.File]::ReadAllText("$Destination\.dotwake-install").Trim() -ne "installed"))){throw "Existing DotWake installation required for update."}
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
    if($activePanel.Count){
        if(!$Update){throw "Close the DotWake panel (not the ChatGPT call) and retry the update."}
        foreach($panel in $activePanel){ if($panel.HasExited){continue}; $closed=$panel.CloseMainWindow(); if($closed -and $panel.WaitForExit(5000)){continue}; if(!$panel.HasExited -and $panel.Path -eq $panelPath){Stop-Process -InputObject $panel -Force; if(!$panel.WaitForExit(5000)){throw "DotWake panel is still running."}} }
    }
    $oldPython=Join-Path $Destination ".venv\Scripts\python.exe"
    $oldScript=Join-Path $Destination "wake_loop.py"
    if((Test-Path -LiteralPath $oldPython) -and (Test-Path -LiteralPath $oldScript)){
        $rootPrefix=Join-Path $Destination ".venv\"
        $oldListener=Join-Path $Destination "DotWakeListener.exe"
        $oldProcesses=@(Get-Process -Name python,pythonw,DotWakeListener -ErrorAction SilentlyContinue | Where-Object {$_.Path -and ($_.Path -eq $oldListener -or $_.Path.StartsWith($rootPrefix,[StringComparison]::OrdinalIgnoreCase))})
        if($oldProcesses.Count){
            $restartListener=$Update
            & $oldPython $oldScript --stop
            foreach($proc in $oldProcesses){if(!$proc.WaitForExit(12000)){throw "DotWake is still stopping. Retry the update in a moment."}}
        }
    }
}
if($Update){
    foreach($proc in @(Get-Process -Name DotWakeTray,WakeState,WakeRefreshTransparentV2,HiddenCallControl,ParkChatWindow -ErrorAction SilentlyContinue | Where-Object {$_.Path -and $_.Path.StartsWith($Destination+"\",[StringComparison]::OrdinalIgnoreCase)})){
        if(!$proc.WaitForExit(12000)){if($restartListener){Start-Process -WindowStyle Hidden -FilePath "$Destination\.venv\Scripts\pythonw.exe" -ArgumentList ([char]34+"$Destination\WakeBackground.pyw"+[char]34) -WorkingDirectory $Destination};throw "DotWake helper is still running. Retry the update."}
    }
}
Write-Output "STAGE|1"
New-Item -ItemType Directory -Path $Destination -Force | Out-Null
$files=@("version.txt","Uninstall.ps1","BackgroundCall.py","CallControlActionV7.py","CallButton.ps1","dotwake.py","wake_loop.py","WakeBackground.pyw","ReconnectBackground.py","RecoverCallWindow.py","requirements.txt","Panel.cmd","PanelPreview.cmd","PanelStart.cmd","WakeLoop.cmd","StopWake.cmd","Calibrate.cmd","Settings.cmd","CallPanelV39.exe","DotWakeListener.exe","DotWakeTray.exe","HiddenCallControl.exe","ParkChatWindow.exe","WakeRefreshTransparentV2.exe","WakeState.exe","README.md","THIRD-PARTY-NOTICES.md")
$restoreFiles=$files+@(".dotwake-install","settings.txt","voice-mic.txt","voice-volume.txt","microphone.json","update-check.txt","tray-visible.txt","call-button.json","runtime-state\SetActivity.ps1","VOSK-LICENSE.txt","autostart-requested")
if($Update){
    $rollback=Join-Path $Destination (".update-backup-"+[Guid]::NewGuid().ToString("N"))
    New-Item -ItemType Directory -Path $rollback | Out-Null
    foreach($file in $restoreFiles){
        $src=Join-Path $Destination $file
        if(Test-Path -LiteralPath $src -PathType Leaf){
            $copy=Join-Path $rollback $file;New-Item -ItemType Directory -Force -Path (Split-Path -Parent $copy)|Out-Null
            Copy-Item -LiteralPath $src -Destination $copy -Force
        }
    }
}
try{
[IO.File]::WriteAllText("$Destination\.dotwake-install","incomplete")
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
    & $exe -B -c "import sys,struct,vosk,sounddevice,pywinauto,pythoncom,win32api,comtypes,janome; assert sys.flags.isolated and sys.version_info[:2]==(3,12) and struct.calcsize('P')==8"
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
foreach($entry in @(@{name="vosk-model-small-ru-0.22";archive="offline-model.zip"},@{name="vosk-model-small-en-us-0.15";archive="offline-model-en.zip"},@{name="vosk-model-small-ja-0.22";archive="offline-model-ja.zip"})){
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
& ".\DotWakeListener.exe" --self-test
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
Make-Shortcut (Join-Path $menu "Calibrate.lnk") "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" ("-NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File "+[char]34+"$Destination\CallButton.ps1"+[char]34+" -Mode Calibrate -Language "+$Language)
Make-Shortcut (Join-Path $menu "Start listener.lnk") "$Destination\.venv\Scripts\pythonw.exe" ([char]34+"$Destination\WakeBackground.pyw"+[char]34)
Make-Shortcut (Join-Path $menu "Stop listener.lnk") "$env:WINDIR\System32\cmd.exe" ("/c "+[char]34+"$Destination\StopWake.cmd"+[char]34)
Make-Shortcut (Join-Path $menu "Uninstall.lnk") "$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe" ("-NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File "+[char]34+"$Destination\Uninstall.ps1"+[char]34+" -Language "+$Language)
}
function Register-InstalledDotWake {
    if($NoShortcuts){return}
    $reg="HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DotWake"
    $psExe="$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
    $command=[string][char]34+$psExe+[char]34+" -NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File "+[char]34+"$Destination\Uninstall.ps1"+[char]34+" -Language "+$Language
    New-Item -Path $reg -Force|Out-Null
    $values=@{DisplayName="DotWake";DisplayVersion=$version;Publisher="DotWake";InstallLocation=$Destination;DisplayIcon="$Destination\CallPanelV39.exe";UninstallString=$command;InstallDate=(Get-Date -Format "yyyyMMdd");URLInfoAbout="https://github.com/toxonpf/DotWake"}
    foreach($v in $values.GetEnumerator()){New-ItemProperty -LiteralPath $reg -Name $v.Key -Value $v.Value -PropertyType String -Force|Out-Null}
    foreach($v in "NoModify","NoRepair"){New-ItemProperty -LiteralPath $reg -Name $v -Value 1 -PropertyType DWord -Force|Out-Null}
}
if($Wizard){
    $initialSettings=Join-Path $PSScriptRoot "setup-settings.txt"
    if(Test-Path -LiteralPath $initialSettings){
        $selected=[IO.File]::ReadAllLines($initialSettings)
        if($selected.Length -ne 3){throw "Invalid setup preferences."}
        if(Test-Path -LiteralPath "$Destination\settings.txt"){
            $previous=[IO.File]::ReadAllLines("$Destination\settings.txt")
            if($previous.Length -eq 3 -and $previous[0] -eq "auto"){$selected[0]="auto"}
        }
        [IO.File]::WriteAllLines("$Destination\settings.txt",$selected,[Text.UTF8Encoding]::new($false))
    }
    if(Test-Path -LiteralPath (Join-Path $PSScriptRoot "setup-voice-mic.txt")){Copy-Item -LiteralPath (Join-Path $PSScriptRoot "setup-voice-mic.txt") -Destination "$Destination\voice-mic.txt" -Force}
    if($Autostart){[IO.File]::WriteAllText("$Destination\autostart-requested","yes")}
    [IO.File]::WriteAllText("$Destination\.dotwake-install","installed")
    Register-InstalledDotWake
    $rollbackSafe=$true
    Write-Output "STAGE|7";return
}
Start-Process -FilePath "$Destination\CallPanelV39.exe" -ArgumentList "--settings" -Wait
Write-Host "Open ChatGPT and the appropriate Dot chat without an active call."
if((Read-Host "Calibrate now? (y/n)") -eq "y"){
    & powershell.exe -NoProfile -STA -ExecutionPolicy Bypass -File "$Destination\CallButton.ps1" -Mode Calibrate -Language $Language
}
if(!$NoShortcuts -and $Autostart -and (Test-Path -LiteralPath "$Destination\call-button.json")){
    Make-Shortcut (Join-Path ([Environment]::GetFolderPath("Startup")) "DotWake.lnk") "$Destination\.venv\Scripts\pythonw.exe" ([char]34+"$Destination\WakeBackground.pyw"+[char]34)
}
[IO.File]::WriteAllText("$Destination\.dotwake-install","installed")
    Register-InstalledDotWake
Write-Host "Installation complete. Start menu -> DotWake."
if(!(Test-Path -LiteralPath "$Destination\call-button.json")){Write-Host "Calibrate before starting the listener. Autostart was not enabled."}

}catch{
    $problem=$_
    if($Update -and $rollback){
        foreach($file in $restoreFiles){
            $old=Join-Path $rollback $file;$target=Join-Path $Destination $file
            if(Test-Path -LiteralPath $old -PathType Leaf){Copy-Item -LiteralPath $old -Destination $target -Force}
            elseif((Test-Path -LiteralPath $target -PathType Leaf) -and $file -in $files){Remove-Item -LiteralPath $target -Force}
        }
        if($backup -and (Test-Path -LiteralPath $backup)){
            if(Test-Path -LiteralPath $runtime){Move-Item -LiteralPath $runtime -Destination (Join-Path $Destination (".venv-failed-"+[Guid]::NewGuid().ToString("N")))}
            Move-Item -LiteralPath $backup -Destination $runtime
        }
        $rollbackSafe=$true
        Write-Output "Previous application files restored."
    }
    throw $problem
}finally{
    if(!$NoRestart -and $Update -and $restartListener -and (Test-Path -LiteralPath "$Destination\.dotwake-install") -and ([IO.File]::ReadAllText("$Destination\.dotwake-install").Trim() -eq "installed")){
        Start-Process -WindowStyle Hidden -FilePath "$Destination\.venv\Scripts\pythonw.exe" -ArgumentList ([char]34+"$Destination\WakeBackground.pyw"+[char]34) -WorkingDirectory $Destination
    }
    if($rollbackSafe -and $rollback -and (Test-Path -LiteralPath $rollback)){
        # The unique backup was created under this installation, never elsewhere.
        $resolved=(Resolve-Path -LiteralPath $rollback).Path
        if($resolved.StartsWith($Destination.TrimEnd('\')+"\.update-backup-",[StringComparison]::OrdinalIgnoreCase) -and ([IO.File]::ReadAllText("$Destination\.dotwake-install").Trim() -eq "installed")){Remove-Item -LiteralPath $resolved -Recurse -Force}
    }
}
