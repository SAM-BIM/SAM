#!/bin/sh
# Release build of the fix only (worktree fix/snap-to-junctions-orientation-q4 with the near-parallel step). Base = the
# 012ff88a build already in 2026-12-06-snap-corner-backtrack/builds/sam_fix (its runs are copied as base-*). Isolated profile.
H=/c/Users/michal/Documents/SAM_daily/2026-10-25-Softthouse/handover; E=$H/evidence/2026-12-07-snap-near-parallel
WT=/c/Users/michal/Documents/GitHub/SAM-BIM/SAM-wt-snap-orientation; SB=$H/tools-2026-10-27-combined/scripts/safebuild.sh
export SAFEBUILD_PROFILE=/c/Users/michal/Documents/GitHub/SAM-BIM/_kink_build/profile
(cd $WT && echo "fix HEAD $(git rev-parse HEAD) dirty: $(git status --short | tr '\n' ' ')" && sh $SB build SAM.sln -c Release > $E/builds/build-fix.log 2>&1; echo "fix build exit $?"); rm -rf $E/builds/sam_fix; cp -r $WT/build $E/builds/sam_fix
echo BUILDDONE
