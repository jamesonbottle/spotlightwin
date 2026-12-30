# MSIX package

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
