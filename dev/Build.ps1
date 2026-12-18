param([switch]$Prepare,[switch]$Incremental,[switch]$UseVS2022,[switch]$Package,[switch]$Test,[switch]$LoaderOnly)
$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
if ($LoaderOnly -and $Package) { throw 'Gere a distribuição somente após uma build completa.' }
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
$range = if ($UseVS2022) { '[17.0,18.0)' } else { '[18.0,19.0)' }
$vs = & $vswhere -latest -products '*' -version $range -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
if (!$vs) { throw "Instale Visual Studio $range com C++ x86/x64 e MFC ou selecione -UseVS2022." }
if (!(Test-Path "$env:DXSDK_DIR\Include\d3dx9.h")) { throw 'DirectX SDK ausente. Verifique DXSDK_DIR.' }
New-Item Build -ItemType Directory -Force | Out-Null
function Invoke-Premake([string]$Action) {
    & .\utils\premake5.exe $Action
    if ($LASTEXITCODE) { throw "Falha em $Action ($LASTEXITCODE)" }
}
if ($Prepare) {
    foreach ($action in 'install_cef','install_unifont','install_discord','install_data') { Invoke-Premake $action }
}
if (!(Test-Path vendor\cef3\cef\include\cef_app.h)) { throw 'Rode com -Prepare primeiro.' }
if (!$Incremental -or !(Test-Path Build/MTASA.sln) -or !(Select-String -Path Build/Loader.vcxproj -SimpleMatch -Pattern 'DevBin' -Quiet)) {
    $previous = $env:MTA_DEV_MULTICLIENT
    try {
        $env:MTA_DEV_MULTICLIENT = '1'
        Invoke-Premake vs2026
    } finally { $env:MTA_DEV_MULTICLIENT = $previous }
}
foreach ($name in 'Client Launcher','Client Core','Loader','Loader Proxy','Client Webbrowser','Client Deathmatch','GUI') {
    if (!(Select-String -Path "Build/$name.vcxproj" -SimpleMatch -Pattern 'MTA_DEV_MULTICLIENT' -Quiet)) { throw "Regere a solução de desenvolvimento. $name sem macro." }
}
$options = @()
if ($UseVS2022) {
    # Only the .rc scripts use afxres. Use the Windows SDK resource definitions.
    Set-Content Build/afxres.h '#include <winres.h>' -Encoding Ascii
    Set-Content Build/dev.props '<Project><ItemDefinitionGroup><ClCompile><LanguageStandard>stdcpplatest</LanguageStandard><AdditionalOptions>%(AdditionalOptions) /MP3</AdditionalOptions></ClCompile><ResourceCompile><AdditionalIncludeDirectories>$(MSBuildThisFileDirectory);%(AdditionalIncludeDirectories)</AdditionalIncludeDirectories></ResourceCompile></ItemDefinitionGroup></Project>' -Encoding Ascii
    $options += '/p:PlatformToolset=v143', "/p:ForceImportBeforeCppTargets=$PWD\Build\dev.props"
}
$targets = '/t:Client\Client Launcher;Client\Loader;Client\Loader Proxy;Client\Client Core;Client\Client Webbrowser;Client\CEFLauncher;Client\CEFLauncher DLL;Client\GUI;Client\Game SA;Client\Multiplayer SA;Client\Client Deathmatch;Shared\XML'
# Mantém os diretórios de saída definidos pelo Premake, inclusive os das bibliotecas estáticas.
if ($LoaderOnly) { $targets = '/t:Client\Loader' }
& "$vs\MSBuild\Current\Bin\amd64\MSBuild.exe" Build/MTASA.sln /p:Configuration=Release /p:Platform=Win32 /m:2 /v:m $targets @options
if ($LASTEXITCODE) { throw "Erro na compilação Release Win32 ($LASTEXITCODE)" }
if (!(Test-Path Build/DevBin/MTA/loader.dll)) { throw 'A compilação não produziu loader.dll.' }
if ($Test) {
    cmd.exe /d /c "call ""$vs\VC\Auxiliary\Build\vcvars32.bat"" >nul && cl /nologo /std:c++latest /utf-8 /EHsc /MT /O2 /DMTA_DEV_MULTICLIENT /DMTA_RELEASE /DWIN32 /D_WIN32_WINNT=0x601 /Zc:__cplusplus /Ivendor /IClient\sdk /IShared\sdk /IClient\loader /FoBuild\LoaderTest.obj /FeBuild\LoaderTest.exe dev\LoaderTest.cpp /link /OPT:REF"
    if ($LASTEXITCODE) { throw 'Falha ao compilar o teste do loader.' }
    & .\Build\LoaderTest.exe
    if ($LASTEXITCODE) { throw "Falha ao validar cópias simultâneas ($LASTEXITCODE)." }
}
if ($LoaderOnly) { return }
if (!(Test-Path Bin/MTA/netc.dll)) { throw 'netc.dll ausente. Execute -Prepare.' }
Copy-Item 'Shared\data\MTA San Andreas\MTA','Shared\data\MTA San Andreas\skins' -Destination Build\DevBin -Recurse -Force
Copy-Item Bin\MTA\netc.dll Build\DevBin\MTA\netc.dll -Force
& "$PSScriptRoot\Launcher.ps1" -VS $vs
if ($Test) {
    cmd.exe /d /c "call ""$vs\VC\Auxiliary\Build\vcvars32.bat"" >nul && cl /nologo /utf-8 /std:c++latest /EHsc /IShared\sdk /IClient\launch /FoBuild\probe.obj /FeBuild\probe.exe dev\Probe.cpp shell32.lib"
    if ($LASTEXITCODE) { throw 'Falha ao compilar o teste nativo.' }
    & "$PSScriptRoot\Test.ps1"
    New-Item -ItemType Directory -Force Build/CefProbe | Out-Null
    Copy-Item vendor/cef3/cef/Release/* Build/CefProbe -Recurse -Force -Exclude *.lib
    Copy-Item vendor/cef3/cef/Resources/* Build/CefProbe -Recurse -Force
    Copy-Item dev/test.html Build/CefProbe
    cmd.exe /d /c "call ""$vs\VC\Auxiliary\Build\vcvars32.bat"" >nul && cl /nologo /std:c++latest /utf-8 /EHsc /MT /IShared\sdk /Ivendor\cef3\cef /FoBuild\CefTest.obj /FeBuild\CefProbe\CefTest.exe dev\CefTest.cpp Build\DevBin\lib\CEF.lib vendor\cef3\cef\Release\libcef.lib shell32.lib user32.lib advapi32.lib ole32.lib shlwapi.lib"
    if ($LASTEXITCODE) { throw 'Falha ao compilar o teste CEF.' }
    & "$PSScriptRoot\Test-Cef.ps1"
    & "$PSScriptRoot\Test-Launcher.ps1" -VS $vs
}
Set-Content Build/DevBin/MTA-Dev.ready 'Win32 Release MTA_DEV_MULTICLIENT' -Encoding Ascii
if ($Package) { & "$PSScriptRoot\Package.ps1" }
