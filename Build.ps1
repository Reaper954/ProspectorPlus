# SPDX-License-Identifier: GPL-3.0-only
param(
    [string]$GameDir = 'C:\Program Files (x86)\Steam\steamapps\common\StellarDrive Demo',
    [switch]$Test
)
$ErrorActionPreference = 'Stop'
$GameDir = (Resolve-Path -LiteralPath $GameDir).Path
$managed = Join-Path $GameDir 'StellarDrive_Data\Managed'
$loader = Join-Path $GameDir 'MelonLoader\net35'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$names = @(
    'mscorlib','System','System.Core','netstandard','Items.Model','GameKit.Dependencies',
    'Ships','Ships.Interface','Research.Interface','Tools','Tools.Interface','UnityEngine.ImageConversionModule',
    'UnityEngine.PhysicsModule','Unity.Localization','UnityEngine.UIElementsModule','Core','Items.Interface',
    'Managers.Interface','Players','Players.Interface','WorldTracking.Interface','FishNet.Runtime','Unity.InputSystem',
    'UnityEngine.IMGUIModule','UnityEngine.TextRenderingModule','Planets','Planets.Interface','UnityEngine.CoreModule'
)
$libs = @($names | ForEach-Object { Join-Path $managed "$_.dll" })
$libs += @("$loader\MelonLoader.dll","$loader\0Harmony.dll","$GameDir\Mods\SDModKit.dll")
foreach ($file in @($compiler) + $libs) {
    if (!(Test-Path -LiteralPath $file -PathType Leaf)) { throw "Missing build dependency $file" }
}
Push-Location $PSScriptRoot
try {
    $build = Join-Path $PSScriptRoot 'build'
    New-Item -ItemType Directory -Force -Path $build | Out-Null
    # Extract the fixed station layout from its original GLB. The bundled station model includes the supplied laser mesh.
    $raw = [IO.File]::ReadAllBytes("$PSScriptRoot\assets\MiningStation.glb")
    $len = [BitConverter]::ToInt32($raw,12)
    $gltf = [Text.Encoding]::UTF8.GetString($raw,20,$len) | ConvertFrom-Json
    $start = 28 + $len
    if (($gltf.accessors.count -ne 4) -or ($gltf.accessors[0].count -ne 19191) -or
        ($gltf.accessors[3].count -ne 22623) -or ($gltf.images[0].mimeType -ne 'image/png')) {
        throw 'Unexpected model layout. Check the bundled station asset.'
    }
    $writer = New-Object IO.BinaryWriter([IO.File]::Create("$build\mesh.bin"))
    try {
        $writer.Write([int]$gltf.accessors[0].count)
        $writer.Write([int]$gltf.accessors[3].count)
        foreach ($index in 0,2,1,3) {
            $v = $gltf.bufferViews[$gltf.accessors[$index].bufferView]
            $writer.Write($raw, [int]($start+$v.byteOffset), [int]$v.byteLength)
        }
    } finally { $writer.Dispose() }
    $v = $gltf.bufferViews[$gltf.images[0].bufferView]
    $png = [IO.File]::Create("$build\console.png")
    try { $png.Write($raw, [int]($start+$v.byteOffset), [int]$v.byteLength) } finally { $png.Dispose() }
    $options = @('/nologo','/noconfig','/nostdlib') + @($libs | ForEach-Object { "/reference:$_" })
    $options += @('/resource:build\mesh.bin,mesh.bin','/resource:build\console.png,console.png')
    $sources = @(Get-ChildItem -LiteralPath src -Filter *.cs -File | Sort-Object Name | ForEach-Object FullName)
    & $compiler @options /target:library /out:build\ProspectorPlus.dll @sources
    if ($LASTEXITCODE) { throw 'Mod compilation failed' }
    if ($Test) {
        $testDir = Join-Path $build 'tests'
        New-Item -ItemType Directory -Force -Path $testDir | Out-Null
        Copy-Item -LiteralPath "$loader\MelonLoader.dll","$managed\Items.Model.dll" -Destination $testDir
        & $compiler @options /target:exe /out:build\tests\Checks.exe @sources tests\Checks.cs
        if ($LASTEXITCODE) { throw 'Test compilation failed' }
        & "$testDir\Checks.exe"
        if ($LASTEXITCODE) { throw 'Checks failed' }
    }
    Get-FileHash -LiteralPath "$build\ProspectorPlus.dll" -Algorithm SHA256
} finally { Pop-Location }
