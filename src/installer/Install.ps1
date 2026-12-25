param([string]$Destination=(Join-Path $env:LOCALAPPDATA "DotWake"),[switch]$Autostart,[switch]$CopyOnly,[switch]$Wizard,[switch]$Update,[switch]$NoShortcuts,[string]$LocalAppearance,[ValidateSet("en","ru")][string]$Language="en")
$ErrorActionPreference="Stop"
$ProgressPreference="SilentlyContinue"
[Console]::OutputEncoding=[Text.Encoding]::UTF8
$root=[IO.Path]::GetFullPath($Destination).TrimEnd('\')
$app=Join-Path $root "app"
$rootMarker=Join-Path $root ".dotwake-install"
$version=[IO.File]::ReadAllText((Join-Path $PSScriptRoot "version.txt")).Trim()
if($root -eq [IO.Path]::GetPathRoot($root).TrimEnd('\')){throw "Choose an application folder, not a drive root."}
if($version -notmatch '^\d+\.\d+\.\d+(-beta)?$'){throw "Invalid installer version."}
if((Test-Path -LiteralPath $root) -and @(Get-ChildItem -LiteralPath $root -Force).Count){
    if(!(Test-Path -LiteralPath $rootMarker -PathType Leaf)){throw "Choose an empty directory or an existing DotWake installation."}
    if((Get-Content -LiteralPath $rootMarker -Raw).Trim() -notin @("installed","incomplete","uninstalled")){throw "Invalid installation marker."}
}
if($Update -and (!(Test-Path -LiteralPath $rootMarker) -or (Get-Content -LiteralPath $rootMarker -Raw).Trim() -ne "installed")){throw "A previous installed version is required."}
if(Test-Path -LiteralPath $root){$dir=Get-Item -LiteralPath $root;while($dir){if($dir.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Installation cannot use a junction or symbolic link."};$dir=$dir.Parent}}
New-Item -ItemType Directory -Force -Path $root|Out-Null
function Assert-UnderRoot([string]$path){
    $resolved=(Resolve-Path -LiteralPath $path).ProviderPath
    if(!$resolved.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw "Refusing path outside DotWake."}
    $item=Get-Item -LiteralPath $resolved -Force
    if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Refusing junction or symbolic link."}
    if($item.PSIsContainer){foreach($child in Get-ChildItem -LiteralPath $resolved -Force){Assert-UnderRoot $child.FullName}}
}
$oldRoot=if(Test-Path -LiteralPath "$app\.dotwake-install" -PathType Leaf){$app}else{$root}
$legacy=(($oldRoot -ieq $root) -and (Test-Path -LiteralPath "$root\WakeBackground.pyw") -and (Test-Path -LiteralPath $rootMarker))
$oldRunning=@(Get-Process -Name python,pythonw,DotWakeListener -ErrorAction SilentlyContinue|Where-Object {$_.Path -and ($_.Path -ieq (Join-Path $oldRoot "DotWakeListener.exe") -or $_.Path.StartsWith($oldRoot+'\.venv\',[StringComparison]::OrdinalIgnoreCase))}).Count -gt 0
$startupPath=Join-Path ([Environment]::GetFolderPath("Startup")) "DotWake.lnk"
$hadStartup=$false
$startupArgs="--startup"
$watcherRunning=@(Get-Process -Name DotWake -ErrorAction SilentlyContinue|Where-Object {$_.Path -ieq (Join-Path $root "DotWake.exe")}).Count -gt 0
if(!$NoShortcuts -and (Test-Path -LiteralPath $startupPath -PathType Leaf)){
    $wsh=New-Object -ComObject WScript.Shell
    $oldLink=$wsh.CreateShortcut($startupPath)
    $hadStartup=($oldLink.TargetPath.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase) -and $oldLink.Arguments -like '*WakeBackground.pyw*') -or ($oldLink.TargetPath -ieq (Join-Path $root "DotWake.exe") -and $oldLink.Arguments -in @("--startup","--watch-chatgpt"))
    if($hadStartup -and $oldLink.Arguments -eq "--watch-chatgpt"){$startupArgs="--watch-chatgpt"}
}
function Stop-OldRuntime{
    foreach($watcher in @(Get-Process -Name DotWake -ErrorAction SilentlyContinue|Where-Object {$_.Path -ieq (Join-Path $root "DotWake.exe")})){
        if(!$watcher.HasExited){Stop-Process -InputObject $watcher -Force;if(!$watcher.WaitForExit(5000)){throw "DotWake startup launcher did not stop."}}
    }
    $panelPath=Join-Path $oldRoot "CallPanelV39.exe"
    foreach($panel in @(Get-Process -Name CallPanelV39 -ErrorAction SilentlyContinue|Where-Object {$_.Path -eq $panelPath})){
        if($panel.HasExited){continue};$closed=$panel.CloseMainWindow();if($closed -and $panel.WaitForExit(5000)){continue}
        if(!$panel.HasExited -and $panel.Path -eq $panelPath){Stop-Process -InputObject $panel -Force;if(!$panel.WaitForExit(5000)){throw "DotWake panel is still running."}}
    }
    if($oldRunning){
        $processes=@(Get-Process -Name python,pythonw,DotWakeListener -ErrorAction SilentlyContinue|Where-Object {$_.Path -and ($_.Path -ieq (Join-Path $oldRoot "DotWakeListener.exe") -or $_.Path.StartsWith($oldRoot+'\.venv\',[StringComparison]::OrdinalIgnoreCase))})
        & "$oldRoot\.venv\Scripts\python.exe" "$oldRoot\wake_loop.py" --stop
        foreach($proc in $processes){if(!$proc.WaitForExit(12000)){throw "DotWake listener is still stopping."}}
    }
    # Wait for temporary window operations to restore ChatGPT before replacing their binaries.
    foreach($proc in @(Get-Process -Name WakeRefreshTransparentV2,HiddenCallControl -ErrorAction SilentlyContinue|Where-Object {$_.Path -and (Split-Path -Parent $_.Path) -ieq $oldRoot})){
        if(!$proc.WaitForExit(25000)){throw "DotWake window operation is still running ($($proc.Name)). Open ChatGPT and retry."}
    }
    foreach($proc in @(Get-Process -Name ParkChatWindow -ErrorAction SilentlyContinue|Where-Object {$_.Path -and (Split-Path -Parent $_.Path) -ieq $oldRoot})){
        if($proc.WaitForExit(1000)){continue}
        # A legacy parking watchdog can intentionally live for the entire call.
        $info=Get-CimInstance Win32_Process -Filter ("ProcessId="+$proc.Id) -ErrorAction SilentlyContinue
        if($info -and $info.ExecutablePath -ieq (Join-Path $oldRoot 'ParkChatWindow.exe') -and $info.CommandLine -match '\s+watch\s+(-?\d+)\s+(\d+)\s+(-?\d+)\s+Local\\DotWake\.Park\.[0-9a-f]{32}\s*$'){
            $restoreArgs=@('restore',$Matches[1],$Matches[2],$Matches[3])
            & (Join-Path $PSScriptRoot 'ParkChatWindow.exe') @restoreArgs
            if($LASTEXITCODE -ne 0){throw "Could not restore the parked ChatGPT window. Open ChatGPT and retry."}
        }
        if(!$proc.WaitForExit(8000)){throw "DotWake parking helper is still running. Open ChatGPT and retry."}
    }
    foreach($proc in @(Get-Process -Name DotWakeTray,WakeState -ErrorAction SilentlyContinue|Where-Object {$_.Path -and (Split-Path -Parent $_.Path) -ieq $oldRoot})){
        if($proc.WaitForExit(2000)){continue}
        if(!$proc.HasExited -and $proc.Path -ieq (Join-Path $oldRoot ($proc.Name+'.exe'))){
            Write-Output ("Stopping stale DotWake helper: "+$proc.Name)
            Stop-Process -InputObject $proc -Force
            if(!$proc.WaitForExit(5000)){throw "DotWake helper did not stop ($($proc.Name))."}
        }
    }
}
function Start-Runtime([string]$folder){
    if($oldRunning -and (Test-Path -LiteralPath "$folder\.venv\Scripts\pythonw.exe") -and (Test-Path -LiteralPath "$folder\call-button.json")){
        Start-Process -WindowStyle Hidden -FilePath "$folder\.venv\Scripts\pythonw.exe" -ArgumentList ([char]34+"$folder\WakeBackground.pyw"+[char]34) -WorkingDirectory $folder
    }
}
$moved=New-Object 'System.Collections.Generic.List[string]'
$coreComplete=$false
try{
    if(!$CopyOnly){Stop-OldRuntime}
    if($legacy){
        if((Test-Path -LiteralPath $app) -and @(Get-ChildItem -LiteralPath $app -Force).Count){throw "The new app directory is not empty."}
        New-Item -ItemType Directory -Path $app -Force|Out-Null
        $owned=@('.venv','__pycache__','vosk-model-small-en-us-0.15','vosk-model-small-ru-0.22','vosk-model-small-ja-0.22','avatar-v14-loops','avatar-v14-transitions','runtime-state','diagnostics','settings.txt','call-button.json','tray-visible.txt','voice-mic.txt','voice-volume.txt','microphone.json','update-check.txt','update-available.txt','tray-status.txt','tray-status.tmp','wake-loop.log','panel-action.txt','panel-lifecycle.txt','autostart-requested','BackgroundCall.py','Calibrate.cmd','CallButton.ps1','CallControlActionV7.py','CallPanelV39.exe','dotwake.py','DotWakeTray.exe','DotWakeListener.exe','HiddenCallControl.exe','Panel.cmd','PanelPreview.cmd','PanelStart.cmd','ParkChatWindow.exe','README.md','ReconnectBackground.py','RecoverCallWindow.py','requirements.txt','Settings.cmd','StopWake.cmd','THIRD-PARTY-NOTICES.md','Uninstall.ps1','VOSK-LICENSE.txt','wake_loop.py','WakeBackground.pyw','WakeLoop.cmd','WakeRefreshTransparentV2.exe','WakeState.exe')
        foreach($name in $owned){$from=Join-Path $root $name;if(Test-Path -LiteralPath $from){Assert-UnderRoot $from;Move-Item -LiteralPath $from -Destination (Join-Path $app $name);$moved.Add($name)}}
        [IO.File]::WriteAllText("$app\.dotwake-install",[IO.File]::ReadAllText($rootMarker))
    }else{New-Item -ItemType Directory -Force -Path $app|Out-Null}
    if(!(Test-Path -LiteralPath $rootMarker)){[IO.File]::WriteAllText($rootMarker,"incomplete")}
    $already=(Test-Path -LiteralPath "$app\.dotwake-install") -and (Get-Content -LiteralPath "$app\.dotwake-install" -Raw).Trim() -eq "installed"
    $params=@{Destination=$app;Wizard=$true;NoShortcuts=$true;NoRestart=$true;Update=$already;CopyOnly=$CopyOnly;Autostart=$Autostart;Language=$Language}
    if($LocalAppearance){$params.LocalAppearance=$LocalAppearance}
    & (Join-Path $PSScriptRoot "InstallRuntime.ps1") @params
    if($CopyOnly){return}
    $coreComplete=$true
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot "DotWake.exe") -Destination "$root\DotWake.exe" -Force
    foreach($meta in @($rootMarker,"$root\version.txt")){
        if(Test-Path -LiteralPath $meta){$item=Get-Item -LiteralPath $meta -Force;$item.Attributes=$item.Attributes -band (-bnot [IO.FileAttributes]::Hidden)}
    }
    [IO.File]::WriteAllText("$root\version.txt",$version)
    [IO.File]::WriteAllText($rootMarker,"installed")
    foreach($meta in @($rootMarker,"$root\version.txt")){(Get-Item -LiteralPath $meta -Force).Attributes=(Get-Item -LiteralPath $meta -Force).Attributes -bor [IO.FileAttributes]::Hidden}
    if(!$NoShortcuts){
        $wsh=New-Object -ComObject WScript.Shell
        function Link([string]$file,[string]$exe,[string]$arguments,[string]$working){
            if(Test-Path -LiteralPath $file){
                $prior=$wsh.CreateShortcut($file);$work=([string]$prior.WorkingDirectory).TrimEnd('\')
                if(!$prior.TargetPath.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase) -and !(($work -ieq $root -or $work.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)) -and $prior.Arguments.IndexOf($root+'\',[StringComparison]::OrdinalIgnoreCase) -ge 0)){return}
            }
            $lnk=$wsh.CreateShortcut($file);$lnk.TargetPath=$exe;$lnk.Arguments=$arguments;$lnk.WorkingDirectory=$working;$lnk.Save()
        }
        $programs=[Environment]::GetFolderPath("Programs");$menu=Join-Path $programs "DotWake"
        New-Item -ItemType Directory -Force -Path $menu|Out-Null
        Link (Join-Path $programs "DotWake.lnk") "$root\DotWake.exe" "" $root
        Link (Join-Path ([Environment]::GetFolderPath("DesktopDirectory")) "DotWake.lnk") "$root\DotWake.exe" "" $root
        Link (Join-Path $menu "Start listener.lnk") "$root\DotWake.exe" "" $root
        Link (Join-Path $menu "Settings.lnk") "$app\CallPanelV39.exe" "--settings" $app
        Link (Join-Path $menu "Panel.lnk") "$app\CallPanelV39.exe" "--initiated" $app
        $psExe="$env:WINDIR\System32\WindowsPowerShell\v1.0\powershell.exe"
        Link (Join-Path $menu "Calibrate.lnk") $psExe ("-NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File "+[char]34+"$app\CallButton.ps1"+[char]34+" -Mode Calibrate -Language "+$Language) $app
        Link (Join-Path $menu "Stop listener.lnk") "$env:WINDIR\System32\cmd.exe" ("/c "+[char]34+"$app\StopWake.cmd"+[char]34) $app
        $uninstallArgs="-NoProfile -STA -WindowStyle Hidden -ExecutionPolicy Bypass -File "+[char]34+"$app\Uninstall.ps1"+[char]34+" -Language "+$Language
        Link (Join-Path $menu "Uninstall.lnk") $psExe $uninstallArgs $app
        if($hadStartup -or $Autostart){
            Link $startupPath "$root\DotWake.exe" $startupArgs $root
        }
        $reg="HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DotWake"
        New-Item -Path $reg -Force|Out-Null
        $values=@{DisplayName="DotWake";DisplayVersion=$version;Publisher="DotWake";InstallLocation=$root;DisplayIcon="$root\DotWake.exe";UninstallString=([string][char]34+$psExe+[char]34+" "+$uninstallArgs);InstallDate=(Get-Date -Format "yyyyMMdd");URLInfoAbout="https://github.com/toxonpf/DotWake"}
        foreach($entry in $values.GetEnumerator()){New-ItemProperty -LiteralPath $reg -Name $entry.Key -Value $entry.Value -PropertyType String -Force|Out-Null}
        foreach($n in "NoModify","NoRepair"){New-ItemProperty -LiteralPath $reg -Name $n -Value 1 -PropertyType DWord -Force|Out-Null}
    }
    # Obsolete generated runtimes can be discarded only after the new runtime passed all checks.
    foreach($folder in @($root,$app)){
        foreach($dir in @(Get-ChildItem -LiteralPath $folder -Directory -Force|Where-Object {$_.Name -match '^\.venv-(backup|stage|failed)-[0-9a-f]{32}$'})){
            try{Assert-UnderRoot $dir.FullName;Remove-Item -LiteralPath $dir.FullName -Recurse -Force}catch{Write-Output "Old generated backup left in place because cleanup was unsafe or unavailable."}
        }
    }
    if($legacy){
        foreach($n in @("CallPanelV38.exe","CallPanelV39-before-control-fix.exe","CallPanelV39-before-layout-motion.exe")){$f=Join-Path $root $n;if(Test-Path -LiteralPath $f -PathType Leaf){try{Assert-UnderRoot $f;Remove-Item -LiteralPath $f -Force}catch{}}}
        # A legacy custom avatar integration may still use the old activity-script path.
        if(Test-Path -LiteralPath "$app\avatar-v14-loops"){
            $compat=Join-Path $root 'runtime-state'
            New-Item -ItemType Directory -Force -Path $compat|Out-Null
            Copy-Item -LiteralPath "$app\runtime-state\SetActivity.ps1" -Destination (Join-Path $compat 'SetActivity.ps1') -Force
        }
    }
    Write-Output "STAGE|7"
}catch{
    if(!$coreComplete -and $legacy){
        for($i=$moved.Count-1;$i -ge 0;$i--){$n=$moved[$i];$from=Join-Path $app $n;if((Test-Path -LiteralPath $from) -and !(Test-Path -LiteralPath (Join-Path $root $n))){Move-Item -LiteralPath $from -Destination (Join-Path $root $n)}}
        if(Test-Path -LiteralPath "$app\.dotwake-install"){Remove-Item -LiteralPath "$app\.dotwake-install" -Force}
        if((Test-Path -LiteralPath $app) -and !@(Get-ChildItem -LiteralPath $app -Force).Count){Remove-Item -LiteralPath $app}
    }
    throw
}finally{
    if(!$CopyOnly){if($coreComplete -or !$legacy -and (Test-Path -LiteralPath "$app\.dotwake-install")){Start-Runtime $app}else{Start-Runtime $oldRoot}
        if($watcherRunning -and $startupArgs -eq "--watch-chatgpt" -and (Test-Path -LiteralPath "$root\DotWake.exe")){Start-Process -WindowStyle Hidden -FilePath "$root\DotWake.exe" -ArgumentList "--watch-chatgpt" -WorkingDirectory $root}
    }
}
