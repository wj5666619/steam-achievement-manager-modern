# 从已打好的自包含 zip 生成 winget / scoop 清单（版本、大小、SHA-256 都从文件里读，避免手抄错）。
#
#   pwsh -File tools\MakePackaging.ps1 -Version 8.9.0 -Zip D:\path\SAM-Modern-8.9.0-win-x86.zip
#
# 产物：
#   packaging\winget\manifests\w\wj5666619\SAMModern\<ver>\*.yaml   （可直接提到 microsoft/winget-pkgs）
#   packaging\scoop\sam-modern.json                                 （可直接放进 scoop bucket）

param(
    [Parameter(Mandatory = $true)]
    [string]$Version,
    [Parameter(Mandatory = $true)]
    [string]$Zip
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $PSScriptRoot
Set-Location -LiteralPath $root

if ((Test-Path -LiteralPath $Zip) -eq $false) {
    throw "找不到安装包：$Zip"
}

$file = Get-Item -LiteralPath $Zip
$hash = (Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
$size = $file.Length
$url = "https://github.com/wj5666619/steam-achievement-manager-modern/releases/download/v$Version/" + $file.Name
$repo = "https://github.com/wj5666619/steam-achievement-manager-modern"

$wingetDir = Join-Path $root "packaging\winget\manifests\w\wj5666619\SAMModern\$Version"
New-Item -ItemType Directory -Force -Path $wingetDir | Out-Null

@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.version.1.6.0.schema.json
PackageIdentifier: wj5666619.SAMModern
PackageVersion: $Version
DefaultLocale: zh-CN
ManifestType: version
ManifestVersion: 1.6.0
"@ | Set-Content -LiteralPath (Join-Path $wingetDir "wj5666619.SAMModern.yaml") -Encoding utf8

@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.installer.1.6.0.schema.json
PackageIdentifier: wj5666619.SAMModern
PackageVersion: $Version
Platform:
  - Windows.Desktop
MinimumOSVersion: 10.0.0.0
InstallerType: zip
NestedInstallerType: portable
NestedInstallerFiles:
  - RelativeFilePath: SAM.exe
    PortableCommandAlias: sam
InstallModes:
  - interactive
  - silent
  - silentWithProgress
UpgradeBehavior: install
Installers:
  - Architecture: x86
    InstallerUrl: $url
    InstallerSha256: $($hash.ToUpperInvariant())
    FileSize: $size
ManifestType: installer
ManifestVersion: 1.6.0
"@ | Set-Content -LiteralPath (Join-Path $wingetDir "wj5666619.SAMModern.installer.yaml") -Encoding utf8

@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.locale.1.6.0.schema.json
PackageIdentifier: wj5666619.SAMModern
PackageVersion: $Version
PackageLocale: zh-CN
Publisher: wj5666619
PublisherUrl: $repo
PublisherSupportUrl: https://github.com/wj5666619/steam-achievement-manager-modern/issues
Author: Gibbed (upstream) · wj5666619 (modern rebuild)
PackageName: Steam Achievement Manager 现代翻新版
PackageUrl: https://wj5666619.github.io/steam-achievement-manager-modern/
License: Zlib
LicenseUrl: $repo/blob/main/LICENSE.txt
ShortDescription: Steam 成就管理器：整库一键解锁、断点续跑、解锁可撤销
Description: 基于 gibbed/SteamAchievementManager 的 .NET 10 翻新版，四个窗口合成单个 SAM.exe，支持简中/英/法/俄/西五种语言与应用内更新。
Tags:
  - steam
  - achievement
  - game
ManifestType: locale
ManifestVersion: 1.6.0
"@ | Set-Content -LiteralPath (Join-Path $wingetDir "wj5666619.SAMModern.locale.zh-CN.yaml") -Encoding utf8

@"
# yaml-language-server: `$schema=https://aka.ms/winget-manifest.locale.1.6.0.schema.json
PackageIdentifier: wj5666619.SAMModern
PackageVersion: $Version
PackageLocale: en-US
Publisher: wj5666619
PublisherUrl: $repo
PublisherSupportUrl: https://github.com/wj5666619/steam-achievement-manager-modern/issues
Author: Gibbed (upstream) · wj5666619 (modern rebuild)
PackageName: Steam Achievement Manager Modern
PackageUrl: https://wj5666619.github.io/steam-achievement-manager-modern/en.html
License: Zlib
LicenseUrl: $repo/blob/main/LICENSE.txt
ShortDescription: Steam achievement manager with whole-library one-click unlock
Description: A .NET 10 rebuild of gibbed/SteamAchievementManager. One SAM.exe for all four windows, five UI languages, resumable batches and in-app updates.
Tags:
  - steam
  - achievement
  - game
ManifestType: locale
ManifestVersion: 1.6.0
"@ | Set-Content -LiteralPath (Join-Path $wingetDir "wj5666619.SAMModern.locale.en-US.yaml") -Encoding utf8

$scoopDir = Join-Path $root "packaging\scoop"
New-Item -ItemType Directory -Force -Path $scoopDir | Out-Null

@"
{
  "`$schema": "https://raw.githubusercontent.com/ScoopInstaller/Scoop/master/schema.json",
  "version": "$Version",
  "description": "Steam achievement manager: whole-library one-click unlock, resumable batches, undoable unlocks.",
  "homepage": "$repo",
  "license": "Zlib",
  "url": "$url",
  "hash": "$hash",
  "bin": "SAM.exe",
  "shortcuts": [["SAM.exe", "Steam Achievement Manager"]],
  "checkver": {
    "github": "$repo"
  },
  "autoupdate": {
    "url": "https://github.com/wj5666619/steam-achievement-manager-modern/releases/download/v`$version/SAM-Modern-`$version-win-x86.zip"
  }
}
"@ | Set-Content -LiteralPath (Join-Path $scoopDir "sam-modern.json") -Encoding utf8

Write-Host "已生成："
Write-Host "  $wingetDir"
Write-Host "  $(Join-Path $scoopDir 'sam-modern.json')"
Write-Host "版本 $Version · $([math]::Round($size / 1MB, 1)) MB · sha256 $hash"

# ---- 上游提交包：本机没有 git，推不了 microsoft/winget-pkgs / ScoopInstaller/Main，
# ---- 这里把「直接能贴进去的文件 + PR 正文」整好，手动 fork 后复制即可。
$submit = Join-Path $root "packaging\submit"
if (Test-Path -LiteralPath $submit) { Remove-Item -LiteralPath $submit -Recurse -Force }
New-Item -ItemType Directory -Force -Path (Join-Path $submit "winget\manifests\w\wj5666619\SAMModern\$Version") | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $submit "scoop") | Out-Null

Copy-Item -Path (Join-Path $wingetDir "*.yaml") -Destination (Join-Path $submit "winget\manifests\w\wj5666619\SAMModern\$Version")
Copy-Item -LiteralPath (Join-Path $scoopDir "sam-modern.json") -Destination (Join-Path $submit "scoop")

@"
# winget 提交（$Version）

本机没有 git，下面这步需要你在有 git 的机器上做，五分钟：

1. fork \`microsoft/winget-pkgs\`，clone 到本地；
2. 把 \`packaging/submit/winget/manifests/w/wj5666619/SAMModern/$Version\` 整个目录复制到仓库的同名路径
   （\`manifests/w/wj5666619/SAMModern/$Version\`）；
3. 本地校验：
   \`\`\`
   winget validate --manifest manifests/w/wj5666619/SAMModern/$Version
   winget install --manifest manifests/w/wj5666619/SAMModern/$Version
   \`\`\`
4. 提交并开 PR，标题：\`New package: wj5666619.SAMModern version $Version\`

PR 正文可直接用：

> Adds **Steam Achievement Manager Modern** (SAM-Modern), a .NET 10 rebuild of the
> well-known gibbed/SteamAchievementManager.
>
> - Publisher: wj5666619, license zlib (same as upstream), open source on GitHub
> - Portable zip, single \`SAM.exe\` (x86, so it can load Steam's 32-bit API)
> - InstallerType: zip + NestedInstallerType: portable, alias \`sam\`
> - Homepage: $repo
> - Release asset: $url
> - SHA256: \`$($hash.ToUpperInvariant())\`, size: $size bytes
>
> \`winget validate\` passes locally; install tested on Windows 11 24H2.
"@ | Set-Content -LiteralPath (Join-Path $submit "winget-pr.md") -Encoding utf8

@"
# Scoop 提交（$Version）

1. 在自己的 bucket 里放 \`bucket/sam-modern.json\`（内容就是 \`packaging/submit/scoop/sam-modern.json\`），
   或直接开 PR 到 \`ScoopInstaller/Extras\`（新兴项目一般先进 Extras，不必进 Main）；
2. 本地自测：
   \`\`\`
   scoop install .\bucket\sam-modern.json
   scoop checkver .\bucket\sam-modern.json
   \`\`\`
3. PR 标题：\`sam-modern: Add version $Version\`

PR 正文：

> **Steam Achievement Manager Modern** — .NET 10 rebuild of gibbed/SteamAchievementManager.
> Whole-library one-click unlock, resumable batches, undoable unlocks, five UI languages,
> in-app self-update with SHA-256 verification.
> Single portable \`SAM.exe\` (x86), zlib licensed, source: $repo
"@ | Set-Content -LiteralPath (Join-Path $submit "scoop-pr.md") -Encoding utf8

Write-Host "上游提交包："
Write-Host "  $submit"
