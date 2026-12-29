G=/c/Users/michal/Documents/GitHub/SAM-BIM; K=$G/_kink_build; D=$K/SAM_OCCT_bvfinal4/build; NAT=$K/native-frozen/SAM.Occt.Native.dll
H=/c/Users/michal/Documents/SAM_daily/2026-10-25-Softthouse/handover; T=$H/tools-2026-10-27-combined; E=$H/evidence/2026-12-07-snap-fixed-point; E1=$H/evidence/2026-12-06-snap-corner-backtrack
E19=$H/evidence/2026-11-19-face2d-orientation-fix; PROBE=$E19/probe/bin/SAM.OCCT.UnitTests.exe; AIR=$E19/evidence/gbxml-air.tsv
SAM_base=$H/evidence/2026-12-07-snap-near-parallel/builds/sam_fix; SAM_fix=$E/builds/sam_fix
FZ=$H/evidence/2026-10-27-combined/frozen/good48.tsv; GATES=$H/evidence/2026-11-16-pr84-q4-remeasure/scripts/gates.sh
PIPE=$T/pipe/bin/Release/net8.0-windows/pipe.exe; INPUTS="$(cygpath -w $H/inputs)"
GBXML='C:\Users\michal\Documents\SAM_daily\2026-10-24-OCCT-models\000000\softhouse3.xml'
export APPDATA="$(cygpath -w $K/profile/AppData/Roaming)"
samdirs() { echo "$(cygpath -w $1);$(cygpath -w $D);$(cygpath -w $K/SAM/build)"; }
