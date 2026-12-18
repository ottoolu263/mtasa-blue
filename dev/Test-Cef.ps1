$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$env:MTA_TEST_ROOT = "$PWD\Build\CEF Perfis $([guid]::NewGuid())"
$program = "$PWD\Build\CefProbe\CefTest.exe"
$finish = "$env:MTA_TEST_ROOT\finish"
foreach ($round in 1,2) {
    $running = @()
    foreach ($index in 1..4) {
        $start = New-Object Diagnostics.ProcessStartInfo($program, "$index $round")
        $start.WorkingDirectory = Split-Path $program
        $start.UseShellExecute = $false
        $start.CreateNoWindow = $true
        $running += [Diagnostics.Process]::Start($start)
    }
    $limit = [datetime]::Now.AddSeconds(70)
    do {
        Start-Sleep -Milliseconds 400
        $ready = @(Get-ChildItem "$env:MTA_TEST_ROOT\*\painted" -ErrorAction SilentlyContinue)
    } until ($ready.Count -eq 4 -or ($running.HasExited -contains $true) -or [datetime]::Now -gt $limit)
    New-Item -Path $finish -ItemType File -Force | Out-Null
    foreach ($p in $running) { if (!$p.WaitForExit(30000)) { throw "Tempo esgotado $($p.Id)" } }
    Write-Host "Rodada $round, pinturas $($ready.Count), códigos $($running.ExitCode -join ',')"
    if ($ready.Count -ne 4 -or ($running.ExitCode | Where-Object { $_ -ne 0 })) { throw "Falha em $env:MTA_TEST_ROOT" }
    foreach ($f in $ready) { Remove-Item -LiteralPath $f.FullName }
    Remove-Item -LiteralPath $finish
}
