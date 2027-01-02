# NextGenSoftware.Logging

**A flexible, pluggable logging library** with a clean `ILogger`/`ILogProvider` abstraction — used across the entire [OASIS Omniverse](https://oasisomniverse.one) ecosystem (HoloNET, OASIS API, STAR ODK, OurWorld, and more).

[![NuGet](https://img.shields.io/nuget/v/NextGenSoftware.Logging.svg)](https://www.nuget.org/packages/NextGenSoftware.Logging)
[![License: MIT](https://img.shields.io/badge/License-MIT-blue.svg)](https://github.com/NextGenSoftwareUK/NextGenSoftware-Libraries/blob/main/LICENSE)
[![.NET](https://img.shields.io/badge/.NET-8%20%7C%209%20%7C%2010-purple.svg)](https://dotnet.microsoft.com)

Part of the **OASIS Omniverse v2.0 Reboot**. Visit [oasisomniverse.one](https://oasisomniverse.one).

---

## Features

- **Pluggable provider model** — register multiple simultaneous providers; all receive every log call
- Built-in **`DefaultLogProvider`** that logs to the console (in colour) and to a file
- **Log files written in the background**, so logging never waits for the disk, with a size limit per file and a limit on how many are kept
- **NLog integration** via the companion [`NextGenSoftware.Logging.NLog`](https://www.nuget.org/packages/NextGenSoftware.Logging.NLog) package
- Write your own provider by implementing `ILogProvider`
- Configurable **log levels**, and `logger.IsEnabled(type)` to skip building messages nobody will see
- Multi-target: **.NET 8, .NET 9, .NET 10**

---

## Installation

```bash
dotnet add package NextGenSoftware.Logging
```

---

## Quick Start

```csharp
using NextGenSoftware.Logging;

var logger = new Logger();
var provider = new DefaultLogProvider(pathToLogFile: "Logs", logFileName: "app.log"); // console and file
logger.AddLogProvider(provider);

logger.Log("Something looks odd.", LogType.Warning);
logger.Log("Something went wrong!", LogType.Error);

provider.Flush(); // optional: waits until everything logged so far is in the file
```

---

## Custom Provider

```csharp
using NextGenSoftware.Logging;
using NextGenSoftware.Logging.Interfaces;

public class MyProvider : LogProviderBase, ILogProvider
{
    public void Log(string message, LogType type, bool logToFile = true, bool logToConsole = true, bool showWorkingAnimation = false, bool logOnNewLine = true, bool insertExtraNewLineAfterLogMessage = false, int? indentLogMessagesBy = 1, bool nextMessageOnSameLine = false)
    {
        if (IsEnabled(type))
            MyTelemetrySystem.Send(message, type.ToString());
    }

    public void Log(string message, LogType type, bool logToFile = true, bool logToConsole = true, ConsoleColor consoleColour = ConsoleColor.White, bool showWorkingAnimation = false, bool logOnNewLine = true, bool insertExtraNewLineAfterLogMessage = false, int? indentLogMessagesBy = 1, bool nextMessageOnSameLine = false)
    {
        if (IsEnabled(type))
            MyTelemetrySystem.Send(message, type.ToString());
    }
}

logger.AddLogProvider(new MyProvider());
```

---

## Log Levels

| Level | Use |
|---|---|
| `LogType.Debug` | Verbose trace for development |
| `LogType.Info` | Normal operational messages |
| `LogType.Warning` | Recoverable unexpected conditions |
| `LogType.Error` | Failures requiring attention |

Only warnings and errors are logged unless you ask for more:

```csharp
LogConfig.FileLoggingMode = LoggingMode.WarningsErrorsInfoAndDebug;
LogConfig.ConsoleLoggingMode = LoggingMode.WarningsErrorsAndInfo;
```

---

- [oasisomniverse.one](https://oasisomniverse.one) | [GitHub](https://github.com/NextGenSoftwareUK/NextGenSoftware-Libraries)

MIT — Copyright (c) NextGen Software Ltd 2019 - 2026