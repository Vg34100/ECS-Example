# Builds the itch.io release of VECTOR (nothing is uploaded).
#   powershell -NoProfile -ExecutionPolicy Bypass -File tools\release-itch.ps1 [-Demo] [-OutDir A:\tmp\vector-release] [-SkipSmoke]
# 1. dotnet publish, Release (DevMode off), Windows x64, self-contained (players need no .NET install).
# 2. Copies only what VECTOR needs into <OutDir>\stage\VECTOR (no .pdb, no other prototypes' art), renames the exe VECTOR.exe,
#    adds README.txt (and demo.txt with -Demo: Arcade up to VOLTAGE 3 + Story Act I).
# 3. Zips it to <OutDir>\VECTOR-<yyyyMMdd>[-demo]-win64.zip and prints the size.
# 4. Smoke test: unzips the zip into <OutDir>\smoke and runs the game there for 25 s with the autoplay bot on a separate,
#    invisible desktop (muted, sandboxed saves: your real saves are not touched), then checks its output for errors.
param(
    [switch]$Demo,
    [string]$OutDir = "A:\tmp\vector-release",
    [switch]$SkipSmoke
)
$ErrorActionPreference = "Stop"
$repo = Split-Path -Parent $PSScriptRoot
$csproj = Join-Path $repo "ECS-Base.csproj"
$stamp = Get-Date -Format "yyyyMMdd"
$suffix = if ($Demo) { "-demo" } else { "" }
$name = "VECTOR-$stamp$suffix-win64"
$publish = Join-Path $OutDir "publish"
$stage = Join-Path $OutDir "stage"
$game = Join-Path $stage "VECTOR"
$zip = Join-Path $OutDir "$name.zip"

foreach ($dir in @($publish, $stage)) { if (Test-Path $dir) { Remove-Item -Recurse -Force $dir } }
New-Item -ItemType Directory -Force -Path $OutDir, $game | Out-Null

Write-Host "== publish (Release, win-x64, self-contained)"
& dotnet publish "$csproj" -c Release -r win-x64 --self-contained true -o "$publish" --disable-build-servers -nodeReuse:false -v:minimal
if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)" }

Write-Host "== stage"
# Other prototypes' runtime art (Dig, GARDEN CREW) is not needed by VECTOR; debug files never ship.
$skipDirs = @("Content\Dig", "Content\GardenCrew")
Get-ChildItem -Path $publish -Recurse -File | ForEach-Object {
    $rel = $_.FullName.Substring($publish.Length + 1)
    if ($rel -like "*.pdb" -or $rel -like "debug*.txt") { return }
    foreach ($skip in $skipDirs) { if ($rel.StartsWith($skip + "\")) { return } }
    $target = Join-Path $game $rel
    New-Item -ItemType Directory -Force -Path (Split-Path -Parent $target) | Out-Null
    Copy-Item $_.FullName $target
}
# The apphost has the dll name built in, so the exe can carry the game's name.
Rename-Item (Join-Path $game "ECS-Base.exe") "VECTOR.exe"
if ($Demo) { Set-Content -Path (Join-Path $game "demo.txt") -Value "VECTOR demo build: delete this file for the full game." -Encoding ASCII }

$readme = @"
VECTOR
======
A retro vector twin-stick shooter.$(if ($Demo) { "`r`nThis is the DEMO: Arcade up to VOLTAGE 3 and Story Act I." })

START
  Unzip the folder anywhere and run VECTOR.exe. Nothing to install (Windows 10/11, 64-bit).

CONTROLS (keyboard and mouse; rebind in SETTINGS > CONTROLS)
  Move            W A S D
  Aim / fire      mouse / left button
  Fire secondary  right button (or E)
  Ability         Q
  Dash            SHIFT
  REWRITE         hold R near an enemy (turns it into an ally)
  Pause           ESC or P
  Fullscreen      F11 or ALT+ENTER

CONTROLS (controller)
  Move / aim      left stick / right stick
  Fire / secondary  RT / LT
  Dash / ability  LB / RB
  REWRITE         hold X
  Pause           START
  Menus           D-pad or left stick, A to pick, B to go back, LB / RB to change page

SAVES
  %LOCALAPPDATA%\VectorArena\  (paste that into the Explorer address bar)
  Each file keeps a .bak copy. To start over, close the game and delete the folder.

REPORTING A BUG
  Tell us what you did, what you saw and what you expected. Please attach:
    - debug.txt and debug-previous.txt from the VECTOR folder (written on every launch)
    - a screenshot or a short clip if you can
  Send it through the itch.io page comments or the community board.
"@
Set-Content -Path (Join-Path $game "README.txt") -Value $readme -Encoding UTF8

Write-Host "== zip"
if (Test-Path $zip) { Remove-Item -Force $zip }
Compress-Archive -Path $game -DestinationPath $zip -CompressionLevel Optimal
$zipMb = [math]::Round((Get-Item $zip).Length / 1MB, 1)
$folderMb = [math]::Round(((Get-ChildItem $game -Recurse -File | Measure-Object Length -Sum).Sum) / 1MB, 1)
$files = (Get-ChildItem $game -Recurse -File).Count
Write-Host "[release] zip $zip"
Write-Host "[release] size zip=$zipMb MB folder=$folderMb MB files=$files"

if ($SkipSmoke) { exit 0 }

Write-Host "== smoke (hidden autoplay from the unzipped release)"
$smoke = Join-Path $OutDir "smoke"
if (Test-Path $smoke) { Remove-Item -Recurse -Force $smoke }
Expand-Archive -Path $zip -DestinationPath $smoke
$exeDir = Join-Path $smoke "VECTOR"
$runOut = Join-Path $OutDir "smoke-run"
New-Item -ItemType Directory -Force -Path $runOut | Out-Null
$env:RUN = "VECTOR.exe vector --autoplay --seconds 25 --bot default --out `"$runOut`""
$env:STDOUT = Join-Path $runOut "stdout.txt"
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot "run-hidden.ps1") -WorkingDirectory $exeDir -FromEnv
$exit = $LASTEXITCODE
$stdout = if (Test-Path $env:STDOUT) { Get-Content $env:STDOUT -Raw } else { "" }
$debug = Join-Path $exeDir "debug.txt"
$debugText = if (Test-Path $debug) { Get-Content $debug -Raw } else { "" }
$bad = @()
foreach ($pattern in @("Error updating system", "Unhandled exception", "CRASH", "Exception:")) {
    if ($stdout -match [regex]::Escape($pattern) -or $debugText -match [regex]::Escape($pattern)) { $bad += $pattern }
}
$devOff = $debugText -notmatch "DevMode: on"
Write-Host "[release] smoke exit=$exit problems=$($bad.Count) $($bad -join ', ') stdout=$($stdout.Length) chars"
if ($exit -ne 0 -or $bad.Count -gt 0) { Write-Host "[release] SMOKE FAILED: see $runOut"; exit 1 }
Write-Host "[release] smoke OK"
