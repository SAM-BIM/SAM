# Project progress: SAM (2027-Q1)

Last updated: 2026-12-30. Active quarter: `sow/2027-Q1`. Frozen quarter: `sow/2026-Q4`.

This file starts the 2027-Q1 record. It does not repeat Q4 history: read the frozen Q4 record with `git show 2c496de6edf220653103bec9c274fddf16d9c1ed:PROJECT_PROGRESS.md`.

## Closeout: SAM#252 (fall back to the installed copy when a default resource is missing) - 2026-12-30

- **PR/status:** [SAM#252](https://github.com/SAM-BIM/SAM/pull/252) merged into `sow/2027-Q1` as `66c69561d2b857172f804fb1dc1197e76e93bf03` on 2026-12-30, on the owner's instruction. Base `ac4bed3567f51c38662f69362391d464752f29d1`; tested code SHA `dd9e55b8`; final PR head `50f83c552c68c5d33728036f3c19c18874e5b5fb` (record document only after the tested SHA). Task branch `fix/resource-fallback-installed-q1` deleted from the remote after the merge.
- **Work:** a default resource missing from `Documents\SAM` or from the loaded assemblies' folder is now read from the installed copy in `%APPDATA%\SAM`. Review added a comment-only correction on the lookup order.
- **Files changed:** `SAM.Core` (`ResourcesPath.cs`, `ResourcesDirectory.cs`, `TemplatesDirectory.cs`, `ActiveManager.cs`, project file), five default queries in `SAM.Analytical/Query`, three Grasshopper internal condition components, `SAM.Tests/ResourceFallbackTests.cs`, `documentation/Resource-Fallback-Installed-Copy-Q1.md`.
- **Decisions/assumptions:** the owner approved merging on local build and test evidence, because Actions is disabled on `SAM` and no GitHub checks ran.
- **Validation:** three independent review rounds (DeepSeek through OpenCode); round 1 asked for changes, three of its four findings were wrong and were withdrawn in round 2; rounds 2 and 3 approved. Local build of `SAM.sln`: 0 errors. Tests: 4699 passed, 0 failed. Build run with redirected `APPDATA`/`USERPROFILE`; installed add-ins unchanged.
- **Remaining gaps/risks:** not checked in Rhino or Grasshopper; no installer test build. Installed Tas defaults in `%APPDATA%\SAM\resources\Analytical\Tas` stay hidden because `SAM_Tas` builds a folder path from `Documents\SAM`. Older than this PR: `SAMAnalyticalUpdateInternalConditionList.cs` line 370 uses `||` where `&&` is meant, so a missing `infiltrations` list would throw.
- **Exact next step:** make `SAM_Tas` look up its default files with `Core.Query.ResourcesPath`; restore Actions on `SAM`.

## Closeout: SAM#251 (2027-Q1 bootstrap) - 2026-12-29

- **PR/status:** [SAM#251](https://github.com/SAM-BIM/SAM/pull/251) merged into `sow/2027-Q1` at `37451425302e5cbf0210f372a02cbb7ad06c5da5` on 2026-12-29, on the owner's instruction.
- **Work:** agent files restored from Q4 with 2027-Q1 references (stale Q4 wording corrected before merge), progress record started, 301 deferred internal files removed (lists in the PR).
- **Validation:** PR checks passed; post-merge runs: [Build (Windows) success](https://github.com/SAM-BIM/SAM/actions/runs/52580003688), [Test success](https://github.com/SAM-BIM/SAM/actions/runs/52580003689).
- **Remaining gaps:** no review was posted. Removed files remain on `sow/2026-Q4`.
- **Follow-up:** keep `sow/2027-Q1` open until the end of March 2027, then release to `master` through `release/2027-Q1` without the internal agent files.

## Frozen Q4 reference

- Frozen branch: `sow/2026-Q4` at `2c496de6edf220653103bec9c274fddf16d9c1ed`. Do not commit to it, except a post-merge docs-only closeout the owner has approved.
- Q4 release: `master` at `7f8c3fc4b8e15c8fad0c4f0afdd71a097619149c` after [SAM-BIM/SAM#250](https://github.com/SAM-BIM/SAM/pull/250) (release PR, merged by the owner).

## Unfinished work carried into 2027-Q1

- Owner decision: deployment of the new `SAM.Analytical.dll` (separate, not done).
- Prioritise follow-ups #235 to #238 (SnapToJunctions; open, not deployed).

## Log

- 2026-12-29: `sow/2027-Q1` created from `master`. `AGENTS.md` and `CLAUDE.md` restored from the frozen Q4 commit; quarter references updated. Deferred internal documents removed in the bootstrap PR (lists in its description).
