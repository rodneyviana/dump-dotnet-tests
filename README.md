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
  `bin`/`obj` first; `--trust-dev-cert` trusts and verifies the local HTTPS
  development certificate).
- `scripts/capture-dump.sh` - runs `ScenarioHost` + `LoadGenerator` per target
  framework and captures a `dotnet-dump` snapshot while requests are still running.
- `force-dotnet-install.sh` - purges any Ubuntu/Canonical-packaged `dotnet` and
  reinstalls the exact SDK/runtime versions straight from Microsoft's
  `dotnet-install.sh`, automatically selecting native x64 or ARM64 packages.
  Other architectures are rejected before any changes are made.
  Ubuntu's repackaged .NET builds don't have matching symbols on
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

### Trust the local HTTPS development certificate

If ScenarioHost reports **"The ASP.NET Core developer certificate is not trusted"**,
run this one-time setup as the same user who runs ScenarioHost:

```bash
./scripts/build.sh --trust-dev-cert
# Both options can be combined in either order:
./scripts/build.sh --clean --trust-dev-cert
```

The trust step is opt-in because it changes the current user's certificate trust
and may prompt for confirmation. A failed trust or verification stops the build.
For setup without building, run:

```bash
dotnet dev-certs https --trust
dotnet dev-certs https --check --trust
```

On Linux, use a recent SDK (recommended: .NET 10); older SDKs such as .NET 6/8
don't support `--trust` on Linux. Official Linux support covers Ubuntu and Fedora.
Ensure `openssl` is on `PATH`; browser trust also requires `certutil` (provided
by `libnss3-tools` on Ubuntu or `nss-tools` on Fedora). Run the commands **without
sudo**, otherwise they configure root's certificate instead of yours.

OpenSSL-based clients on Linux may also need `SSL_CERT_DIR` set in the shell that
runs the client or ScenarioHost. Run `dotnet dev-certs https --trust --verbose`
and use the directory settings printed for your system, retaining the system CA
directory. A typical Ubuntu setting is:

```bash
export SSL_CERT_DIR="$HOME/.aspnet/dev-certs/trust:/usr/lib/ssl/certs"
```

Restart ScenarioHost and any open browsers after changing trust. These certificates
are for local development only. They don't affect trust for the multilingual XML
fixture's download from `raw.githubusercontent.com`; failures there require checking
network access and the system/proxy CA configuration, not trusting a localhost cert.
See Microsoft's [platform-specific certificate guidance](https://aka.ms/aspnet/https-trust-dev-cert)
if trust still fails.

### Capture dumps

Capture a dump for every configured target framework:

```bash
./scripts/capture-dump.sh
```

Slow requests default to a 400-second hold. To shorten the hold or capture
only one framework, use environment overrides (see the script for the full list):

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
