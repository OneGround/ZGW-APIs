---
name: pr-description
description: Write a pull request description for this GitHub repository (the ZGW APIs) from its pull request template. Use when creating a pull request, drafting or updating a PR description or body, or running `gh pr create` / `gh pr edit` for this repository. Do not use it for pull requests to any other repository, including one that includes this repository as a submodule.
---

# PR description

Pull request bodies in this repository follow `.github/pull_request_template.md`.
`scripts/New-PrDescription.ps1` fills that template; do not hand-write the body or drop its sections.
This skill applies only to pull requests to this repository; another repository that includes it
as a submodule follows its own conventions.

## Steps

1. Read the diff against `main` and write a short description of *what* changes and *why*.
2. Pick the boxes that are true for this change:
   - Type of Change: `Bug fix`, `New feature`, `Breaking change`, `Documentation`
   - Testing: `Tests pass` only after running them; `Manual testing completed` only if done
   - Checklist: `Self-review completed`, `Documentation updated`, and
     `Third-party notices regenerated` when NuGet packages changed
3. Run the script (PowerShell 7) from the repository root:

   ```powershell
   $out = Join-Path ([IO.Path]::GetTempPath()) 'pr-body.md'
   ./.claude/skills/pr-description/scripts/New-PrDescription.ps1 `
       -Description "Adds X so that Y." `
       -RelatedIssues "Fixes #123" `
       -Check 'New feature', 'Tests pass', 'Self-review completed' `
       -OutFile $out
   ```

   Write the body to the temp folder, never inside the checkout, so it cannot be committed.

   `-Check` takes the start of a box label, ignoring case; an exact label wins over longer ones.
   The script fails if a label matches no box or several — fix the label, never edit the template.
4. Show the body to the user. Create or update the PR with `gh pr create --body-file $out`
   (or `gh pr edit --body-file $out`) only when they ask, then delete `$out`.

## Public repository

This repository is public: the title, description and related issues are published as soon as
the PR is opened. Describe *what* changes, not *who* asked for it or *where* it runs.

- A ticket ID (e.g. `ABC-123 Fixed a typo in the expand functionality`) is fine; a link to an
  internal tracker, wiki or other internal URL is not. Link only to issues in this GitHub repository.
- Never include organization or customer names (or their registration numbers), internal project
  or product code names, client IDs or customer data.
- Never include hostnames, IP addresses, internal URLs, test-environment names or
  product-specific database or table names.
- Never include people's names or email addresses, quotes from internal chat, or local file paths.
- Never mention past vulnerabilities or incidents, or call the change a temporary workaround or hack.
- Never include passwords, keys, tokens, connection strings or default-password patterns.
- When unsure whether something is safe to publish, ask before opening the PR.

## Tests

```powershell
Invoke-Pester ./.claude/skills/pr-description/scripts
```
