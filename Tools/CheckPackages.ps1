#Requires -Version 7.0
$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# Never install or remove anything on a developer machine or a persistent runner.
if (-not $IsWindows -or $env:GITHUB_ACTIONS -ne 'true' -or
    $env:VELORA_PACKAGE_RUNNER -ne 'github-hosted' -or -not $env:RUNNER_TEMP) {
    throw 'Package checks require a GitHub-hosted Windows runner.'
}

$root = Split-Path -Parent $PSScriptRoot
$bin = Join-Path $root 'bin'
$archive = Join-Path $root 'dist\VeloraBar-Portable.zip'
$setup = Join-Path $root 'dist\VeloraBar-Setup.exe'
$install = Join-Path $env:LOCALAPPDATA 'Programs\VeloraBar'
$uninstaller = Join-Path $install 'Uninstall.exe'
$programs = [Environment]::GetFolderPath('Programs')
$shortcut = Join-Path $programs 'VeloraBar.lnk'
$alternate = Join-Path $programs 'VeloraBar (Installed).lnk'
$registration = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\VeloraBar'
$version = (Get-Item -LiteralPath "$bin\VeloraBar.exe").VersionInfo.FileVersion -replace '\.0$',''
if ((Get-Item -LiteralPath $setup).VersionInfo.ProductVersion -ne $version) {
    throw 'The installer and application versions differ.'
}

function Assert-CleanMachine {
    foreach ($path in @($install, $shortcut, $alternate, $registration)) {
        if (Test-Path -LiteralPath $path) { throw "Expected an absent path: $path" }
    }
    if (Get-Process -Name VeloraBar, VeloraGuard -ErrorAction SilentlyContinue) {
        throw 'Unexpected VeloraBar or VeloraGuard process.'
    }
}

# Use the same runtime list as the portable updater and Tools/package.py.
$core = Get-Content -LiteralPath "$root\Source\App\Core.cs" -Raw
$manifest = [regex]::Match($core, 'var files=new\[\]\{([^}]*)\}').Groups[1].Value
$hashes = @{}
foreach ($entry in [regex]::Matches($manifest, '"([^"]+)"')) {
    $file = $entry.Groups[1].Value
    $hashes.Add($file, (Get-FileHash -LiteralPath (Join-Path $bin $file) -Algorithm SHA256).Hash)
}
if (-not $hashes.ContainsKey('VeloraBar.exe')) { throw 'No runtime manifest found.' }

function Test-Runtime([string] $folder) {
    foreach ($file in $hashes.Keys) {
        $hash = (Get-FileHash -LiteralPath (Join-Path $folder $file) -Algorithm SHA256).Hash
        if ($hash -ne $hashes[$file]) { throw "Runtime mismatch: $folder\$file" }
    }
    $process = Start-Process -FilePath "$folder\VeloraBar.exe" -ArgumentList '-Test', '-Quiet' -PassThru -Wait
    $report = Join-Path $folder 'check-error.txt'
    if (Test-Path -LiteralPath $report) { Get-Content -LiteralPath $report -Encoding UTF8 }
    if ($process.ExitCode -ne 0) { throw "Self-check failed in $folder ($($process.ExitCode))" }
    Write-Host "PASS: $($hashes.Count) matching runtime files and self-check in $folder"
}

function Invoke-SilentSetup([string] $file, [string] $arguments = '/S') {
    # -Wait includes the temporary process launched by the NSIS uninstaller.
    $process = Start-Process -FilePath $file -ArgumentList $arguments -WorkingDirectory $root -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Setup failed: $file ($($process.ExitCode))" }
}

