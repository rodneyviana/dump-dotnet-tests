# dump-dotnet-tests

A .NET Core scenario lab for generating Linux process dumps that exercise the
domain-specific commands in [NetExt](https://github.com/rodneyviana/netext) - things
like `!whttp`, `!wdict`, `!wservice`, `!wsql`, `!wcookie`, `!wtoken`, `!wthreads`, and
friends. A single long-running process roots every fixture (collections, exceptions,
threads, sockets, XML, ASP.NET Core HTTP traffic, a CoreWCF service, SQL commands) so
**one dump captures everything at once**, across several target .NET runtimes.

See [PLAN.md](PLAN.md) for the full design/decisions and [PROGRESS.md](PROGRESS.md)
for current status.

## Layout

- `src/ScenarioHost` - multi-targeted (`net6.0;net8.0;net9.0;net10.0`) ASP.NET Core
  app that hosts every fixture:
  - `Fixtures/` - collections (`Dictionary`/`Hashtable`/`ConcurrentDictionary`),
    arrays, exceptions, GC handles, sockets, threading, `AppDomain`/
    `AssemblyLoadContext`, claims/tokens, and SQL commands.
  - `Web/` - minimal-API endpoints covering assorted verbs/status codes, cookie
    auth, and a slow endpoint that stays in flight.
  - `Wcf/` - a CoreWCF `IOrderService` (basicHttpBinding) at `/soap/OrderService.svc`.
- `src/LoadGenerator` - drives >=10 concurrent HTTP/HTTPS/WCF calls against a running
  `ScenarioHost`, deliberately leaving some slow calls in flight.
- `scripts/build.sh` - restores and builds the whole solution (`--clean` wipes
  `bin`/`obj` first).
- `scripts/capture-dump.sh` - runs `ScenarioHost` + `LoadGenerator` per target
  framework and captures a `dotnet-dump` snapshot while requests are still running.
- `force-dotnet-install.sh` - purges any Ubuntu/Canonical-packaged `dotnet` and
  reinstalls the exact SDK/runtime versions straight from Microsoft's
  `dotnet-install.sh`. Ubuntu's repackaged .NET builds don't have matching symbols on
  Microsoft's symbol servers, so WinDBG/NetExt can't resolve them - run this once if
  you hit that.
- `.config/dotnet-tools.json` - pins the exact `dotnet-dump` version as a repo-local
  tool, so it always matches the Microsoft-installed SDKs (`dotnet tool restore`).

## Prerequisites

- .NET SDKs for whichever `TargetFrameworks` you want to exercise (see
  `src/ScenarioHost/ScenarioHost.csproj`), installed from Microsoft (not a Linux
  distro's package manager - see `force-dotnet-install.sh`) so WinDBG/NetExt can
  resolve symbols against the runtime.
- `dotnet-dump`: `dotnet tool restore` (uses the pinned version in
  `.config/dotnet-tools.json`) or `dotnet tool install --global dotnet-dump`.
- Optional: a real SQL Server/LocalDB/container connection string to exercise the
  `!wsql` fixture (skipped otherwise).

## Usage

Build everything:

```bash
./scripts/build.sh
```

Capture a dump for every configured target framework:

```bash
./scripts/capture-dump.sh
```

Useful environment overrides (see the top of the script for the full list):

```bash
TFMS="net8.0" HOLD_SECONDS=30 SETTLE_SECONDS=5 \
SQL_CONNECTION_STRING="Server=...;Database=...;User Id=...;Password=...;" \
./scripts/capture-dump.sh
```

Dumps land under `dumps/<tfm>/`, each with a matching `.log` (ScenarioHost console
output) and `.manifest.json` (TFM, pid, ports, timestamp). `dumps/` is gitignored -
copy the files you want to keep elsewhere before analyzing them with NetExt.

## Excluded scenarios

`!widnauls` (needs a Time Travel Debugging `.run` trace) and `!wsetruntime` (needs two
CLRs hosted side-by-side) are out of scope. `!wtime`, `!wapppool`, IIS-specific
commands, `!wconfig`, and `!wruntime` have no fixture either - see PLAN.md for why.
