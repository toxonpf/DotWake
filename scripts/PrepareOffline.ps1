param([string]$Python="py.exe")
$ErrorActionPreference="Stop";Set-Location -LiteralPath (Join-Path $PSScriptRoot "..")
New-Item -ItemType Directory -Force -Path dist,dist\offline-wheelhouse | Out-Null
[string[]]$argsPrefix=if($Python -eq "py.exe"){@("-3.12")}else{@()}
& $Python @argsPrefix -c "import sys,struct; assert sys.version_info[:2]==(3,12) and struct.calcsize('P')==8"
if($LASTEXITCODE){throw "Python 3.12 x64 is required."}
& $Python @argsPrefix -m pip wheel --wheel-dir dist\offline-wheelhouse --disable-pip-version-check -r src\runtime\requirements.txt
if($LASTEXITCODE){throw "Preparing wheels failed."}
if(!(Test-Path -LiteralPath dist\offline-model.zip)){Invoke-WebRequest -UseBasicParsing -Uri "https://alphacephei.com/vosk/models/vosk-model-small-ru-0.22.zip" -OutFile dist\offline-model.zip}
if(!(Test-Path -LiteralPath dist\offline-model-license.txt)){Invoke-WebRequest -UseBasicParsing -Uri "https://www.apache.org/licenses/LICENSE-2.0.txt" -OutFile dist\offline-model-license.txt}
if(!(Test-Path -LiteralPath dist\offline-model-en.zip)){Invoke-WebRequest -UseBasicParsing -Uri "https://alphacephei.com/vosk/models/vosk-model-small-en-us-0.15.zip" -OutFile dist\offline-model-en.zip}
if(!(Test-Path -LiteralPath dist\offline-model-ja.zip)){Invoke-WebRequest -UseBasicParsing -Uri "https://alphacephei.com/vosk/models/vosk-model-small-ja-0.22.zip" -OutFile dist\offline-model-ja.zip}
Write-Host "Offline dependency payload prepared."