param([switch] $Desktop)
$ErrorActionPreference = 'Stop'
Push-Location -LiteralPath (Split-Path -Parent $PSScriptRoot)
try {
    $cs = "$env:SystemRoot\Microsoft.NET\Framework\v4.0.30319\csc.exe"
    $dir = (New-Item -ItemType Directory -Path ("build\tray-test-" + [Guid]::NewGuid().ToString('N'))).FullName
    # Prefer a name with no existing clients, even in a restricted test session.
    $name = if (Get-Process -Name Weixin -ErrorAction SilentlyContinue) { 'WeChat.exe' } else { 'Weixin.exe' }
    $exe = Join-Path $dir $name
    $wpf = Join-Path (Split-Path -Parent $cs) 'WPF'
    & $cs /nologo /warnaserror+ /codepage:65001 /target:exe /main:TrayWindowFixture "/out:$exe" /r:$wpf\WindowsBase.dll /r:$wpf\UIAutomationClient.dll /r:$wpf\UIAutomationTypes.dll tests\fixtures\*.cs (Get-ChildItem src\*.cs).FullName
    if ($LASTEXITCODE -ne 0) { throw 'Cannot build the tray fixture' }

    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut((Join-Path $dir 'Sample.lnk'))
    $link.TargetPath = $exe
    $link.WorkingDirectory = $dir
    $link.Save()
    foreach ($test in 'direct', 'link', 'missing', 'first', 'delayed', 'unavailable', 'visible') {
        & $exe $test
        if ($LASTEXITCODE -ne 0) { throw "Failed tray fixture $test ($LASTEXITCODE)" }
        Write-Host "Passed tray fixture $test"
    }
    $qq = Join-Path $dir 'QQNT.exe'
    Copy-Item -LiteralPath $exe -Destination $qq
    $link = $shell.CreateShortcut((Join-Path $dir 'QQ.lnk'))
    $link.TargetPath = $qq
    $link.Save()
    foreach ($test in 'qq-close', 'qq-missing') {
        & $qq $test
        if ($LASTEXITCODE -ne 0) { throw "Failed tray fixture $test ($LASTEXITCODE)" }
        Write-Host "Passed tray fixture $test"
    }
    $cases = @('window', 'link', 'min', 'multiple', 'tray', 'blocked', 'timeout', 'fallback', 'args')
    if ($Desktop) { $cases += @('notify', 'ambiguous') }
    foreach ($test in $cases) {
        $sample = (New-Item -ItemType Directory -Path (Join-Path $dir $test)).FullName
        $player = Join-Path $sample 'FixturePlayer.exe'
        Copy-Item -LiteralPath $exe -Destination $player
        $link = $shell.CreateShortcut((Join-Path $sample ($test + '.lnk')))
        $link.TargetPath = $player
        if ($test -eq 'args') { $link.Arguments = '--sample "workspace with spaces"' }
        $link.Save()
        & $player "generic-$test"
        if ($LASTEXITCODE -ne 0) { throw "Failed generic fixture $test ($LASTEXITCODE)" }
        Write-Host "Passed generic fixture $test"
    }
} finally {
    Pop-Location
}
