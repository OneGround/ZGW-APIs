function Get-UpstreamLicense([string]$Url) {
    [Net.Http.HttpClient]::new().GetByteArrayAsync($Url).GetAwaiter().GetResult()
}

function Save-UpstreamLicense([string]$Id, [string]$Version, [string]$RepoUrl, [string]$UpstreamDir) {
    $repo = Split-Path $RepoUrl -Leaf
    $upstreamFile = Join-Path $UpstreamDir "${repo}__${Version}.LICENSE"
    if (Test-Path $upstreamFile) {
        return
    }
    $licenseUrl = "$($RepoUrl -replace '^https://github.com/', 'https://raw.githubusercontent.com/')/v$Version/LICENSE"
    $saveHint = "$Id $Version has a project-specific license text that its package does not ship. Check $licenseUrl and save it as $upstreamFile."
    try {
        $downloaded = Get-UpstreamLicense $licenseUrl
    } catch {
        throw "$saveHint Download failed: $($_.Exception.GetBaseException().Message)"
    }
    # Only an unchanged text is saved unattended; a change (often the copyright year) needs a person to check it.
    $previous = Get-ChildItem $UpstreamDir -Filter "${repo}__*.LICENSE" |
        Sort-Object { [version]($_.BaseName -replace '^.*__', '') } |
        Select-Object -Last 1
    if (-not $previous) {
        throw "$saveHint There is no earlier license file of $repo to compare it with."
    }
    if (-not [Linq.Enumerable]::SequenceEqual([byte[]]$downloaded, [IO.File]::ReadAllBytes($previous.FullName))) {
        throw "$saveHint Its text differs from $($previous.Name)."
    }
    [IO.File]::WriteAllBytes($upstreamFile, $downloaded)
    Write-Host "Saved $upstreamFile, unchanged from $($previous.Name)."
}

# Dot-sourcing loads only the functions above, so the tests can run them without a restore.
if ($MyInvocation.InvocationName -eq '.') {
    return
}

$ErrorActionPreference = 'Stop'

$nugetLicenseVersion = '4.0.21'
$allowedLicenses = 'MIT;Apache-2.0;BSD-3-Clause;PostgreSQL;LGPL-3.0-or-later;LGPL-3.0-only'
$rootDir = Resolve-Path "$PSScriptRoot/../../"
$solution = Join-Path $rootDir 'src/ZGW.all.sln'
$overrides = Join-Path $PSScriptRoot 'third-party-notices-overrides.json'
$noticesFile = Join-Path $rootDir 'THIRD-PARTY-NOTICES.md'
$packagesDir = Join-Path $rootDir 'third-party-licenses/nuget'
$upstreamDir = Join-Path $rootDir 'third-party-licenses/upstream'

if (-not (Get-Command nuget-license -ErrorAction SilentlyContinue)) {
    Write-Error "nuget-license is not installed. Run: dotnet tool install --global nuget-license --version $nugetLicenseVersion"
}
$installedVersion = ((nuget-license --version) -replace '\+.*$', '').Trim()
if ($installedVersion -ne $nugetLicenseVersion) {
    Write-Error "nuget-license $installedVersion is installed, but CI uses $nugetLicenseVersion. Run: dotnet tool update --global nuget-license --version $nugetLicenseVersion"
}

Write-Host "Restoring $solution..."
dotnet restore $solution
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

Write-Host 'Generating third-party notices...'
nuget-license -i $solution -t -exclude-projects '*Tests*' -ignore 'CSharpier.MsBuild' -override $overrides -a $allowedLicenses -o Markdown -fo $noticesFile
if ($LASTEXITCODE -ne 0) {
    Write-Error "nuget-license failed with exit code $LASTEXITCODE. A license outside '$allowedLicenses' is listed as a validation error in $noticesFile."
}

if (Test-Path $packagesDir) {
    Remove-Item $packagesDir -Recurse -Force
}
New-Item -ItemType Directory $packagesDir | Out-Null

Write-Host 'Copying license and notice files shipped inside packages...'
$globalPackages = ((dotnet nuget locals global-packages --list) -replace '^global-packages:\s*', '').Trim()
foreach ($row in Get-Content $noticesFile | Select-Object -Skip 2) {
    $cells = $row.Split('|').Trim()
    $id = $cells[1]
    $version = $cells[2]
    $packageDir = Join-Path $globalPackages "$($id.ToLowerInvariant())/$($version.ToLowerInvariant())"
    $license = ([xml](Get-Content (Join-Path $packageDir "$($id.ToLowerInvariant()).nuspec") -Raw)).package.metadata.license
    $files = @(Get-ChildItem $packageDir -File -Depth 1 | Where-Object Name -Match '^(THIRDPARTY)?NOTICES?(\.|$)')
    if ($license.type -eq 'file') {
        $files += Get-Item (Join-Path $packageDir ($license.'#text' -replace '\\', '/'))
    }
    foreach ($file in $files) {
        # Copy-Item would keep the 744 mode NuGet gives extracted files on Linux, which git reports as a change.
        [IO.File]::WriteAllBytes((Join-Path $packagesDir "${id}__${version}.$($file.Name)"), [IO.File]::ReadAllBytes($file.FullName))
    }
    if ($cells[4] -eq 'PostgreSQL') {
        Save-UpstreamLicense -Id $id -Version $version -RepoUrl $cells[8].TrimEnd('/') -UpstreamDir $upstreamDir
    }
}

Write-Host "Updated $noticesFile, $packagesDir and $upstreamDir. Commit all three."
