param(
    [string]$Configuration = 'Release',
    [string]$Version = ''
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path -Parent $PSScriptRoot

if (-not $Version) {
    [xml]$buildProps = Get-Content (Join-Path $repo 'Directory.Build.props') -Raw
    $Version = (($buildProps.Project.PropertyGroup | Select-Object -First 1).Version)
}
if (-not $Version) { throw 'Could not determine AppVersion from Directory.Build.props' }
if ($Version -notmatch '^\d+\.\d+\.\d+$') {
    throw "Invalid app version '$Version'. Expected format: major.minor.patch"
}

$dotnet = $null
$dotnetCandidates = @()
$dotnetCommand = Get-Command dotnet.exe -ErrorAction SilentlyContinue
if ($dotnetCommand) { $dotnetCandidates += $dotnetCommand.Source }
$dotnetCandidates += (Join-Path $env:USERPROFILE '.dotnet\dotnet.exe')
foreach ($candidate in $dotnetCandidates) {
    if (-not (Test-Path $candidate)) { continue }
    $sdks = & $candidate --list-sdks 2>$null
    if ($LASTEXITCODE -eq 0 -and $sdks) { $dotnet = $candidate; break }
}
if (-not $dotnet) { throw 'dotnet SDK not found' }

$iscc = (Get-Command iscc.exe -ErrorAction SilentlyContinue).Source
if (-not $iscc) {
    $candidates = @(
        'C:\Program Files (x86)\Inno Setup 6\ISCC.exe',
        'C:\Program Files\Inno Setup 6\ISCC.exe',
        (Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe')
    )
    $iscc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $iscc) {
    throw 'Inno Setup compiler (ISCC.exe) not found. Install Inno Setup 6 first.'
}

$publishDir = Join-Path $repo 'artifacts\publish'
if (Test-Path $publishDir) {
    Remove-Item -LiteralPath $publishDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $publishDir | Out-Null
$installerDir = Join-Path $repo 'artifacts\installer'
if (Test-Path $installerDir) {
    Remove-Item -LiteralPath $installerDir -Recurse -Force
}
New-Item -ItemType Directory -Force -Path $installerDir | Out-Null

& $dotnet publish (Join-Path $repo 'src\MeiPcAssistant.App\MeiPcAssistant.App.csproj') `
    -c $Configuration -r win-x64 --self-contained true -o $publishDir --nologo
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

& $iscc "/DAppVersion=$Version" (Join-Path $PSScriptRoot 'MeiPcAssistant.iss')
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$expectedInstaller = Join-Path $installerDir "MEI-PC-Assistant-Setup-$Version.exe"
if (-not (Test-Path -LiteralPath $expectedInstaller)) {
    throw "Installer was not created: $expectedInstaller"
}

# Files created inside a restricted workspace may inherit a Low mandatory
# integrity label. Inno Setup's SetupLdr must run at Medium integrity to
# extract itself into %TEMP%; otherwise installation fails with Error 5.
$icacls = Join-Path $env:SystemRoot 'System32\icacls.exe'
if (Test-Path -LiteralPath $icacls) {
    & $icacls $expectedInstaller /setintegritylevel Medium | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-Warning "Could not set Medium integrity level on installer: $expectedInstaller"
    }
}

Write-Output "Installer built: $expectedInstaller"
