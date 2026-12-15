$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName Microsoft.VisualBasic

# 2026-12-15 用户批准清理 085-R 第 5 节第 4 项：旧于最近三个版本且引用和复用=否的 TMP 文件。
# 只处理下面的固定清单；全部通过 Microsoft.VisualBasic FileSystem 发送到回收站。
$root = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..\..'))
$tmpRoot = [IO.Path]::GetFullPath((Join-Path $root 'TMP'))
$targets = @(
    'TMP/0.1.0/ilspy-may.log',
    'TMP/1.4.2/build-shopfix-1.4.1-dup.log',
    'TMP/1.5.2/git-bundle.log',
    'TMP/1.5.2/old-sha-replacements.txt',
    'TMP/1.5.2/oldlog-fork.txt',
    'TMP/1.5.2/oldlog-parent.txt',
    'TMP/1.10.0/check-release-precommit.log',
    'TMP/1.14.2/obj-v111',
    'TMP/1.14.2/obj-v114',
    'TMP/1.14.2/removed-output-1.13.3',
    'TMP/1.14.3/removed-output-1.14.0',
    'TMP/1.14.4/removed-output-1.14.1',
    'TMP/1.15.0/removed-probe',
    'TMP/1.15.0/removed-output-1.14.2',
    'TMP/1.15.3/obj-v111',
    'TMP/1.15.3/obj-v114',
    'TMP/1.17.0/settings.save.new',
    'TMP/1.17.0/settings.save.new2',
    'TMP/1.17.0/settings.save.new3',
    'TMP/1.17.0/settings.save.new4',
    'TMP/1.17.1/build-v115-relative',
    'TMP/1.17.2/watcher-decompile'
)

$totalFiles = 0
$totalBytes = 0
foreach ($rel in $targets) {
    $full = [IO.Path]::GetFullPath((Join-Path $root $rel))
    $prefix = $tmpRoot.TrimEnd('\') + '\'
    if (-not $full.StartsWith($prefix, [StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing path outside TMP: $rel"
    }
    if (-not (Test-Path -LiteralPath $full)) {
        throw "Missing target: $rel"
    }
    $item = Get-Item -LiteralPath $full -Force
    if ($item.Attributes -band [IO.FileAttributes]::ReparsePoint) {
        throw "Refusing reparse point: $rel"
    }
    $isDir = $item.PSIsContainer
    $files = if ($isDir) {
        @(Get-ChildItem -LiteralPath $full -Recurse -Force -File)
    } else {
        @($item)
    }
    $bytes = 0
    foreach ($f in $files) { $bytes += $f.Length }
    $totalFiles += $files.Count
    $totalBytes += $bytes
    Write-Output ("TARGET`t{0}`tfiles={1}`tbytes={2}" -f $rel, $files.Count, $bytes)
    if ($isDir) {
        [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteDirectory(
            $full,
            [Microsoft.VisualBasic.FileIO.UIOption]::OnlyErrorDialogs,
            [Microsoft.VisualBasic.FileIO.RecycleOption]::SendToRecycleBin)
    } else {
        [Microsoft.VisualBasic.FileIO.FileSystem]::DeleteFile(
            $full,
            [Microsoft.VisualBasic.FileIO.UIOption]::OnlyErrorDialogs,
            [Microsoft.VisualBasic.FileIO.RecycleOption]::SendToRecycleBin)
    }
    if (Test-Path -LiteralPath $full) {
        throw "Target still exists after recycle attempt: $rel"
    }
    Write-Output ("RECYCLED`t{0}" -f $rel)
}
Write-Output ("TOTAL`ttargets={0}`tfiles={1}`tbytes={2}" -f $targets.Count, $totalFiles, $totalBytes)
