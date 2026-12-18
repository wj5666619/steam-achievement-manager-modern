# 生成「概念示意图」截图：不包含任何真实游戏名 / 库数量 / 个人信息。
# 用 System.Drawing 按真实窗口的配色与布局画一遍，文字用的是占位名（示例游戏 A…）。
Add-Type -AssemblyName System.Drawing

$out = "D:\myq\EN相目\steam成就\SAM-Modern\docs\preview"
$Pal = @{
    bg     = [Drawing.ColorTranslator]::FromHtml("#0d1218")
    panel  = [Drawing.ColorTranslator]::FromHtml("#131a22")
    line   = [Drawing.ColorTranslator]::FromHtml("#23303c")
    text   = [Drawing.ColorTranslator]::FromHtml("#e7eef6")
    dim    = [Drawing.ColorTranslator]::FromHtml("#9db0c2")
    accent = [Drawing.ColorTranslator]::FromHtml("#4fa3ff")
    head   = [Drawing.ColorTranslator]::FromHtml("#101720")
    row2   = [Drawing.ColorTranslator]::FromHtml("#151d26")
    sel    = [Drawing.ColorTranslator]::FromHtml("#1d2b3a")
    ok     = [Drawing.ColorTranslator]::FromHtml("#5ad19a")
    warn   = [Drawing.ColorTranslator]::FromHtml("#f0b455")
    bad    = [Drawing.ColorTranslator]::FromHtml("#ef7b7b")
}

