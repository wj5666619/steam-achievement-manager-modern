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
License: MIT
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
License: MIT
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
  "license": "MIT",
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
