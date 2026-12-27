# SPDX-FileCopyrightText: 2026 The Keepers of the CryptoHives
# SPDX-License-Identifier: MIT OR Apache-2.0

<#
 .SYNOPSIS
    Downloads the packages of an Azure Pipelines build for a release.

 .DESCRIPTION
    Finds the successful pack build of the version and downloads its Release artifact, which has the
    symbol packages that the preview feed lacks. Every package must be identical to the one in the
    feed, because several builds can pack the same version and only the first one gets into the feed.
    A version without a pre-release label must come from main.

    Prints the build as an object. Inside GitHub Actions it also sets the outputs tag, commit and
    prerelease, and writes the job summary.

 .PARAMETER Version
    NuGet version as shown in the preview feed, e.g. 0.7.93 or 0.7.15-g15daa74903.

 .PARAMETER Destination
    Directory for the packages. It must not exist yet.

 .EXAMPLE
    ./scripts/get-release-packages.ps1 -Version 0.7.93 -Destination ./packages
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidatePattern('^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?$')]
    [string]$Version,

    [Parameter(Mandatory)]
    [string]$Destination
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$project = 'https://dev.azure.com/cryptohives/Foundation'
$feed = 'https://pkgs.dev.azure.com/cryptohives/Foundation/_packaging/foundation/nuget/v3/flat2'
$packDefinition = 8
$retry = @{ MaximumRetryCount = 3; RetryIntervalSec = 5 }

if (Test-Path $Destination) {
    throw "Destination already exists: $Destination"
}

$release, $label = $Version -split '-', 2
$query = "definitions=$packDefinition&resultFilter=succeeded&buildNumber=$release*&queryOrder=finishTimeAscending&api-version=7.1"
$builds = @((Invoke-RestMethod -Uri "$project/_apis/build/builds?$query" @retry).value)

$temp = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    $found = $null
    foreach ($build in $builds) {
        $artifacts = (Invoke-RestMethod -Uri "$project/_apis/build/builds/$($build.id)/artifacts?api-version=7.1" @retry).value
        $artifact = $artifacts | Where-Object { $_.name -match "^cryptohives_Release_.+_$([regex]::Escape($Version))$" }
        if (-not $artifact) { continue }

        $zip = Join-Path $temp "$($build.id).zip"
        $folder = Join-Path $temp $build.id
        Invoke-WebRequest -Uri $artifact.resource.downloadUrl -OutFile $zip @retry
        Expand-Archive -Path $zip -DestinationPath $folder

        $packages = @(Get-ChildItem -Path $folder -Recurse -Filter '*.nupkg')
        $different = @(foreach ($package in $packages) {
            $id = $package.Name.Substring(0, $package.Name.Length - ".$Version.nupkg".Length).ToLowerInvariant()
            $name = "$id.$Version.nupkg".ToLowerInvariant()
            $copy = Join-Path $temp $name
            Invoke-WebRequest -Uri "$feed/$id/$($Version.ToLowerInvariant())/$name" -OutFile $copy @retry
            if ((Get-FileHash $copy).Hash -ne (Get-FileHash $package.FullName).Hash) { $package.Name }
        })

        if ($packages.Count -gt 0 -and $different.Count -eq 0) {
            $found = $build
            break
        }
        Write-Verbose "Build $($build.id) differs from the feed: $($different -join ', ')"
    }

    if (-not $found) {
        throw "No successful pack build of $Version matches the packages in the preview feed. Azure Pipelines deletes builds after some weeks."
    }
    if (-not $label -and $found.sourceBranch -ne 'refs/heads/main') {
        throw "$Version has no pre-release label, but was built from $($found.sourceBranch) instead of main."
    }

    New-Item -ItemType Directory -Path $Destination | Out-Null
    $files = @(Get-ChildItem -Path $folder -Recurse -File -Include '*.nupkg', '*.snupkg' | Sort-Object Name)
    $files | Copy-Item -Destination $Destination
}
finally {
    Remove-Item -Path $temp -Recurse -Force
}

if ($env:GITHUB_OUTPUT) {
    @(
        "tag=$($found.buildNumber)"
        "commit=$($found.sourceVersion)"
        "prerelease=$(([bool]$label).ToString().ToLowerInvariant())"
    ) | Out-File -FilePath $env:GITHUB_OUTPUT -Encoding utf8 -Append
}

if ($env:GITHUB_STEP_SUMMARY) {
    @(
        "## Release $Version"
        ''
        "- Tag: ``$($found.buildNumber)``"
        "- Commit: $($found.sourceVersion) from ``$($found.sourceBranch)``"
        "- Build: [$($found.id)]($project/_build/results?buildId=$($found.id))"
        '- Files:'
        $files | ForEach-Object { "  - ``$($_.Name)``" }
    ) | Out-File -FilePath $env:GITHUB_STEP_SUMMARY -Encoding utf8 -Append
}

[pscustomobject]@{
    Version = $Version
    Tag     = $found.buildNumber
    Commit  = $found.sourceVersion
    Branch  = $found.sourceBranch
    BuildId = $found.id
    Files   = $files.Name
}
