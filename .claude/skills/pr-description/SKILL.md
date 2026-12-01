---
name: pr-description
description: Write a pull request description for this repository from its GitHub pull request template. Use whenever creating a pull request, drafting or updating a PR description or body, or running `gh pr create` / `gh pr edit` here.
---

# PR description

Pull request bodies in this repository follow `.github/pull_request_template.md`.
`scripts/New-PrDescription.ps1` fills that template; do not hand-write the body or drop its sections.

## Steps

1. Read the diff against `main` and write a short description of *what* changes and *why*.
2. Pick the boxes that are true for this change:
   - Type of Change: `Bug fix`, `New feature`, `Breaking change`, `Documentation`
   - Testing: `Tests pass` only after running them; `Manual testing completed` only if done
   - Checklist: `Self-review completed`, `Documentation updated`, and
     `Third-party notices regenerated` when NuGet packages changed
3. Run the script (PowerShell 7) from the repository root:

   ```powershell
   ./.claude/skills/pr-description/scripts/New-PrDescription.ps1 `
       -Description "Adds X so that Y." `
       -RelatedIssues "Fixes #123" `
       -Check 'New feature', 'Tests pass', 'Self-review completed' `
       -OutFile pr-body.md
   ```

   `-Check` takes the start of a box label, ignoring case; an exact label wins over longer ones.
   The script fails if a label matches no box or several — fix the label, never edit the template.
4. Show the body to the user. Create or update the PR with `gh pr create --body-file pr-body.md`
   (or `gh pr edit --body-file`) only when they ask, then delete `pr-body.md`.

## Public repository

This repository is public. The description, title and related issues must not contain
organization or customer names, internal project names, internal ticket IDs, hostnames, URLs
of internal systems, people's names or email addresses, or credentials. Link only to issues in
this GitHub repository.

## Tests

```powershell
Invoke-Pester ./.claude/skills/pr-description/scripts
```
