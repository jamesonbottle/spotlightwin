# Installers

Each GitHub release has two unsigned packages of the same build. Install one of them, not both.

## MSI

Run `Spotlight.msi`. It installs to `C:\Program Files\Spotlight` and adds a Start menu entry; a newer
release installs over an older one. Remove it in Settings, Apps; that also removes the indexer's
scheduled task. The first file search asks for administrator approval once and registers the task.

To build it locally (Visual Studio with the C++ workload and the Microsoft Visual Studio Installer
Projects extension):

```powershell
dotnet publish src/Spotlight.Indexer -c Release -r win-x64 -o out/indexer
dotnet publish src/Spotlight.App -c Release -r win-x64 -p:Platform=x64 -o out/app
Copy-Item out/indexer/Spotlight.Indexer.exe out/app/
./packaging/pack-msi.ps1
```

## MSIX

The package is unsigned. Windows 11 installs it only from an administrator PowerShell.

Get `Spotlight.msix` from the latest GitHub release, then:

```powershell
Add-AppxPackage -Path .\Spotlight.msix -AllowUnsigned
```

Start **Spotlight** from the Start menu. A newer release installs over an older one with the same
command. To remove it:

```powershell
Get-AppxPackage Spotlight | Remove-AppxPackage
```

The installed package asks for administrator approval each time the indexer starts, which it does on
the first file search and again after five idle minutes.

To build it locally (Visual Studio C++ workload and Windows SDK needed):

```powershell
dotnet publish src/Spotlight.Indexer -c Release -r win-x64 -o out/indexer
./packaging/pack-msix.ps1
```
