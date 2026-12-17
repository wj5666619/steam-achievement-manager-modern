# 三个辅助工具的端到端自测：IconBuilder / Preview / WindowShot。
# 用法：
#   .\run-tools-test.ps1              # 跑全部用例，结束给出 PASS/FAIL 汇总
#   .\run-tools-test.ps1 -SkipWindow  # 跳过需要启动窗口的用例（无人值守/无桌面时）
#   .\run-tools-test.ps1 -Keep        # 保留临时产物便于排查
param(
    [switch]$SkipWindow,
    [switch]$Keep
)

$ErrorActionPreference = "Stop"
$tools = $PSScriptRoot
$root = Split-Path -Parent $tools

$iconBuilder = Join-Path $tools "IconBuilder\bin\Release\IconBuilder.exe"
$preview = Join-Path $tools "Preview\bin\Release\SAM.Preview.exe"
$windowShot = Join-Path $tools "WindowShot\bin\Release\WindowShot.exe"

$work = Join-Path $env:TEMP ("sam-tools-test-" + [Guid]::NewGuid().ToString("N").Substring(0, 8))
New-Item -ItemType Directory -Path $work -Force | Out-Null

$results = New-Object System.Collections.ArrayList

function Add-Result
{
    param([string]$Name, [bool]$Passed, [string]$Detail)
    [void]$results.Add([pscustomobject]@{ Name = $Name; Passed = $Passed; Detail = $Detail })
    $tag = if ($Passed) { "PASS" } else { "FAIL" }
    $color = if ($Passed) { "Green" } else { "Red" }
    Write-Host ("[{0}] {1,-34} {2}" -f $tag, $Name, $Detail) -ForegroundColor $color
}

# 跑一个命令并拿退出码 + 输出（不因非零退出码中断脚本）
function Invoke-Tool
{
    param([string]$Exe, [string[]]$Arguments)

    if (-not (Test-Path -LiteralPath $Exe)) {
        return [pscustomobject]@{ Code = -1; Output = "找不到可执行文件: $Exe" }
    }

    $output = & $Exe @Arguments 2>&1 | Out-String
    return [pscustomobject]@{ Code = $LASTEXITCODE; Output = $output.Trim() }
}

Write-Host ""
Write-Host "SAM 工具自测" -ForegroundColor Cyan
Write-Host "  工具目录: $tools"
Write-Host "  临时目录: $work"
Write-Host ""

# ---------------------------------------------------------------- IconBuilder

$help = Invoke-Tool $iconBuilder @("--help")
Add-Result "IconBuilder --help" ($help.Code -eq 0 -and $help.Output -match "build") "exit=$($help.Code)"

$ico = Join-Path $work "test.ico"
$frames = Join-Path $work "frames"
$build = Invoke-Tool $iconBuilder @("build", "$root\SAM.UI\Assets\source-icon.png", $ico, "--inset", "6", "--radius", "26", "--frames", $frames)

$icoOk = (Test-Path -LiteralPath $ico) -and ((Get-Item -LiteralPath $ico).Length -gt 20000)
$frameCount = if (Test-Path -LiteralPath $frames) { (Get-ChildItem -LiteralPath $frames -Filter "frame-*.png").Count } else { 0 }
Add-Result "IconBuilder build" ($build.Code -eq 0 -and $icoOk -and $frameCount -eq 7) `
    ("exit={0}, ico={1} KB, frames={2}" -f $build.Code, [Math]::Round($(if ($icoOk) { (Get-Item -LiteralPath $ico).Length / 1KB } else { 0 })), $frameCount)

$verifyPng = Join-Path $work "verify.png"
$verify = Invoke-Tool $iconBuilder @("verify", $ico, "--png", $verifyPng, "--size", "256")
Add-Result "IconBuilder verify" ($verify.Code -eq 0 -and (Test-Path -LiteralPath $verifyPng)) `
    ("exit={0}, png={1} B" -f $verify.Code, $(if (Test-Path -LiteralPath $verifyPng) { (Get-Item -LiteralPath $verifyPng).Length } else { 0 }))

