# Build a private, redistributable Python environment from the official
# embeddable distribution and the same offline wheelhouse used by DotWake.
param([string]$Python="py.exe")
$ErrorActionPreference="Stop"
$root=[IO.Path]::GetFullPath((Join-Path $PSScriptRoot ".."))
Set-Location -LiteralPath $root
$dist=Join-Path $root "dist"
$cache=Join-Path $dist "python-runtime"
New-Item -ItemType Directory -Force -Path $cache | Out-Null
$source=Join-Path $cache "python-3.12.10-embed-amd64.zip"
$expected="4ACBED6DD1C744B0376E3B1CF57CE906F9DC9E95E68824584C8099A63025A3C3"
if(!(Test-Path -LiteralPath $source)){
    Invoke-WebRequest -UseBasicParsing -Uri "https://www.python.org/ftp/python/3.12.10/python-3.12.10-embed-amd64.zip" -OutFile $source
}
if((Get-FileHash -LiteralPath $source).Hash -ne $expected){throw "Official Python runtime checksum mismatch."}
$wheels=Join-Path $dist "offline-wheelhouse"
if(!(Test-Path -LiteralPath $wheels)){throw "Prepare offline dependency wheels first."}
$stage=Join-Path $cache ("stage-"+[Guid]::NewGuid().ToString("N"))
$runtime=Join-Path $stage "Scripts"
New-Item -ItemType Directory -Force -Path $runtime | Out-Null
try{
    Expand-Archive -LiteralPath $source -DestinationPath $runtime
    $site=Join-Path $runtime "Lib\site-packages"
    New-Item -ItemType Directory -Force -Path $site | Out-Null
    # Retain the legacy .venv\Scripts launcher path. The embedded interpreter
    # is isolated from PATH, PYTHONHOME, system packages and the registry.
    [IO.File]::WriteAllLines((Join-Path $runtime "python312._pth"),@("python312.zip",".","Lib\site-packages","..\..","import site"),[Text.UTF8Encoding]::new($false))
    [string[]]$prefix=if($Python -eq "py.exe"){@("-3.12")}else{@()}
    & $Python @prefix -c "import sys,struct; assert sys.version_info[:2]==(3,12) and struct.calcsize('P')==8"
    if($LASTEXITCODE){throw "Building requires Python 3.12 x64."}
    & $Python @prefix -m pip install --no-index --find-links $wheels --disable-pip-version-check --no-compile --target $site -r "$root\src\runtime\requirements.txt"
    if($LASTEXITCODE){throw "Preparing embedded Python dependencies failed."}
    # pip's optional command entry points can contain the builder's absolute
    # Python path. The application imports libraries directly, so do not ship them.
    $bin=Join-Path $site "bin"
    if(Test-Path -LiteralPath $bin){
        $resolved=[IO.Path]::GetFullPath($bin)
        if(!$resolved.StartsWith($stage+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase)){throw "Invalid staging directory."}
        Remove-Item -LiteralPath $bin -Recurse -Force
    }
    Add-Type -AssemblyName System.IO.Compression,System.IO.Compression.FileSystem
    $temp=Join-Path $cache ("runtime-"+[Guid]::NewGuid().ToString("N")+".zip")
    [IO.Compression.ZipFile]::CreateFromDirectory($stage,$temp,[IO.Compression.CompressionLevel]::Optimal,$false)
    # Test imports without involving any system interpreter or microphone.
    & "$runtime\python.exe" -B -c "import sys,struct,vosk,sounddevice,pywinauto,pythoncom,win32api,comtypes,janome; assert sys.flags.isolated and sys.version_info[:2]==(3,12) and struct.calcsize('P')==8; print('Private Python and dependencies verified.')"
    if($LASTEXITCODE){throw "Embedded Python dependency test failed."}
    Move-Item -LiteralPath $temp -Destination (Join-Path $dist "offline-python-runtime.zip") -Force
}finally{
    $resolved=[IO.Path]::GetFullPath($stage)
    if($resolved.StartsWith($cache+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $stage)){Remove-Item -LiteralPath $stage -Recurse -Force}
}