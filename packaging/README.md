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

The first file search of an installed copy asks for administrator approval once and registers a
scheduled task, which later searches use without a prompt. Removing the package leaves the task; delete
it from an administrator PowerShell, signed in as the same user:

```powershell
schtasks /delete /tn "Spotlight Indexer $([Security.Principal.WindowsIdentity]::GetCurrent().User.Value)" /f
```

To build it locally (Visual Studio C++ workload and Windows SDK needed):

```powershell
dotnet publish src/Spotlight.Indexer -c Release -r win-x64 -o out/indexer
./packaging/pack-msix.ps1
```
