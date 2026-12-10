$ErrorActionPreference = 'Stop'
$framework = Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319'
$metadata = Join-Path $env:windir 'System32/WinMetadata'
$target = Join-Path $PSScriptRoot '../../Assets/StreamingAssets/Playbulb'
[void][IO.Directory]::CreateDirectory($target)
$refs = @('System.Runtime.dll','System.Collections.dll','System.Runtime.InteropServices.WindowsRuntime.dll') |
    ForEach-Object { '/reference:' + (Join-Path $framework $_) }
$refs += @('Windows.Foundation','Windows.Devices','Windows.Storage') |
    ForEach-Object { '/reference:' + (Join-Path $metadata ($_ + '.winmd')) }
$curve = Join-Path $PSScriptRoot '../../Assets/Scripts/V5/Lighting/LampFadeCurve.cs'
& (Join-Path $framework 'csc.exe') /nologo /optimize+ /platform:anycpu /target:exe ("/out:" + (Join-Path $target 'Playbulb.exe')) @refs $curve (Join-Path $PSScriptRoot 'Sphere.cs') (Join-Path $PSScriptRoot 'Program.cs')
if ($LASTEXITCODE -ne 0) { throw 'PLAYBULB build failed.' }
