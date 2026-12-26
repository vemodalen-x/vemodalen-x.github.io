$ErrorActionPreference = 'Stop'
$target = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..\SocraticTutor.exe')).Path
$desktop = [Environment]::GetFolderPath('Desktop')
$file = Join-Path $desktop '问知 · AI 面试.lnk'
$shell = New-Object -ComObject WScript.Shell
$link = $shell.CreateShortcut($file)
if (Test-Path -LiteralPath $file) {
    if ($link.TargetPath -ne $target -or $link.Arguments) { throw 'A different shortcut exists. No changes made.' }
} else {
    $link.TargetPath = $target
    $link.WorkingDirectory = Split-Path -Parent $target
    $link.Description = '问知 · 苏格拉底式 AI 面试研习室'
    $link.Save()
}
$verify = $shell.CreateShortcut($file)
if ($verify.TargetPath -ne $target -or !(Test-Path -LiteralPath $verify.TargetPath -PathType Leaf)) { throw 'Shortcut verification failed' }
$verify | Select-Object FullName,TargetPath
