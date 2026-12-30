#Requires -Version 7.0
# Run before rebuilding in CI, or after building with -Record in release.ps1.
param([switch]$Record)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
Push-Location -LiteralPath $root
try {
    $checksums = Get-Content .\downloads\SHA256SUMS.txt
    $manifest = [xml](Get-Content .\src\VisionDesk.manifest -Raw)
    $version = [version]$manifest.assembly.assemblyIdentity.version
    $binary = $null
    foreach ($locale in 'zh-CN','en-US') {
        $name = "VisionDesk-win-x64-$locale.zip"
        $path = Join-Path $root "downloads\$name"
        $digest = (Get-FileHash $path).Hash.ToLowerInvariant()
        if ($checksums.Count -ne 2 -or $checksums -cnotcontains "$digest  $name") { throw "Checksum mismatch for $name" }
        $zip = [IO.Compression.ZipFile]::OpenRead($path)
        try {
            $stream = $zip.GetEntry('VisionDesk/VisionDesk.exe').Open()
            try { $exe = (Get-FileHash -InputStream $stream).Hash } finally { $stream.Dispose() }
            if ($binary -and $exe -cne $binary) { throw 'The two downloads contain different executables.' }
            $binary = $exe
            $reader = [IO.StreamReader]::new($zip.GetEntry('VisionDesk/language.txt').Open())
            try { $lang = $reader.ReadToEnd().Trim() } finally { $reader.Dispose() }
            if ($lang -cne $locale) { throw "Wrong language in $name" }
            $reader = [IO.StreamReader]::new($zip.GetEntry('VisionDesk/README.md').Open())
            try { $manual = $reader.ReadToEnd() } finally { $reader.Dispose() }
            if (!$manual.Contains("VisionDesk $($version.ToString(3))")) { throw "Wrong manual version in $name" }
        } finally { $zip.Dispose() }
    }

    # Bind both ZIP checksums to their build inputs. Normalize Git line endings.
    $inputs = @('src/*.cs','src/VisionDesk.manifest','guides/*.json','guides-en/*.json',
        'vendor/models/*.onnx','vendor/models/*.txt','vendor/camera-bin/*.dll','vendor/camera-bin/*.txt',
        'README.zh-CN.md','README.en.md','guides-api.md','guides-api.en.md',
        'build.ps1','release.ps1','downloads/SHA256SUMS.txt')
    [string[]]$paths = foreach ($file in Get-ChildItem -Path $inputs -File) {
        [IO.Path]::GetRelativePath($root,$file.FullName).Replace('\','/')
    }
    [array]::Sort($paths,[StringComparer]::Ordinal)
    $sha = [Security.Cryptography.SHA256]::Create()
    try {
        $lines = foreach ($relative in $paths) {
            $full = Join-Path $root $relative
            if ($relative -match '\.(onnx|dll)$') {
                $fileHash = (Get-FileHash -LiteralPath $full).Hash
            } else {
                $text = [IO.File]::ReadAllText($full).Replace("`r`n","`n")
                $fileHash = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($text))).Replace('-','')
            }
            "$fileHash  $relative"
        }
        $sum = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes(($lines -join "`n")))).Replace('-','').ToLowerInvariant()
    } finally { $sha.Dispose() }
    $receipt = Join-Path $root 'downloads/BUILD.sha256'
    if ($Record) { Set-Content -LiteralPath $receipt -Value $sum -Encoding ascii }
    if (!(Test-Path -LiteralPath $receipt) -or (Get-Content -LiteralPath $receipt -Raw).Trim() -cne $sum) {
        throw 'The downloads do not match the current build inputs. Run pwsh -File ./release.ps1 and commit both packages with their checksums.'
    }
    Write-Output "PASS: VisionDesk $($version.ToString(3)) has paired downloads for this source revision."
} finally { Pop-Location }
