# Builds the unsigned MSIX. The indexer must already be published.
param(
    [string]$Indexer = 'out/indexer/Spotlight.Indexer.exe',
    [string]$Output = 'out/msix/Spotlight.msix',
    [version]$Version = '1.0.0.0'
)

$ErrorActionPreference = 'Stop'
$work = Join-Path ([IO.Path]::GetTempPath()) "spotlight-msix-$PID"
$package = Join-Path $work 'package'
$layout = Join-Path $work 'layout'

try {
    # Optimized publish skips the step that writes the package (microsoft/WindowsAppSDK#6897).
    dotnet publish src/Spotlight.App -c Release -r win-x64 -p:Platform=x64 `
        -p:WindowsPackageType=MSIX -p:GenerateAppxPackageOnBuild=true -p:AppxPackageSigningEnabled=false `
        -p:UseOptimizedPublish=false -p:DebugType=none "-p:AppxPackageDir=$work/packages/" -o $layout
    if ($LASTEXITCODE -ne 0) { throw 'Publish failed' }

    $built = @(Get-ChildItem "$work/packages" -Recurse -Filter Spotlight.App*.msix |
        Where-Object { $_.FullName -notmatch 'Dependencies' })
    if ($built.Count -ne 1) { throw "Expected one package, found $($built.Count)" }

    $makeappx = Get-ChildItem "${env:ProgramFiles(x86)}\Windows Kits\10\bin\10.*\x64\makeappx.exe" |
        Sort-Object { [version]$_.Directory.Parent.Name } | Select-Object -Last 1
    if (-not $makeappx) { throw 'makeappx.exe not found; install the Windows SDK' }

    & $makeappx.FullName unpack /o /p $built[0].FullName /d $package | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Unpack failed' }

    # The package is written before native compilation, so it holds the managed build. The binaries
    # come from the publish output; the manifest, resource index and images from the package.
    # The two footprint files are written again by the pack below.
    $skip = '.dll', '.exe', '.mui', '.pdb', '.winmd'
    $root = (Resolve-Path -LiteralPath $package).ProviderPath
    Get-ChildItem -LiteralPath $root -Recurse -File |
        Where-Object {
            $_.Extension -notin $skip -and $_.Name -notin 'AppxBlockMap.xml', '[Content_Types].xml' -and
            $_.Name -notlike '*.deps.json' -and $_.Name -notlike '*.runtimeconfig.json'
        } |
        ForEach-Object {
            $target = Join-Path $layout ([IO.Path]::GetRelativePath($root, $_.FullName))
            if (-not (Test-Path -LiteralPath $target)) {
                New-Item -ItemType Directory -Force (Split-Path $target) | Out-Null
                Copy-Item -LiteralPath $_.FullName -Destination $target
            }
        }

    # The app starts the indexer from its own folder.
    Copy-Item $Indexer (Join-Path $layout 'Spotlight.Indexer.exe')

    foreach ($managed in 'coreclr.dll', 'Spotlight.App.dll') {
        if (Test-Path (Join-Path $layout $managed)) { throw "The package is not the AOT build: $managed" }
    }
    $foreign = Get-ChildItem $layout -Recurse -Filter *.mui | Where-Object { $_.Directory.Name -ne 'en-us' }
    if ($foreign) { throw "Other languages in the package: $($foreign.FullName -join ', ')" }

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
