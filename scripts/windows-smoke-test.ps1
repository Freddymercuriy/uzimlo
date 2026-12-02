# Builds the per-user installer from the publish stage and smoke-tests it on Windows (F-13, F-21, F-22):
# silent install without admin rights, files and Start-menu shortcut present, installed UzImlo.exe
# --selftest, cold-start measurement, portable zip self-test, silent uninstall leaves nothing behind.
# Usage (after scripts/publish.sh): pwsh scripts/windows-smoke-test.ps1 -Version 1.0.0
param(
    [Parameter(Mandatory = $true)][string]$Version,
    [string]$Rid = "win-x64"
)
$ErrorActionPreference = "Stop"
$root = Resolve-Path (Join-Path $PSScriptRoot "..")
$stage = Join-Path $root "artifacts\stage\$Rid\UzImlo"
$dist = Join-Path $root "artifacts\dist"
$work = Join-Path ([System.IO.Path]::GetTempPath()) "uzimlo-smoke-$PID"
New-Item -ItemType Directory -Force -Path $work | Out-Null

function Step($text) { Write-Host "== $text" }

# 1. Inno Setup
$iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
    $iscc = @("${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe", "$env:ProgramFiles\Inno Setup 6\ISCC.exe", "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $iscc) {
    Step "installing Inno Setup (build tool)"
    choco install innosetup -y --no-progress | Out-Null
    $iscc = "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe"
}
Step "ISCC: $iscc"

# 2. Installer
& $iscc /Q "/DAppVersion=$Version" "/DSourceDir=$stage" "/DOutputDir=$dist" (Join-Path $root "installer\UzImlo.iss")
if ($LASTEXITCODE -ne 0) { throw "ISCC failed with $LASTEXITCODE" }
$setup = Join-Path $dist "UzImlo-Setup-$Version.exe"
if (-not (Test-Path $setup)) { throw "installer not found: $setup" }
Step ("installer: {0:N1} MB" -f ((Get-Item $setup).Length / 1MB))

