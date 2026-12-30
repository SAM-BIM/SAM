# Fall back to the installed copy when a default resource is missing

- PR: [SAM#252](https://github.com/SAM-BIM/SAM/pull/252). Base: `sow/2027-Q1` (`ac4bed35`). Branch: `fix/resource-fallback-installed-q1`.
- Tested content SHA: `dd9e55b83fe424a37a813138ec5eda45c0449ad7` (comment-only change after `720bd719`).
- Companion: [SAM_UI#251](https://github.com/SAM-BIM/SAM_UI/pull/251) (PrintRDS template). It needs this change first.
- Status: reviewed. Owner approved merging (2026-12-30) on local build and test evidence, since no
  GitHub checks run. No installer build, tag or publish.

## Problem

Installer `v20261229.2`, Rhino 8.37 and 9.1: Grasshopper showed a loading error for
`SAMAnalytical.CreateInternalConditionByProfiles` and the component was missing.

## Cause (reproduced)

- `Documents\SAM\resources\Analytical` existed with folders but no default library files.
  `Core.Query.ResourcesDirectory` chose it per folder, so the installed files in
  `%APPDATA%\SAM\resources` were never reached and every default library was null.
- The component's `Inputs` getter dereferenced the profile and degree-of-activity libraries.
- Rhino package folders hold no `resources`, and `%APPDATA%\SAM` was not a lookup candidate.

## Change

- Candidate roots, in order: `Documents\SAM`, the parent of the loaded assemblies' folder,
  that folder, then `%APPDATA%\SAM` (new).
- Files are found one by one (`Core.Query.ResourcesPath`, `TemplatesPath`, `ResourcesFilePaths`):
  analytical defaults, TM59 and space-use fallbacks, special character maps.
- Folders (`ResourcesDirectory`, `TemplatesDirectory`): the first that holds a file, else the
  first that exists, else beside the assemblies as before.
- `CreateInternalConditionByProfiles` registers without a default when a library is absent.
  The `Infiltration` lookup at solve time is null-safe there and in both
  `UpdateInternalCondition` components.
- Component GUIDs, parameters and versions are unchanged. Nothing is written or copied.

## Behaviour to know

A `Documents\SAM\resources` folder with no file anywhere in it no longer wins over an installed
folder that has files. Dialogs that open at such a folder now open at the installed one.

## Validation (local, Windows, .NET SDK 10.0.401)

```powershell
dotnet test SAM/SAM.Tests/SAM.Tests.csproj -c Release
```

- Full suite: 4699 passed, 0 failed.
- `ResourceFallbackTests` against the old lookup behaviour behind the same seam: 5 failed,
  6 passed. With the change: 11 passed. They use temporary folders only.
- `SAM.sln` Release build: 0 errors. Built from a scratch copy with the Grasshopper
  `PostBuild` targets removed, because they write into the installed SAM.

Machine-local check, harness not committed: a console program loaded the installed package
DLLs (copied to a temporary folder) with Rhino 8's managed `RhinoCommon` and `Grasshopper`,
without starting Rhino, and read the component's `Inputs` getter.

| On the test machine | Shipped `v20261229.2` | This change |
| --- | --- | --- |
| Profile, degree-of-activity, material libraries | not found in `Documents` | found in `%APPDATA%` |
| `Inputs` getter | `NullReferenceException` | 17 inputs, both defaults set |
| `Inputs` getter, libraries removed | n/a | 17 inputs, no defaults |
| `templates\RDS\PDF_Print_RDS.xlsm` | not found | found |
| New Analytical Model templates | 0 | 2 |
| Special character maps | 0 | 4 |

## GitHub checks

- `SAM#252`: none ran. GitHub created no Actions run for any push, a reopen or an empty commit,
  and a manual dispatch returns `HTTP 422: Actions has been disabled for this repository`, while
  the repository's Actions permission reads `enabled: true`. Runs last appeared on 2026-12-29.
  The setting was not changed. The final head is not verified by CI.
- Indirect evidence: the `SAM_UI#251` build (run `52733194712`) passed; it cloned this branch and
  rebuilt `SAM.sln` on a Windows runner. It does not run the `SAM` tests.
- The SPDX header rule, applied locally to every changed `.cs` file: all pass.
- Local run of the `Build (Windows)` and `Test` steps on `570b3e517` (2026-12-30), from a
  `git archive` export with the Grasshopper `PostBuild` targets removed: MSBuild Restore and
  Rebuild of `SAM.sln` (Release, `SAMVersion=2027.1.0.0`) with 0 errors; `dotnet test` 4699 passed,
  0 failed. This is not a GitHub check.

## Independent review (2026-12-30)

Three rounds by DeepSeek V4 Pro in OpenCode, read-only; findings checked against the code.

- Round 1, REVISE, four findings. Three withdrawn in round 2: the default `Setting` is never
  persisted; `DefaultPath` still returns null without `ResourcesDirectoryName`; the `SAM_UI` callers
  open files and do not save. The fourth (`||` instead of `&&` on `infiltrations` in
  `SAMAnalyticalUpdateInternalConditionList`) predates this change and is left as is.
- Round 2, APPROVE, one finding: a stale comment on `ResourcesRootDirectories`, fixed in `dd9e55b83`.
- Round 3, APPROVE, nothing to fix before merge.
- Local run on `dd9e55b83`: `SAM.sln` Release Rebuild 0 errors, `dotnet test` 4699 passed, 0 failed.
  `APPDATA` and `USERPROFILE` were redirected, so `PostBuild` did not touch the installed SAM.

## Not verified

- No run inside Rhino or Grasshopper; no installer build. The component has no automated test:
  the Grasshopper test project needs a running Rhino and is not part of CI.
- Excel printing itself was not rerun.

## Open, outside this change

- `SAM_Tas` builds its resources folder as `Analytical\Tas` below the Analytical folder. Where
  `Documents\SAM\resources\Analytical` holds any file, the installed Tas defaults (TCR, TIC, TCD)
  are still hidden. It needs `Core.Query.ResourcesPath` in `SAM_Tas`.
- Other repositories that combine a file name with `ResourcesDirectory` get the folder rule, not
  the per-file one.
- Why `Documents\SAM\resources` holds an empty folder tree is not established.

## Next step

Merge this, then the `SAM_UI` change, then a new installer test build. Actions on `SAM` still needs
restoring.

Generated by Michal Dengusiak and CodeClaude
