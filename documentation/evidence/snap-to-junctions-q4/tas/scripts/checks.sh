#!/bin/bash
# T1, T5-T10 extracts from out/tas-areas-*.tsv, runs/*/<id>-zones.csv and models/*-matched-panels.csv. Prints a report.
cd "$(dirname "$0")"
IDS="M0-R M1-F M1-R M2-F M2-R"
zone() { awk -F, -v z="$2" 'NR>1 { n=$1; gsub(/"/,"",n); if (n ~ z) printf "    %s: volume %s m3, heating %s kWh, cooling %s kWh, peak heating %s W\n", n, $4, $5, $6, $7 }' runs/$1/$1-zones.csv; }
links() { awk -F'\t' -v a="$2" -v b="$3" '($1 ~ a && $2 ~ b) { printf "    %s -> %s  %s BE=%s BEType=%s ghost=%s  %s m2 (%s surfaces)\n", $1, $2, $3, $4, $5, $6, $7, $8 }' out/tas-areas-$1.tsv; }

echo "== T1 zones (count, total volume, total heating/cooling)"
for id in $IDS; do awk -F, -v id=$id 'NR>1 { n++; v+=$4; h+=$5; c+=$6 } END { printf "  %s: %d zones, volume %.3f m3, heating %.2f kWh, cooling %.2f kWh\n", id, n, v, h, c }' runs/$id/$id-zones.csv; done

echo "== T5 Air links (every BE 'Air' surface group)"
for id in $IDS; do echo "  $id"; awk -F'\t' '$4=="Air" { printf "    %s -> %s  BEType=%s ghost=%s  %s m2 (%s)\n", $1, $2, $5, $6, $7, $8 }' out/tas-areas-$id.tsv; done

echo "== T6 house-D ground (Kitchen 1 D105-6) <-> D206 zone: every link"
for id in $IDS; do echo "  $id"; links $id "Kitchen 1 D105-6" "Circulation 9 1OG D206"; done

echo "== T7 C109/C203"
for id in $IDS; do echo "  $id"; zone $id "C109|C203"; links $id "C109" "C203"; done

echo "== T9 per order: building totals M1 vs M2"
for o in F R; do awk -F, -v o=$o '{ h1+=$4; h2+=$5; c1+=$6; c2+=$7; d=$5-$4; if (d<0) d=-d; if (d>maxd) { maxd=d; z=$1 } ; r=($4>0)? d/$4 : 0; if (r>0.001) nr++ } END { printf "  %s: heating M1 %.2f M2 %.2f (%+.4f %%), cooling M1 %.2f M2 %.2f; largest zone change %.2f kWh (%s); zones beyond 0.1 %%: %d\n", o, h1, h2, (h2-h1)/h1*100, c1, c2, maxd, z, nr }' out/t9-M1-vs-M2-$o.csv; done
