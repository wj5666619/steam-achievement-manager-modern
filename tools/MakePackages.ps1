# 生成三份发布包：自包含 zip / 轻量（依赖运行时）zip / 源码 zip，并写 SHA256SUMS.txt。
#
# 用法（在仓库根或任意位置）：
#   pwsh -File tools\MakePackages.ps1 [-OutDir ..\..\发布\assets] [-SkipPublish]
#
# 前置：dist\SAM.exe（自包含 46 MB 左右）与 dist-fd\SAM.exe（1 MB 左右）已经 publish 好；
#       加 -SkipPublish 表示直接打包现有产物。打包前会先结束占用 dist 的 SAM.exe 进程。

[CmdletBinding()]
param(
    [string]$OutDir,
    [switch]$SkipPublish
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent (Split-Path -Parent $MyInvocation.MyCommand.Path)
Set-Location -LiteralPath $root

if (-not $OutDir) { $OutDir = Join-Path (Split-Path -Parent $root) "发布\assets" }
$OutDir = [IO.Path]::GetFullPath($OutDir)

$props = Get-Content (Join-Path $root "Directory.Build.props") -Raw -Encoding utf8
if ($props -notmatch '<Version>\s*([0-9][^<]*?)\s*</Version>') { throw "Directory.Build.props 里没有 <Version>" }
$version = $Matches[1]
Write-Host "版本 $version -> $OutDir"

if (-not $SkipPublish) {
    Get-Process SAM -ErrorAction SilentlyContinue | Stop-Process -Force
    foreach ($dir in @("dist", "dist-fd")) {
        if (Test-Path $dir) { Remove-Item $dir -Recurse -Force }
    }
    dotnet publish SAM\SAM.csproj -c Release -r win-x86 --self-contained true -o dist -v quiet --nologo
    if ($LASTEXITCODE -ne 0) { throw "自包含 publish 失败" }
    dotnet publish SAM\SAM.csproj -c Release -r win-x86 --self-contained false -o dist-fd -v quiet --nologo
    if ($LASTEXITCODE -ne 0) { throw "轻量 publish 失败" }
    Get-ChildItem dist, dist-fd -Filter *.pdb -ErrorAction SilentlyContinue | Remove-Item -Force
}

if (-not (Test-Path "dist\SAM.exe")) { throw "缺少 dist\SAM.exe" }
if (-not (Test-Path "dist-fd\SAM.exe")) { throw "缺少 dist-fd\SAM.exe" }

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$selfContained = Join-Path $OutDir "SAM-Modern-$version-win-x86.zip"
$frameworkDep = Join-Path $OutDir "SAM-Modern-$version-win-x86-fd.zip"
$sourceZip = Join-Path $OutDir "SAM-Modern-$version-source.zip"
foreach ($f in @($selfContained, $frameworkDep, $sourceZip)) {
    if (Test-Path $f) { Remove-Item -LiteralPath $f -Force }
}

Compress-Archive -Path "dist\*" -DestinationPath $selfContained -CompressionLevel Optimal
Compress-Archive -Path "dist-fd\*" -DestinationPath $frameworkDep -CompressionLevel Optimal

$stage = Join-Path ([IO.Path]::GetTempPath()) "sam-src-stage"
if (Test-Path $stage) { Remove-Item $stage -Recurse -Force }
# 源码包里不再塞设计原图（source-*.png，共 0.8 MB）：图标已经烘成 .ico 提交在仓库里，
# 打包时留着的只是 Photoshop/画图 的中间稿，开发者用不上。
robocopy . $stage /E /XD bin obj .vs dist dist-fd dist-test dist-raw preview .git /XF *.user "source-icon.png" "source-launcher.png" "source-picker.png" /NFL /NDL /NJH /NJS /NP | Out-Null
$rc = $LASTEXITCODE
if ($rc -ge 8) { throw "robocopy 失败: $rc" }
Compress-Archive -Path (Join-Path $stage "*") -DestinationPath $sourceZip -CompressionLevel Optimal
Remove-Item $stage -Recurse -Force

$sums = Get-ChildItem $OutDir -Filter "SAM-Modern-*.zip" | Sort-Object Name | ForEach-Object {
    $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "{0}  {1}" -f $hash, $_.Name
}
$sums | Set-Content (Join-Path $OutDir "SHA256SUMS.txt") -Encoding utf8NoBOM

Get-ChildItem $OutDir -Filter "SAM-Modern-*.zip" | Sort-Object Name | ForEach-Object {
    "{0,-38} {1,12:N0} B  {2}" -f $_.Name, $_.Length, (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
}

# ---- 同步 site\version.json：版本、完整包与轻量包各自的哈希/体积 ----
# 更新器会按运行形态挑包，所以两个包必须各有自己的 sha256 与 bytes，不能只写完整包。
$manifestPath = Join-Path $root "site\version.json"
if (Test-Path -LiteralPath $manifestPath) {
    $full = Get-ChildItem $OutDir -Filter "SAM-Modern-$version-win-x86.zip" | Select-Object -First 1
    $lite = Get-ChildItem $OutDir -Filter "SAM-Modern-$version-win-x86-fd.zip" | Select-Object -First 1
    $manifest = Get-Content -LiteralPath $manifestPath -Raw -Encoding utf8 | ConvertFrom-Json

    $manifest.version = $version
    $manifest.tag = "v$version"

    if ($full) {
        $manifest.sha256 = (Get-FileHash -LiteralPath $full.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
        $manifest.bytes = $full.Length
    }

    if ($lite) {
        $manifest | Add-Member -NotePropertyName sha256Lite -NotePropertyValue ((Get-FileHash -LiteralPath $lite.FullName -Algorithm SHA256).Hash.ToLowerInvariant()) -Force
        $manifest | Add-Member -NotePropertyName bytesLite -NotePropertyValue $lite.Length -Force
        $liteUrls = @($manifest.downloads | ForEach-Object { $_ -replace '-win-x86\.zip$', '-win-x86-fd.zip' })
        $manifest | Add-Member -NotePropertyName downloadsLite -NotePropertyValue $liteUrls -Force
    }

    $manifest | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $manifestPath -Encoding utf8NoBOM
    Write-Host ("已同步 site\version.json：{0} · 完整包 {1:N0} B / 轻量包 {2:N0} B" -f $manifest.tag, $manifest.bytes, $manifest.bytesLite)
}
