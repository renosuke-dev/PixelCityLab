# 画像を格子に並べて1枚にする（2026-12-07 Phase 2 塊C。自然物の一覧、風のコマ）。
# 入力：JSON（cells の配列。file＝画像、label＝下に書く文字、empty＝空欄の理由）。各画像は中央の cropW×cropH を等倍で切り出す（拡大しない）。
# 2026-12-07 追加：scale（整数。中央の cropW÷scale × cropH÷scale を、ぼかさずに scale 倍に拡大）、セルごとの offsetX・offsetY（切り出す位置を、元の画像の画素でずらす）。
# 2026-12-08 追加：shrink（整数。中央の cropW×shrink × cropH×shrink を、1／shrink に縮める。最近傍。全体を小さく並べるとき）。
# 使い方：powershell -ExecutionPolicy Bypass -File Pipeline/tools/compose_grid.ps1 -Spec 一覧.json -Out Captures/xxx.png
param(
    [Parameter(Mandatory = $true)][string]$Spec,
    [Parameter(Mandatory = $true)][string]$Out
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
$specJson = [System.IO.File]::ReadAllText($Spec, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
$cols = [int]$specJson.cols; $cropW = [int]$specJson.cropW; $cropH = [int]$specJson.cropH
$scaleK = 1; if ($specJson.scale) { $scaleK = [int]$specJson.scale }
$shrinkK = 1; if ($specJson.shrink) { $shrinkK = [int]$specJson.shrink }
$srcW = [int]($cropW * $shrinkK / $scaleK); $srcH = [int]($cropH * $shrinkK / $scaleK)
$cellList = @($specJson.cells)
$rowsN = [Math]::Ceiling($cellList.Count / $cols)
$labelH = 34; $titleH = 56; $footH = 40; $gapPx = 6
$canvasW = $cols * $cropW + ($cols - 1) * $gapPx
$canvasH = $titleH + $rowsN * ($cropH + $labelH + $gapPx) + $footH
$canvas = New-Object System.Drawing.Bitmap([int]$canvasW, [int]$canvasH)
$gfx = [System.Drawing.Graphics]::FromImage($canvas)
$gfx.InterpolationMode = 'NearestNeighbor'; $gfx.PixelOffsetMode = 'Half'; $gfx.TextRenderingHint = 'AntiAliasGridFit'
$gfx.Clear([System.Drawing.Color]::FromArgb(28, 28, 30))
$fontTitle = New-Object System.Drawing.Font('Yu Gothic UI', 17, [System.Drawing.FontStyle]::Bold)
$fontLabel = New-Object System.Drawing.Font('Yu Gothic UI', 13, [System.Drawing.FontStyle]::Bold)
$fontBody = New-Object System.Drawing.Font('Yu Gothic UI', 11)
$brushWhite = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(235, 235, 235))
$brushGray = New-Object System.Drawing.SolidBrush([System.Drawing.Color]::FromArgb(170, 170, 170))
$gfx.DrawString([string]$specJson.title, $fontTitle, $brushWhite, 10, 12)
for ($k = 0; $k -lt $cellList.Count; $k++) {
    $cellInfo = $cellList[$k]
    $cx = ($k % $cols) * ($cropW + $gapPx)
    $cy = $titleH + [Math]::Floor($k / $cols) * ($cropH + $labelH + $gapPx)
    if ($cellInfo.file) {
        $bmp = [System.Drawing.Bitmap]::FromFile([string]$cellInfo.file)
        $sx = [int](($bmp.Width - $srcW) / 2); $sy = [int](($bmp.Height - $srcH) / 2)
        if ($cellInfo.offsetX) { $sx += [int]$cellInfo.offsetX }
        if ($cellInfo.offsetY) { $sy += [int]$cellInfo.offsetY }
        $gfx.DrawImage($bmp, [System.Drawing.Rectangle]::new([int]$cx, [int]$cy, $cropW, $cropH), $sx, $sy, $srcW, $srcH, [System.Drawing.GraphicsUnit]::Pixel)
        $bmp.Dispose()
    } else {
        $gfx.DrawString([string]$cellInfo.empty, $fontBody, $brushGray, [System.Drawing.RectangleF]::new([float]($cx + 10), [float]($cy + 10), [float]($cropW - 20), [float]($cropH - 20)))
    }
    $gfx.DrawString([string]$cellInfo.label, $fontLabel, $brushWhite, $cx + 4, $cy + $cropH + 4)
}
$gfx.DrawString([string]$specJson.note, $fontBody, $brushGray, 10, $canvasH - 30)
$canvas.Save($Out, [System.Drawing.Imaging.ImageFormat]::Png)
$gfx.Dispose(); $canvas.Dispose()
$Out
