param([switch]$TestOnly,[switch]$CompileOnly,[string]$Preview)
$ErrorActionPreference = 'Stop'
$dest = Join-Path $PSScriptRoot '..\SocraticTutor.exe'
if (!$TestOnly) {
    $framework = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
    $sdk = (dotnet --list-sdks | Select-Object -Last 1) -split ' \['
    $compiler = Join-Path $sdk[1].TrimEnd(']') "$($sdk[0])\Roslyn\bincore\csc.dll"
    $lib = @('mscorlib','System','System.Core','System.Xml','System.Xaml','System.Runtime.Serialization','WPF\PresentationCore','WPF\PresentationFramework','WPF\WindowsBase','WPF\System.Speech')
    $argsList = @('/nologo','/nostdlib+','/deterministic','/optimize+','/target:winexe','/platform:x64','/codepage:65001',"/out:$dest")
    $argsList += $lib | ForEach-Object { "/reference:$framework\$_.dll" }
    $argsList += @('Window.xaml','Cases.txt','..\question-bank.md','..\fde-2026-job-search-guide.md') | ForEach-Object { "/resource:$PSScriptRoot\$_,$([IO.Path]::GetFileName($_))" }
    $argsList += "/resource:$PSScriptRoot\Lessons.txt,Lessons.txt"
    $argsList += "/resource:$PSScriptRoot\Labs.txt,Labs.txt"
    $argsList += "/resource:$PSScriptRoot\Handbook.txt,Handbook.txt"
    $argsList += "/reference:$framework\System.Web.Extensions.dll"
    $argsList += 'Engine.cs','Tutor.cs','Atlas.cs','Scenes.cs','Labs.cs','Experiments.cs','Coach.cs','Mentor.cs','Interview.cs','Checks.cs' | ForEach-Object { Join-Path $PSScriptRoot $_ }
    & dotnet $compiler @argsList
    if ($LASTEXITCODE) { throw 'Compilation failed' }
}
if (!$CompileOnly) {
    $check = [Diagnostics.ProcessStartInfo]::new($dest)
    $check.Arguments = '--check "' + $Preview + '"'
    $p = [Diagnostics.Process]::Start($check)
    if (!$p.WaitForExit(25000)) { throw 'Test timed out' }
    if ($p.ExitCode) { throw "Check failed at $($p.ExitCode)" }
    Write-Output 'PASS: content, progression, recovery and WPF smoke tests'
}
