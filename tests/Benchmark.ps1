# Rebuild the inference-only benchmark. Each frequency runs in a fresh process.
param([ValidateRange(6,300)][int]$Seconds = 9)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$exe = Join-Path $root 'vendor\Benchmark.exe'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$sample = Join-Path $PSScriptRoot 'FaceSample.jpg'
$sources = @(
    (Join-Path $root 'src\Language.cs')
    (Join-Path $root 'src\Face.cs')
    (Join-Path $root 'src\Net.cs')
    (Join-Path $PSScriptRoot 'Benchmark.cs')
)
& $csc /nologo /utf8output /codepage:65001 /platform:x64 /unsafe /optimize+ /target:exe "/out:$exe" /reference:System.Drawing.dll $sources
if ($LASTEXITCODE) { throw 'Benchmark compilation failed.' }
Write-Output 'Offline inference only. 640x360 RGB24, 24 warm-up frames, one static sample. No camera, GUI, or storage work.'
Write-Output 'CPU is process CPU time / elapsed time / logical CPU count. Memory is sampled at the end of each run.'
Write-Output 'To limit timer aliasing, individual deadlines are shifted by 0-15 ms. Small CPU deltas remain approximate.'
foreach ($rate in 2, 4, 7) {
    & $exe $sample $rate $Seconds
    if ($LASTEXITCODE) { throw "Benchmark failed at $rate Hz." }
}
