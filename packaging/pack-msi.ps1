# Builds the MSI with Visual Studio's setup project (the Microsoft Visual Studio Installer Projects
# extension). A setup project names every file, so it is written from the publish output each time.
param(
    [string]$Source = 'out/app',
    [string]$Output = 'out/msi/Spotlight.msi',
    [version]$Version = '1.0.0'
)

$ErrorActionPreference = 'Stop'

# Fixed for the life of the product: it is how a newer package finds the one to replace.
$upgradeCode = '{6C0B7C1E-2B8E-4E39-9C57-3F1A8D2E5B41}'

$root = (Resolve-Path -LiteralPath $Source).ProviderPath
foreach ($required in 'Spotlight.App.exe', 'Spotlight.Indexer.exe', 'Assets\Spotlight.ico') {
    if (-not (Test-Path (Join-Path $root $required))) { throw "$required is not in $Source" }
}

$studio = & "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe" -latest -property installationPath
if (-not $studio) { throw 'Visual Studio not found' }
$ide = Join-Path $studio 'Common7\IDE'
$outOfProc = Join-Path $ide 'CommonExtensions\Microsoft\VSI\DisableOutOfProcBuild'
if (-not (Test-Path $outOfProc)) { throw 'The Installer Projects extension is not installed' }

function Key { '_' + [guid]::NewGuid().ToString('N').ToUpperInvariant() }
function Text([string]$value) { '"8:' + $value.Replace('\', '\\') + '"' }
function Block([string]$name, [string[]]$lines) { @($name, '{') + $lines + @('}') }

$folderType = '{9EF0B969-E518-4E46-987F-47570745A589}'
$files = [System.Collections.Generic.List[string]]::new()
$keys = @{}
$target = Key
$menu = Key

# The files of one folder, and the blocks of the folders below it.
function Add-Folder([string]$path, [string]$key) {
    foreach ($file in Get-ChildItem -LiteralPath $path -File | Sort-Object Name) {
        $id = Key
        $keys[[IO.Path]::GetRelativePath($root, $file.FullName)] = $id
        $files.AddRange([string[]](Block "`"{1FB2D0AE-D3B9-43D4-B9DD-F88EC61E35DE}:$id`"" @(
            "`"SourcePath`" = $(Text $file.FullName)"
            "`"TargetName`" = $(Text $file.Name)"
            '"Tag" = "8:"'
            "`"Folder`" = `"8:$key`""
            '"Condition" = "8:"'
            '"Transitive" = "11:FALSE"'
            '"Vital" = "11:TRUE"'
            '"ReadOnly" = "11:FALSE"'
            '"Hidden" = "11:FALSE"'
            '"System" = "11:FALSE"'
            '"Permanent" = "11:FALSE"'
            '"SharedLegacy" = "11:FALSE"'
            '"PackageAs" = "3:1"'
            '"Register" = "3:1"'
            '"Exclude" = "11:FALSE"'
            '"IsDependency" = "11:FALSE"'
            '"IsolateTo" = "8:"')))
    }

    foreach ($folder in Get-ChildItem -LiteralPath $path -Directory | Sort-Object Name) {
        $id = Key
        Block "`"${folderType}:$id`"" (@(
            "`"Name`" = $(Text $folder.Name)"
            '"AlwaysCreate" = "11:FALSE"'
            '"Condition" = "8:"'
            '"Transitive" = "11:FALSE"'
            "`"Property`" = `"8:$(Key)`""
        ) + (Block '"Folders"' @(Add-Folder $folder.FullName $id)))
    }
}

$subfolders = @(Add-Folder $root $target)
$folders = (Block "`"{3C67513D-01DD-4637-8A68-80971EB9504F}:$target`"" (@(
        '"DefaultLocation" = "8:[ProgramFiles64Folder]Spotlight"'
        '"Name" = "8:#1925"'
        '"AlwaysCreate" = "11:FALSE"'
        '"Condition" = "8:"'
        '"Transitive" = "11:FALSE"'
        '"Property" = "8:TARGETDIR"'
    ) + (Block '"Folders"' $subfolders))) +
    (Block "`"{1525181F-901A-416C-8A58-119130FE478E}:$menu`"" (@(
        '"Name" = "8:#1919"'
        '"AlwaysCreate" = "11:FALSE"'
        '"Condition" = "8:"'
        '"Transitive" = "11:FALSE"'
        '"Property" = "8:ProgramMenuFolder"'
    ) + (Block '"Folders"' @())))

$shortcut = Block "`"{970C0BB2-C7D0-45D7-ABFA-7EC378858BC0}:$(Key)`"" @(
    '"Name" = "8:Spotlight"'
    '"Arguments" = "8:"'
    '"Description" = "8:"'
    '"ShowCmd" = "3:1"'
    '"IconIndex" = "3:0"'
    '"Transitive" = "11:FALSE"'
    "`"Target`" = `"8:$($keys['Spotlight.App.exe'])`""
    "`"Folder`" = `"8:$menu`""
    "`"WorkingFolder`" = `"8:$target`""
    '"Icon" = "8:"'
    '"Feature" = "8:"')

