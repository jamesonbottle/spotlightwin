# Installer

Each GitHub release has one unsigned MSI.


Run `Spotlight.msi`. It installs to `C:\Program Files\Spotlight` and adds a Start menu entry; a newer
release installs over an older one. Remove it in Settings, Apps; that also stops the program and removes
the indexer's scheduled task, its index, and each user's launch history and settings. An upgrade keeps
them. A user who is signed out during removal keeps a harmless sign-in entry in the registry. The first file search asks for administrator approval once and registers the task.

To build it locally (Visual Studio with the C++ workload and the Microsoft Visual Studio Installer
Projects extension):

```powershell
dotnet publish src/Spotlight.Indexer -c Release -r win-x64 -o out/indexer
dotnet publish src/Spotlight.App -c Release -r win-x64 -p:Platform=x64 -o out/app
Copy-Item out/indexer/Spotlight.Indexer.exe out/app/
./packaging/pack-msi.ps1
```

