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
    @("现代翻新版 $old", "现代翻新版 $Version")
)

Replace-InFile "site\en.html" @(
    @("v$old", "v$Version")
)

# 其余语种页面（en / fr / ru / es）：下载按钮与三个包名一起换
foreach ($page in @("en.html", "fr.html", "ru.html", "es.html")) {
    Replace-InFile "site\$page" @(
        @("v$old", "v$Version"),
        @("SAM-Modern-$old-", "SAM-Modern-$Version-")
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
