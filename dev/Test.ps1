$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$env:MTA_TEST_ROOT = "$PWD\Build\Teste múltiplo $([guid]::NewGuid())"
$probe = "$PWD\Build\probe.exe"
function Start-Probe([string]$Arguments) {
    $info = New-Object Diagnostics.ProcessStartInfo($probe, $Arguments)
    $info.UseShellExecute = $false
    $info.RedirectStandardOutput = $true
    $info.CreateNoWindow = $true
    [Diagnostics.Process]::Start($info)
}
function Assert-Probe($Arguments, $Code) {
    $p = Start-Probe $Arguments
    if (!$p.WaitForExit(12000) -or $p.ExitCode -ne $Code) { throw "Probe $Arguments retornou $($p.ExitCode), esperado $Code" }
    $p.StandardOutput.ReadToEnd().Trim()
}
$jobs = @()
try {
    1..5 | ForEach-Object { $jobs += Start-Probe 'hold' }
    $ids = foreach ($p in $jobs) { $p.StandardOutput.ReadLine() }
    if (($ids | Sort-Object) -join ',' -ne '01,02,03,04,05') { throw "IDs inesperados $ids" }
    Assert-Probe '--dev-profile=02' 1
    $victim = $jobs[[array]::IndexOf($ids,'02')]
    $victim.Kill()
    $victim.WaitForExit()
    if ((Assert-Probe 'mtasa://localhost:22003 --dev-profile-name="São Paulo" --dev-separate-taskbar' 0) -ne '02') { throw 'Reuso' }
    Write-Host 'OK 5 processos, colisão, crash, reuso, Unicode e URI'
} finally {
    foreach ($p in $jobs) { if (!$p.HasExited) { $p.Kill(); $p.WaitForExit() } }
}
foreach ($invalid in @('00','1','001','../02','-1','1:2','1234567890','')) { Assert-Probe "--dev-profile=$invalid" 2 }
Assert-Probe '--dev-profile=01 --dev-profile=02' 2
Assert-Probe '--dev-profile-name=../' 2
Assert-Probe '--user-data-dir=C:\temp' 2
Write-Host 'OK argumentos inválidos'
$p = Start-Probe '--dev-profile=07 inherit'
$p.WaitForExit()
if ($p.ExitCode) { throw "Herança $($p.ExitCode)" }
Assert-Probe '--dev-profile=07' 1
Start-Sleep -Milliseconds 3200
Assert-Probe '--dev-profile=07' 0
Write-Host 'OK reserva herdada e liberação após saída do filho'
