#!/bin/bash
# 2026-12-10 海抜の地形：Codex の原案（生成だけ。写しは Claude Code）。この指示の上限 20枚、週の枠 50% で止める。
cd "C:/Users/zgmfx/Claude/Projects/PixelCityLab"
P=Pipeline/orders/prompts/c4
SUFFIX=sea bash $P/run_a.sh "$@"
