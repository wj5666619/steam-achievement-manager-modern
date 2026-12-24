# 往五语语言包里按顺序插入键值（锚点行之后），保持 2 空格缩进与 CRLF，不加 BOM。
param(
    [Parameter(Mandatory = $true)][string]$Anchor,
    [Parameter(Mandatory = $true)][hashtable]$Values  # key -> (zh,en,fr,ru,es)
)

$ErrorActionPreference = 'Stop'
$dir = 'D:\myq\EN相目\steam成就\SAM-Modern\SAM.UI\Lang'
$files = @{
    'zh-Hans' = 'zh-Hans.json'
    'en'      = 'en.json'
    'fr'      = 'fr.json'
    'ru'      = 'ru.json'
    'es'      = 'es.json'
}

foreach ($lang in $files.Keys) {
    $path = Join-Path $dir $files[$lang]
    $text = [IO.File]::ReadAllText($path)
    if ($text.Contains('"' + $Anchor + '"') -eq $false) {
        throw "$($files[$lang]) 里找不到锚点 $Anchor"
    }

    $lines = New-Object System.Collections.Generic.List[string]
    foreach ($key in $Values.Keys) {
        if ($text.Contains('"' + $key + '"') -eq $true) {
            Write-Host "  $($files[$lang]) 已有 $key，跳过"
            continue
        }
        $value = $Values[$key][$lang]
        if ($null -eq $value) { throw "缺 $key 的 $lang 译文" }
        $escaped = $value.Replace('\', '\\').Replace('"', '\"')
        $lines.Add('  "' + $key + '": "' + $escaped + '",')
    }

    if ($lines.Count -eq 0) { continue }

    $anchorIndex = $text.IndexOf('"' + $Anchor + '"')
    $lineEnd = $text.IndexOf("`n", $anchorIndex)
    $insert = ($lines -join "`r`n") + "`r`n"
    $text = $text.Insert($lineEnd + 1, $insert)
    [IO.File]::WriteAllText($path, $text, (New-Object Text.UTF8Encoding($false)))
    Write-Host "  $($files[$lang]) +$($lines.Count) 键"
}

# 校验 JSON 可解析
foreach ($lang in $files.Keys) {
    $path = Join-Path $dir $files[$lang]
    $null = Get-Content $path -Raw | ConvertFrom-Json
    Write-Host "  $($files[$lang]) JSON OK"
}
