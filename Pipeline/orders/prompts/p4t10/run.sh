#!/bin/bash
# 2027-01-03 Phase 4 試し10：Codex の原案（生成だけ。写しは Claude Code）。種類ごとに 1つの処理で、同時に出す。週の枠 55% で止める。
#   bash run.sh <版の後ろ（""、b）> <種類>...
cd "C:/Users/zgmfx/Claude/Projects/PixelCityLab"; P=Pipeline/orders/prompts/p4t10; SUF=$1; shift; LOG=$P/codex_log.tsv
LIMD=/c/Users/zgmfx/AppData/Local/Temp/claude/s/312826228811/scratchpad
lim() { (cd $LIMD && timeout 60 node limits.mjs 2>/dev/null) | node -e 'let s="";process.stdin.on("data",d=>s+=d).on("end",()=>{try{const j=JSON.parse(s.slice(s.indexOf("{"))).rateLimits;console.log(j.primary.usedPercent+" "+j.secondary.usedPercent)}catch(e){console.log("? ?")}})'; }
[ -f $LOG ] || printf 'time\tname\tsec\tsource\tdest\tstatus\n' > $LOG
read b5 bw < <(lim); printf '%s\t枠（前）\t-\t5時間 %s%%\t週 %s%%\t-\n' "$(date +%T)" $b5 $bw >> $LOG
if [ "$bw" = "?" ] || [ "$bw" -ge 55 ]; then echo "STOP weekly $bw"; exit 0; fi
one() { local n=$1 t0=$(date +%s) dest="SourceArt/テクスチャ原案/p4t10-$1$SUF-codex-20270103.png"; [ -f "$dest" ] && { echo "skip $n"; return; }
  timeout 400 codex exec --skip-git-repo-check -s read-only --json -o $P/$n$SUF.last.txt - < $P/$n$SUF.txt > $P/$n$SUF.jsonl 2> $P/$n$SUF.err
  local th=$(grep -o '"thread_id":"[^"]*"' $P/$n$SUF.jsonl | head -1 | cut -d'"' -f4) src; src=$(ls -t /c/Users/zgmfx/.codex/generated_images/$th/*.png 2>/dev/null | head -1); local st=生成なし; [ -n "$th" ] && [ -n "$src" ] && cp -n "$src" "$dest" && st=保存
  printf '%s\t%s\t%s\t%s\t%s\t%s\n' "$(date +%T)" $n$SUF $(( $(date +%s)-t0 )) "$src" "$dest" $st >> $LOG; echo "$n$SUF $st $(( $(date +%s)-t0 ))s"; }
for n in "$@"; do one $n & done; wait
read a5 aw < <(lim); printf '%s\t枠（後）\t-\t5時間 %s%%\t週 %s%%\t-\n' "$(date +%T)" $a5 $aw >> $LOG; echo "5h $b5->$a5 week $bw->$aw"
