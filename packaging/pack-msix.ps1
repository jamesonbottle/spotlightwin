# Builds the unsigned MSIX. The indexer must already be published.
param(
    [string]$Indexer = 'out/indexer/Spotlight.Indexer.exe',
    [string]$Output = 'out/msix/Spotlight.msix',
    [version]$Version = '1.0.0.0'
)

$ErrorActionPreference = 'Stop'
$work = Join-Path ([IO.Path]::GetTempPath()) "spotlight-msix-$PID"
$layout = Join-Path $work 'layout'

try {
    # Optimized publish skips the step that writes the package (microsoft/WindowsAppSDK#6897).
    dotnet publish src/Spotlight.App -c Release -r win-x64 -p:Platform=x64 `
        -p:WindowsPackageType=MSIX -p:GenerateAppxPackageOnBuild=true -p:AppxPackageSigningEnabled=false `
        -p:UseOptimizedPublish=false -p:DebugType=none "-p:AppxPackageDir=$work/packages/"
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }

    $built = @(Get-ChildItem "$work/packages" -Recurse -Filter Spotlight.App*.msix |
        Where-Object { $_.FullName -notmatch 'Dependencies' })
    if ($built.Count -ne 1) { throw "Expected one package, found $($built.Count)" }

    $makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" |
        Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
    if (-not $makeappx) { throw 'makeappx.exe not found; install the Windows SDK' }

    & $makeappx.FullName unpack /o /p $built[0].FullName /d $layout | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Unpack failed' }

    # Written again by the pack below.
    foreach ($name in 'AppxBlockMap.xml', '[Content_Types].xml') {
        Remove-Item -LiteralPath (Join-Path $layout $name) -ErrorAction SilentlyContinue
    }

    # The app starts the indexer from its own folder.
    Copy-Item $Indexer (Join-Path $layout 'Spotlight.Indexer.exe')

    # en-US only: the Windows App SDK brings every language.
    Get-ChildItem $layout -Recurse -Filter *.mui |
        Where-Object { $_.Directory.Name -ne 'en-us' } |
        ForEach-Object { $_.Directory.FullName } | Sort-Object -Unique |
        ForEach-Object { Remove-Item $_ -Recurse -Force }

    if (Test-Path (Join-Path $layout 'coreclr.dll')) { throw 'The package is not the AOT build' }

    $manifest = Join-Path $layout 'AppxManifest.xml'
    $xml = [xml](Get-Content $manifest -Raw)
    $xml.Package.Identity.Version = $Version.ToString()
    $xml.Save($manifest)

    New-Item -ItemType Directory -Force (Split-Path $Output) | Out-Null
    & $makeappx.FullName pack /o /d $layout /p $Output | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Pack failed' }
    Write-Host "Package: $Output, version $Version"
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
