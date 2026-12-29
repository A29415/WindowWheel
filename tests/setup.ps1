# Exercise the real per-user installer. Never replace an existing installation.
[CmdletBinding()]
param([switch]$Portable)
Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$setup = Join-Path $root 'dist\WindowWheel-Setup.exe'
$payload = if ($Portable) { Join-Path $root 'WindowWheel.exe' } else { Join-Path $root 'build\WindowWheel.exe' }
$hash = (Get-FileHash -LiteralPath $payload).Hash
$version = (Get-Item -LiteralPath $payload).VersionInfo.FileVersion
if ((Get-Item -LiteralPath $setup).VersionInfo.FileVersion -ne $version) { throw 'Unexpected setup version' }

$dir = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Programs\WindowWheel'
$exe = Join-Path $dir 'WindowWheel.exe'
$uninstall = Join-Path $dir 'Uninstall.exe'
$reg = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\WindowWheel'
$menu = Join-Path ([Environment]::GetFolderPath('Programs')) 'WindowWheel.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'WindowWheel.lnk'
$login = Join-Path ([Environment]::GetFolderPath('Startup')) 'WindowWheel.lnk'
$targets = @($dir, $reg, $menu, $desktop, $login)
foreach ($target in $targets) {
    if (Test-Path -LiteralPath $target) { throw "Already exists, test skipped: $target" }
}

function Invoke-SetupTestProcess([string]$Program, [string]$Options) {
    $p = Start-Process -FilePath $Program -ArgumentList $Options -WindowStyle Hidden -Wait -PassThru
    if ($p.ExitCode -ne 0) { throw "Exit code $($p.ExitCode) for $Program $Options" }
}
function Confirm-Shortcut([string]$Path, [bool]$Expected) {
    if ((Test-Path -LiteralPath $Path) -ne $Expected) { throw "Unexpected shortcut state: $Path" }
    if ($Expected -and $shell.CreateShortcut($Path).TargetPath -ne $exe) { throw "Wrong shortcut: $Path" }
}
function Confirm-Installation([bool]$DesktopEnabled, [bool]$LoginEnabled) {
    if ((Get-FileHash -LiteralPath $exe).Hash -ne $hash) { throw 'Installed EXE differs from the payload' }
    $entry = Get-ItemProperty -LiteralPath $reg
    if ($entry.InstallLocation -ne $dir -or $entry.UninstallString -ne ('"' + $uninstall + '"') -or
        $entry.DisplayVersion -ne ([version]$version).ToString(3)) { throw 'Invalid uninstall registration' }
    Confirm-Shortcut $menu $true
    Confirm-Shortcut $desktop $DesktopEnabled
    Confirm-Shortcut $login $LoginEnabled
    Write-Output "PASS installed EXE, shortcuts, uninstall entry. Desktop=$DesktopEnabled Startup=$LoginEnabled"
}

$shell = New-Object -ComObject WScript.Shell
try {
    Invoke-SetupTestProcess $setup '/S'
    Confirm-Installation $true $false
    Invoke-SetupTestProcess $setup '/S /DESKTOP=0 /STARTUP=1'
    Confirm-Installation $false $true
    Invoke-SetupTestProcess $setup '/S'
    Confirm-Installation $false $true
    Invoke-SetupTestProcess $setup '/S /DESKTOP=1 /STARTUP=0'
    Confirm-Installation $true $false
    Invoke-SetupTestProcess $setup '/S /STARTUP=1'
    Confirm-Installation $true $true
} finally {
    if ((Test-Path -LiteralPath $uninstall) -and (Test-Path -LiteralPath $reg) -and
        (Get-ItemProperty -LiteralPath $reg).InstallLocation -eq $dir) {
        Invoke-SetupTestProcess $uninstall '/S'
    }
    foreach ($target in $targets) {
        if (Test-Path -LiteralPath $target) { throw "Check test residue: $target" }
    }
    Write-Output 'PASS clean uninstall'
}
