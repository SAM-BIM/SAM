#!/bin/sh
# Usage: run.sh <base|fix> . Control (no openings) from the source solids in F and R, then A (3 openings) and B (openings + Air)
# generated from that build's own extracted panels, replayed, per-stair report. One native process at a time.
. "$(dirname "$0")/env.sh"
L=$1; eval S=\$SAM_$L
[ "$(sha256sum $D/SAM.Occt.Native.dll | cut -c1-64)" = "$(sha256sum $NAT | cut -c1-64)" ] || { echo "native differs from pinned: stop"; exit 1; }
for r in F R; do
  X=; [ $r = R ] && X=REVFACES=1
  out=$E/runs/$L-Q-$r; rm -rf $out; mkdir -p $out; W=$(cygpath -w $out)
  echo "== $L Q-$r $(date +%T)"; timeout -k 10 1500 sh $T/scripts/softhouse.sh $out "$(samdirs $S)" $X > $out.log 2>&1
  sh $GATES $out $FZ > $out/gates.txt 2>&1; head -1 $out/gates.txt
  V=$E/variants/$L-$r; mkdir -p $V
  SAMDIRS="$(samdirs $S)" $PROBE variants $(cygpath -w $out/panels_extended.json) $(cygpath -w $AIR) ID_surface738,ID_surface779,ID_surface780 $(cygpath -w $V) $L-$r > $V/variants.console 2>&1
  for v in A B; do
    o=$E/runs/$L-$v-$r; rm -rf $o; mkdir -p $o; W=$(cygpath -w $o); Vj=$V/$v.json; b="$(samdirs $S)"
    echo "== $L $v-$r $(date +%T)"
    env SAMDIRS="$b" CONT=0.01 MINTHK=0.04 MAXRATIO=0.2 SNAP=0.3 BBL=0.21 FILL=0.5 CHAIN=1 INPANELS="$(cygpath -w $Vj)" $X "$PIPE" "$INPUTS\solids_panels_392.3dm" "$INPUTS\windows_201.3dm" "$W" > "$o/chain.log" 2>&1
    cp $Vj $o/panels_extended.json
    env SAMDIRS="$b" ASMOUT="$W\assemblies_rooms2.txt" ROOMS2=1 MODEL="$W\model.json" PANELS="$W\panels_extended.json" GBXML="$GBXML" PREFIX=v2_ "$PIPE" x x "$W" > "$o/rooms2.log" 2>&1
    env SAMDIRS="$b" ASMOUT="$W\assemblies_good.txt" GOOD_ROOMS="$W\v2_rooms.tsv" GOOD_SPACES="$W\v2_spaces.tsv" FIXOUT=good.tsv "$PIPE" x x "$W" > "$o/good.log" 2>&1
    grep -E '^OCCT .*spaces=|NATIVE_FAILED' $o/chain.log | cut -c1-200 | head -3
    [ -s $o/good.tsv ] && { sh $GATES $o $FZ > $o/gates.txt 2>&1; head -1 $o/gates.txt; }
  done
done
# stairs for every run with a model.json
for d in $E/runs/$L-*/; do [ -s $d/model.json ] || continue
  SAMDIRS="$(samdirs $S)" $PROBE stairs $(cygpath -w $d/model.json) $(cygpath -w $AIR) ID_surface738,ID_surface779,ID_surface780 $(cygpath -w $d/stairs.txt) 3.475 > $d/stairs.console 2>&1; echo "stairs $(basename $d)"
done
echo "RUNDONE $L"
