param([Parameter(Mandatory)][string]$VS)
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$dir = (Resolve-Path Build).Path
cmd.exe /d /c "call ""$vs\VC\Auxiliary\Build\vcvars32.bat"" >nul && cl /nologo /std:c++latest /utf-8 /EHsc /MT /IShared\sdk /IClient\core /FoBuild\WindowIconTest.obj /FeBuild\WindowIconTest.exe dev\WindowIconTest.cpp shell32.lib user32.lib gdi32.lib ole32.lib uuid.lib"
if ($LASTEXITCODE) { throw 'Falha ao compilar o teste de ícones.' }
& .\Build\WindowIconTest.exe
if ($LASTEXITCODE) { throw "Erro ao validar os ícones da janela ($LASTEXITCODE)." }
$test = Join-Path $dir ("Servidor simulado ç " + [guid]::NewGuid())
New-Item -ItemType Directory $test | Out-Null
$csc = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319\csc.exe"
& $csc /nologo /codepage:65001 /platform:x64 /target:winexe /define:SERVER_STUB "/out:$test\MTA Server64.exe" dev\ServerTest.cs
if ($LASTEXITCODE) { throw 'Falha no simulador local.' }
& $csc /nologo /codepage:65001 /platform:x86 "/out:$test\Test.exe" dev\ServerTest.cs dev\LocalServer.cs
if ($LASTEXITCODE) { throw 'Falha ao compilar o teste do servidor.' }
& "$test\Test.exe" $test
if ($LASTEXITCODE) { throw "Teste de inicialização do servidor falhou ($LASTEXITCODE)." }
$info = [Diagnostics.ProcessStartInfo]::new("$dir\DevBin\MTA Dev Launcher.exe", "--test-ui")
$info.WorkingDirectory=$dir
$info.UseShellExecute=$false
$info.CreateNoWindow=$true
$p=[Diagnostics.Process]::Start($info)
if(!$p.WaitForExit(30000)){throw "Tempo limite do painel."}
if ($p.ExitCode) {Get-Content Build/Launcher-error.txt -Tail 9; throw 'Falha nos testes do painel.'}
Write-Host 'Painel WPF, ícones padrão, importação e restauração aprovados.'
