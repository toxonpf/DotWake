param([ValidateSet('Calibrate','Probe','Invoke','BackgroundProbe','BackgroundInvoke')][string]$Mode='Probe',[ValidateSet('en','ru')][string]$Language='en')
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
}
"@
try { [DotWakeInput]::SetProcessDpiAwarenessContext([IntPtr]::new(-4)) | Out-Null } catch {}
$cfgPath=Join-Path $PSScriptRoot 'call-button.json'
$root=[System.Windows.Automation.AutomationElement]::RootElement
$walker=[System.Windows.Automation.TreeWalker]::ControlViewWalker
$startCall='(?i)(start.?call|call.?dot|call|начать.{0,12}звонок|позвонить|созвониться|звонок)'
$endCall='(?i)(end.?call|hang.?up|заверш|законч|прервать|отключ)'
try {
  if ($Mode -eq 'Calibrate') {
    Write-Host (Say 'Открой чат Dot без активного звонка. Наведи курсор на кнопку НОВОГО звонка.' 'Open the Dot chat with no active call. Hover over the START CALL button.')
    Write-Host (Say 'Через 8 секунд проверю только выбранную кнопку, не нажимая её.' 'In 8 seconds, the selected button will be inspected without clicking it.')
    Start-Sleep -Seconds 8
    $pos=[System.Windows.Forms.Cursor]::Position
    $el=[System.Windows.Automation.AutomationElement]::FromPoint([System.Windows.Point]::new($pos.X,$pos.Y))
    while ($el -and $el.Current.ControlType -ne [System.Windows.Automation.ControlType]::Button) { $el=$walker.GetParent($el) }
    if (-not $el) {throw (Say 'Не обнаружена кнопка через Windows Accessibility.' 'No button found through Windows Accessibility.')}
    $name=$el.Current.Name
    if ($name -notmatch $startCall -or $name -match $endCall) {throw (Say "Не подтверждена кнопка начала звонка: $name" "The start call button was not confirmed: $name")}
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
    Write-Host (Say "Кнопка: $name; окно: $($cfg.windowName); процесс: $process" "Button: $name; window: $($cfg.windowName); process: $process")
    if ((Read-Host (Say 'Это кнопка начала звонка Dot? Введи YES' 'Is this the Dot start call button? Type YES')) -cne 'YES'){throw (Say 'Калибровка отменена.' 'Calibration canceled.')}
    $cfg | ConvertTo-Json | Set-Content -LiteralPath $cfgPath -Encoding UTF8
    if(Test-Path -LiteralPath (Join-Path $PSScriptRoot "autostart-requested")){
      try{
        $wsh=New-Object -ComObject WScript.Shell
        $lnkPath=Join-Path ([Environment]::GetFolderPath("Startup")) "DotWake.lnk"
        if(!(Test-Path -LiteralPath $lnkPath)){
          $lnk=$wsh.CreateShortcut($lnkPath)
          $lnk.TargetPath=Join-Path $PSScriptRoot ".venv\Scripts\pythonw.exe"
          $lnk.Arguments=[char]34+(Join-Path $PSScriptRoot "WakeBackground.pyw")+[char]34
          $lnk.WorkingDirectory=$PSScriptRoot;$lnk.Save()
          Write-Host (Say 'Автозапуск включён.' 'Autostart enabled.')
        }else{Write-Host (Say 'Ярлык автозапуска уже существует и не изменён.' 'An existing startup shortcut was left unchanged.')}
      }catch{Write-Host (Say 'Автозапуск не удалось включить.' 'Could not enable autostart.')}
    }
    Write-Host (Say 'Кнопка сохранена. Ничего не нажато.' 'Button saved. Nothing was clicked.')
    exit 0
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
} catch {Write-Host "Ошибка: $($_.Exception.Message)"; exit 1}