Assert-CleanMachine
$temp = Join-Path $env:RUNNER_TEMP ('VeloraBar-' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $temp | Out-Null
try {
    [IO.Compression.ZipFile]::ExtractToDirectory($archive, $temp)
    if (@(Get-ChildItem -LiteralPath $temp -File -Force -Recurse).Count -ne $hashes.Count) {
        throw 'Portable archive contains unexpected files or is incomplete.'
    }
    Test-Runtime (Join-Path $temp 'VeloraBar')
} finally {
    Remove-Item -LiteralPath $temp -Recurse -Force
}

function Assert-OriginalShortcut([string] $expectedHash) {
    if (-not (Test-Path -LiteralPath $shortcut -PathType Leaf) -or
        (Get-FileHash -LiteralPath $shortcut -Algorithm SHA256).Hash -ne $expectedHash) {
        throw 'Setup removed or modified a pre-existing shortcut.'
    }
}

function Test-Installation([string] $expectedShortcut, [string] $originalHash = '', [bool] $custom = $false) {
    try {
        if ($custom) {
            Invoke-SilentSetup $setup "/S /D=$install"
            if (-not (Test-Path -LiteralPath $uninstaller)) { throw 'Custom path ignored.' }
            python "$PSScriptRoot\CheckWizard.py" $setup $install existing
            if ($LASTEXITCODE -ne 0) { throw 'Existing installation was not detected.' }
            Invoke-SilentSetup $setup
            if (Test-Path -LiteralPath $defaultInstall) { throw 'Setup forgot custom path.' }
        } else {
            Invoke-SilentSetup $setup
        }
        if (-not (Test-Path -LiteralPath $uninstaller -PathType Leaf)) { throw 'Missing uninstaller.' }
        if ($originalHash) { Assert-OriginalShortcut $originalHash }
        if (-not (Test-Path -LiteralPath $expectedShortcut -PathType Leaf)) { throw "Missing $expectedShortcut" }
        $record = Get-ItemProperty -LiteralPath $registration
        if ($record.DisplayName -ne 'VeloraBar' -or $record.DisplayVersion -ne $version -or
            $record.InstallLocation -ne $install -or $record.DisplayIcon -ne "$install\VeloraBar.exe" -or
            $record.UninstallString -ne ('"' + $uninstaller + '"') -or $record.NoModify -ne 1 -or $record.NoRepair -ne 1) {
            throw 'Incorrect uninstall registration.'
        }
        # IShellLinkW in the installed app avoids WScript.Shell's ANSI conversion.
        $env:VELORA_TEST_LINK = $expectedShortcut
        try { Test-Runtime $install } finally { Remove-Item Env:VELORA_TEST_LINK }
        Write-Host "PASS: VeloraBar $version Unicode Start shortcut and uninstall registration"
    } finally {
        if (Test-Path -LiteralPath $uninstaller -PathType Leaf) { Invoke-SilentSetup $uninstaller }
    }
    if ($originalHash) { Assert-OriginalShortcut $originalHash }
    if (Test-Path -LiteralPath $expectedShortcut) { throw "Orphaned shortcut: $expectedShortcut" }
}

Assert-CleanMachine
$shell = New-Object -ComObject WScript.Shell
python "$PSScriptRoot\CheckWizard.py" $setup $install
if ($LASTEXITCODE -ne 0) { throw 'Installer GUI check failed.' }
# Simulate a previous default installation with no registry entry.
# Check the path selected by the interactive wizard without running that copy.
$legacy = Join-Path $install 'Installed'
New-Item -ItemType Directory -Path $install | Out-Null
try {
    New-Item -ItemType Directory -Path "$legacy\System" -Force | Out-Null
    Copy-Item "$bin\VeloraBar.exe" $legacy
    Copy-Item "$bin\System\VeloraGuard.exe" "$legacy\System"
    New-Item -ItemType File -Path "$legacy\Uninstall.exe" | Out-Null
    python "$PSScriptRoot\CheckWizard.py" $setup $legacy existing
    if ($LASTEXITCODE -ne 0) { throw 'Legacy installation was not detected.' }
    Write-Host 'PASS: existing legacy installation found without a registry entry'
} finally {
    Remove-Item -LiteralPath $install -Recurse -Force
}
Assert-CleanMachine
Test-Installation $shortcut
Assert-CleanMachine
Write-Host 'PASS: silent uninstall removed application files, Start shortcut and uninstall registration'

# Simulate a name collision, without opening Explorer. Only remove the exact
# temporary shortcut created here after verifying it survived both operations.
$original = $shell.CreateShortcut($shortcut)
$original.TargetPath = Join-Path $env:WINDIR 'explorer.exe'
$original.Save()
$originalHash = (Get-FileHash -LiteralPath $shortcut -Algorithm SHA256).Hash
try {
    Test-Installation $alternate $originalHash
} finally {
    if ((Test-Path -LiteralPath $shortcut -PathType Leaf) -and
        (Get-FileHash -LiteralPath $shortcut -Algorithm SHA256).Hash -eq $originalHash) {
        Remove-Item -LiteralPath $shortcut
    }
}
Assert-CleanMachine
Write-Host 'PASS: an unrelated shortcut survived installation and removal of the alternate shortcut'
$defaultInstall = $install
$install = Join-Path $env:RUNNER_TEMP ("Панель задач " + [guid]::NewGuid().ToString("N"))
$uninstaller = Join-Path $install 'Uninstall.exe'
Assert-CleanMachine
Test-Installation $shortcut '' $true
Assert-CleanMachine
Write-Host 'PASS: custom Unicode path, reinstall to remembered location, runtime and uninstall'
exit 0
