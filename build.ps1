#Requires -Version 7.0
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$build=New-Item -ItemType Directory -Path .\build -Force
$libs=Get-ChildItem .\vendor\camera-bin\*.dll
$flags=@('/nologo','/utf8output','/codepage:65001','/unsafe','/platform:x64','/optimize+','/langversion:5','/r:System.Drawing.dll','/r:System.Windows.Forms.dll','/r:System.Web.Extensions.dll') + @($libs | ForEach-Object { '/r:'+$_.FullName })
& .\tests\safety.ps1
& .\tests\GuideParity.ps1 -WarningAction Stop
& $csc @flags /out:build\Layout.exe /main:VisionDesk.Layout src\*.cs tests\Layout.cs tests\AssistIntegration.cs
if($LASTEXITCODE){throw 'UI build failed'}

$editions=@(
    @{ Language='zh-CN'; Preview='build'; Guides='guides'; Destination='dist\VisionDesk'; API='guides-api.md'; Manual='README.zh-CN.md' }
    @{ Language='en-US'; Preview='build\en-US'; Guides='guides-en'; Destination='dist\VisionDesk-en-US'; API='guides-api.en.md'; Manual='README.en.md' }
)
function Copy-VisionDeskResources($edition, $folder) {
    $guidePath=New-Item -ItemType Directory -Path (Join-Path $folder 'guides') -Force
    Copy-Item (Join-Path $edition.Guides '*.json') -Destination $guidePath.FullName -Force
    Copy-Item .\vendor\camera-bin\*.dll -Destination $folder -Force
    Set-Content -LiteralPath (Join-Path $folder 'language.txt') -Value $edition.Language -Encoding ascii
}
foreach ($edition in $editions) {
    $preview=New-Item -ItemType Directory -Path $edition.Preview -Force
    Copy-VisionDeskResources $edition $preview.FullName
    if ($edition.Preview -ne 'build') {Copy-Item .\build\Layout.exe -Destination $preview.FullName -Force}
    & (Join-Path $preview.FullName 'Layout.exe') $preview.FullName $edition.Language
    if ($LASTEXITCODE) {throw "UI verification failed for $($edition.Language)"}
}
& $csc @flags /target:winexe /win32icon:build\VisionDesk.ico /win32manifest:src\VisionDesk.manifest /out:build\VisionDesk.exe src\*.cs
if($LASTEXITCODE){throw 'Release build failed'}
foreach ($edition in $editions) {
    $dest=New-Item -ItemType Directory -Path $edition.Destination -Force
    Copy-VisionDeskResources $edition $dest.FullName
    Copy-Item .\build\VisionDesk.exe,.\vendor\camera-bin\*.txt -Destination $dest.FullName -Force
    $models=New-Item -ItemType Directory -Path (Join-Path $dest.FullName 'models') -Force
    Copy-Item .\vendor\models\*.onnx,.\vendor\models\*.txt -Destination $models.FullName -Force
    Copy-Item $edition.API -Destination (Join-Path $dest.FullName 'guides-api.md') -Force
    $manual=[IO.File]::ReadAllText((Resolve-Path $edition.Manual))
    [IO.File]::WriteAllText((Join-Path $dest.FullName 'README.md'),$manual.Replace('(guides-api.en.md)','(guides-api.md)'))
    Write-Output "Built $($edition.Language) $($dest.FullName)\VisionDesk.exe"
}
