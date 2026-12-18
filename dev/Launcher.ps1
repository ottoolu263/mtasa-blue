param([Parameter(Mandatory)][string]$VS)
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
cmd.exe /d /c "call ""$vs\VC\Auxiliary\Build\vcvars32.bat"" >nul && cl /nologo /std:c++20 /utf-8 /EHsc /MT /LD /FoBuild\Audio.obj /FeBuild\DevAudio.dll dev\Audio.cpp ole32.lib user32.lib /link /IMPLIB:Build\DevAudio.lib"
if ($LASTEXITCODE) { throw 'Falha no módulo de áudio.' }
$fx = "$env:WINDIR\Microsoft.NET\Framework\v4.0.30319"
$wpf = @("/r:$fx\WPF\WindowsBase.dll","/r:$fx\WPF\PresentationCore.dll")
& "$fx\csc.exe" /nologo /platform:x86 /codepage:65001 /r:System.Xaml.dll /define:ICON_BUILD /out:Build\IconBuilder.exe @wpf dev\ProfileIcons.cs
if ($LASTEXITCODE) { throw 'Falha ao compilar o gerador de ícones.' }
& .\Build\IconBuilder.exe Build\Launcher.ico
if ($LASTEXITCODE) { throw 'Falha ao criar o ícone do launcher.' }
Copy-Item Build\DevAudio.dll Build\DevBin\DevAudio.dll -Force
& "$fx\csc.exe" /nologo /target:winexe /platform:x86 /optimize+ /codepage:65001 '/out:Build\DevBin\MTA Dev Launcher.exe' /win32icon:Build\Launcher.ico /win32manifest:dev\Launcher.manifest /resource:dev\Launcher.xaml,Launcher.xaml /r:System.Xaml.dll /r:System.Windows.Forms.dll /r:System.Drawing.dll "/r:$fx\WPF\WindowsBase.dll" "/r:$fx\WPF\PresentationCore.dll" "/r:$fx\WPF\PresentationFramework.dll" dev\Launcher.cs dev\LocalServer.cs dev\ProfileIcons.cs
if ($LASTEXITCODE) { throw 'Falha na interface WPF.' }
