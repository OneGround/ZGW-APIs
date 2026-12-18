#requires -Version 7.0
#requires -Modules @{ ModuleName = 'Pester'; ModuleVersion = '5.0.0' }

BeforeAll {
    . (Join-Path $PSScriptRoot 'Update-ThirdPartyNotices.ps1')

    $script:RepoUrl = 'https://github.com/example/somelib'
    $script:License = [Text.Encoding]::UTF8.GetBytes("Copyright (c) 2002-2025, Example`n`nPermission to use...`n")

    function Get-SavedLicense([string]$Version) {
        Join-Path $script:Dir "somelib__$Version.LICENSE"
    }
}

Describe 'Save-UpstreamLicense' {
    BeforeEach {
        $script:Dir = Join-Path $TestDrive ([guid]::NewGuid())
        New-Item -ItemType Directory $script:Dir | Out-Null
    }

    It 'saves the downloaded text when it matches the previous version' {
        [IO.File]::WriteAllBytes((Get-SavedLicense '1.0.0'), $script:License)
        Mock Get-UpstreamLicense { $script:License }

        Save-UpstreamLicense -Id 'SomeLib' -Version '1.0.1' -RepoUrl $script:RepoUrl -UpstreamDir $script:Dir

        [IO.File]::ReadAllBytes((Get-SavedLicense '1.0.1')) | Should -Be $script:License
        Should -Invoke Get-UpstreamLicense -Times 1 -Exactly -ParameterFilter {
            $Url -eq 'https://raw.githubusercontent.com/example/somelib/v1.0.1/LICENSE'
        }
    }

    It 'compares with the highest version, not the last file name in alphabetical order' {
        [IO.File]::WriteAllBytes((Get-SavedLicense '1.0.9'), [Text.Encoding]::UTF8.GetBytes('old text'))
        [IO.File]::WriteAllBytes((Get-SavedLicense '1.0.10'), $script:License)
        Mock Get-UpstreamLicense { $script:License }

        Save-UpstreamLicense -Id 'SomeLib' -Version '1.0.11' -RepoUrl $script:RepoUrl -UpstreamDir $script:Dir

        Get-SavedLicense '1.0.11' | Should -Exist
    }

    It 'stops and saves nothing when the text differs from the previous version' {
        [IO.File]::WriteAllBytes((Get-SavedLicense '1.0.0'), $script:License)
        Mock Get-UpstreamLicense { [Text.Encoding]::UTF8.GetBytes("Copyright (c) 2002-2026, Example`n`nPermission to use...`n") }

        { Save-UpstreamLicense -Id 'SomeLib' -Version '1.0.1' -RepoUrl $script:RepoUrl -UpstreamDir $script:Dir } |
            Should -Throw '*Its text differs from somelib__1.0.0.LICENSE.'
        Get-SavedLicense '1.0.1' | Should -Not -Exist
    }

    It 'stops and saves nothing when there is no earlier license file to compare with' {
        Mock Get-UpstreamLicense { $script:License }

        { Save-UpstreamLicense -Id 'SomeLib' -Version '1.0.1' -RepoUrl $script:RepoUrl -UpstreamDir $script:Dir } |
            Should -Throw '*There is no earlier license file of somelib to compare it with.'
        Get-SavedLicense '1.0.1' | Should -Not -Exist
    }

    It 'stops with the download error and saves nothing when the download fails' {
        [IO.File]::WriteAllBytes((Get-SavedLicense '1.0.0'), $script:License)
        Mock Get-UpstreamLicense { throw [Net.Http.HttpRequestException]::new('Response status code does not indicate success: 404 (Not Found).') }

        { Save-UpstreamLicense -Id 'SomeLib' -Version '1.0.1' -RepoUrl $script:RepoUrl -UpstreamDir $script:Dir } |
            Should -Throw '*Check https://raw.githubusercontent.com/example/somelib/v1.0.1/LICENSE and save it as*Download failed: *404 (Not Found).'
        Get-SavedLicense '1.0.1' | Should -Not -Exist
    }

    It 'does not download when the license file of the version is already saved' {
        [IO.File]::WriteAllBytes((Get-SavedLicense '1.0.1'), $script:License)
        Mock Get-UpstreamLicense { throw 'should not be called' }

        Save-UpstreamLicense -Id 'SomeLib' -Version '1.0.1' -RepoUrl $script:RepoUrl -UpstreamDir $script:Dir

        Should -Invoke Get-UpstreamLicense -Times 0 -Exactly
    }
}