# Removes the indexer's scheduled tasks before the indexer itself goes.
$action = Key
$actions = Block "`"{4AA51A2D-7D85-4A59-BA75-B0809FC8B380}:$action`"" @(
    '"Name" = "8:Remove the indexer task"'
    '"Condition" = "8:"'
    "`"Object`" = `"8:$($keys['Spotlight.Indexer.exe'])`""
    '"FileType" = "3:2"'
    '"InstallAction" = "3:4"'
    '"Arguments" = "8:--unregister"'
    '"EntryPoint" = "8:"'
    '"Sequence" = "3:1"'
    "`"Identifier`" = `"8:$(Key)`""
    '"InstallerClass" = "11:FALSE"'
    '"CustomActionData" = "8:"'
    '"Run64Bit" = "11:TRUE"')

$product = @(
    '"Name" = "8:Microsoft Visual Studio"'
    '"ProductName" = "8:Spotlight"'
    "`"ProductCode`" = `"8:{$([guid]::NewGuid().ToString().ToUpperInvariant())}`""
    "`"PackageCode`" = `"8:{$([guid]::NewGuid().ToString().ToUpperInvariant())}`""
    "`"UpgradeCode`" = `"8:$upgradeCode`""
    '"AspNetVersion" = "8:4.0.30319.0"'
    '"RestartWWWService" = "11:FALSE"'
    '"RemovePreviousVersions" = "11:TRUE"'
    '"DetectNewerInstalledVersion" = "11:TRUE"'
    '"InstallAllUsers" = "11:TRUE"'
    "`"ProductVersion`" = `"8:$($Version.ToString(3))`""
    '"Manufacturer" = "8:Spotlight"'
    '"ARPHELPTELEPHONE" = "8:"'
    '"ARPHELPLINK" = "8:"'
    '"Title" = "8:Spotlight"'
    '"Subject" = "8:"'
    '"ARPCONTACT" = "8:Spotlight"'
    '"Keywords" = "8:"'
    '"ARPCOMMENTS" = "8:"'
    '"ARPURLINFOABOUT" = "8:"'
    "`"ARPPRODUCTICON`" = `"8:$($keys['Assets\Spotlight.ico'])`""
    '"ARPIconIndex" = "3:0"'
    '"SearchPath" = "8:"'
    '"UseSystemSearchPath" = "11:TRUE"'
    '"TargetPlatform" = "3:1"'
    '"PreBuildEvent" = "8:"'
    '"PostBuildEvent" = "8:"'
    '"RunPostBuildEvent" = "3:0"')

$configuration = Block '"Release"' @(
    '"DisplayName" = "8:Release"'
    '"IsDebugOnly" = "11:FALSE"'
    '"IsReleaseOnly" = "11:TRUE"'
    '"OutputFilename" = "8:Release\\Spotlight.msi"'
    '"PackageFilesAs" = "3:2"'
    '"PackageFileSize" = "3:-2147483648"'
    '"CabType" = "3:1"'
    '"Compression" = "3:2"'
    '"SignOutput" = "11:FALSE"'
    '"CertificateFile" = "8:"'
    '"PrivateKeyFile" = "8:"'
    '"TimeStampServer" = "8:"'
    '"InstallerBootstrapper" = "3:1"')

$deployable =
    (Block '"CustomAction"' $actions) +
    (Block '"DefaultFeature"' @('"Name" = "8:DefaultFeature"')) +
    (Block '"ExternalPersistence"' (Block '"LaunchCondition"' @())) +
    (Block '"File"' $files) +
    (Block '"FileType"' @()) +
    (Block '"Folder"' $folders) +
    (Block '"LaunchCondition"' @()) +
    (Block '"Locator"' @()) +
    (Block '"MsiBootstrapper"' @('"LangId" = "3:1033"', '"RequiresElevation" = "11:FALSE"')) +
    (Block '"Product"' $product) +
    (Block '"Shortcut"' $shortcut) +
    (Block '"UserInterface"' @()) +
    (Block '"MergeModule"' @()) +
    (Block '"ProjectOutput"' @())

$project = Block '"DeployProject"' (@(
    '"VSVersion" = "3:800"'
    '"ProjectType" = "8:{978C614F-708E-4E1A-B201-565925725DBA}"'
    '"IsWebType" = "8:FALSE"'
    '"ProjectName" = "8:Spotlight"'
    '"LanguageId" = "3:1033"'
    '"CodePage" = "3:1252"'
    '"UILanguageId" = "3:1033"'
    '"SccProjectName" = "8:"'
    '"SccLocalPath" = "8:"'
    '"SccAuxPath" = "8:"'
    '"SccProvider" = "8:"'
) + (Block '"Hierarchy"' @()) + (Block '"Configurations"' $configuration) + (Block '"Deployable"' $deployable))

