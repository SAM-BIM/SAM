# Project progress: SAM (2027-Q1)

Last updated: 2026-12-29. Active quarter: `sow/2027-Q1`. Frozen quarter: `sow/2026-Q4`.

This file starts the 2027-Q1 record. It does not repeat Q4 history: read the frozen Q4 record with `git show 2c496de6edf220653103bec9c274fddf16d9c1ed:PROJECT_PROGRESS.md`.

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
