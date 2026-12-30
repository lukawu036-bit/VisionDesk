#Requires -Version 7.0
# Run offline with pwsh -NoProfile -File tests/GuideParity.ps1
[CmdletBinding()]
param([string] $Root = (Split-Path -Parent $PSScriptRoot))

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$utf8 = [System.Text.UTF8Encoding]::new($false, $true)
$wiki = @{
    '%E8%8D%89%E8%8E%93' = 'Strawberry'
    '%E6%98%A5%E5%AD%A3' = 'Spring'
    '%E7%9F%BF%E4%BA%95' = 'The_Mines'
    '%E9%92%93%E9%B1%BC' = 'Fishing'
}

function Assert-GuideField([object] $Value, [int] $Limit, [string] $Location, [bool] $English) {
    if ($Value -isnot [string] -or [string]::IsNullOrWhiteSpace($Value) -or
        $Value.Length -gt $Limit -or $Value -cne $Value.Trim() -or
        $Value -match '[\x00-\x09\x0B-\x1F\x7F]') {
        throw "$Location must have 1 to $Limit characters, with no padding or control codes."
    }
    if ($English -and $Value -match '[^\x20-\x7E\n\u00A0-\u00FF\u2010-\u2027]') {
        throw "$Location contains non-English text or unsupported punctuation."
    }
}

function Read-GuideFile([System.IO.FileInfo] $File, [bool] $English) {
    $where = "$($File.Directory.Name)/$($File.Name)"
    if ($File.Length -le 0 -or $File.Length -gt 65536 -or
        ($File.Attributes -band [System.IO.FileAttributes]::ReparsePoint)) {
        throw "$where must be an ordinary JSON file up to 64 KiB."
    }
    $raw = $utf8.GetString([System.IO.File]::ReadAllBytes($File.FullName)).TrimStart([char]0xFEFF)
    $guide = ConvertFrom-Json -InputObject $raw -Depth 8 -AsHashtable -NoEnumerate
    if ($guide -isnot [System.Collections.IDictionary] -or $guide.Count -ne 4 -or
        $guide.Id -isnot [string] -or $guide.Id -cnotmatch '^[a-z0-9][a-z0-9_-]{0,63}$' -or
        $guide.Id -cne $File.BaseName) { throw "$where has an invalid ID or root object." }
    Assert-GuideField $guide.Name 48 "$where Name" $English
    if ($guide.Name.Contains([char]10)) { throw "$where Name must fit on one line." }
    if ($guide.Processes -isnot [array] -or $guide.Processes.Count -gt 32) {
        throw "$where Processes must be an array of at most 32 names."
    }
    foreach ($name in $guide.Processes) {
        Assert-GuideField $name 132 "$where Processes" $English
        $stem = $name -replace '\.exe$', ''
        if (!$stem -or $stem.Length -gt 128 -or $stem -match '[\\/:*?"<>|\n]|[. ]$') {
            throw "$where has an invalid process name."
        }
    }
    if ($guide.Pages -isnot [array] -or $guide.Pages.Count -notin (3..5)) {
        throw "$where must contain 3 to 5 starter pages."
    }
    $titles = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
    for ($i = 0; $i -lt $guide.Pages.Count; $i++) {
        $p = $guide.Pages[$i]
        $page = "$where page $($i + 1)"
        if ($p -isnot [System.Collections.IDictionary] -or $p.Count -ne 3 -or $p.Url -isnot [string]) {
            throw "$page must contain Title, Text and Url."
        }
        Assert-GuideField $p.Title 32 "$page Title" $English
        if ($p.Title.Contains([char]10) -or !$titles.Add($p.Title)) {
            throw "$page must have a distinct, single-line title."
        }
        Assert-GuideField $p.Text 160 "$page Text" $English
        $lines = $p.Text.Split([char]10)
        if ($lines.Count -notin (3..6)) { throw "$page must contain 3 to 6 lines." }
        foreach ($line in $lines) {
            if (!$line -or $line -cne $line.Trim()) { throw "$page has a blank or padded line." }
            if ($English -and ($line.Length -lt 30 -or $line.Length -gt 44)) {
                Write-Warning "$page has a line outside the recommended 30 to 44 characters."
            }
        }
        if ($p.Url) {
            Assert-GuideField $p.Url 2048 "$page Url" $English
            $uri = $null
            if (![Uri]::TryCreate($p.Url, [UriKind]::Absolute, [ref]$uri) -or
                $uri.Scheme -ne 'https' -or !$uri.IsDefaultPort -or !$uri.IsWellFormedOriginalString() -or
                $uri.IsLoopback -or $uri.UserInfo -or !$uri.Host.Contains('.') -or
                $uri.HostNameType -ne [UriHostNameType]::Dns) { throw "$page has an invalid reference." }
        }
    }
    return $guide
}

$zhFiles = @(Get-ChildItem -LiteralPath (Join-Path $Root 'guides') -File -Filter '*.json')
$enFiles = @(Get-ChildItem -LiteralPath (Join-Path $Root 'guides-en') -File -Filter '*.json')
if ($zhFiles.Count -lt 14 -or $zhFiles.Count -gt 128 -or $zhFiles.Count -ne $enFiles.Count) {
    throw 'Both catalogs must include the starter collection and have matching file counts.'
}
$pageCount = 0
$processes = [System.Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
foreach ($file in $zhFiles) {
    $match = @($enFiles | Where-Object { $_.Name -ceq $file.Name })
    if ($match.Count -ne 1) { throw "Missing English file for $($file.Name)." }
    $zh = Read-GuideFile $file $false
    $en = Read-GuideFile $match[0] $true
    if ($zh.Id -cne $en.Id -or $zh.Processes.Count -ne $en.Processes.Count -or
        $zh.Pages.Count -ne $en.Pages.Count) { throw "$($file.Name) metadata differs." }
    for ($i = 0; $i -lt $zh.Processes.Count; $i++) {
        if ($zh.Processes[$i] -cne $en.Processes[$i] -or
            !$processes.Add(($en.Processes[$i] -replace '\.exe$', ''))) {
            throw "$($file.Name) has a different or duplicate process alias."
        }
    }
    for ($i = 0; $i -lt $zh.Pages.Count; $i++) {
        $reference = $zh.Pages[$i].Url
        if ($reference -cmatch '^https://zh\.stardewvalleywiki\.com/([^/?#]+)$') {
            $target = $wiki[$Matches[1]]
            if (!$target) { throw "Missing English Stardew Valley Wiki mapping for $reference." }
            $reference = 'https://stardewvalleywiki.com/' + $target
        }
        if ($en.Pages[$i].Url -cne $reference) {
            throw "$($file.Name) page $($i + 1) has a different reference or page order."
        }
        $pageCount++
    }
}
Write-Output "PASS: $($zhFiles.Count) bilingual guides, $pageCount paired pages and $($processes.Count) process aliases."
