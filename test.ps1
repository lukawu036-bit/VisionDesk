$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
& .\build.ps1
& .\tests\camera.ps1
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$flags=@('/nologo','/utf8output','/codepage:65001','/unsafe','/optimize+','/platform:x64','/r:System.Windows.Forms.dll','/r:System.Drawing.dll','/r:System.Web.Extensions.dll')
$cases=[ordered]@{
    Photo='PhotoStore'
    Tracking='Settings','Net'
    Signals='DesktopSignals'
    Replay='Replay'
    Face='Face','Net'
    Resource='Sensing','Face','Net','Palm','HandTracker'
    DouyinWindow='DouyinWindow','WheelRouter','DesktopSignals'
    Swipe='SwipeMotion'
    Palm='Palm','Face','Net'
    Wheel='WheelRouter','DesktopSignals'
    Guide='GuideCatalog','GuideLink'
    Assistant='GuideMotion','GuideLink','GuideUpdates'
}
New-Item -Path .\build\models -ItemType Directory -Force | Out-Null
Copy-Item .\vendor\models\* -Destination .\build\models -Force
foreach ($case in $cases.Keys) {
    if ("$case" -eq 'Face' -and !(Test-Path .\tests\FaceSample.jpg)) { Write-Output 'SKIP: optional FaceSample.jpg is absent.'; continue }
    if ("$case" -eq 'Face' -and !(Test-Path (Join-Path ([Environment]::SystemDirectory) 'onnxruntime.dll'))) { Write-Output 'SKIP: system onnxruntime.dll is absent.'; continue }
    $exe="build\$($case)Tests.exe"
    $sources=@($cases[$case] | ForEach-Object { "src\$_.cs" })
    & $csc @flags "/out:$exe" @sources src\Language.cs "tests\$($case)Tests.cs"
    if ($LASTEXITCODE) {throw "$case build failed"}
    & ".\$exe"
    if ($LASTEXITCODE) {throw "$case failed"}
}
& $csc @flags /out:build\GuideWindowTest.exe src\GuideWindow.cs src\Language.cs tests\GuideWindowTest.cs
if($LASTEXITCODE){throw 'Guide window test build failed'}
& .\build\GuideWindowTest.exe "$PSScriptRoot\build\GuidePreview.png"
if($LASTEXITCODE){throw 'Guide window test failed'}
Write-Output 'PASS: test suite completed without accessing the camera or an OBS server.'
