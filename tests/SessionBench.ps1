$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'vendor\SessionBench.exe'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' -File |
    Where-Object { $_.Name -ne 'Camera.cs' } | Select-Object -ExpandProperty FullName)
$sources += Join-Path $PSScriptRoot 'SessionBench.cs'
& $csc /nologo /utf8output /codepage:65001 /unsafe /platform:x64 /target:exe /optimize+ /main:VisionDesk.SessionBench "/out:$exe" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll $sources
if ($LASTEXITCODE) { throw 'Session benchmark build failed.' }
& $exe (Join-Path $PSScriptRoot 'FaceSample.jpg')
if ($LASTEXITCODE) { throw 'Session benchmark run failed.' }
