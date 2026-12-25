param([ValidateSet('Calibrate','CalibrationPreview','CaptureCalibration','SaveCalibration','Probe','Invoke','BackgroundProbe','BackgroundInvoke')][string]$Mode='Probe',[ValidateSet('en','ru')][string]$Language='en')
$ErrorActionPreference='Stop'
function Say($ru,$en){if($Language -eq 'ru'){$ru}else{$en}}
[Console]::OutputEncoding=[Text.Encoding]::UTF8
Add-Type -AssemblyName UIAutomationClient,UIAutomationTypes,WindowsBase,System.Windows.Forms
Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
public static class DotWakeInput {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hwnd);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hwnd, int cmd);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint flags, uint dx, uint dy, uint data, UIntPtr extra);
  [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr context);
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X; public int Y; }
  [DllImport("user32.dll")] public static extern bool GetPhysicalCursorPos(out POINT p);
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPhysicalPoint(POINT p);
  [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
  [DllImport("user32.dll")] public static extern bool ReleaseCapture();
  [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
}
"@
try { [DotWakeInput]::SetProcessDpiAwarenessContext([IntPtr]::new(-4)) | Out-Null } catch {}
$cfgPath=Join-Path $PSScriptRoot 'call-button.json'
$root=[System.Windows.Automation.AutomationElement]::RootElement
$walker=[System.Windows.Automation.TreeWalker]::ControlViewWalker
$startCall='(?i)(start.?call|call.?dot|call|начать.{0,12}звонок|позвонить|созвониться|звонок)'
$endCall='(?i)(end.?call|hang.?up|заверш|законч|прервать|отключ)'
function Get-CalibrationTarget {
    # UI Automation uses physical screen coordinates, including mixed-DPI monitors.
    $native=[DotWakeInput+POINT]::new()
    if(-not [DotWakeInput]::GetPhysicalCursorPos([ref]$native)){throw (Say 'Не удалось получить положение курсора.' 'Could not read the cursor position.')}
    $point=[System.Windows.Point]::new($native.X,$native.Y)
    $hit=$null
    try{$hit=[System.Windows.Automation.AutomationElement]::FromPoint($point)}catch{}
    $el=$null
    foreach($view in @($walker,[System.Windows.Automation.TreeWalker]::RawViewWalker)){
      $candidate=$hit
      for($i=0;$candidate -and $i -lt 40;$i++){
        try{
          $current=$candidate.Current
          if($current.ControlType -eq [System.Windows.Automation.ControlType]::Button -and $current.Name -match $startCall -and $current.Name -notmatch $endCall -and $current.IsEnabled -and -not $current.IsOffscreen -and $current.BoundingRectangle.Contains($point)){
            $el=$candidate;break
          }
          $candidate=$view.GetParent($candidate)
        }catch{break}
      }
      if($el){break}
    }
    if(-not $el){
      # FromPoint can return the containing WebView instead of its button.
      $hwnd=[DotWakeInput]::WindowFromPhysicalPoint($native)
      $top=[DotWakeInput]::GetAncestor($hwnd,2)
      if($top -ne [IntPtr]::Zero){
        $window=[System.Windows.Automation.AutomationElement]::FromHandle($top)
        $proc=Get-Process -Id $window.Current.ProcessId -ErrorAction SilentlyContinue
        if($proc -and $proc.ProcessName -match '(?i)openai|chatgpt|codex'){
          $buttonCondition=[System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button)
          $atPoint=@(foreach($button in $window.FindAll([System.Windows.Automation.TreeScope]::Descendants,$buttonCondition)){
            try{
              $current=$button.Current
              if($current.IsEnabled -and -not $current.IsOffscreen -and $current.Name -match $startCall -and $current.Name -notmatch $endCall -and $current.BoundingRectangle.Contains($point)){$button}
            }catch{}
          })
          if($atPoint.Count -eq 1){$el=$atPoint[0]}
        }
      }
    }
    if(-not $el){
      $kind=if($hit){try{$hit.Current.ControlType.ProgrammaticName}catch{'unknown'}}else{'unknown'}
      throw (Say "Кнопка начала звонка под курсором не найдена (тип: $kind). Открой именно чат Dot в приложении ChatGPT, не начинай звонок, наведи курсор на кнопку звонка и повтори." "No start-call button under the cursor (type: $kind). Open the Dot chat in the desktop ChatGPT app with no active call, hover over Start call and retry.")
    }
    $name=$el.Current.Name
    # InvokePattern не обязателен: кнопка будет проверена по живой точке.
    $win=$el
    while ($win) {
      $parent=$walker.GetParent($win)
      if (-not $parent -or $parent.Equals($root)) {break}
      $win=$parent
    }
    if (-not $win -or -not $win.Current.Name){throw (Say 'Не найдено родительское окно.' 'The parent window was not found.')}
    $process=(Get-Process -Id $win.Current.ProcessId -ErrorAction Stop).ProcessName
    if ($process -notmatch '(?i)openai|chatgpt|codex') {throw (Say "Выбрана кнопка не в официальном приложении: $process" "The selected button is not in the official app: $process")}
    $cfg=@{windowName=$win.Current.Name; processName=$process; name=$name; automationId=$el.Current.AutomationId}

    return $cfg
}
function Save-CalibrationTarget($cfg) {
    $status=''
    $installRoot=Split-Path -Parent $cfgPath
    $cfg | ConvertTo-Json | Set-Content -LiteralPath $cfgPath -Encoding UTF8
    if(Test-Path -LiteralPath (Join-Path $installRoot "autostart-requested")){
      try{
        $wsh=New-Object -ComObject WScript.Shell
        $lnkPath=Join-Path ([Environment]::GetFolderPath("Startup")) "DotWake.lnk"
        if(!(Test-Path -LiteralPath $lnkPath)){
          $lnk=$wsh.CreateShortcut($lnkPath)
          $lnk.TargetPath=Join-Path $installRoot ".venv\Scripts\pythonw.exe"
          $lnk.Arguments=[char]34+(Join-Path $installRoot "WakeBackground.pyw")+[char]34
          $lnk.WorkingDirectory=$installRoot;$lnk.Save()
          $status=(Say 'Автозапуск включён.' 'Autostart enabled.')
        }else{$status=(Say 'Ярлык автозапуска уже существует и не изменён.' 'An existing startup shortcut was left unchanged.')}
      }catch{$status=(Say 'Автозапуск не удалось включить.' 'Could not enable autostart.')}
    }

    return $status
}
function Set-CalibrationRound($control,[int]$diameter) {
    $w=$control.Width;$h=$control.Height
    $d=[Math]::Min($diameter,[Math]::Min($w,$h))
    if($d -lt 2){return}
    $path=New-Object System.Drawing.Drawing2D.GraphicsPath
    $path.AddArc(0,0,$d,$d,180,90)
    $path.AddArc($w-$d,0,$d,$d,270,90)
    $path.AddArc($w-$d,$h-$d,$d,$d,0,90)
    $path.AddArc(0,$h-$d,$d,$d,90,90)
    $path.CloseFigure()
    $previous=$control.Region
    $control.Region=New-Object System.Drawing.Region($path)
    if($previous){$previous.Dispose()}
    $path.Dispose()
}
function Set-CalibrationButtonStyle($button,[bool]$main,$bg,$ink,$field,$edge,$accent) {
    $button.FlatStyle=[System.Windows.Forms.FlatStyle]::Flat
    $button.UseVisualStyleBackColor=$false
    $button.BackColor=if($main){$accent}else{$field}
    $button.ForeColor=if($main){$bg}else{$ink}
    $button.Font=New-Object System.Drawing.Font('Segoe UI Semibold',10)
    $button.FlatAppearance.BorderSize=if($main){0}else{1}
    $button.FlatAppearance.BorderColor=$edge
    $button.FlatAppearance.MouseOverBackColor=if($main){[System.Drawing.Color]::FromArgb(218,218,218)}else{$edge}
    $button.FlatAppearance.MouseDownBackColor=[System.Drawing.Color]::FromArgb(100,100,100)
    Set-CalibrationRound $button 12
}
function New-CalibrationWizard {
    $form=New-Object System.Windows.Forms.Form
    $form.Text='DotWake | '+(Say 'Калибровка' 'Calibration')
    $form.ClientSize=New-Object System.Drawing.Size(560,386)
    $form.AutoScaleMode=[System.Windows.Forms.AutoScaleMode]::Dpi
    $form.Font=New-Object System.Drawing.Font('Segoe UI',11)
    $form.FormBorderStyle=[System.Windows.Forms.FormBorderStyle]::None
    $form.MaximizeBox=$false
    $form.MinimizeBox=$false
    $form.StartPosition=[System.Windows.Forms.FormStartPosition]::Manual
    $area=[System.Windows.Forms.Screen]::PrimaryScreen.WorkingArea
    $form.Location=New-Object System.Drawing.Point(($area.Left+20),($area.Top+20))
    $form.TopMost=$true
    $ink=[System.Drawing.Color]::FromArgb(244,244,244)
    $muted=[System.Drawing.Color]::FromArgb(180,180,180)
    $bg=[System.Drawing.Color]::FromArgb(32,32,32)
    $field=[System.Drawing.Color]::FromArgb(48,48,48);$accent=[System.Drawing.Color]::FromArgb(242,242,242);$edge=[System.Drawing.Color]::FromArgb(64,64,64)
    if([System.Windows.Forms.SystemInformation]::HighContrast){
      $ink=[System.Drawing.SystemColors]::WindowText
      $muted=$ink
      $bg=[System.Drawing.SystemColors]::Window
      $field=[System.Drawing.SystemColors]::Control;$edge=$ink;$accent=[System.Drawing.SystemColors]::Highlight
    }
    $form.BackColor=$bg
    $form.ForeColor=$ink
    $step=New-Object System.Windows.Forms.Label
    $step.SetBounds(24,19,470,24)
    $step.ForeColor=$muted
    $title=New-Object System.Windows.Forms.Label
    $title.SetBounds(24,47,512,48)
    $title.Font=New-Object System.Drawing.Font('Segoe UI Semibold',21)
    $body=New-Object System.Windows.Forms.Label
    $body.SetBounds(24,105,512,178)
    $body.ForeColor=$ink
    $progress=New-Object System.Windows.Forms.ProgressBar
    $progress.SetBounds(24,290,512,8)
    $progress.Minimum=0
    $progress.Maximum=10
    $progress.Visible=$false
    $primary=New-Object System.Windows.Forms.Button
    $primary.SetBounds(24,321,326,44)
    Set-CalibrationButtonStyle $primary $true $bg $ink $field $edge $accent
    if([System.Windows.Forms.SystemInformation]::HighContrast){$primary.ForeColor=[System.Drawing.SystemColors]::HighlightText}
    $retry=New-Object System.Windows.Forms.Button
    $retry.SetBounds(362,321,174,44)
    Set-CalibrationButtonStyle $retry $false $bg $ink $field $edge $accent
    if([System.Windows.Forms.SystemInformation]::HighContrast){$retry.ForeColor=[System.Drawing.SystemColors]::ControlText}
    $retry.Text=(Say 'Закрыть' 'Close')
    $retry.DialogResult=[System.Windows.Forms.DialogResult]::None
    $close=New-Object System.Windows.Forms.Button
    $close.SetBounds(510,8,40,34)
    $close.Text='×'
    $close.AccessibleName=(Say 'Закрыть калибровку' 'Close calibration')
    Set-CalibrationButtonStyle $close $false $bg $ink $bg $edge $accent
    $close.FlatAppearance.BorderSize=0
    $close.Add_Click({$this.FindForm().Close()})
    $form.Controls.AddRange(@($step,$title,$body,$progress,$primary,$retry,$close))
    Set-CalibrationRound $form 20
    $form.Add_SizeChanged({Set-CalibrationRound $this 20})
    $drag={param($sender,$e)if($e.Button -eq [System.Windows.Forms.MouseButtons]::Left){$f=if($sender -is [System.Windows.Forms.Form]){$sender}else{$sender.FindForm()};[DotWakeInput]::ReleaseCapture()|Out-Null;[DotWakeInput]::SendMessage($f.Handle,0xA1,[IntPtr]2,[IntPtr]::Zero)|Out-Null}}
    $form.Add_MouseDown($drag);$step.Add_MouseDown($drag);$title.Add_MouseDown($drag)
    $form.AcceptButton=$primary
    $form.KeyPreview=$true
    return @{Form=$form; Step=$step; Title=$title; Body=$body; Progress=$progress; Primary=$primary; Retry=$retry}
}
function Show-CalibrationWizard {
    $ui=New-CalibrationWizard
    $demo=$Mode -eq 'CalibrationPreview'
    if($demo){$ui.Form.Text="DotWake | "+(Say "Предпросмотр" "Preview")}
    $timer=New-Object System.Windows.Forms.Timer
    $timer.Interval=1000
    $state=@{Page='intro'; Seconds=10; Target=$null; ExitCode=1}
    $intro=(Say "1. Откройте приложение ChatGPT для Windows и выберите чат Dot. Если звонок уже идёт, завершите его.`n`n2. Нажмите кнопку ниже. У вас будет 10 секунд, чтобы навести курсор на кнопку начала звонка (телефонная трубка) в чате Dot. НЕ нажимайте её.`n`n3. Проверьте найденное название кнопки и подтвердите." "1. Open the ChatGPT app for Windows and select your Dot chat. End any active call first.`n`n2. Select the button below. You have 10 seconds to hover over the start-call button (phone icon) in the Dot chat. Do NOT click it.`n`n3. Check the detected button name and confirm.")
    $ui.Step.Text=if($demo){(Say "Предпросмотр · Шаг 1 из 3" "Preview · Step 1 of 3")}else{(Say "Шаг 1 из 3" "Step 1 of 3")}
    $ui.Title.Text=(Say 'Настройка кнопки звонка' 'Set up the call button')
    $ui.Body.Text=$intro
    $ui.Primary.Text=(Say 'Начать · 10 секунд' 'Start · 10 seconds')
    $startCapture={
      $state.Page='capture'
      $state.Seconds=10
      $state.Target=$null
      $ui.Step.Text=(Say 'Шаг 2 из 3' 'Step 2 of 3')
      $ui.Title.Text=(Say 'Наведите курсор · 10 с' 'Hover over the button · 10 s')
      $ui.Body.Text=(Say "Переключитесь в чат Dot и оставьте курсор точно над кнопкой начала звонка (телефонная трубка).`n`nНе нажимайте кнопку. DotWake только проверит её, когда время истечёт." "Switch to the Dot chat and keep the cursor directly over the start-call button (phone icon).`n`nDo not click it. DotWake will only inspect it after the countdown.")
      $ui.Primary.Enabled=$false
      $ui.Retry.Text=(Say 'Отмена' 'Cancel')
      $ui.Progress.Value=0
      $ui.Progress.Visible=$true
      $timer.Start()
    }
    $showError={
      param([string]$message)
      $state.Page='error'
      $ui.Step.Text=(Say 'Кнопка не найдена' 'Button not detected')
      $ui.Title.Text=(Say 'Попробуйте ещё раз' 'Try again')
      $ui.Body.Text=$message
      $ui.Progress.Visible=$false
      $ui.Primary.Text=(Say 'Повторить · 10 секунд' 'Try again · 10 seconds')
      $ui.Primary.Enabled=$true
      $ui.Retry.Text=(Say 'Закрыть' 'Close')
      $ui.Form.Activate()
    }
    $captureTick={
      $state.Seconds--
      $ui.Progress.Value=10-$state.Seconds
      $ui.Title.Text=(Say "Наведите курсор · $($state.Seconds) с" "Hover over the button · $($state.Seconds) s")
      if($state.Seconds -gt 0){return}
      $timer.Stop()
      $ui.Title.Text=(Say 'Проверка кнопки…' 'Inspecting button…')
      $ui.Form.Refresh()
      try{
        $state.Target=if($demo){@{name=(Say "Начать звонок" "Start call");windowName="ChatGPT";processName="ChatGPT";automationId="preview"}}else{Get-CalibrationTarget}
        $state.Page='confirm'
        $ui.Step.Text=(Say 'Шаг 3 из 3' 'Step 3 of 3')
        $ui.Title.Text=(Say 'Подтвердите кнопку' 'Confirm the button')
        $name=$state.Target.name
        $window=$state.Target.windowName
        $ui.Body.Text=(Say "Кнопка: $name`nОкно: $window`n`nЭто именно кнопка начала звонка Dot, а не завершения звонка или микрофона?`n`nСохранять только если всё верно. Ничего не нажато." "Button: $name`nWindow: $window`n`nIs this the Dot start-call button, not the end-call or microphone button?`n`nSave only if it's correct. Nothing was clicked.")
        $ui.Primary.Text=(Say 'Сохранить эту кнопку' 'Save this button')
        $ui.Primary.Enabled=$true
        $ui.Retry.Text=(Say 'Выбрать заново' 'Choose again')
        $ui.Progress.Visible=$false
        $ui.Form.Activate()
      }catch{
        & $showError ($_.Exception.Message)
      }
    }
    $timer.Add_Tick($captureTick)
    $primaryClick={
      switch($state.Page){
        'intro' {& $startCapture}
        'error' {& $startCapture}
        'confirm' {
          try{
            $extra=if($demo){' '}else{Save-CalibrationTarget $state.Target}
            $state.Page='done'
            $state.ExitCode=0
            $ui.Step.Text=(Say 'Готово' 'Complete')
            $ui.Title.Text=(Say 'Кнопка сохранена' 'Button saved')
            $ui.Body.Text=(Say "Калибровка завершена. Звонок не был запущен.`n`nТеперь запустите голосовой триггер DotWake и произнесите свою фразу." "Calibration complete. No call was started.`n`nNow start the DotWake voice listener and say your wake phrase.")+$(if($extra){"`n`n"+$extra})
            $ui.Primary.Text=(Say 'Готово' 'Done')
            $ui.Retry.Visible=$false
          }catch{& $showError ($_.Exception.Message)}
        }
        'done' {$ui.Form.Close()}
      }
    }
    $ui.Primary.Add_Click($primaryClick)
    $retryClick={
      if($state.Page -eq 'confirm'){
        & $startCapture
      }else{
        $timer.Stop()
        $ui.Form.Close()
      }
    }
    $ui.Retry.Add_Click($retryClick)
    $ui.Form.Add_KeyDown({param($sender,$e)if($e.KeyCode -eq [System.Windows.Forms.Keys]::Escape){$e.Handled=$true;$timer.Stop();$ui.Form.Close()}})
    try{[void]$ui.Form.ShowDialog()}finally{$timer.Stop();$timer.Dispose();$ui.Form.Dispose()}
    return $state.ExitCode
}
try {
  if ($Mode -eq 'CaptureCalibration') {
    $cfg=Get-CalibrationTarget
    $name64=[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$cfg.name))
    $window64=[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes([string]$cfg.windowName))
    $json64=[Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes(($cfg|ConvertTo-Json -Compress)))
    Write-Output "CAL|$name64|$window64|$json64"
    exit 0
  }
  if ($Mode -eq 'SaveCalibration') {
    $cfg=[Text.Encoding]::UTF8.GetString([Convert]::FromBase64String([Console]::In.ReadToEnd().Trim()))|ConvertFrom-Json
    if(-not $cfg.windowName -or $cfg.name -notmatch $startCall -or $cfg.name -match $endCall -or $cfg.processName -notmatch '(?i)openai|chatgpt|codex'){throw (Say 'Не удалось подтвердить кнопку начала звонка.' 'The start-call button could not be confirmed.')}
    $extra=Save-CalibrationTarget $cfg
    if($extra){Write-Output $extra}
    exit 0
  }
  if ($Mode -in @('Calibrate','CalibrationPreview')) {
    exit (Show-CalibrationWizard)
  }
  if (-not (Test-Path -LiteralPath $cfgPath -PathType Leaf)) {throw 'Сначала запусти Calibrate.cmd.'}
  $cfg=Get-Content -LiteralPath $cfgPath -Raw | ConvertFrom-Json
  if($cfg.name -notmatch $startCall -or $cfg.name -match $endCall -or $cfg.processName -notmatch '(?i)openai|chatgpt|codex'){throw 'Некорректная конфигурация.'}
  $cond=[System.Windows.Automation.AndCondition]::new(
    [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ControlTypeProperty,[System.Windows.Automation.ControlType]::Button),
    [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::NameProperty,[string]$cfg.name))
  function Find-CallButton {
    foreach($window in $root.FindAll([System.Windows.Automation.TreeScope]::Children,[System.Windows.Automation.Condition]::TrueCondition)){
      if($window.Current.Name -cne $cfg.windowName){continue}
      $proc=Get-Process -Id $window.Current.ProcessId -ErrorAction SilentlyContinue
      if(-not $proc -or $proc.ProcessName -cne $cfg.processName){continue}
      foreach($candidate in $window.FindAll([System.Windows.Automation.TreeScope]::Descendants,$cond)){
        if($cfg.automationId -and $candidate.Current.AutomationId -cne $cfg.automationId){continue}
        if($candidate.Current.IsEnabled){$candidate}
      }
    }
  }
  $launched=$false
  $matches=@(Find-CallButton)
  if($Mode -eq 'Invoke' -and $matches.Count -eq 0 -and -not (Get-Process -Name $cfg.processName -ErrorAction SilentlyContinue)){
    Write-Host 'Открываю ChatGPT...'
    $app=Get-StartApps | Where-Object {$_.Name -eq 'ChatGPT' -and $_.AppID -like 'OpenAI.Codex_*!App'} | Select-Object -First 1
    if(-not $app){throw 'Не найдено установленное официальное приложение ChatGPT.'}
    Start-Process explorer.exe -ArgumentList "shell:AppsFolder\$($app.AppID)"
    $launched=$true
    $until=(Get-Date).AddSeconds(25)
    do {
      Start-Sleep -Milliseconds 750
      $matches=@(Find-CallButton)
    } until($matches.Count -ne 0 -or (Get-Date) -ge $until)
  }
  if($matches.Count -ne 1){throw "Кнопка не найдена однозначно ($($matches.Count)). Открой чат Dot, не начинай звонок; при необходимости повтори Calibrate.cmd."}
  $button=$matches[0]
  if($Mode -eq 'BackgroundProbe'){
    Write-Host ('Native handle: '+$button.Current.NativeWindowHandle)
    Write-Host ('Framework: '+$button.Current.FrameworkId)
    Write-Host ('Class: '+$button.Current.ClassName)
    Write-Host ('Enabled: '+$button.Current.IsEnabled+'; Offscreen: '+$button.Current.IsOffscreen)
    Write-Host ('Managed patterns: '+(($button.GetSupportedPatterns() | ForEach-Object {$_.ProgrammaticName}) -join ', '))
  }
  if($Mode -in @('BackgroundProbe','BackgroundInvoke')){
    $parent=$button
    while($parent){
      $next=$walker.GetParent($parent)
      if(-not $next -or $next.Equals($root)){break}
      $parent=$next
    }
    if(-not $parent -or $parent.Current.Name -cne $cfg.windowName){throw 'Родительское окно изменилось.'}
    $hwnd=$parent.Current.NativeWindowHandle
    if(-not $hwnd){throw 'Нет дескриптора окна.'}
    $py=Join-Path $PSScriptRoot '.venv\Scripts\python.exe'
    $helper=Join-Path $PSScriptRoot 'BackgroundCall.py'
    $params=@($helper,[string]$hwnd,[string]$parent.Current.ProcessId,[string]$cfg.windowName,[string]$cfg.name)
    if($cfg.automationId){$params+=@('--automation-id',[string]$cfg.automationId)}
    if($Mode -eq 'BackgroundProbe'){$params+='--probe'}
    & $py @params
    exit $LASTEXITCODE
  }
  $pattern=$null
  if($button.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern,[ref]$pattern)){
    if($Mode -eq 'Probe'){Write-Host 'OK: кнопка найдена, InvokePattern доступен. Ничего не нажато.'; exit 0}
    $pattern.Invoke()
  } else {
    # UIA may expose a button but not an InvokePattern. Re-resolve its live point and validate hit-testing before clicking.
    $parent=$button
    while($parent){
      $next=$walker.GetParent($parent)
      if(-not $next -or $next.Equals($root)){break}
      $parent=$next
    }
    if(-not $parent -or $parent.Current.Name -cne $cfg.windowName){throw 'Родительское окно изменилось.'}
    $hwnd=[IntPtr]$parent.Current.NativeWindowHandle
    if($hwnd -eq [IntPtr]::Zero){throw 'Нет дескриптора окна для безопасного клика.'}
    $wasMinimized=[DotWakeInput]::IsIconic($hwnd)
    $originalCursor=[System.Windows.Forms.Cursor]::Position
    $cursorMoved=$false
    try {
    if($wasMinimized){[DotWakeInput]::ShowWindow($hwnd,9)|Out-Null}
    [DotWakeInput]::SetForegroundWindow($hwnd)|Out-Null
    Start-Sleep -Milliseconds 250
    if([DotWakeInput]::GetForegroundWindow() -ne $hwnd){throw 'Не удалось активировать окно ChatGPT. Открой чат Dot вручную.'}
    $point=[System.Windows.Point]::new(0,0)
    if(-not $button.TryGetClickablePoint([ref]$point)){
      $rect=$button.Current.BoundingRectangle
      if($rect.IsEmpty -or $rect.Width -le 0 -or $rect.Height -le 0){throw 'Координаты кнопки недоступны.'}
      $point=[System.Windows.Point]::new($rect.Left+$rect.Width/2,$rect.Top+$rect.Height/2)
    }
    $hit=[System.Windows.Automation.AutomationElement]::FromPoint($point)
    $same=$false
    for($i=0;$hit -and $i -lt 24;$i++){
      if($hit.Equals($button)){$same=$true;break}
      $hit=$walker.GetParent($hit)
    }
    if(-not $same -or -not $button.Current.IsEnabled -or $button.Current.IsOffscreen){throw 'Точка не принадлежит видимой кнопке начала звонка.'}
    if($Mode -eq 'Probe'){Write-Host 'OK: кнопка найдена и её точка проверена. Ничего не нажато.'; exit 0}
    if(-not [DotWakeInput]::SetCursorPos([int]$point.X,[int]$point.Y)){throw 'Не удалось переместить курсор.'}
    $cursorMoved=$true
    $hit=[System.Windows.Automation.AutomationElement]::FromPoint($point)
    $same=$false
    for($i=0;$hit -and $i -lt 24;$i++){
      if($hit.Equals($button)){$same=$true;break}
      $hit=$walker.GetParent($hit)
    }
    if(-not $same -or [DotWakeInput]::GetForegroundWindow() -ne $hwnd){throw 'Кнопка или окно изменились перед кликом; ничего не нажато.'}
    [DotWakeInput]::mouse_event(2,0,0,0,[UIntPtr]::Zero)
    [DotWakeInput]::mouse_event(4,0,0,0,[UIntPtr]::Zero)
    } finally {
      if($cursorMoved){
        $now=[System.Windows.Forms.Cursor]::Position
        if($now.X -eq [int]$point.X -and $now.Y -eq [int]$point.Y){
          [DotWakeInput]::SetCursorPos($originalCursor.X,$originalCursor.Y)|Out-Null
        }
      }
      if($wasMinimized -or ($launched -and $Mode -eq 'Invoke')){
        Start-Sleep -Milliseconds 350
        [DotWakeInput]::ShowWindow($hwnd,6)|Out-Null
      }
    }
  }
  Write-Host 'Команда начала звонка отправлена. Убедись, что звонок действительно открылся.'
  exit 0
} catch {if($Mode -eq 'Calibrate'){[void][System.Windows.Forms.MessageBox]::Show($_.Exception.Message,'DotWake',[System.Windows.Forms.MessageBoxButtons]::OK,[System.Windows.Forms.MessageBoxIcon]::Error)}else{Write-Host "Ошибка: $($_.Exception.Message)"}; exit 1}
