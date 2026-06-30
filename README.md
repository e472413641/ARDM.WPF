# ARDM.WPF

WPF port of [Another Redis Desktop Manager](https://github.com/qishibo/AnotherRedisDesktopManager) for **.NET Framework 4.8**.

Licensed under the [MIT License](LICENSE).

## Features

- Connection management (Standalone, Cluster, Sentinel, SSH tunnel, TLS, ACL, Readonly)
- SCAN-based key browsing with flat list and tree view
- Key editors for string, hash, list, set, zset, stream, and RedisJSON
- Format viewers (Text, Hex, Binary, JSON, Gzip, Deflate, Custom scripts)
- Status, CLI console, Command log, Slow log, Memory analysis
- Key import/export (DUMP/RESTORE), batch command import, Flush DB
- Connection import/export (`.ano` format compatible with original ARDM)
- Settings: theme, language, key batch size, auto-update check

## Requirements

- Windows
- .NET Framework 4.8
- Redis server for testing

## Build

```powershell
cd ARDM.WPF
dotnet restore
dotnet build
```

Run: `ARDM.WPF\bin\Debug\net48\ARDM.WPF.exe`

## Project Structure

- `ARDM.Core` — Redis client, SSH tunnels, storage, formatters
- `ARDM.WPF` — MahApps.Metro UI, MVVM views and view models

## Configuration Storage

 `%AppData%\ARDM\` — connections, settings, search history, custom formatters

## CLI Launch

```
ARDM.WPF.exe --host 127.0.0.1 --port 6379 --save
```
