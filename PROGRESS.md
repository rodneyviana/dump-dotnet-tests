# Progress

Status legend: [ ] not started, [~] in progress, [x] done

- [x] Step 1 - Scaffold solution/projects
  - `NetExtDumpLab.sln`, `src/ScenarioHost` (multi-target net6.0;net8.0;net9.0;net10.0),
    `src/LoadGenerator` (net8.0) created and building.
  - Packages added: ScenarioHost -> CoreWCF.Primitives 1.9.1, CoreWCF.Http 1.9.1,
    Microsoft.Data.SqlClient 7.0.2. LoadGenerator -> System.ServiceModel.Http /
    System.ServiceModel.Primitives 10.0.652802.
  - Confirmed installed SDKs: 6.0.136, 8.0.129, 9.0.119, 10.0.110. `dotnet-dump`
    global tool already installed (9.0.661903).
- [x] Step 2 - Generic fixtures (collections/arrays/xml/exceptions/gchandles/sockets/appdomain)
  - `Fixtures/CollectionsFixtures.cs`, `OrderRecord.cs`, `ExceptionFixtures.cs`,
    `XmlFixtures.cs`, `GcHandleFixtures.cs`, `SocketFixtures.cs`, `AppDomainFixtures.cs`.
- [x] Step 3 - Threading fixtures (`Fixtures/ThreadingFixtures.cs`: monitor-blocked,
  event-waiting, cpu-spin, timer-callback threads).
- [x] Step 4 - ASP.NET Core Kestrel host + endpoints (`Web/ScenarioEndpoints.cs`,
  `Web/ExceptionRecordingMiddleware.cs`, cookie auth wired in `Program.cs`).
- [x] Step 5 - CoreWCF service (`Wcf/IOrderService.cs`, `Wcf/OrderService.cs`,
  basicHttpBinding at `/soap/OrderService.svc`).
- [x] Step 6 - SQL fixtures (`Fixtures/SqlFixtures.cs`, Microsoft.Data.SqlClient,
  finished + idle + long-running WAITFOR DELAY command).
- [x] Step 7 - `Program.cs` wiring + readiness signal (writes `scenario-host.ready`
  file + prints `SCENARIO_READY` line once Kestrel is actually listening).
- [x] Step 8 - LoadGenerator implementation
  - `src/LoadGenerator/Program.cs` fires order CRUD calls (200/201/404), `/api/secure`
    (401/200), `/api/boom` (500), cookie-session repeats (`/api/whoami`/`/api/secure`
    reused cookies), HTTPS `/health`, and CoreWCF calls (`PutOrder`/`GetOrder`) via
    `ChannelFactory<IOrderServiceClient>`; leaves N `/api/slow` HTTP calls and one WCF
    `GetOrderSlow` call deliberately in flight, then holds for `--hold-seconds` so a
    dump can be captured mid-flight.
  - Fixed a CoreWCF/System.ServiceModel gotcha: `[MessageContract]` return types can't
    be mixed with plain typed parameters in the same operation (CoreWCF rejects it) -
    switched `OrderDetails` to a plain `[DataContract]` POCO with an explicit shared
    `Namespace`/`Name` instead.
  - Fixed a contract-name mismatch: client-side interface was named
    `IOrderServiceClient`, which produced different default WCF Action strings than
    the server's `IOrderService` - fixed via explicit `[ServiceContract(Name =
    "IOrderService")]` on the client interface.
  - `System.ServiceModel.Http`/`.Primitives` version `10.0.652802` ships lib/ref
    assets only for `net10.0`/`net462`/`netstandard2.0` (no `net8.0`), so
    LoadGenerator targets `net10.0` only (it's just a driver, doesn't need to match
    ScenarioHost's TFM under test).
- [x] Step 9 - capture-dump.sh script
  - `scripts/capture-dump.sh` runs ScenarioHost per TFM, waits for the
    `scenario-host.ready` file, runs LoadGenerator, settles briefly, runs
    `dotnet-dump collect`, writes a `manifest.json`, then stops the host. Adds
    `~/.dotnet/tools` to PATH since global tools aren't always on PATH in
    non-interactive shells.
  - End-to-end verified: ran the full matrix (net6.0/net8.0/net9.0/net10.0) - all
    four produced a dump + manifest under `dumps/<tfm>/` with the expected HTTP
    status codes (200/201/401/404/500) and a successful CoreWCF call in the log.
    net6.0 does start and run correctly at runtime despite its EOL/NU1903-adjacent
    build warnings, so it was kept in the TFM matrix.
- [x] Git repo initialized, committed, and pushed to
  `https://github.com/rodneyviana/dump-dotnet-tests` (`main` branch).
- [x] `.env` support: `DotNetEnv` (via `Env.TraversePath().Load()`) loads a repo-root
  `.env` in both `ScenarioHost` and `LoadGenerator` for standalone runs; `.env` is also
  sourced directly by `scripts/capture-dump.sh`. Documented in `.env.example`
  (`.env` itself is gitignored).
- [x] Replaced the copied NetExt docs with a project-specific `README.md`.
- [x] Root cause found for WinDBG/NetExt symbol resolution failures: Ubuntu's
  repackaged `dotnet` builds don't have matching symbols published to Microsoft's
  symbol servers. Added `force-dotnet-install.sh` (purges the distro packages and
  reinstalls the exact SDK/runtime versions via Microsoft's official
  `dotnet-install.sh`) and re-verified the full `capture-dump.sh` matrix afterward.
- [x] Added `scripts/build.sh` (restore + build, `--clean` wipes `bin`/`obj`) since
  there was no standalone build script before.
- [x] Added `.config/dotnet-tools.json` pinning `dotnet-dump` as a repo-local tool
  (moved from a stray root-level `dotnet-tools.json`); `capture-dump.sh` now prefers
  `dotnet tool restore` + `dotnet dotnet-dump` over a global PATH install, falling
  back to a global `dotnet-dump` if no manifest is present.

## Notes / open items
- SQL connection string is read from `--sql-connection-string` CLI arg,
  `DUMPLAB_SQL_CONNSTRING` (env/.env), or `SQL_CONNECTION_STRING` (capture-dump.sh's own
  var). `SqlFixtures.StartAsync` failures are now caught in `Program.cs` so a bad/
  unreachable connection string only skips `!wsql` instead of crashing the whole host.
- Found and fixed a real bug while testing `.env`: `ScenarioHost.csproj` had
  `InvariantGlobalization=true`, which breaks `Microsoft.Data.SqlClient` entirely
  ("Globalization Invariant Mode is not supported") - flipped to `false`. This would
  have silently broken `!wsql` even with a valid connection string.
- Not yet exercised against a real SQL Server/LocalDB/container - still needs a real
  connection string from the user to validate `!wsql` end-to-end.
- Manual dump-analysis verification (opening a produced dump in NetExt via lldb+SOS
  and confirming each targeted command's output) has NOT been done yet - that's the
  last item in the plan's Verification section and needs the user's NetExt build.
- CoreWCF's WSDL/metadata endpoint (`?wsdl`) was not enabled (returns 400) - not
  required since LoadGenerator's `ChannelFactory` doesn't need it, but browsing the
  WSDL manually would need `AddServiceModelMetadata()`/`UseServiceModelMetadata()`
  wiring if ever desired.
