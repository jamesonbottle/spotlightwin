# MSIX package

The package is unsigned. Windows 11 installs it only from an administrator PowerShell.

Get `msix/Spotlight.msix` from the `spotlight-x64` artifact of a CI run, then:

```powershell
Add-AppxPackage -Path .\Spotlight.msix -AllowUnsigned
```

Start **Spotlight** from the Start menu. A newer CI build installs over an older one with the same
command. To remove it:

```powershell
Get-AppxPackage Spotlight | Remove-AppxPackage
```

To build it locally (Visual Studio C++ workload and Windows SDK needed):

```powershell
dotnet publish src/Spotlight.Indexer -c Release -r win-x64 -o out/indexer
./packaging/pack-msix.ps1
```
