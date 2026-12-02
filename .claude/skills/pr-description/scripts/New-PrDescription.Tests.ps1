#requires -Version 7.0
#requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '5.0.0' }

BeforeAll {
    $script:Script = Join-Path $PSScriptRoot 'New-PrDescription.ps1'
    $script:RealTemplate = Join-Path $PSScriptRoot '../../../../.github/pull_request_template.md'

    $script:Template = Join-Path $TestDrive 'template.md'
    @(
        '# Pull Request'
        ''
        '## Description'
        ''
        '<!-- Brief description of the changes -->'
        ''
        '## Type of Change'
        ''
        '- [ ] Bug fix'
        '- [ ] New feature'
        ''
        '## Related Issues'
        ''
        '<!-- Link to issues: Fixes #123 -->'
        ''
        '## Checklist'
        ''
        '- [ ] Self-review completed'
        '- [ ] Third-party notices regenerated with `x.ps1` (if NuGet packages changed)'
    ) -join "`r`n" | Set-Content -LiteralPath $script:Template -NoNewline
}

Describe 'New-PrDescription' {
    It 'replaces the Description placeholder with the given text' {
        $body = & $script:Script -Description 'Adds a thing.' -TemplatePath $script:Template

        $body | Should -Match '(?m)^## Description\n\nAdds a thing\.\n\n## Type of Change'
        $body | Should -Not -Match 'Brief description of the changes'
    }

    It 'keeps a multi-line description intact' {
        $body = & $script:Script -Description "Line one.`n`n- point" -TemplatePath $script:Template

        $body | Should -Match '(?m)^Line one\.\n\n- point\n\n## Type of Change'
    }

    It 'replaces the Related Issues placeholder when issues are given' {
        $body = & $script:Script -Description 'x' -RelatedIssues 'Fixes #42' -TemplatePath $script:Template

        $body | Should -Match '(?m)^## Related Issues\n\nFixes #42\n'
        $body | Should -Not -Match 'Link to issues'
    }

    It 'leaves the Related Issues placeholder when no issues are given' {
        $body = & $script:Script -Description 'x' -TemplatePath $script:Template

        $body | Should -Match '<!-- Link to issues: Fixes #123 -->'
    }

    It 'ticks the boxes named in -Check and leaves the others open' {
        $body = & $script:Script -Description 'x' -Check 'Bug fix', 'Self-review completed' -TemplatePath $script:Template

        $body | Should -Match '(?m)^- \[x\] Bug fix$'
        $body | Should -Match '(?m)^- \[x\] Self-review completed$'
        $body | Should -Match '(?m)^- \[ \] New feature$'
    }

    It 'matches a box by the start of its label, case-insensitively' {
        $body = & $script:Script -Description 'x' -Check 'third-party notices regenerated' -TemplatePath $script:Template

        $body | Should -Match '(?m)^- \[x\] Third-party notices regenerated with'
    }

    It 'prefers a box whose whole label equals the -Check label over longer ones it starts' {
        $overlap = Join-Path $TestDrive 'overlap.md'
        "## Description`n`n<!-- d -->`n`n- [ ] Documentation`n- [ ] Documentation updated (if needed)" |
            Set-Content -LiteralPath $overlap -NoNewline

        $body = & $script:Script -Description 'x' -Check 'documentation' -TemplatePath $overlap

        $body | Should -Match '(?m)^- \[x\] Documentation$'
        $body | Should -Match '(?m)^- \[ \] Documentation updated'
    }

    It 'ticks only template boxes, never a box line inside the description' {
        $template = Join-Path $TestDrive 'docs-box.md'
        "## Description`n`n<!-- d -->`n`n## Checklist`n`n- [ ] Documentation updated (if needed)" |
            Set-Content -LiteralPath $template -NoNewline

        $body = & $script:Script -Description "Follow-ups:`n- [ ] Documentation updated" -Check 'Documentation updated' -TemplatePath $template

        $body | Should -Match '(?m)^- \[ \] Documentation updated$'
        $body | Should -Match '(?m)^- \[x\] Documentation updated \(if needed\)$'
    }

    It 'fails when a -Check label matches no box' {
        { & $script:Script -Description 'x' -Check 'Refactoring' -TemplatePath $script:Template } |
            Should -Throw '*Refactoring*'
    }

    It 'fails when a -Check label matches more than one box' {
        $ambiguous = Join-Path $TestDrive 'ambiguous.md'
        "## Description`n`n<!-- d -->`n`n- [ ] Tests pass`n- [ ] Tests pass locally" |
            Set-Content -LiteralPath $ambiguous -NoNewline

        { & $script:Script -Description 'x' -Check 'Tests' -TemplatePath $ambiguous } |
            Should -Throw '*more than one*'
    }

    It 'fails when the template has no Description section' {
        $noDescription = Join-Path $TestDrive 'no-description.md'
        "## Testing`n`n- [ ] Tests pass" | Set-Content -LiteralPath $noDescription -NoNewline

        { & $script:Script -Description 'x' -TemplatePath $noDescription } |
            Should -Throw '*Description*'
    }

    It 'rejects an empty description' {
        { & $script:Script -Description ' ' -TemplatePath $script:Template } | Should -Throw '*must not be empty*'
    }

    It 'writes the body to -OutFile as UTF-8 without BOM' {
        $out = Join-Path $TestDrive 'body.md'

        & $script:Script -Description 'Café' -TemplatePath $script:Template -OutFile $out

        $bytes = [System.IO.File]::ReadAllBytes($out)
        $bytes[0..2] | Should -Not -Be @(0xEF, 0xBB, 0xBF)
        [System.IO.File]::ReadAllText($out) | Should -Match 'Café'
    }

    It 'uses the repository template by default and knows every box the skill names' {
        $labels = 'Bug fix', 'New feature', 'Breaking change', 'Documentation',
            'Tests pass', 'Manual testing completed', 'Self-review completed',
            'Documentation updated', 'Third-party notices regenerated'

        $body = & $script:Script -Description 'x' -Check $labels

        $body | Should -Not -Match '- \[ \]'
        (Resolve-Path $script:RealTemplate) | Should -Exist
    }
}
