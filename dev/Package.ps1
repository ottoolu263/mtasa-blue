$ErrorActionPreference = 'Stop'
Set-Location "$PSScriptRoot\.."
$dest = Join-Path (Split-Path -Parent $PWD.Path) ("MTA-Dev\Release-"+(Get-Date -Format yyyyMMdd-HHmmss))
if (Test-Path $dest) { throw "Destino já existe em $dest" }

# Lista fechada para não levar dados de sessão, caches, dumps ou downloads de jogadores.
$files = @('MTA-Dev.ready','Multi Theft Auto.exe','MTA Dev Launcher.exe','DevAudio.dll',
    'MTA\loader.dll','MTA\mtasa.dll','MTA\netc.dll','MTA\core.dll','MTA\cgui.dll','MTA\game_sa.dll',
    'MTA\multiplayer_sa.dll','MTA\xmll.dll','MTA\cefweb.dll','MTA\pthread.dll',
    'MTA\icudtl.dat','MTA\resources.pak','MTA\chrome_100_percent.pak','MTA\chrome_200_percent.pak',
    'MTA\cef\CEFLauncher.exe','MTA\cef\CEFLauncher_DLL.dll',
    'mods\deathmatch\client.dll','mods\deathmatch\lua5.1c.dll','mods\deathmatch\pcre2.dll')
$files += Get-ChildItem 'Shared\data\MTA San Andreas\MTA' -File | Where-Object {
    $_.Extension -in '.dll','.dat' -and $_.Name -notlike '*.maetro.dll'
} | ForEach-Object { "MTA\$($_.Name)" }
$files += Get-ChildItem vendor\cef3\cef\Release -File | Where-Object {
    $_.Extension -in '.dll','.exe','.bin','.json' -and $_.Name -ne 'd3dcompiler_47.dll'
} | ForEach-Object { "MTA\$($_.Name)" }
$required = $files + @('MTA\libcef.dll','MTA\libGLESv2.dll','MTA\libEGL.dll','MTA\cef\locales\en-US.pak',
    'MTA\data\gta_sa_diff.dat','MTA\cgui\images\background_logo.png','MTA\cgui\images\radarset\up.png','MTA\cgui\images\busy_spinner.png')
function Test-ClientBuild($path) {
    foreach ($name in $required) {
        $file = Join-Path $path $name
        if (!(Test-Path -LiteralPath $file) -or !(Get-Item -LiteralPath $file).Length) { throw "Componente ausente em $file" }
        if ($name -match '\.(dll|exe)$') {
            $reader=[IO.BinaryReader]::new([IO.File]::OpenRead($file))
            try {
                if ($reader.ReadUInt16() -ne 0x5A4D) { throw "Assinatura MZ ausente em $name" }
                $reader.BaseStream.Position=60
                $reader.BaseStream.Position=$reader.ReadInt32()
                if ($reader.ReadUInt32() -ne 0x4550 -or $reader.ReadUInt16() -ne 332) { throw "Esperado PE x86 em $name" }
            } finally { $reader.Dispose() }
        }
    }
}
Test-ClientBuild "$PWD\Build\DevBin"
New-Item $dest -Type Directory | Out-Null
foreach ($name in $files) {
    $target = Join-Path $dest $name
    New-Item (Split-Path $target) -Type Directory -Force | Out-Null
    Copy-Item -LiteralPath "Build\DevBin\$name" -Destination $target
    if ($name -match '\.(dll|exe)$') {
        $pdb = [IO.Path]::ChangeExtension($name,'pdb')
        $symbol = "Build\DevBin\$pdb"
        # Some dependencies are emitted once and copied to the client without their PDB.
        if ($name -in 'MTA\xmll.dll','MTA\pthread.dll') {
            $symbol = Join-Path 'Build\DevBin\server' (Split-Path $pdb -Leaf)
        } elseif ($name -eq 'mods\deathmatch\pcre2.dll') {
            $symbol = Join-Path 'Build\DevBin\server' $pdb
        }
        if (Test-Path -LiteralPath $symbol) {
            New-Item (Split-Path "$dest\Symbols\$pdb") -Type Directory -Force | Out-Null
            Copy-Item -LiteralPath $symbol -Destination "$dest\Symbols\$pdb"
        }
    }
}
foreach ($dir in 'MTA\cgui','MTA\data','MTA\locale','skins') {
    Copy-Item -Recurse -LiteralPath "Shared\data\MTA San Andreas\$dir" -Destination "$dest\$dir"
}
Copy-Item -Recurse -LiteralPath 'vendor\cef3\cef\Resources\locales' -Destination "$dest\MTA\cef\locales"
New-Item "$dest\MTA\config" -Type Directory | Out-Null
Copy-Item 'Shared\data\MTA San Andreas\MTA\config\chatboxpresets.xml' "$dest\MTA\config"
Copy-Item LICENSE,README_DEV.md,BUILD_DEV.md,TEST_REPORT.md,CHANGELOG_DEV.md -Destination $dest
Copy-Item vendor\cef3\cef\LICENSE.txt "$dest\CEF-LICENSE.txt"
Copy-Item vendor\cef3\cef\CREDITS.html "$dest\CEF-CREDITS.html"
Test-ClientBuild $dest
foreach ($name in $files) {
    if ((Get-FileHash -LiteralPath "Build\DevBin\$name").Hash -ne (Get-FileHash -LiteralPath "$dest\$name").Hash) {
        throw "Divergência após a cópia de $name"
    }
}
Set-Content Build/package-path.txt $dest
Write-Host "Distribuição local verificada em $dest"
