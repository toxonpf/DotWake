param([ValidateSet('en','ru')][string]$Language='en',[switch]$Preview)
$ErrorActionPreference='Stop'
Add-Type -AssemblyName System.Windows.Forms,System.Drawing
function T($ru,$en){if($Language -eq 'ru'){$ru}else{$en}}
$root=[IO.Path]::GetFullPath($PSScriptRoot).TrimEnd('\')
$marker=Join-Path $root '.dotwake-install'
$parent=Split-Path -Parent $root
$installRoot=if((Split-Path -Leaf $root) -eq 'app' -and (Test-Path -LiteralPath (Join-Path $parent '.dotwake-install'))){$parent}else{$root}
$knownFiles=@('version.txt','BackgroundCall.py','CallControlActionV7.py','CallButton.ps1','dotwake.py','wake_loop.py','WakeBackground.pyw','ReconnectBackground.py','RecoverCallWindow.py','requirements.txt','Panel.cmd','PanelPreview.cmd','PanelStart.cmd','WakeLoop.cmd','StopWake.cmd','Calibrate.cmd','Settings.cmd','CallPanelV39.exe','DotWakeTray.exe','DotWakeListener.exe','tray-status.txt','tray-status.tmp','update-available.txt','wake-loop.log','CallPanelV38.exe','HiddenCallControl.exe','ParkChatWindow.exe','WakeRefreshTransparentV2.exe','WakeState.exe','README.md','THIRD-PARTY-NOTICES.md','VOSK-LICENSE.txt','autostart-requested','panel-action.txt','Uninstall.ps1')
$knownDirs=@('.venv','vosk-model-small-en-us-0.15','vosk-model-small-ru-0.22','vosk-model-small-ja-0.22','runtime-state','diagnostics','__pycache__')
function Assert-InstallRoot {
    if($root -eq [IO.Path]::GetPathRoot($root).TrimEnd('\') -or !(Test-Path -LiteralPath $marker -PathType Leaf)){throw (T 'Не найдена корректная установка DotWake.' 'A valid DotWake installation was not found.')}
    $m=Get-Content -LiteralPath $marker -Raw
    if($m.Trim() -notin @('installed','incomplete','uninstalled')){throw 'Invalid installation marker.'}
    $dir=Get-Item -LiteralPath $root
    while($dir){if($dir.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Uninstall cannot remove a directory reached through a junction or symbolic link.'};$dir=$dir.Parent}
}
function Assert-OwnedTree([string]$path) {
    $resolved=(Resolve-Path -LiteralPath $path).ProviderPath
    if(!$resolved.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase)){throw 'Refusing to remove a path outside DotWake.'}
    $item=Get-Item -LiteralPath $resolved -Force
    if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Refusing to remove a junction or symbolic link.'}
    if($item.PSIsContainer){foreach($child in Get-ChildItem -LiteralPath $resolved -Force){Assert-OwnedTree $child.FullName}}
}
function Remove-OwnedFile([string]$name) {
    $path=Join-Path $root $name
    if(Test-Path -LiteralPath $path){Assert-OwnedTree $path;Remove-Item -LiteralPath $path -Force}
}
function Remove-OwnedFolder([string]$name) {
    $path=Join-Path $root $name
    if(Test-Path -LiteralPath $path){Assert-OwnedTree $path;Remove-Item -LiteralPath $path -Recurse -Force}
}
function Remove-ShortcutIfOwned([string]$path) {
    if(!(Test-Path -LiteralPath $path -PathType Leaf)){return}
    $wsh=New-Object -ComObject WScript.Shell
    $lnk=$wsh.CreateShortcut($path)
    $target=[string]$lnk.TargetPath;$arguments=[string]$lnk.Arguments;$working=[string]$lnk.WorkingDirectory
    if($target -ieq (Join-Path $installRoot "DotWake.exe") -or $target.StartsWith($root+'\',[StringComparison]::OrdinalIgnoreCase) -or ($working.TrimEnd('\') -ieq $root -and $arguments.IndexOf($root+'\',[StringComparison]::OrdinalIgnoreCase) -ge 0)){
        Remove-Item -LiteralPath $path -Force
    }
}
function Invoke-Uninstall([bool]$keep) {
    Assert-InstallRoot
    foreach($name in $knownDirs+$knownFiles+@('settings.txt','call-button.json','tray-visible.txt','voice-mic.txt','voice-volume.txt','microphone.json','update-check.txt')){
        $path=Join-Path $root $name;if(Test-Path -LiteralPath $path){Assert-OwnedTree $path}
    }
    foreach($watcher in @(Get-Process -Name DotWake -ErrorAction SilentlyContinue|Where-Object {$_.Path -ieq (Join-Path $installRoot "DotWake.exe")})){Stop-Process -InputObject $watcher -Force;if(!$watcher.WaitForExit(5000)){throw "DotWake startup launcher did not stop."}}
    $processes=@(Get-Process -Name CallPanelV39,DotWakeTray,DotWakeListener,CallPanelV38,HiddenCallControl,ParkChatWindow,WakeRefreshTransparentV2,WakeState,python,pythonw -ErrorAction SilentlyContinue|Where-Object{
        $_.Path -and ($_.Path.StartsWith($root+'\.venv\',[StringComparison]::OrdinalIgnoreCase) -or ((Split-Path -Parent $_.Path) -ieq $root -and $_.Name -notin @('python','pythonw')))
    })
    foreach($process in $processes){Stop-Process -Id $process.Id -ErrorAction Stop;if(!$process.WaitForExit(10000)){throw 'DotWake did not stop.'}}
    foreach($name in $knownDirs){Remove-OwnedFolder $name}
    foreach($name in $knownFiles|Where-Object {$_ -ne 'Uninstall.ps1'}){Remove-OwnedFile $name}
    if(!$keep){Remove-OwnedFile 'settings.txt';Remove-OwnedFile 'call-button.json';Remove-OwnedFile 'tray-visible.txt';Remove-OwnedFile 'voice-mic.txt';Remove-OwnedFile 'voice-volume.txt';Remove-OwnedFile 'microphone.json';Remove-OwnedFile 'update-check.txt'}
    $menu=Join-Path ([Environment]::GetFolderPath('Programs')) 'DotWake'
    foreach($n in 'Settings.lnk','Panel.lnk','Calibrate.lnk','Start listener.lnk','Stop listener.lnk','Uninstall.lnk'){Remove-ShortcutIfOwned (Join-Path $menu $n)}
    Remove-ShortcutIfOwned (Join-Path ([Environment]::GetFolderPath('Startup')) 'DotWake.lnk')
    Remove-ShortcutIfOwned (Join-Path ([Environment]::GetFolderPath('Programs')) 'DotWake.lnk')
    Remove-ShortcutIfOwned (Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'DotWake.lnk')
    if((Test-Path -LiteralPath $menu -PathType Container) -and -not @(Get-ChildItem -LiteralPath $menu -Force).Count){Remove-Item -LiteralPath $menu -Force}
    $reg='HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\DotWake'
    if(Test-Path -LiteralPath $reg){$registered=(Get-ItemProperty -LiteralPath $reg).InstallLocation;if($registered -and [IO.Path]::GetFullPath($registered).TrimEnd('\') -ieq $installRoot){Remove-Item -LiteralPath $reg -Force}}
    Remove-OwnedFile 'Uninstall.ps1'
    if($keep -or @(Get-ChildItem -LiteralPath $root -Force|Where-Object Name -ne '.dotwake-install').Count){[IO.File]::WriteAllText($marker,'uninstalled')}
    else{Remove-OwnedFile '.dotwake-install';if(-not @(Get-ChildItem -LiteralPath $root -Force).Count){Remove-Item -LiteralPath $root -Force}}
    if($installRoot -ine $root){
        $parentMarker=Join-Path $installRoot ".dotwake-install"
        if(!(Test-Path -LiteralPath $parentMarker -PathType Leaf)){throw "Invalid parent installation marker."}
        $compat=Join-Path $installRoot "runtime-state"
        if(Test-Path -LiteralPath $compat -PathType Container){
            $compatItem=Get-Item -LiteralPath $compat -Force
            if(!($compatItem.Attributes -band [IO.FileAttributes]::ReparsePoint)){
                foreach($name in "SetActivity.ps1","activity.txt"){
                    $f=Join-Path $compat $name
                    if(Test-Path -LiteralPath $f -PathType Leaf){$item=Get-Item -LiteralPath $f -Force;if(!($item.Attributes -band [IO.FileAttributes]::ReparsePoint)){Remove-Item -LiteralPath $f -Force}}
                }
                if(!@(Get-ChildItem -LiteralPath $compat -Force).Count){Remove-Item -LiteralPath $compat -Force}
            }
        }
        foreach($name in "DotWake.exe","version.txt"){
            $f=Join-Path $installRoot $name
            if(Test-Path -LiteralPath $f -PathType Leaf){$item=Get-Item -LiteralPath $f -Force;if($item.Attributes -band [IO.FileAttributes]::ReparsePoint){throw "Refusing linked root file."};Remove-Item -LiteralPath $f -Force}
        }
        if($keep -or (Test-Path -LiteralPath $root) -or @(Get-ChildItem -LiteralPath $installRoot -Force|Where-Object Name -ne ".dotwake-install").Count){(Get-Item -LiteralPath $parentMarker -Force).Attributes=(Get-Item -LiteralPath $parentMarker -Force).Attributes -band (-bnot [IO.FileAttributes]::Hidden);[IO.File]::WriteAllText($parentMarker,"uninstalled")}
        else{Remove-Item -LiteralPath $parentMarker -Force;if(!@(Get-ChildItem -LiteralPath $installRoot -Force).Count){Remove-Item -LiteralPath $installRoot -Force}}
    }
}
function Round($c,[int]$d){
 $w=$c.Width;$h=$c.Height;$g=New-Object System.Drawing.Drawing2D.GraphicsPath
 $g.AddArc(0,0,$d,$d,180,90);$g.AddArc($w-$d,0,$d,$d,270,90);$g.AddArc($w-$d,$h-$d,$d,$d,0,90);$g.AddArc(0,$h-$d,$d,$d,90,90);$g.CloseFigure();$c.Region=New-Object System.Drawing.Region($g);$g.Dispose()
}
if(!$Preview){Assert-InstallRoot}
[System.Windows.Forms.Application]::EnableVisualStyles()
$f=New-Object System.Windows.Forms.Form
$f.Text='DotWake | '+(T 'Удаление' 'Uninstall');$f.ClientSize=New-Object System.Drawing.Size(560,360);$f.StartPosition='CenterScreen';$f.FormBorderStyle='None';$f.BackColor=[System.Drawing.Color]::FromArgb(32,32,32);$f.ForeColor=[System.Drawing.Color]::FromArgb(244,244,244);$f.Font=New-Object System.Drawing.Font('Segoe UI',11);$f.AutoScaleMode='Dpi';Round $f 20
function LabelAt($text,$x,$y,$w,$h,$size,$muted=$false){$l=New-Object System.Windows.Forms.Label;$l.Text=$text;$l.SetBounds($x,$y,$w,$h);$l.Font=New-Object System.Drawing.Font($(if($size -gt 14){'Segoe UI Semibold'}else{'Segoe UI'}),$size);if($muted){$l.ForeColor=[System.Drawing.Color]::FromArgb(180,180,180)};$f.Controls.Add($l);return $l}
function Btn($text,$x,$w,$primary){$b=New-Object System.Windows.Forms.Button;$b.Text=$text;$b.SetBounds($x,292,$w,44);$b.FlatStyle='Flat';$b.UseVisualStyleBackColor=$false;$b.BackColor=if($primary){[System.Drawing.Color]::FromArgb(242,242,242)}else{[System.Drawing.Color]::FromArgb(48,48,48)};$b.ForeColor=if($primary){$f.BackColor}else{$f.ForeColor};$b.FlatAppearance.BorderSize=if($primary){0}else{1};$b.FlatAppearance.BorderColor=[System.Drawing.Color]::FromArgb(64,64,64);Round $b 12;$f.Controls.Add($b);return $b}
$tag=LabelAt (T 'DotWake · Удаление' 'DotWake · Uninstall') 24 22 512 24 10 $true
$title=LabelAt (T 'Удалить DotWake?' 'Uninstall DotWake?') 24 52 512 50 23
$body=LabelAt (T "Будут удалены файлы DotWake, модели распознавания и ярлыки. ChatGPT и текущий звонок не будут затронуты." "DotWake files, recognition models and shortcuts will be removed. ChatGPT and the current call will not be affected.") 24 110 512 75 11 $true
$loc=LabelAt $(if($Preview){'C:\Users\Example\AppData\Local\DotWake'}else{$root}) 24 184 512 32 10 $true
$keep=New-Object System.Windows.Forms.CheckBox;$keep.Text=(T 'Сохранить имя, фразу и калибровку' 'Keep name, wake phrase and calibration');$keep.SetBounds(24,222,512,40);$keep.Checked=$true;$f.Controls.Add($keep)
$cancel=Btn (T 'Отмена' 'Cancel') 24 165 $false
$remove=Btn (T 'Удалить' 'Uninstall') 204 332 $true
$cancel.Add_Click({$f.Close()});$f.CancelButton=$cancel;$f.AcceptButton=$remove
$remove.Add_Click({
 if($remove.Text -eq (T 'Готово' 'Done')){$f.Close();return}
 $remove.Enabled=$false;$cancel.Enabled=$false;$keep.Enabled=$false
 try{if(!$Preview){Invoke-Uninstall $keep.Checked}
 $title.Text=(T 'DotWake удалён' 'DotWake uninstalled');$body.Text=if($Preview){T 'Предпросмотр: ничего не удалено.' 'Preview: nothing was deleted.'}else{T 'Приложение удалено. Другие файлы не затронуты.' 'The app was removed. Other files were left untouched.'};$keep.Visible=$false;$loc.Visible=$false;$cancel.Visible=$false;$remove.Text=(T 'Готово' 'Done');$remove.Enabled=$true
 }catch{$title.Text=(T 'Не удалось удалить' 'Uninstall could not finish');$body.Text=$_.Exception.Message;$cancel.Enabled=$true;$remove.Enabled=$true}
})
[void]$f.ShowDialog()
$f.Dispose()
