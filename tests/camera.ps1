param([switch]$Enumerate)
$ErrorActionPreference = 'Stop'
$project = Split-Path -Parent $PSScriptRoot
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$bin = Join-Path $project 'vendor\camera-bin'
$build = Join-Path $PSScriptRoot 'camera-out'
New-Item -ItemType Directory -Force -Path $build | Out-Null
$references = foreach ($file in Get-ChildItem -LiteralPath $bin -Filter '*.dll') {
    Copy-Item -LiteralPath $file.FullName -Destination $build
    "/reference:$($file.FullName)"
}
$exe = Join-Path $build 'CameraTests.exe'
& $csc /nologo /utf8output /codepage:65001 /platform:x64 /target:exe "/out:$exe" /reference:System.Drawing.dll $references (Join-Path $project 'src\Language.cs') (Join-Path $project 'src\Camera.cs') (Join-Path $PSScriptRoot 'CameraTests.cs')
if ($LASTEXITCODE) { throw 'Camera test build failed' }
if ($Enumerate) { & $exe --enumerate } else { & $exe }
if ($LASTEXITCODE) { throw 'Camera tests failed' }
