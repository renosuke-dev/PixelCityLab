#!/bin/bash
# 2026-12-10 車の作り直し（塊A）：Codex の原案を順に作る（生成だけ。写しは Claude Code）。週の枠 50% で止める（本人が 2026-12-10 に決めた）。
cd "C:/Users/zgmfx/Claude/Projects/PixelCityLab"
P=Pipeline/orders/prompts/c4
COMP=/c/Users/zgmfx/.claude/plugins/cache/openai-codex/codex/1.0.6/scripts/codex-companion.mjs
LIMD=/c/Users/zgmfx/AppData/Local/Temp/claude/s/909129284453/scratchpad/codex
LOG=$P/codex_log.tsv
[ -f $LOG ] || printf 'name\tstart\tend\tsec\t5h_before\tweek_before\t5h_after\tweek_after\tsource\tdest\tstatus\n' > $LOG
lim() { (cd $LIMD && timeout 90 node limits.mjs 2>/dev/null) | node -e 'let s="";process.stdin.on("data",d=>s+=d).on("end",()=>{try{const j=JSON.parse(s).rateLimits;console.log(j.primary.usedPercent+" "+j.secondary.usedPercent)}catch(e){console.log("? ?")}})'; }
for item in "$@"; do
  name=${item%%:*}; kind=${item##*:}; suffix=${SUFFIX:-car}
  dest="$name-$suffix-codex-$(date +%Y%m%d).png"
  if [ -f "SourceArt/テクスチャ原案/$dest" ]; then echo "skip $name"; continue; fi
  { sed "s#@DEST@#$dest#" $P/_head.txt; cat $P/$name.body; echo; cat $P/_$kind.txt; cat $P/_tail.txt; } > $P/$name.txt
  read b5 bw < <(lim)
  if [ "$bw" = "?" ] || [ "$bw" -ge 50 ]; then printf '%s\t-\t-\t-\t%s\t%s\t-\t-\t-\t-\t週の枠50%%で停止（または読めない）\n' $name $b5 $bw >> $LOG; echo "STOP weekly $bw"; exit 0; fi
  if [ "$b5" -ge 95 ]; then printf '%s\t-\t-\t-\t%s\t%s\t-\t-\t-\t-\t5時間の枠で停止\n' $name $b5 $bw >> $LOG; echo "STOP 5h $b5"; exit 0; fi
  touch $P/.mark; t0=$(date +%s); s0=$(date +%H:%M:%S)
  timeout 600 node $COMP task --json --prompt-file $P/$name.txt > $P/$name.codex.json 2> $P/$name.codex.err
  t1=$(date +%s); s1=$(date +%H:%M:%S)
  src=$(find /c/Users/zgmfx/.codex/generated_images -name "*.png" -newer $P/.mark 2>/dev/null | head -1)
  read a5 aw < <(lim)
  st="生成なし"
  if [ -n "$src" ]; then cp -n "$src" "SourceArt/テクスチャ原案/$dest" && st="保存"; fi
  printf '%s\t%s\t%s\t%s\t%s\t%s\t%s\t%s\t%s\t%s\t%s\n' $name $s0 $s1 $((t1-t0)) $b5 $bw $a5 $aw "$src" "SourceArt/テクスチャ原案/$dest" "$st" >> $LOG
  echo "$name $st $((t1-t0))s 5h $b5->$a5 week $bw->$aw"
done
echo DONE
