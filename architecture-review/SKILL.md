---
name: architecture-review
description: Checks CADS Data Service changes against the team's Clean/Onion architecture, placement and naming rules. Use when reviewing a pull request or branch, before raising a PR, or when deciding where a new class, interface or model should live or what to call it.
---

# Architecture review

Read `references/rules.md` before reviewing. It is the source of truth for the rules.

## Scope

Review **only what changed** unless asked for a full audit:

    git diff --name-status main...HEAD
    git status --short

Existing violations are listed in `tests/Cads.Cds.Tests.Unit/Architecture/KnownExceptions.cs`.
Do not report them again, but do report new code that copies one of them.

## Steps

1. Run the automated rules:

       dotnet test tests/Cads.Cds.Tests.Unit --filter FullyQualifiedName~Architecture

   If they cannot be run, say so. Do not claim they passed.
2. Read each changed file and apply the judgement rules that tests cannot check:
   - Does the name say what the class works on and what it does?
   - Is each interface and implementation in the right layer?
   - Is there business logic in a controller, endpoint or Infrastructure class?
   - Does it duplicate something that exists in BuildingBlocks or another module?
   - Is something added to BuildingBlocks really used by more than one module?
3. Report.

## Report format

One entry per finding, most serious first:

- **File and line**
- **Rule** broken
- **Why it matters** here, in one sentence
- **Fix**: the new name or the new location

Label each as **must fix** (dependency direction, module independence, duplicated code) or
**should fix** (naming, placement). If there is nothing to report, say so.
Do not pad the review with style points that `dotnet format` covers.

## Limits

- Do not change code unless asked.
- Do not add to `KnownExceptions.cs` to make a test pass. Only the lead developer approves exceptions.