# 3. Silent per-user install
$dir = Join-Path $work "Programs\UzImlo"
$p = Start-Process -FilePath $setup -ArgumentList @("/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CURRENTUSER", "/DIR=`"$dir`"", "/LOG=`"$work\install.log`"") -Wait -PassThru
if ($p.ExitCode -ne 0) { Get-Content "$work\install.log" -Tail 30; throw "installer exited with $($p.ExitCode)" }
foreach ($f in @("UzImlo.exe", "uzimlo-cli.exe", "data\compiled\uzimlo-lat95.dfa", "data\morphology\uzbek.morph", "THIRD_PARTY_NOTICES.md", "unins000.exe")) {
    if (-not (Test-Path (Join-Path $dir $f))) { throw "missing after install: $f" }
}
if (Test-Path (Join-Path $dir "portable.txt")) { throw "portable.txt must not be installed" }
$shortcut = Join-Path ([Environment]::GetFolderPath("Programs")) "UzImlo.lnk"
if (-not (Test-Path $shortcut)) { throw "Start-menu shortcut missing: $shortcut" }
Step "installed to $dir (no administrator rights requested)"

# 4. Self-test of the installed program
$exe = Join-Path $dir "UzImlo.exe"
$p = Start-Process -FilePath $exe -ArgumentList "--selftest" -Wait -PassThru -NoNewWindow -RedirectStandardOutput "$work\selftest.txt"
Get-Content "$work\selftest.txt"
if ($p.ExitCode -ne 0) { throw "installed UzImlo.exe --selftest exited with $($p.ExitCode)" }
"Bu kitb yaxshi." | & (Join-Path $dir "uzimlo-cli.exe") check
if ($LASTEXITCODE -ne 1) { throw "uzimlo-cli check should report one issue (exit 1), got $LASTEXITCODE" }
$global:LASTEXITCODE = 0  # the expected exit code 1 above must not fail the CI step

# 5. Cold start (window shown + first check), measured twice; informational if no desktop is available
foreach ($run in 1..2) {
    $report = Join-Path $work "startup-$run.txt"
    $p = Start-Process -FilePath $exe -ArgumentList @("--measure-startup", "`"$report`"") -PassThru
    if (-not $p.WaitForExit(90000)) { $p.Kill(); Write-Warning "start-up run $run did not finish in 90 s (no interactive desktop?)"; continue }
    if (Test-Path $report) { Write-Host "start-up run ${run}: $((Get-Content $report) -join ' ')" } else { Write-Warning "start-up run $run wrote no report" }
}

# 5b. Screenshots of the installed program on the real desktop, light and dark (informational:
#     they show fonts, title bar and backdrop as Windows draws them; a failed capture never fails
#     the test, but the program must stay running: it starts here with a document and with a
#     settings file that holds one key only, as after an upgrade or a manual edit)
$crashed = $null
try {
    Add-Type -AssemblyName System.Drawing, System.Windows.Forms
    try { Set-DisplayResolution -Width 1920 -Height 1080 -Force | Out-Null } catch { }
    $shots = Join-Path $dist "screenshots"
    New-Item -ItemType Directory -Force $shots | Out-Null
    $sample = Join-Path $PSScriptRoot "smoke-sample.txt"
    $userData = Join-Path $env:APPDATA "UzImlo"
    $hadUserData = Test-Path $userData
    foreach ($theme in @("light", "dark")) {
        New-Item -ItemType Directory -Force $userData | Out-Null
        Set-Content -Path (Join-Path $userData "settings.json") -Value "{ `"theme`": `"$theme`", `"showIzoh`": true }" -Encoding utf8
        $p = Start-Process -FilePath $exe -ArgumentList "`"$sample`"" -PassThru
        Start-Sleep -Seconds 8
        if ($p.HasExited) { $crashed = "UzImlo.exe exited with $($p.ExitCode) when started with a document and a settings.json holding only the theme ($theme)"; break }
        $b = [System.Windows.Forms.Screen]::PrimaryScreen.Bounds
        $bmp = New-Object System.Drawing.Bitmap $b.Width, $b.Height
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($b.Location, [System.Drawing.Point]::Empty, $b.Size)
        $bmp.Save((Join-Path $shots "windows-$theme.png"), [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
        if (-not $p.HasExited) { $p.Kill() }
        $p.WaitForExit(10000) | Out-Null
    }
    if (-not $hadUserData) { Remove-Item $userData -Recurse -Force -ErrorAction SilentlyContinue }
    if (-not $crashed) { Step "screenshots saved to $shots ($($b.Width)x$($b.Height))" }
} catch { Write-Warning "screenshots skipped: $_" }
if ($crashed) { throw $crashed }

# 6. Portable zip
$zip = Join-Path $dist "UzImlo-$Version-portable-$Rid.zip"
Expand-Archive -Path $zip -DestinationPath (Join-Path $work "portable") -Force
$pexe = Join-Path $work "portable\UzImlo\UzImlo.exe"
if (-not (Test-Path (Join-Path $work "portable\UzImlo\portable.txt"))) { throw "portable.txt missing from the zip" }
$p = Start-Process -FilePath $pexe -ArgumentList "--selftest" -Wait -PassThru -NoNewWindow -RedirectStandardOutput "$work\selftest-portable.txt"
Get-Content "$work\selftest-portable.txt" | Select-Object -Last 1
if ($p.ExitCode -ne 0) { throw "portable UzImlo.exe --selftest exited with $($p.ExitCode)" }

# 7. Silent uninstall
$p = Start-Process -FilePath (Join-Path $dir "unins000.exe") -ArgumentList @("/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART") -Wait -PassThru
$deadline = (Get-Date).AddSeconds(60)
while ((Test-Path $exe) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 1 }
if (Test-Path $exe) { throw "UzImlo.exe still present after uninstall" }
if (Test-Path $shortcut) { throw "Start-menu shortcut still present after uninstall" }
$left = if (Test-Path $dir) { @(Get-ChildItem -Recurse -File $dir).Count } else { 0 }
if ($left -gt 0) { throw "$left file(s) left in $dir after uninstall" }
Step "uninstalled cleanly"
Write-Host "windows smoke test: OK"
exit 0