$exeIcon = Join-Path $work "exe-icon.png"
$exePath = Join-Path $root "dist\SAM.Launcher.exe"
$extract = Invoke-Tool $iconBuilder @("extract", $exePath, $exeIcon)
$extractOk = (Test-Path -LiteralPath $exeIcon) -and ((Get-Item -LiteralPath $exeIcon).Length -gt 500)
Add-Result "IconBuilder extract" ($extract.Code -eq 0 -and $extractOk) `
    ("exit={0}, png={1} B" -f $extract.Code, $(if ($extractOk) { (Get-Item -LiteralPath $exeIcon).Length } else { 0 }))

# 错误输入必须给出非零退出码，而不是静默成功
$bogus = Join-Path $work "bogus.ico"
Set-Content -LiteralPath $bogus -Value "not an icon" -Encoding ascii
$bogusResult = Invoke-Tool $iconBuilder @("verify", $bogus)
Add-Result "IconBuilder verify(坏文件)" ($bogusResult.Code -ne 0) "exit=$($bogusResult.Code)（期望非 0）"

$missing = Invoke-Tool $iconBuilder @("build", (Join-Path $work "nope.png"), (Join-Path $work "nope.ico"))
Add-Result "IconBuilder build(缺源图)" ($missing.Code -eq 2) "exit=$($missing.Code)（期望 2）"

# -------------------------------------------------------------------- Preview

$previewDir = Join-Path $work "preview"
$previewRun = Invoke-Tool $preview @($previewDir)
$expected = @("manager-achievements.png", "manager-statistics.png", "picker.png", "icons.png")
$missingFiles = $expected | Where-Object { -not (Test-Path -LiteralPath (Join-Path $previewDir $_)) }
$previewSizes = ($expected | ForEach-Object { (Get-Item -LiteralPath (Join-Path $previewDir $_)).Length } | Measure-Object -Minimum).Minimum
Add-Result "Preview 全量出图" ($previewRun.Code -eq 0 -and $missingFiles.Count -eq 0 -and $previewSizes -gt 2000) `
    ("exit={0}, 4 张最小 {1} B" -f $previewRun.Code, $previewSizes)

$onlyDir = Join-Path $work "preview-icons-only"
$onlyRun = Invoke-Tool $preview @($onlyDir, "--only", "icons")
$onlyOk = (Test-Path -LiteralPath (Join-Path $onlyDir "icons.png")) -and
          (-not (Test-Path -LiteralPath (Join-Path $onlyDir "picker.png")))
Add-Result "Preview --only icons" ($onlyRun.Code -eq 0 -and $onlyOk) "exit=$($onlyRun.Code)"

$badArg = Invoke-Tool $preview @($previewDir, "--only", "nonsense")
Add-Result "Preview 非法参数" ($badArg.Code -eq 1) "exit=$($badArg.Code)（期望 1）"

# ---------------------------------------------------------------- WindowShot

if ($SkipWindow) {
    Write-Host "[SKIP] WindowShot 用例（-SkipWindow）" -ForegroundColor Yellow
}
else {
    $shot = Join-Path $work "launcher.png"
    $shotRun = Invoke-Tool $windowShot @($exePath, $shot, "--wait", "9000", "--settle", "1200")
    $shotOk = (Test-Path -LiteralPath $shot) -and ((Get-Item -LiteralPath $shot).Length -gt 5000)
    $titleOk = $shotRun.Output -match "title=`"[^`"]*8\.0"
    Add-Result "WindowShot 抓启动器窗口" ($shotRun.Code -eq 0 -and $shotOk -and $titleOk) `
        ("exit={0}, png={1} KB" -f $shotRun.Code, $(if ($shotOk) { [Math]::Round((Get-Item -LiteralPath $shot).Length / 1KB) } else { 0 }))

    $badExe = Invoke-Tool $windowShot @((Join-Path $work "nope.exe"), (Join-Path $work "nope.png"))
    Add-Result "WindowShot 缺 exe" ($badExe.Code -eq 2) "exit=$($badExe.Code)（期望 2）"
}

# 残留进程检查：截图工具应该自己把拉起的窗口关掉
$leftover = Get-Process -Name "SAM.Launcher" -ErrorAction SilentlyContinue
Add-Result "无残留进程" ($null -eq $leftover) $(if ($null -eq $leftover) { "已全部关闭" } else { "还有 $($leftover.Count) 个在跑" })

# ------------------------------------------------------------------- 汇总

$failed = @($results | Where-Object { -not $_.Passed })
Write-Host ""
Write-Host ("合计 {0} 项，通过 {1}，失败 {2}" -f $results.Count, ($results.Count - $failed.Count), $failed.Count) `
    -ForegroundColor $(if ($failed.Count -eq 0) { "Green" } else { "Red" })

if ($failed.Count -gt 0) {
    $failed | ForEach-Object { Write-Host ("  失败: " + $_.Name + "  " + $_.Detail) -ForegroundColor Red }
}

if ($Keep) {
    Write-Host ("产物保留在: " + $work)
}
else {
    Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}

exit $(if ($failed.Count -eq 0) { 0 } else { 1 })
