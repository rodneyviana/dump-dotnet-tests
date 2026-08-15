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
- [ ] Step 8 - LoadGenerator implementation
- [ ] Step 9 - capture-dump.sh script

`dotnet build NetExtDumpLab.sln` succeeds with 0 errors across net6.0/net8.0/net9.0/net10.0
(pinned `System.Security.Cryptography.Xml` 10.0.11 directly to clear the NU1903
vulnerability warning from CoreWCF's transitive 8.0.3 reference).

## Notes / open items
- Still need to verify net6.0 actually RUNS the CoreWCF/SqlClient stack at runtime (only
  build-verified so far); may drop net6.0 if it fails at startup.
- SQL connection string is read from `--sql-connection-string` CLI arg or
  `DUMPLAB_SQL_CONNSTRING` env var; scenario is skipped with a console warning if absent.
- Not yet runtime-tested: need to smoke test endpoints via curl, and confirm CoreWCF
  endpoint actually responds to SOAP calls, before wiring LoadGenerator against it.
