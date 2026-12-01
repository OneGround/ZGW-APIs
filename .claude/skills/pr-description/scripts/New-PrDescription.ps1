#requires -Version 7.0
<#
.SYNOPSIS
    Build a pull request body from the repository's GitHub pull request template.

.DESCRIPTION
    Reads .github/pull_request_template.md, puts -Description and -RelatedIssues in place of the
    placeholder comments of their sections, and ticks every checkbox named in -Check. Fails rather
    than guess when a section is missing or a -Check label matches no box or more than one.

.PARAMETER Description
    Text for the Description section. May span several lines.

.PARAMETER RelatedIssues
    Text for the Related Issues section, e.g. "Fixes #123". Omit to keep the placeholder comment.

.PARAMETER Check
    Checkbox labels to tick. Each must match the start of exactly one box label, ignoring case.

.PARAMETER TemplatePath
    Template to fill. Defaults to the repository's pull request template.

.PARAMETER OutFile
    Also write the body to this file as UTF-8 without BOM, for `gh pr create --body-file`.

.EXAMPLE
    ./New-PrDescription.ps1 -Description 'Adds X.' -Check 'New feature', 'Tests pass' -OutFile pr-body.md
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [string]$Description,

    [string]$RelatedIssues,

    [string[]]$Check = @(),

    [string]$TemplatePath = (Join-Path $PSScriptRoot '../../../../.github/pull_request_template.md'),

    [string]$OutFile
)
$ErrorActionPreference = 'Stop'

if ([string]::IsNullOrWhiteSpace($Description)) {
    throw 'Description must not be empty.'
}

$text = (Get-Content -LiteralPath $TemplatePath -Raw) -replace "`r`n", "`n"
$lines = [System.Collections.Generic.List[string]]::new([string[]]($text -split "`n"))

function Set-SectionText([string]$Heading, [string]$Value) {
    $start = $lines.FindIndex({ param($l) $l -match "^##\s+$([regex]::Escape($Heading))\s*$" })
    if ($start -lt 0) {
        throw "Template has no '## $Heading' section."
    }
    $end = $lines.FindIndex($start + 1, { param($l) $l -match '^##\s' })
    if ($end -lt 0) {
        $end = $lines.Count
    }
    $placeholder = -1
    for ($i = $start + 1; $i -lt $end; $i++) {
        if ($lines[$i] -match '^\s*<!--.*-->\s*$') {
            $placeholder = $i
            break
        }
    }
    if ($placeholder -lt 0) {
        throw "Section '## $Heading' has no placeholder comment to replace."
    }
    $lines.RemoveAt($placeholder)
    $lines.InsertRange($placeholder, [string[]](($Value -replace "`r`n", "`n").TrimEnd() -split "`n"))
}

Set-SectionText 'Description' $Description
if (-not [string]::IsNullOrWhiteSpace($RelatedIssues)) {
    Set-SectionText 'Related Issues' $RelatedIssues
}

foreach ($label in $Check) {
    $wanted = $label.Trim()
    $exact = @()
    $prefix = @()
    for ($i = 0; $i -lt $lines.Count; $i++) {
        if ($lines[$i] -match '^\s*[-*]\s+\[[ xX]\]\s+(.*?)\s*$') {
            $boxLabel = $Matches[1]
            if ($boxLabel.Equals($wanted, [System.StringComparison]::OrdinalIgnoreCase)) {
                $exact += $i
            }
            elseif ($boxLabel.StartsWith($wanted, [System.StringComparison]::OrdinalIgnoreCase)) {
                $prefix += $i
            }
        }
    }
    $hits = if ($exact.Count -gt 0) { $exact } else { $prefix }
    if ($hits.Count -eq 0) {
        throw "No checkbox in the template starts with '$label'."
    }
    if ($hits.Count -gt 1) {
        throw "'$label' matches more than one checkbox; use a longer part of the label."
    }
    $lines[$hits[0]] = $lines[$hits[0]] -replace '^(\s*[-*]\s+)\[[ xX]\]', '$1[x]'
}

$body = $lines -join "`n"

if ($OutFile) {
    [System.IO.File]::WriteAllText(
        [System.IO.Path]::GetFullPath($OutFile, (Get-Location).Path),
        $body,
        [System.Text.UTF8Encoding]::new($false))
}

$body
