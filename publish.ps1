# Builds the Windows release, publish\BfresStudio-<version>-win-x64.zip. It uploads nothing: attach the file to a release by hand.
# The version is the one in Directory.Build.props, and the release's tag has to match it for the updater to take it.
$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$out = Join-Path $root 'publish\win-x64'
$build = Join-Path $out 'BfresStudio'
if (Test-Path -LiteralPath $out) { Remove-Item -LiteralPath $out -Recurse -Force }

dotnet publish (Join-Path $root 'src\BfresStudio.App') -c Release -r win-x64 --self-contained false -o $build --artifacts-path (Join-Path $out 'obj') `
    -p:StudioRelease=true -p:DebugType=none -p:DebugSymbols=false "-p:PathMap=$root=/_/"
if ($LASTEXITCODE -ne 0) { exit $LASTEXITCODE }

$version = Get-Content -LiteralPath (Join-Path $build 'release-files.txt') -TotalCount 1
$zip = Join-Path $root "publish\BfresStudio-$version-win-x64.zip"
if (Test-Path -LiteralPath $zip) { Remove-Item -LiteralPath $zip -Force }
Compress-Archive -LiteralPath $build -DestinationPath $zip
Write-Host "Made $zip"
