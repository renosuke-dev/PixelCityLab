# 素材の候補を、注文から比較画像まで通す（2026-12-07 Phase 2 塊A。構想メモ 5-1 の②〜⑦）。
#   1. 整形・検査・ノーマルマップ（pixelpipe order）        … Pipeline/candidates/<注文>/
#   2. 仮の取り込み（Unity：CandidatePreview.Prepare）       … Assets/PixelCity/*/Candidates/、Scenes/Candidates/Preview_<注文>.unity
#   3. 撮影と見え方の数値（Unity：CandidatePreview.Capture） … Pipeline/candidates/<注文>/captures/
#   4. 見え方を台帳へ（pixelpipe view）                     … Pipeline/ledger.csv
#   5. 比較画像（compose_compare.ps1）                      … Captures/<日付>_比較_<名前>_<光>.png
# 本人が選んだあとの反映は、別に：.\Pipeline\pixelpipe.cmd promote <注文> <候補>
# 前提：Unity エディタでこのプロジェクトが開いていて、再生中でないこと。Unity CLI（unity）が使えること。
# 使い方：powershell -ExecutionPolicy Bypass -File Pipeline/tools/compare.ps1 -Order wall_brick_02 -Name 外壁レンガ
param(
    [Parameter(Mandatory = $true)][string]$Order,
    [Parameter(Mandatory = $true)][string]$Name
)
$ErrorActionPreference = 'Stop'
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
Push-Location $repoRoot
try {
    & "$repoRoot\Pipeline\pixelpipe.cmd" order $Order
    if ($LASTEXITCODE -ne 0) { throw "pixelpipe order が失敗しました" }
    foreach ($step in @('Prepare', 'Capture')) {
        # Windows PowerShell 5.1 は、外部コマンドへ渡す引数の中の " を消すので、C# は一時ファイルに書いて渡す
        $codeFile = Join-Path ([System.IO.Path]::GetTempPath()) "pixelcity_candidate_$step.cs"
        [System.IO.File]::WriteAllText($codeFile, "return PixelCity.EditorTools.CandidatePreview.$step(""$Order"");", (New-Object System.Text.UTF8Encoding($false)))
        & unity command script eval --project-path $repoRoot --caller plugin --skill unity-pipeline --file $codeFile --timeout 600
        Remove-Item $codeFile -ErrorAction SilentlyContinue
        if ($LASTEXITCODE -ne 0) { throw "Unity の $step が失敗しました" }
    }
    & "$repoRoot\Pipeline\pixelpipe.cmd" view $Order
    $stamp = Get-Date -Format 'yyyyMMdd'
    & "$PSScriptRoot\compose_compare.ps1" -Order $Order -OutPrefix "Captures/${stamp}_比較_${Name}"
}
finally { Pop-Location }
