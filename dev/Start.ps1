param([ValidateRange(1,999999999)][int]$Count=2)
$ErrorActionPreference = 'Stop'
$base = (Resolve-Path "$PSScriptRoot\..\Build\DevBin").Path
$exe = Join-Path $base 'Multi Theft Auto.exe'
if (!(Test-Path "$base\MTA-Dev.ready")) { throw "Execute dev\Build.ps1 antes de abrir o cliente." }
for ($n=0; $n -lt $Count; ++$n) {
    Start-Process -FilePath $exe -WorkingDirectory $base -WindowStyle Normal
}