function Invoke-Com($object, [string]$kind, [string]$name, [object[]]$arguments) {
    # PowerShell wraps values that come out of a pipeline; the installer rejects the wrapper as a
    # type mismatch.
    $plain = [object[]]::new($arguments.Count)
    for ($at = 0; $at -lt $plain.Count; $at++) { $plain[$at] = $arguments[$at].psobject.BaseObject }
    $object.GetType().InvokeMember($name, $kind, $null, $object, $plain)
}

# The rows of a query, each as the strings of its columns.
function Get-Rows($database, [string]$query, [int]$columns) {
    $view = Invoke-Com $database InvokeMethod OpenView @($query)
    $null = Invoke-Com $view InvokeMethod Execute @()
    while ($record = Invoke-Com $view InvokeMethod Fetch @()) {
        , @(1..$columns | ForEach-Object { Invoke-Com $record GetProperty StringData @($_) })
    }
    $null = Invoke-Com $view InvokeMethod Close @()
}

function Invoke-Statement($database, [string]$statement) {
    $view = Invoke-Com $database InvokeMethod OpenView @($statement)
    $null = Invoke-Com $view InvokeMethod Execute @()
    $null = Invoke-Com $view InvokeMethod Close @()
}

# On a real uninstall, not an upgrade, removes what the program saved: as the uninstalling user, the
# menu's settings and launch history; as SYSTEM, the index. A setup project's own actions run as
# SYSTEM with no condition of their own, so these are written into the package.
# Types: 18 (installed exe) + 1024 (deferred) + 64 (never fails the uninstall); 2048 runs as SYSTEM.
function Add-CleanupActions([string]$package) {
    $installer = New-Object -ComObject WindowsInstaller.Installer
    $database = Invoke-Com $installer InvokeMethod OpenDatabase @($package, 1)
    try {
        $rows = @(Get-Rows $database 'SELECT `File`, `FileName` FROM `File`' 2)
        $removal = @(Get-Rows $database "SELECT ``Sequence`` FROM ``InstallExecuteSequence`` WHERE ``Action``='RemoveFiles'" 1)
        if ($removal.Count -ne 1) { throw 'The package is not laid out as expected' }

        foreach ($action in @(
                @{ Name = 'ForgetUser'; Type = 1106; Program = 'Spotlight.App.exe'; Argument = '--forget'; Before = 2 }
                @{ Name = 'PurgeIndex'; Type = 3154; Program = 'Spotlight.Indexer.exe'; Argument = '--purge'; Before = 1 })) {
            $program = @($rows | Where-Object { $_[1].Split('|')[-1] -eq $action.Program })
            if ($program.Count -ne 1) { throw "$($action.Program) is not in the package" }
            Invoke-Statement $database ("INSERT INTO ``CustomAction`` (``Action``, ``Type``, ``Source``, ``Target``) " +
                "VALUES ('$($action.Name)', $($action.Type), '$($program[0][0])', '$($action.Argument)')")
            Invoke-Statement $database ("INSERT INTO ``InstallExecuteSequence`` (``Action``, ``Condition``, ``Sequence``) " +
                "VALUES ('$($action.Name)', 'REMOVE=`"ALL`" AND NOT UPGRADINGPRODUCTCODE', $([int]$removal[0][0] - $action.Before))")
        }

        # A setup project's shortcut is an advertised one, which cannot take its icon from the program
        # and shows a blank one for an .ico file. An ordinary shortcut shows the program's own icon.
        Invoke-Statement $database "INSERT INTO ``Property`` (``Property``, ``Value``) VALUES ('DISABLEADVTSHORTCUTS', '1')"
        $null = Invoke-Com $database InvokeMethod Commit @()
    }
    finally {
        # The file stays locked while these live.
        $null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($database)
        $null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($installer)
        [GC]::Collect()
        [GC]::WaitForPendingFinalizers()
    }
}

$work = Join-Path ([IO.Path]::GetTempPath()) "spotlight-msi-$PID"
try {
    New-Item -ItemType Directory -Force $work | Out-Null
    $definition = Join-Path $work 'Spotlight.vdproj'
    Set-Content -LiteralPath $definition -Value $project -Encoding utf8NoBOM

    # Without this the command line cannot build a setup project (HRESULT 8000000A).
    Push-Location $outOfProc
    try { & .\DisableOutOfProcBuild.exe | Out-Host } finally { Pop-Location }

    $log = Join-Path $work 'build.log'
    & (Join-Path $ide 'devenv.com') $definition /Build Release /Out $log | Out-Host
    $exit = $LASTEXITCODE
    $built = Join-Path $work 'Release\Spotlight.msi'
    if ($exit -ne 0 -or -not (Test-Path $built)) {
        if (Test-Path $log) { Get-Content $log | Out-Host }
        throw "The setup project did not build (exit code $exit)"
    }

    Add-CleanupActions $built

    New-Item -ItemType Directory -Force (Split-Path $Output) | Out-Null
    Copy-Item -LiteralPath $built -Destination $Output -Force
    Write-Host "Package: $Output, version $($Version.ToString(3)), $($keys.Count) files"
}
finally {
    Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
}
