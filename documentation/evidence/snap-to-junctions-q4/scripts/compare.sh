#!/bin/sh
# Room membership / closure / volume per run (cell names are renumbered: compare by the room set per cell). Usage: compare.sh  -> runs/rooms-all.tsv + diffs
R=$(dirname "$0")/../runs
for d in $R/*/; do t=$(basename $d)
  awk -F'\t' -v SP="$d/v2_spaces.tsv" -v T=$t 'BEGIN{while((getline l<SP)>0){split(l,a,"\t");cl[a[1]]=a[5];vo[a[1]]=a[6];nk[a[1]]=a[3]}}
   FNR>1{c=$5; if(c==""||c=="-"){c="-"} ; printf "%s\t%s\t%s\t%s\t%s\n",$1,c,(c=="-"?"-":cl[c]),(c=="-"?"-":vo[c]),(c=="-"?"-":nk[c])}' $d/good.tsv | sort > $d/rooms.tsv
  # canonical partition: room set per cell + closed + volume
  awk -F'\t' '{k[$2]=k[$2] (k[$2]==""?"":" | ") $1; v[$2]=$4" closed="$3" naked="$5} END{for(c in k) print v[c]"\t"k[c]}' $d/rooms.tsv | sort > $d/partition.tsv
done
for b in base fix; do for r in F R; do for v in A B; do
  if cmp -s $R/$b-Q-$r/partition.tsv $R/$b-$v-$r/partition.tsv; then echo "$b $v-$r vs own control Q-$r: IDENTICAL partition ($(wc -l < $R/$b-Q-$r/partition.tsv) cells)"
  else echo "$b $v-$r vs own control Q-$r: DIFFERS"; diff $R/$b-Q-$r/partition.tsv $R/$b-$v-$r/partition.tsv | cut -c1-400 | head -12; fi
done; done; done
for r in F R; do cmp -s $R/base-Q-$r/partition.tsv $R/fix-Q-$r/partition.tsv && echo "controls Q-$r base vs fix: IDENTICAL" || echo "controls Q-$r base vs fix: DIFFER"; done
