param(
 [Parameter(Mandatory=$true)][ValidateSet('ready','thinking','working','searching','creating','needs-input','paused','error')][string]$State,
 [ValidateRange(1,120)][int]$Seconds=30
)
$ErrorActionPreference='Stop'
$now=[DateTimeOffset]::UtcNow.ToUnixTimeMilliseconds()
$expires=$now+1000L*$Seconds
$path=Join-Path $PSScriptRoot 'activity.txt'
$temp=Join-Path $PSScriptRoot ('activity.'+[Guid]::NewGuid().ToString('N')+'.tmp')
[IO.File]::WriteAllText($temp,("$State|$now|$expires"),[Text.UTF8Encoding]::new($false))
if(Test-Path -LiteralPath $path){Move-Item -LiteralPath $temp -Destination $path -Force}else{[IO.File]::Move($temp,$path)}