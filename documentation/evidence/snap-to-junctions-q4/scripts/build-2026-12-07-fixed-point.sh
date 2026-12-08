#!/bin/sh
# Release build of the branch at its clean HEAD (second-review fix). Base = the be843c6b build in 2026-12-07-snap-near-parallel/builds/sam_fix. Isolated profile.
H=/c/Users/michal/Documents/SAM_daily/2026-10-25-Softthouse/handover; E=$H/evidence/2026-12-07-snap-fixed-point
WT=/c/Users/michal/Documents/GitHub/SAM-BIM/SAM-wt-snap-orientation; SB=$H/tools-2026-10-27-combined/scripts/safebuild.sh
export SAFEBUILD_PROFILE=/c/Users/michal/Documents/GitHub/SAM-BIM/_kink_build/profile
(cd $WT && echo "fix HEAD $(git rev-parse HEAD) dirty: $(git status --short | tr '\n' ' ')" && sh $SB build SAM.sln -c Release > $E/builds/build-fix.log 2>&1; echo "fix build exit $?"); rm -rf $E/builds/sam_fix; cp -r $WT/build $E/builds/sam_fix
echo BUILDDONE
