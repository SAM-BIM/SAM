#!/bin/sh
# Release builds: base = SAM sow/2026-Q4 f8f8eb64 (git archive), fix = worktree fix/snap-to-junctions-orientation-q4. Isolated profile.
H=/c/Users/michal/Documents/SAM_daily/2026-10-25-Softthouse/handover; E=$H/evidence/2026-12-06-snap-corner-backtrack
WT=/c/Users/michal/Documents/GitHub/SAM-BIM/SAM-wt-snap-orientation; SB=$H/tools-2026-10-27-combined/scripts/safebuild.sh
export SAFEBUILD_PROFILE=/c/Users/michal/Documents/GitHub/SAM-BIM/_kink_build/profile
B=$E/builds/src-base; rm -rf $B; mkdir -p $B; git -C $WT archive f8f8eb64 | tar -x -C $B
(cd $B && sh $SB build SAM.sln -c Release > $E/builds/build-base.log 2>&1; echo "base build exit $?"); rm -rf $E/builds/sam_base; cp -r $B/build $E/builds/sam_base
(cd $WT && echo "fix HEAD $(git rev-parse HEAD) dirty: $(git status --short | tr '\n' ' ')" && sh $SB build SAM.sln -c Release > $E/builds/build-fix.log 2>&1; echo "fix build exit $?"); rm -rf $E/builds/sam_fix; cp -r $WT/build $E/builds/sam_fix
echo BUILDDONE
