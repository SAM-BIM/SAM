#!/bin/bash
# T2 against the native panel totals: per unordered zone pair and construction, SAM panel area (rot20 inventory, interzone
# panels incl. Air) vs Tas linked area (one direction). Prints pairs that differ by more than 0.01 m2, and small SAM panels.
cd "$(dirname "$0")"; id=$1
awk -F, 'NR>1 { n=split($0, c, ","); }' /dev/null
# SAM side: use a CSV-aware split (FPAT)
gawk -v FPAT='([^,]*)|("[^"]*")' -v OFS='\t' 'NR>1 && $7==2 { s=$8; gsub(/"/,"",s); split(s,z,"|"); a=(z[1]<z[2])?z[1]"|"z[2]:z[2]"|"z[1]; con=$5; gsub(/"/,"",con); if (con=="") con="Air"; k=a"|"con; sam[k]+=$6; nn[k]++; if ($6<0.1) small[k]=small[k] sprintf(" %.3f",$6) }
  END { for (k in sam) printf "%s\t%.3f\t%d\t%s\n", k, sam[k], nn[k], small[k] }' models/$id-rot20-panels.csv | sort > out/sam-pairs-$id.tsv
awk -F'\t' -v OFS='\t' '$3=="tbdLink" { a=($1<$2)?$1"|"$2:$2"|"$1; if ($1<$2) { k=a"|"$4; t[k]+=$7; n[k]+=$8 } } END { for (k in t) printf "%s\t%.2f\t%d\n", k, t[k], n[k] }' out/tas-areas-$id.tsv | sort > out/tas-pairs-$id.tsv
join -t $'\t' -a1 -a2 -e MISSING -o 0,1.2,1.3,2.2,2.3,1.4 out/sam-pairs-$id.tsv out/tas-pairs-$id.tsv | awk -F'\t' -v OFS='\t' '{d=($4=="MISSING"||$2=="MISSING")?999:$4-$2; if (d>0.01||d<-0.01) print $0, sprintf("%+.3f", d)}' > out/t2-native-$id.txt
echo "$id: SAM pairs $(wc -l < out/sam-pairs-$id.tsv), Tas pairs $(wc -l < out/tas-pairs-$id.tsv), differ >0.01 m2: $(wc -l < out/t2-native-$id.txt)"
