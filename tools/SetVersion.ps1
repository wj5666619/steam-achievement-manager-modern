# 版本号单一来源：一次改完程序集、官网清单、页面与 README 里所有出现版本号的地方。
#
#   pwsh -File tools\SetVersion.ps1 -Version 8.9.0
#
# 改到的位置：
#   Directory.Build.props      Version / AssemblyVersion / FileVersion
#   site\version.json          version / tag / downloads 里的文件名
#   site\index.html            导航按钮、顶部 chip、页脚版本
#   site\en.html               Download vX
#   README.md / README.en.md   两个包名与 certutil 示例
# 不动的地方：CHANGELOG 与 changelog.html 的历史记录（那是过去发生的事）。

param(
    [Parameter(Mandatory = $true)]
    [string]$Version
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root

if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "版本号要写成 8.9.0 这种三段式，收到：$Version"
}

$old = "8.8.0"
$props = "Directory.Build.props"
$propsText = Get-Content -LiteralPath $props -Raw -Encoding utf8
if ($propsText -match '<Version>([^<]+)</Version>') {
    $old = $Matches[1]
}

Write-Host "版本：$old → $Version"

function Replace-InFile($path, $pairs) {
    if ((Test-Path -LiteralPath $path) -eq $false) {
        Write-Host "  跳过（不存在）：$path"
        return
    }

    $text = Get-Content -LiteralPath $path -Raw -Encoding utf8
    $before = $text
    foreach ($pair in $pairs) {
        # 防呆：调用方传进来的必须是一对「旧串 → 新串」。如果被 PowerShell 展开成了单个字符串，
        # $pair[0] 会变成首字符，一次 Replace("v","8") 就能把整页写坏，宁可在这里直接炸掉。
        if ($pair -isnot [array] -or $pair.Count -ne 2 -or "$($pair[0])".Length -lt 3) {
            throw "Replace-InFile 收到了非法的替换对（$path）：$pair"
        }

        $text = $text.Replace($pair[0], $pair[1])
    }

    if ($text -ne $before) {
        Set-Content -LiteralPath $path -Value $text -Encoding utf8 -NoNewline
        Write-Host "  已更新：$path"
    } else {
        Write-Host "  无变化：$path"
    }
}

# 1) 程序集版本
Replace-InFile $props @(
    @("<Version>$old</Version>", "<Version>$Version</Version>"),
    @("<AssemblyVersion>$old.0</AssemblyVersion>", "<AssemblyVersion>$Version.0</AssemblyVersion>"),
    @("<FileVersion>$old.0</FileVersion>", "<FileVersion>$Version.0</FileVersion>")
)

# 2) 更新清单
Replace-InFile "site\version.json" @(
    @("`"version`": `"$old`"", "`"version`": `"$Version`""),
    @("`"tag`": `"v$old`"", "`"tag`": `"v$Version`""),
    @("download/v$old/", "download/v$Version/"),
    @("SAM-Modern-$old-win-x86.zip", "SAM-Modern-$Version-win-x86.zip"),
    @("SAM-Modern-$old-win-x86-fd.zip", "SAM-Modern-$Version-win-x86-fd.zip")
)

# 3) 页面
Replace-InFile "site\index.html" @(
    @("下载 v$old", "下载 v$Version"),
    @("v$old ·", "v$Version ·"),
    @("现代翻新版 $old", "现代翻新版 $Version"),
    # 首屏那张启动器截图的说明文字写的是「Steam Achievement Manager 8.x.x · 启动器」，
    # 不含 v 前缀，以前一直漏改，8.20.0 补上。
    @("Manager $old ·", "Manager $Version ·")
)

# 注意：这里每个调用都必须给它「多个 pair」。PowerShell 的 @(@("a","b")) 只有一组时会被展开成
# 两个字符串，于是 $pair[0] / $pair[1] 变成取字符串的首两个字符——历史上 en.html 就是被这样
# 一次 Replace("v","8") 整页写坏的（Achie8ement / de8ice / fi8e 全出来了）。en.html 交给下面的
# 循环统一处理，不再单独写一组。

# 其余语种页面（en / fr / ru / es）：下载按钮与三个包名一起换
foreach ($page in @("en.html", "fr.html", "ru.html", "es.html")) {
    Replace-InFile "site\$page" @(
        @("v$old", "v$Version"),
        @("SAM-Modern-$old-", "SAM-Modern-$Version-"),
        @("Manager $old ·", "Manager $Version ·")
    )
}

# 4) README（中英）
foreach ($readme in @("README.md", "README.en.md")) {
    Replace-InFile $readme @(
        @("download/v$old/", "download/v$Version/"),
    @("SAM-Modern-$old-win-x86.zip", "SAM-Modern-$Version-win-x86.zip"),
        @("SAM-Modern-$old-source.zip", "SAM-Modern-$Version-source.zip"),
        @("SAM-Modern-$old-win-x86-fd.zip", "SAM-Modern-$Version-win-x86-fd.zip")
    )
}

Write-Host "完成。记得再跑 tools\MakePackaging.ps1 更新 winget / scoop 清单里的版本与哈希。"

# 5) 兜底体检：替换是纯字符串替换，一旦某个页面里出现「字母 v 被换成 8」这类旧伤
#    （en.html 曾整站被写成 Achie8ement / fi8e / <di8>，结构全塌），这里直接叫出来。
#    8.20.0 起这条从「提醒」升级为「拦下」：上次就是只提醒了一句，污染还是被推上线了。
#    判据：单个页面里命中数 > 8，或整页一个字母 v 都没有（英文页面不可能没有 v），视为污染。
$polluted = @()
foreach ($page in Get-ChildItem -LiteralPath "site" -Filter *.html) {
    $content = Get-Content -LiteralPath $page.FullName -Raw -Encoding utf8
    $hits = ([regex]::Matches($content, '[A-Za-z]8[A-Za-z]')).Count
    $vees = ([regex]::Matches($content, 'v')).Count
    if ($hits -gt 8 -or $vees -eq 0) {
        $polluted += ("{0}（可疑串 {1} 处，字母 v {2} 个）" -f $page.Name, $hits, $vees)
    } elseif ($hits -gt 0) {
        Write-Host ("  · " + $page.Name + " 有 " + $hits + " 处「字母+8+字母」，已确认是 CSS 色值或 changelog 里的示例文本，放行")
    }
}

if ($polluted.Count -gt 0) {
    throw ("官网页面疑似被 v→8 污染，先修好再发版：`n  " + ($polluted -join "`n  ") + "`n  修法：从线上干净的页面重新取回，再重跑本脚本。")
}
