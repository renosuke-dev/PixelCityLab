# 候補の比較画像を1枚にまとめる（2026-12-07 Phase 2 塊A。構想メモ 5-2 の⑦）。
# 入力：Pipeline/candidates/<注文>/captures/metrics.json と撮影の画像（Unity の CandidatePreview.Capture が出す）
# 出力：光ごとに1枚。上段＝L2の画面（1280×720、等倍）を候補の数だけ横に並べる。下段＝外壁の同じ箇所（黄色の枠）を4倍に拡大。
#       検査（整形の道具）と、見え方（Unity上の明暗）の警告を文字で添える。
# 使い方：powershell -ExecutionPolicy Bypass -File Pipeline/tools/compose_compare.ps1 -Order wall_brick_02 -OutPrefix Captures/20261207_比較_外壁レンガ
# 注意：PowerShell の変数名は大文字と小文字を区別しない。名前がぶつからないようにしている。
param(
    [Parameter(Mandatory = $true)][string]$Order,
    [Parameter(Mandatory = $true)][string]$OutPrefix,
    [int]$Zoom = 4
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$repoRoot = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$capDir = Join-Path $repoRoot "Pipeline\candidates\$Order\captures"
$metricsJson = [System.IO.File]::ReadAllText((Join-Path $capDir 'metrics.json'), [System.Text.Encoding]::UTF8) | ConvertFrom-Json
$outputs = @()

foreach ($lightInfo in $metricsJson.lights) {
    $shotList = @($lightInfo.shots)
    $nShots = $shotList.Count
    $shotW = 1280; $shotH = 720
    $titleH = 64; $labelH = 44; $zoomLabelH = 36; $footH = 250; $gap = 8
    $canvasW = $nShots * $shotW + ($nShots - 1) * $gap
    $canvasH = $titleH + $labelH + $shotH + $zoomLabelH + $shotH + $footH
    $canvas = New-Object System.Drawing.Bitmap($canvasW, $canvasH)
    $gfx = [System.Drawing.Graphics]::FromImage($canvas)
    $gfx.InterpolationMode = [System.Drawing.Drawing2D.InterpolationMode]::NearestNeighbor
    $gfx.PixelOffsetMode = [System.Drawing.Drawing2D.PixelOffsetMode]::Half
    $gfx.TextRenderingHint = [System.Drawing.Text.TextRenderingHint]::AntiAliasGridFit
    $gfx.Clear([System.Drawing.Color]::FromArgb(28, 28, 30))
    $fontTitle = New-Object System.Drawing.Font('Yu Gothic UI', 20, [System.Drawing.FontStyle]::Bold)
    $fontLabel = New-Object System.Drawing.Font('Yu Gothic UI', 16, [System.Drawing.FontStyle]::Bold)
    $fontBody = New-Object System.Drawing.Font('Yu Gothic UI', 13)
    $brushWhite = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(235, 235, 235))
    $brushGray = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(170, 170, 170))
    $brushWarn = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(255, 196, 64))
    $penCrop = New-Object System.Drawing.Pen([System.Drawing.Color]::FromArgb(255, 230, 40), 2)

    $titleText = "$($metricsJson.title)（注文 $($metricsJson.order)）　光：$($lightInfo.light)　カメラ：$($metricsJson.camera)　風：$($metricsJson.wind)"
    $gfx.DrawString($titleText, $fontTitle, $brushWhite, 12, 14)

    for ($col = 0; $col -lt $nShots; $col++) {
        $shotInfo = $shotList[$col]
        $colX = $col * ($shotW + $gap)
        $labelText = if ($shotInfo.id -eq 'current') { "今の採用品（$($metricsJson.target)）" } else { "$($shotInfo.label)" }
        $gfx.DrawString($labelText, $fontLabel, $brushWhite, $colX + 8, $titleH + 6)
        $shotBmp = [System.Drawing.Bitmap]::FromFile((Join-Path $capDir $shotInfo.file))
        $gfx.DrawImage($shotBmp, (New-Object System.Drawing.Rectangle($colX, ($titleH + $labelH), $shotW, $shotH)), 0, 0, $shotW, $shotH, [System.Drawing.GraphicsUnit]::Pixel)
        # 拡大する箇所（metrics の枠は、画像の左上からの座標）
        $cropRect = New-Object System.Drawing.Rectangle($lightInfo.cropX, $lightInfo.cropY, $lightInfo.cropW, $lightInfo.cropH)
        $gfx.DrawRectangle($penCrop, $colX + $cropRect.X, $titleH + $labelH + $cropRect.Y, $cropRect.Width, $cropRect.Height)
        $zoomY = $titleH + $labelH + $shotH + $zoomLabelH
        # PowerShell では , が * より先に結び付くので、掛け算は括弧に入れる
        $zoomW = [int]($cropRect.Width * $Zoom); $zoomH = [int]($cropRect.Height * $Zoom)
        $gfx.DrawImage($shotBmp, [System.Drawing.Rectangle]::new([int]$colX, [int]$zoomY, $zoomW, $zoomH), $cropRect.X, $cropRect.Y, $cropRect.Width, $cropRect.Height, [System.Drawing.GraphicsUnit]::Pixel)
        $shotBmp.Dispose()
        $gfx.DrawString("下段：上の黄色の枠（$($cropRect.Width)×$($cropRect.Height)画素）を${Zoom}倍に拡大（ぼかしなし）", $fontBody, $brushGray, $colX + 8, $titleH + $labelH + $shotH + 8)

        # 添える文字
        $footY = $zoomY + $cropRect.Height * $Zoom + 10
        $st = $shotInfo.stats
        $inspectText = if ($shotInfo.pass) { '検査（整形の道具）：合格' } else { '検査（整形の道具）：不合格' }
        $gfx.DrawString($inspectText, $fontLabel, $brushWhite, $colX + 8, $footY)
        $lineY = $footY + 34
        foreach ($w in @($shotInfo.inspectWarnings)) {
            if ($w) { $gfx.DrawString("警告（検査）：$w", $fontBody, $brushWarn, $colX + 8, $lineY); $lineY += 26 }
        }
        $numText = ('対象の部分の画面の明るさ：平均 {0:0.0}、明暗の幅 {1:0.0}、細かな明暗 {2:0.00}（画素 {3}）' -f $st.mean, $st.range, $st.local, $st.pixels)
        $gfx.DrawString($numText, $fontBody, $brushGray, $colX + 8, $lineY); $lineY += 26
        if ($shotInfo.id -ne 'current') {
            $baseStats = $shotList[0].stats
            $ratioText = ('今の採用品との比：平均 {0:0.00} 倍、明暗の幅 {1:0.00} 倍、細かな明暗 {2:0.00} 倍' -f ($st.mean / $baseStats.mean), ($st.range / $baseStats.range), ($st.local / $baseStats.local))
            $gfx.DrawString($ratioText, $fontBody, $brushGray, $colX + 8, $lineY); $lineY += 26
            $viewWarns = @($shotInfo.viewWarnings | Where-Object { $_ })
            if ($viewWarns.Count -eq 0) { $gfx.DrawString("見え方の警告：なし（しきい値：$($metricsJson.thresholds)）", $fontBody, $brushGray, $colX + 8, $lineY); $lineY += 26 }
            foreach ($vw in $viewWarns) { $gfx.DrawString("警告（見え方）：$vw", $fontBody, $brushWarn, $colX + 8, $lineY); $lineY += 26 }
        }
    }
    $legend = "対象の部分：$($metricsJson.region)（黒と白に塗り替えて2回撮った差から求めた範囲）。明るさは画面の値（0〜255）。明暗の幅＝下から10%と90%の差。細かな明暗＝となりの画素との明るさの差の平均。見え方の警告は合否にしない"
    $gfx.DrawString($legend, $fontBody, $brushGray, 8, $canvasH - 32)
    $outPath = Join-Path $repoRoot ("{0}_{1}.png" -f $OutPrefix, $lightInfo.light)
    $canvas.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
    $gfx.Dispose(); $canvas.Dispose()
    $outputs += $outPath
}
$outputs
