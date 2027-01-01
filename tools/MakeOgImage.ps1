# 生成站点分享卡（og:image）：1200x630，与应用同一套深色配色。
# 用法：pwsh -File tools\MakeOgImage.ps1
Add-Type -AssemblyName System.Drawing

$out = Join-Path $PSScriptRoot "..\site\assets\og.png"
$version = (Get-Content (Join-Path $PSScriptRoot "..\site\version.json") -Raw | ConvertFrom-Json).version
$W = 1200; $H = 630

$bmp = New-Object Drawing.Bitmap($W, $H)
$g = [Drawing.Graphics]::FromImage($bmp)
$g.SmoothingMode = [Drawing.Drawing2D.SmoothingMode]::AntiAlias
$g.TextRenderingHint = [Drawing.Text.TextRenderingHint]::ClearTypeGridFit

function Col([string]$hex) { [Drawing.ColorTranslator]::FromHtml($hex) }

# 背景：深色渐变 + 顶部光晕
$rect = New-Object Drawing.Rectangle(0, 0, $W, $H)
$bg = New-Object Drawing.Drawing2D.LinearGradientBrush($rect, (Col "#0B0D10"), (Col "#13161A"), 45.0)
$g.FillRectangle($bg, $rect)
$bg.Dispose()

$glow = New-Object Drawing.Drawing2D.GraphicsPath
$glow.AddEllipse(-260, -420, 900, 700)
$glowBrush = New-Object Drawing.Drawing2D.PathGradientBrush($glow)
$glowBrush.CenterColor = [Drawing.Color]::FromArgb(66, 88, 182, 239)
$glowBrush.SurroundColors = @([Drawing.Color]::FromArgb(0, 88, 182, 239))
$g.FillPath($glowBrush, $glow)
$glowBrush.Dispose(); $glow.Dispose()

$glow2 = New-Object Drawing.Drawing2D.GraphicsPath
$glow2.AddEllipse(760, 380, 700, 520)
$b2 = New-Object Drawing.Drawing2D.PathGradientBrush($glow2)
$b2.CenterColor = [Drawing.Color]::FromArgb(36, 46, 134, 194)
$b2.SurroundColors = @([Drawing.Color]::FromArgb(0, 46, 134, 194))
$g.FillPath($b2, $glow2)
$b2.Dispose(); $glow2.Dispose()

# 左侧竖条
$bar = New-Object Drawing.SolidBrush((Col "#58B6EF"))
$g.FillRectangle($bar, 84, 150, 6, 330)
$bar.Dispose()

# 标题
$title = New-Object Drawing.Font("Microsoft YaHei", 52, [Drawing.FontStyle]::Bold, [Drawing.GraphicsUnit]::Pixel)
$sub = New-Object Drawing.Font("Microsoft YaHei", 27, [Drawing.FontStyle]::Regular, [Drawing.GraphicsUnit]::Pixel)
$small = New-Object Drawing.Font("Microsoft YaHei", 21, [Drawing.FontStyle]::Regular, [Drawing.GraphicsUnit]::Pixel)
$chip = New-Object Drawing.Font("Microsoft YaHei", 20, [Drawing.FontStyle]::Bold, [Drawing.GraphicsUnit]::Pixel)

$white = New-Object Drawing.SolidBrush([Drawing.Color]::White)
$dim = New-Object Drawing.SolidBrush((Col "#9BA8B2"))
$accent = New-Object Drawing.SolidBrush((Col "#58B6EF"))
$ok = New-Object Drawing.SolidBrush((Col "#46C77A"))

$g.DrawString("Steam Achievement Manager", $title, $white, 118, 152)
$g.DrawString("现代翻新版 · .NET 10 单文件 · 深色界面", $sub, $accent, 122, 236)
$g.DrawString("整库一键解锁 · 受保护成就自动跳过 · 断点续跑 · 解锁可撤销", $small, $dim, 122, 292)
$g.DrawString("简中 / English / Français / Русский / Español", $small, $dim, 122, 332)

# 底部信息条
$pill = New-Object Drawing.Drawing2D.GraphicsPath
$pill.AddArc(122, 412, 28, 28, 180, 90)
$pill.AddArc(122 + 268 - 28, 412, 28, 28, 270, 90)
$pill.AddArc(122 + 268 - 28, 412 + 44 - 28, 28, 28, 0, 90)
$pill.AddArc(122, 412 + 44 - 28, 28, 28, 90, 90)
$pill.CloseFigure()
$pillFill = New-Object Drawing.SolidBrush([Drawing.Color]::FromArgb(36, 46, 134, 194))
$g.FillPath($pillFill, $pill)
$pillFill.Dispose(); $pill.Dispose()
$g.DrawString("v$version", $chip, $ok, 152, 421)

$repo = "github.com/wj5666619/steam-achievement-manager-modern"
$g.DrawString($repo, $small, $dim, 122, 520)

# 右下角图标块
$iconPath = Join-Path $PSScriptRoot "..\site\assets\logo.png"
if (Test-Path $iconPath) {
    $icon = [Drawing.Image]::FromFile((Resolve-Path $iconPath))
    $g.InterpolationMode = [Drawing.Drawing2D.InterpolationMode]::HighQualityBicubic
    $g.DrawImage($icon, 900, 150, 190, 190)
    $icon.Dispose()
}

$g.Dispose()
$bmp.Save($out, [Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose()
"wrote $out  ({0:N0} KB)" -f ((Get-Item $out).Length / 1KB)
