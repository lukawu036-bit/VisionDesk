# Independent processes, no real camera or application input.
param([ValidateRange(6,120)][int]$Seconds = 10)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'vendor\AssistBench.exe'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sources = @(Get-ChildItem -LiteralPath (Join-Path $root 'src') -Filter '*.cs' -File |
    Where-Object { $_.Name -ne 'Camera.cs' } | Select-Object -ExpandProperty FullName)
$sources += Join-Path $PSScriptRoot 'AssistBench.cs'
& $csc /nologo /utf8output /codepage:65001 /unsafe /platform:x64 /target:exe /optimize+ /main:VisionDesk.AssistBench "/out:$exe" /reference:System.Drawing.dll /reference:System.Windows.Forms.dll /reference:System.Web.Extensions.dll $sources
if ($LASTEXITCODE) { throw 'Assistant benchmark build failed.' }
Write-Output 'Offline 640x360 static RGB24 frame. 15 Hz feed, 4 Hz dense inference, 2 s warmup per fresh process.'
Write-Output "CPU is process CPU time divided by wall time and $([Environment]::ProcessorCount) logical processors. Memory is sampled at end."
Write-Output 'No real camera, native hook, foreground resolver, user settings or hardware input. Guide changes render off screen.'
foreach ($stage in 'posture','scroll','reading','gesture') {
    & $exe (Join-Path $PSScriptRoot 'FaceSample.jpg') (Join-Path $root 'guides') $stage $Seconds
    if ($LASTEXITCODE) { throw "Assistant benchmark failed for $stage." }
}