function New-Bitmap([int]$w, [int]$h) {
    $bmp = New-Object Drawing.Bitmap($w, $h)
    $g = [Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
    $g.TextRenderingHint = [Drawing.Text.TextRenderingHint]::ClearTypeGridFit
    $g.Clear($Pal.bg)
    return @{ Bitmap = $bmp; Graphics = $g }
}

function F([string]$name, [single]$size, [string]$style = "Regular") {
    return New-Object Drawing.Font($name, $size, [Drawing.FontStyle]::$style, [Drawing.GraphicsUnit]::Pixel)
}

function T($g, [string]$text, $font, $color, [single]$x, [single]$y, [single]$w = 0) {
    if ($null -eq $color) { Write-Host ("NULLCOLOR: " + $text); $color = [Drawing.Color]::White }
    $brush = New-Object Drawing.SolidBrush($color)
    if ($w -gt 0) {
        $fmt = New-Object Drawing.StringFormat
        $fmt.Trimming = [Drawing.StringTrimming]::EllipsisCharacter
        $g.DrawString($text, $font, $brush, (New-Object Drawing.RectangleF($x, $y, $w, 40)), $fmt)
    } else {
        $g.DrawString($text, $font, $brush, $x, $y)
    }
    $brush.Dispose()
}

function Box($g, $rect, $fill, $stroke = $null, [int]$radius = 8) {
    if ($radius -le 0) {
        if ($null -ne $fill) { $b = New-Object Drawing.SolidBrush($fill); $g.FillRectangle($b, $rect); $b.Dispose() }
        if ($null -ne $stroke) { $p = New-Object Drawing.Pen($stroke, 1); $g.DrawRectangle($p, $rect); $p.Dispose() }
        return
    }

    $path = New-Object Drawing.Drawing2D.GraphicsPath
    $d = $radius * 2
    $path.AddArc($rect.X, $rect.Y, $d, $d, 180, 90)
    $path.AddArc($rect.Right - $d, $rect.Y, $d, $d, 270, 90)
    $path.AddArc($rect.Right - $d, $rect.Bottom - $d, $d, $d, 0, 90)
    $path.AddArc($rect.X, $rect.Bottom - $d, $d, $d, 90, 90)
    $path.CloseFigure()
    if ($null -ne $fill) { $b = New-Object Drawing.SolidBrush($fill); $g.FillPath($b, $path); $b.Dispose() }
    if ($null -ne $stroke) { $p = New-Object Drawing.Pen($stroke, 1); $g.DrawPath($p, $path); $p.Dispose() }
    $path.Dispose()
}

function Window-Chrome($g, [int]$w, [string]$title, [string]$subtitle = $null) {
    $g.Clear($Pal.bg)
    Box $g (New-Object Drawing.Rectangle(0, 0, $w, 34)) $Pal.head $null 0
    T $g $title (F "Segoe UI" 12.5) $Pal.dim 14 9
    T $g "—" (F "Segoe UI" 12) $Pal.dim ($w - 96) 8
    T $g "▢" (F "Segoe UI" 11) $Pal.dim ($w - 66) 9
    T $g "✕" (F "Segoe UI" 12) $Pal.dim ($w - 36) 8
    if ($subtitle) { T $g $subtitle (F "Microsoft YaHei" 13 "Bold") $Pal.text 24 52 }
}

# ---------------------------------------------------------------- 批量窗口（扫描完 / 跑完）
function Draw-Batch([string]$file, [bool]$withResults) {
    $w = 736; $h = 566
    $c = New-Bitmap $w $h
    $g = $c.Graphics
    Window-Chrome $g $w "Steam Achievement Manager 8.8 · 全库一键解锁"
    T $g "全库一键解锁" (F "Microsoft YaHei" 17 "Bold") $Pal.text 24 50
    T $g "逐款解锁 Steam 允许的成就；受保护、没有数据的自动跳过，8 路并发跑完整库。" (F "Microsoft YaHei" 12) $Pal.dim 24 80
    Box $g (New-Object Drawing.Rectangle(600, 52, 96, 26)) $Pal.panel $Pal.line 6
    T $g "简体中文" (F "Microsoft YaHei" 11) $Pal.dim 612 57

    # 表头
    Box $g (New-Object Drawing.Rectangle(24, 108, 672, 30)) $Pal.panel $null 0
    T $g "游戏" (F "Microsoft YaHei" 11.5) $Pal.dim 36 114
    T $g "结果" (F "Microsoft YaHei" 11.5) $Pal.dim 420 114

    $names = @("示例游戏 A", "示例游戏 B", "示例游戏 C", "示例游戏 D", "示例游戏 E", "示例游戏 F", "示例游戏 G", "示例游戏 H", "示例游戏 I")
    $results = @("解锁 12 项", "受保护，已跳过", "解锁 5 项", "失败：exit 1", "解锁 21 项", "没有成就数据，已跳过", "解锁 3 项", "解锁 8 项", "解锁 16 项")
    $colors = @($Pal.ok, $Pal.warn, $Pal.ok, $Pal.bad, $Pal.ok, $Pal.dim, $Pal.ok, $Pal.ok, $Pal.ok)

    for ($i = 0; $i -lt $names.Count; $i++) {
        $y = 138 + $i * 29
        $fill = if ($i -eq 0) { $Pal.sel } else { if ($i % 2 -eq 0) { $Pal.row2 } else { $Pal.bg } }
        Box $g (New-Object Drawing.Rectangle(24, $y, 672, 29)) $fill $null 0
        T $g $names[$i] (F "Microsoft YaHei" 11.5) $Pal.text 36 ($y + 5)
        if ($withResults) { T $g $results[$i] (F "Microsoft YaHei" 11.5) $colors[$i] 420 ($y + 5) }
    }

    # 进度条
    Box $g (New-Object Drawing.Rectangle(24, 418, 672, 6)) $Pal.panel $null 3
    Box $g (New-Object Drawing.Rectangle(24, 418, $(if ($withResults) { 672 } else { 120 }), 6)) $Pal.accent $null 3

    # 状态 + 复选框行
    T $g $(if ($withResults) { "完成：6 款解锁 · 1 跳过 · 1 失败 · 共 65 项" } else { "找到示例库里的 9 款游戏" }) (F "Microsoft YaHei" 11) $Pal.dim 24 432
    Box $g (New-Object Drawing.Rectangle(316, 434, 12, 12)) $null $Pal.dim 2
    T $g "只扫有成就的" (F "Microsoft YaHei" 11) $Pal.dim 336 431
    Box $g (New-Object Drawing.Rectangle(486, 434, 12, 12)) $Pal.accent $null 2
    T $g "跳过已知无成就" (F "Microsoft YaHei" 11) $Pal.dim 506 431

    # 按钮两行
    Box $g (New-Object Drawing.Rectangle(24, 460, 168, 40)) $Pal.accent $null 9
    T $g "开始解锁" (F "Microsoft YaHei" 12.5 "Bold") ([Drawing.ColorTranslator]::FromHtml("#06121f")) 58 471
    Box $g (New-Object Drawing.Rectangle(204, 460, 120, 40)) $Pal.panel $Pal.line 9
    T $g "停止" (F "Microsoft YaHei" 12) $Pal.dim 252 471
    Box $g (New-Object Drawing.Rectangle(336, 460, 148, 40)) $Pal.panel $Pal.line 9
    T $g "只重试失败" (F "Microsoft YaHei" 12) $Pal.dim 368 471
    Box $g (New-Object Drawing.Rectangle(496, 460, 148, 40)) $Pal.panel $Pal.line 9
    T $g "打开报告" (F "Microsoft YaHei" 12) $Pal.dim 538 471

    Box $g (New-Object Drawing.Rectangle(24, 512, 168, 40)) $Pal.panel $Pal.line 9
    T $g "撤销本次解锁" (F "Microsoft YaHei" 12) $Pal.dim 44 523
    Box $g (New-Object Drawing.Rectangle(568, 512, 128, 40)) $Pal.panel $Pal.line 9
    T $g "关闭" (F "Microsoft YaHei" 12) $Pal.text 618 523

    $c.Bitmap.Save($file, [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $c.Bitmap.Dispose()
    "wrote $file"
}

# ---------------------------------------------------------------- 选择器（封面网格，占位）
function Draw-Picker([string]$file) {
    $w = 1100; $h = 640
    $c = New-Bitmap $w $h
    $g = $c.Graphics
    Window-Chrome $g $w "Steam Achievement Manager 8.8 · 选一个游戏…任何游戏…"
    T $g "刷新游戏" (F "Microsoft YaHei" 12) $Pal.dim 24 48
    Box $g (New-Object Drawing.Rectangle(196, 44, 176, 28)) $Pal.panel $Pal.line 7
    T $g "+ 添加游戏" (F "Microsoft YaHei" 12) $Pal.dim 384 48
    T $g "简体中文" (F "Microsoft YaHei" 12) $Pal.dim 620 48
    T $g "筛选" (F "Microsoft YaHei" 12) $Pal.dim 760 48
    Box $g (New-Object Drawing.Rectangle(832, 44, 240, 28)) $Pal.panel $Pal.line 7

    $tiles = @(
        @("#1c3b52", "#2f6f8f"), @("#3b2340", "#7b4a7a"), @("#123a2e", "#2f7a55"), @("#4a2a20", "#8f5a3a"),
        @("#2a2f4a", "#5a6f9f"), @("#402a1c", "#8f6a3a"), @("#1c2f3b", "#3f7a8f"), @("#3b1c28", "#7a4a5f"),
        @("#1f331c", "#4f7a3f"), @("#332a1c", "#7a6a3f"), @("#1c2a3b", "#3f5a8f"), @("#3b2c1c", "#7a5a3f")
    )

    for ($i = 0; $i -lt $tiles.Count; $i++) {
        $col = $i % 4
        $row = [math]::Floor($i / 4)
        $x = 24 + $col * 266
        $y = 92 + $row * 168
        $rect = New-Object Drawing.Rectangle($x, $y, 250, 140)
        $brush = New-Object Drawing.Drawing2D.LinearGradientBrush($rect, [Drawing.ColorTranslator]::FromHtml($tiles[$i][0]), [Drawing.ColorTranslator]::FromHtml($tiles[$i][1]), 45.0)
        $g.FillRectangle($brush, $rect)
        $brush.Dispose()
        $pen = New-Object Drawing.Pen($Pal.line, 1)
        $g.DrawRectangle($pen, $rect)
        $pen.Dispose()
        T $g ("示例封面 " + ("{0:00}" -f ($i + 1))) (F "Microsoft YaHei" 16 "Bold") ([Drawing.Color]::FromArgb(120, 230, 240, 250)) ($x + 18) ($y + 54)
        T $g ("示例游戏 " + ("{0:00}" -f ($i + 1))) (F "Microsoft YaHei" 11) $Pal.dim ($x + 4) ($y + 146)
    }

    T $g "显示示例库里的游戏，共 12 款。" (F "Microsoft YaHei" 11) $Pal.dim 24 606
    $c.Bitmap.Save($file, [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $c.Bitmap.Dispose()
    "wrote $file"
}

# ---------------------------------------------------------------- 管理器（占位成就）
function Draw-Manager([string]$file) {
    $w = 1057; $h = 704
    $c = New-Bitmap $w $h
    $g = $c.Graphics
    Window-Chrome $g $w "Steam Achievement Manager 8.8 · 示例游戏"
    T $g "刷新" (F "Microsoft YaHei" 12) $Pal.dim 40 48
    T $g "重置" (F "Microsoft YaHei" 12) $Pal.dim 140 48
    T $g "简体中文" (F "Microsoft YaHei" 12) $Pal.dim 730 48
    Box $g (New-Object Drawing.Rectangle(880, 44, 150, 30)) $Pal.panel $Pal.line 8
    T $g "提交修改" (F "Microsoft YaHei" 12) $Pal.dim 918 50

    Box $g (New-Object Drawing.Rectangle(18, 92, 122, 34)) $Pal.sel $Pal.accent 8
    T $g "成就" (F "Microsoft YaHei" 12.5 "Bold") $Pal.text 52 99
    T $g "统计数据" (F "Microsoft YaHei" 12) $Pal.dim 176 99

    T $g "锁定" (F "Microsoft YaHei" 12) $Pal.dim 36 148
    T $g "反选" (F "Microsoft YaHei" 12) $Pal.dim 116 148
    T $g "解锁" (F "Microsoft YaHei" 12) $Pal.dim 196 148
    Box $g (New-Object Drawing.Rectangle(300, 140, 148, 32)) $Pal.accent $null 8
    T $g "解锁并保存" (F "Microsoft YaHei" 12) ([Drawing.ColorTranslator]::FromHtml("#06121f")) 318 147
    T $g "显示" (F "Microsoft YaHei" 12) $Pal.dim 480 148
    Box $g (New-Object Drawing.Rectangle(524, 140, 76, 30)) $Pal.panel $Pal.line 7
    T $g "未解锁" (F "Microsoft YaHei" 11.5) $Pal.dim 540 146
    Box $g (New-Object Drawing.Rectangle(608, 140, 76, 30)) $Pal.panel $Pal.line 7
    T $g "已解锁" (F "Microsoft YaHei" 11.5) $Pal.text 624 146
    T $g "筛选" (F "Microsoft YaHei" 12) $Pal.dim 760 148
    Box $g (New-Object Drawing.Rectangle(806, 140, 224, 30)) $Pal.panel $Pal.line 7

    Box $g (New-Object Drawing.Rectangle(14, 184, 1030, 30)) $Pal.panel $null 0
    T $g "名称" (F "Microsoft YaHei" 11.5) $Pal.dim 24 190
    T $g "说明" (F "Microsoft YaHei" 11.5) $Pal.dim 320 190
    T $g "解锁时间" (F "Microsoft YaHei" 11.5) $Pal.dim 942 190

    $items = @(
        @("示例成就 01", "完成示例任务，获得示例奖励。", "2026-01-01 00:00:00", $true),
        @("示例成就 02", "在示例地图里取得一定分数。", "2026-01-02 12:34:56", $true),
        @("示例成就 03", "收集全部示例道具。", "", $false),
        @("示例成就 04", "受保护成就示例（不可修改）。", "", $false),
        @("示例成就 05", "连续登录示例天数。", "2026-01-03 08:00:00", $true),
        @("示例成就 06", "完成示例挑战。", "2026-01-04 19:20:31", $true)
    )

    for ($i = 0; $i -lt $items.Count; $i++) {
        $y = 214 + $i * 30
        $fill = if ($i % 2 -eq 0) { $Pal.row2 } else { $Pal.bg }
        Box $g (New-Object Drawing.Rectangle(14, $y, 1030, 30)) $fill $null 0
        T $g ("☑ " + $items[$i][0]) (F "Microsoft YaHei" 11.5) $Pal.text 24 ($y + 5)
        T $g $items[$i][1] (F "Microsoft YaHei" 11.5) $Pal.dim 320 ($y + 5) 600
        T $g $items[$i][2] (F "Microsoft YaHei" 11.5) $Pal.dim 942 ($y + 5)
    }

    T $g "已读取 6 项成就，其中 1 项受保护。" (F "Microsoft YaHei" 11) $Pal.dim 24 686
    $c.Bitmap.Save($file, [Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $c.Bitmap.Dispose()
    "wrote $file"
}

Draw-Batch (Join-Path $out "batch-scan.png") $false
Draw-Batch (Join-Path $out "batch-run.png") $true
Copy-Item (Join-Path $out "batch-run.png") (Join-Path $out "batch-window.png") -Force
Draw-Picker (Join-Path $out "picker.png")
Draw-Manager (Join-Path $out "manager-window.png")
