# SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
# SPDX-License-Identifier: MIT OR Apache-2.0

# update-docfx-licenses.ps1
# Writes docfx/docfx-template-licenses.txt, the licenses of the JavaScript libraries that the docfx
# template puts into the site. docfx does not ship them. To update docfx, change its version in the
# workflows, build the site with the new version, run this script and commit the result. Needs PowerShell 7.
# Usage: .\scripts\update-docfx-licenses.ps1 [-SiteDir docfx/_site]

[CmdletBinding()]
param(
    [string]$SiteDir = (Join-Path (Split-Path -Parent $PSScriptRoot) "docfx/_site")
)

$ErrorActionPreference = "Stop"

$outputPath = Join-Path (Split-Path -Parent $PSScriptRoot) "docfx/docfx-template-licenses.txt"
$version = ((docfx --version) -split '\+')[0]
$source = "https://raw.githubusercontent.com/dotnet/docfx/v$version"

# The source maps name the packages that are really in the site, the lock file of docfx their versions.
$packages = [System.Collections.Generic.SortedSet[string]]::new([StringComparer]::Ordinal)
foreach ($map in Get-ChildItem (Join-Path $SiteDir "public") -Filter *.map) {
    foreach ($file in (Get-Content -Raw $map.FullName | ConvertFrom-Json -AsHashtable).sources) {
        if ($file -match '(node_modules/.*node_modules/|node_modules/)(@[^/]+/)?[^/]+') { [void]$packages.Add($Matches[0]) }
    }
}
if ($packages.Count -eq 0) { throw "No source maps with packages in $SiteDir/public" }

$lock = (Invoke-WebRequest "$source/templates/package-lock.json").Content | ConvertFrom-Json -AsHashtable

# vscode-uri is a bundle already, so the source maps have only the name of the package inside it.
if ($packages.Remove("node_modules/path-browserify")) {
    [void]$packages.Add("node_modules/vscode-uri")
    $lock.packages["node_modules/path-browserify"] = @{
        version = "1.0.1"
        resolved = "https://registry.npmjs.org/path-browserify/-/path-browserify-1.0.1.tgz"
        integrity = "sha512-b7uo2UCUOYZcnF/3ID0lulOJi/bafxa1xPe7ZPsammBSpjSWQkjNxlt635YGS2MiR9GjvuXCtz2emr3jbsz98g=="
    }
    [void]$packages.Add("node_modules/path-browserify")
}

$work = Join-Path ([System.IO.Path]::GetTempPath()) "docfx-licenses-$([guid]::NewGuid().ToString('N'))"
$texts = [ordered]@{}

function Add-License([string]$Title, [string]$Text) {
    $text = (($Text -replace "`r", "") -split "`n" | ForEach-Object { $_.TrimEnd() }) -join "`n"
    $text = $text.Trim("`n")
    if (-not $texts.Contains($text)) { $texts[$text] = [System.Collections.Generic.List[string]]::new() }
    if (-not $texts[$text].Contains($Title)) { $texts[$text].Add($Title) }
}

try {
    Add-License "docfx $version, https://github.com/dotnet/docfx" (Invoke-WebRequest "$source/LICENSE").Content

    foreach ($path in $packages) {
        $entry = $lock.packages[$path]
        $name = $path -replace '^.*node_modules/', ''
        if ($null -eq $entry) { throw "$path is not in the lock file of docfx $version" }

        $folder = New-Item -ItemType Directory -Force (Join-Path $work ([guid]::NewGuid().ToString('N')))
        $archive = Join-Path $folder "package.tgz"
        Invoke-WebRequest $entry.resolved -OutFile $archive
        $hash = [Convert]::ToBase64String([System.Security.Cryptography.SHA512]::HashData([System.IO.File]::ReadAllBytes($archive)))
        if ($entry.integrity -ne "sha512-$hash") { throw "Wrong hash for $($entry.resolved)" }
        $gzip = [System.IO.Compression.GZipStream]::new([System.IO.File]::OpenRead($archive), [System.IO.Compression.CompressionMode]::Decompress)
        try { [System.Formats.Tar.TarFile]::ExtractToDirectory($gzip, $folder, $true) } finally { $gzip.Dispose() }

        $root = Get-ChildItem $folder -Directory | Select-Object -First 1
        $files = @(Get-ChildItem $root -File | Where-Object Name -Match '^(licen[sc]e|copying|notice)' | Sort-Object Name)
        if ($files.Count -eq 0) { throw "No license file in $name $($entry.version)" }
        foreach ($file in $files) {
            Add-License "$name $($entry.version), https://www.npmjs.com/package/$name/v/$($entry.version)" (Get-Content -Raw $file.FullName)
        }
    }
}
finally {
    if (Test-Path $work) { Remove-Item -Recurse -Force $work }
}

$line = "-" * 78
$lines = [System.Collections.Generic.List[string]]::new()
$lines.Add("Licenses of the docfx template")
$lines.Add("")
$lines.Add("This site was built with docfx $version. Its template contains the libraries below. docfx")
$lines.Add("bundles and minifies them. The links lead to the original packages.")
foreach ($text in $texts.Keys) {
    $lines.Add("")
    $lines.Add($line)
    $lines.AddRange($texts[$text])
    $lines.Add($line)
    $lines.Add("")
    $lines.Add($text)
}
$content = ($lines -join "`n").Replace("`n", [Environment]::NewLine) + [Environment]::NewLine
[System.IO.File]::WriteAllText($outputPath, $content, [System.Text.UTF8Encoding]::new($false))
Write-Host "$outputPath written for docfx $version" -ForegroundColor Green
