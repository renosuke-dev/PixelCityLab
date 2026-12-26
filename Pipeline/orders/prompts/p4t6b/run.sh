#!/bin/bash
# 2026-12-26 Phase 4 試し6b：Codex の原案（生成だけ。写しは Claude Code）。今の原案を、描き方の見本として添える。3つを同時に出す。週の枠 55% で止める。作業の場所は、一時フォルダ（プロジェクトのフォルダでは動かさない）
#   bash run.sh <一時フォルダ（limits.mjs がある所）> <種類>...
R="C:/Users/zgmfx/Claude/Projects/PixelCityLab"; P=$R/Pipeline/orders/prompts/p4t6b; A=$R/SourceArt/テクスチャ原案; LOG=$P/codex_log.tsv; T=$1; shift; cd "$T" || exit 1
declare -A REF=([blossom]="blossom-clump-codex-20261207" [conifer]="conifer-clump-bright-codex-20261207" [tuft]="flower-bed-codex-20261207 grass-tuft-gen-20261206")
lim() { timeout 60 node limits.mjs 2>/dev/null | node -e 'let s="";process.stdin.on("data",d=>s+=d).on("end",()=>{try{const j=JSON.parse(s).rateLimits;console.log(j.primary.usedPercent+" "+j.secondary.usedPercent)}catch(e){console.log("? ?")}})'; }
[ -f $LOG ] || printf 'time\tname\tsec\tdest\tstatus\n' > $LOG
read b5 bw < <(lim); printf '%s\t枠（前）\t-\t5時間 %s%%・週 %s%%\t-\n' "$(date +%T)" $b5 $bw >> $LOG
if [ "$bw" = "?" ] || [ "$bw" -ge 55 ]; then echo "STOP weekly $bw"; exit 0; fi
one() { local n=$1 t0=$(date +%s) dest="$A/p4t6b-$1-codex-20261226.png" im=(); [ -f "$dest" ] && { echo "skip $n"; return; }
  for r in ${REF[$n]}; do cp "$A/$r.png" "ref_$r.png"; im+=("--image=$T/ref_$r.png"); done
  timeout 400 codex exec --skip-git-repo-check -s read-only "${im[@]}" --json -o $n.last.txt - < $P/$n.txt > $n.jsonl 2> $n.err
  local th=$(grep -o '"thread_id":"[^"]*"' $n.jsonl | head -1 | cut -d'"' -f4) src; src=$(ls -t /c/Users/zgmfx/.codex/generated_images/$th/*.png 2>/dev/null | head -1); local st=生成なし; [ -n "$th" ] && [ -n "$src" ] && cp -n "$src" "$dest" && st=保存
  printf '%s\t%s\t%s\t%s\t%s\n' "$(date +%T)" $n $(( $(date +%s)-t0 )) "p4t6b-$n-codex-20261226.png" $st >> $LOG; echo "$n $st $(( $(date +%s)-t0 ))s"; }
for n in "$@"; do one $n & done; wait
read a5 aw < <(lim); printf '%s\t枠（後）\t-\t5時間 %s%%・週 %s%%\t-\n' "$(date +%T)" $a5 $aw >> $LOG; echo "5h $b5->$a5 week $bw->$aw"
