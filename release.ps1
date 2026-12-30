#Requires -Version 7.0
# Build once. Test both languages. Package only known distribution files.
$ErrorActionPreference = 'Stop'
Set-Location -LiteralPath $PSScriptRoot
& .\test.ps1
$version = [Reflection.AssemblyName]::GetAssemblyName("$PSScriptRoot\build\VisionDesk.exe").Version
$manifest = [xml](Get-Content .\src\VisionDesk.manifest -Raw)
if ($manifest.assembly.assemblyIdentity.version -ne $version.ToString()) { throw 'Manifest version mismatch' }
$editions = [ordered]@{'zh-CN'='dist\VisionDesk'; 'en-US'='dist\VisionDesk-en-US'}
$files = @(
    'VisionDesk.exe','language.txt','README.md','guides-api.md',
    'AForge.dll','AForge.Video.dll','AForge.Video.DirectShow.dll',
    'AForge-NOTICE.txt','AForge-GPL-3.0.txt','AForge-LGPL-3.0.txt',
    'models/LICENSE.txt','models/NOTICE.txt','models/face_detection_short_range.onnx',
    'models/face_mesh_Nx3x192x192.onnx','models/palm_detection_mediapipe_2023feb.onnx',
    'models/handpose_estimation_mediapipe_2023feb.onnx'
)
$files += @(Get-ChildItem .\guides -File -Filter '*.json' | Sort-Object Name | ForEach-Object { 'guides/' + $_.Name })
$stage = New-Item -ItemType Directory -Path .\build\packages -Force
$checksums = foreach ($language in $editions.Keys) {
    $dir = Join-Path $PSScriptRoot $editions[$language]
    if ((Get-Content "$dir\language.txt" -Raw).Trim() -cne $language) { throw 'Missing language setting' }
    if (!(Get-Content "$dir\README.md" -Raw).Contains("VisionDesk $($version.ToString(3))")) { throw 'Manual version mismatch' }
    if ((Get-FileHash "$dir\VisionDesk.exe").Hash -ne (Get-FileHash .\build\VisionDesk.exe).Hash) { throw 'Different application binaries' }
    $name = "VisionDesk-win-x64-$language.zip"
    $zip = Join-Path $stage.FullName $name
    $stream = [IO.File]::Create($zip)
    try {
        $archive = [IO.Compression.ZipArchive]::new($stream,'Create')
        try {
            foreach ($file in $files) {
                $path = Join-Path $dir $file
                if ((Get-Item -LiteralPath $path).Attributes -band [IO.FileAttributes]::ReparsePoint) { throw "Linked file $file" }
                [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($archive,$path,"VisionDesk/$file",'Optimal')
            }
        } finally { $archive.Dispose() }
    } finally { $stream.Dispose() }
    $check = [IO.Compression.ZipFile]::OpenRead($zip)
    try {
        if ($check.Entries.Count -ne $files.Count) { throw 'Unexpected file count' }
        foreach ($file in $files) {
            $reader = $check.GetEntry("VisionDesk/$file").Open()
            try {
                $hash = (Get-FileHash -InputStream $reader -Algorithm SHA256).Hash
                if ($hash -ne (Get-FileHash -LiteralPath (Join-Path $dir $file)).Hash) { throw "Archive mismatch for $file" }
            } finally { $reader.Dispose() }
        }
    } finally { $check.Dispose() }
    (Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant() + '  ' + $name
}
# Only replace the downloads after both ZIP files have passed validation.
$out = New-Item -ItemType Directory -Path .\downloads -Force
foreach ($language in $editions.Keys) {
    Copy-Item -LiteralPath (Join-Path $stage.FullName "VisionDesk-win-x64-$language.zip") -Destination $out.FullName -Force
}
Set-Content -LiteralPath (Join-Path $out.FullName 'SHA256SUMS.txt') -Value $checksums -Encoding ascii
& .\tests\ReleaseParity.ps1 -Record
Write-Output "Verified VisionDesk $($version.ToString(3)) in both languages ($($files.Count) files each)."
$checksums
