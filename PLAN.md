# Plan: NetExt Linux/.NET Core Dump Scenario Lab

Single .NET Core process (`ScenarioHost`) that roots every domain-specific fixture NetExt
needs to exercise on a Linux dump - collections, exceptions, threads, sockets, XML,
ASP.NET Core HTTP traffic, a CoreWCF service, and SQL commands - all at once, so **one
dump captures everything**. A companion `LoadGenerator` fires >=10 concurrent
HTTP/HTTPS/WCF calls (some deliberately left in-flight) right before capture, and a
script drives `dotnet-dump collect` per target framework.

## Decisions
- Scope: Linux + .NET Core only (no .NET Framework/System.Web/classic WCF target).
- Confirmed installed SDKs (via `dotnet --list-sdks` on this machine): 6.0.136, 8.0.129,
  9.0.119, 10.0.110. `ScenarioHost` multi-targets `net6.0;net8.0;net9.0;net10.0`.
  `net6.0` is EOL and pulls transitive packages not tested against it (NU1903/NETSDK1138
  warnings) - kept for now, will be dropped if it fails to actually run.
- `!wdomain`: in scope (default AppDomain still exists on Core; optional
  AssemblyLoadContext analog for a second "domain").
- Excluded as N/A on Core / not worth faking: `!wtime` (trivial, needs no fixture),
  `!wapppool`, IIS-specific commands, `!wconfig`, `!wruntime` (no meaningful modern
  equivalent type to exercise).
- `!whttp`, `!wcookie`, `!wtoken`, `!wservice`, `!wsql`: build MODERN-SHAPED
  forward-looking fixtures (ASP.NET Core `HttpContext`, `ClaimsPrincipal`, CoreWCF
  `ServiceHost` analog, `Microsoft.Data.SqlClient`) even though current NetExt may target
  the legacy type names.
- Explicitly excluded (too exotic/out of scope): `!widnauls` (needs Time Travel
  Debugging `.run` trace), `!wsetruntime` (needs 2 CLRs hosted side-by-side).
- SQL: a real DB is available; connection string is passed as a CLI arg/env var.
- Dump capture: scripted (`dotnet-dump collect`), app blocks until a ready signal, then
  `LoadGenerator` fires >=10 concurrent calls (some left in-flight/slow) before capture,
  so the dump shows both "Running" and "Finished" requests, like the docs' `!whttp`
  example.
- Single process hosts ALL scenarios together - one dump per run, not one per command.
- Not phased into big blocks - ordered step list, dependencies noted per step.
- No extra markdown docs beyond this plan/progress pair unless requested.

## Steps
1. Scaffold solution: `NetExtDumpLab.sln`, `src/ScenarioHost` (multi-target),
   `src/LoadGenerator`, `.gitignore`.
2. *(depends on 1)* Generic cross-platform fixtures in `ScenarioHost/Fixtures`:
   `Dictionary`/`Hashtable`/`ConcurrentDictionary` (`!wdict`/`!whash`/`!wconcurrentdict`),
   arrays (`object[]`/`byte[]`/`char[]`/`int[,]`) for `!wdo`/`!wfrom`/`!wselect`/`!wheap`
   variety, `XmlDocument` samples (`!wxml`), exceptions caught+rooted in a static list
   with nested `InnerException` chains and varied types (`!wpe`/`!wdae`), GC
   handles/pinned/static-rooted objects (`!wgchandles`), sockets (`!wsocket`),
   `AppDomain`/`AssemblyLoadContext` fixture (`!wdomain`).
3. *(depends on 1, parallel with 2/4/5)* Threading fixtures: timer callback,
   `Monitor`-blocked, `ManualResetEventSlim`-waiting, CPU-spin worker, misc
   background/foreground threads (`!wthreads`/`!wclrstack`/`!wk`/`!wstack`).
4. *(depends on 1, parallel with 2/3/5)* ASP.NET Core Kestrel host (http+https):
   varied verbs/status codes, cookie session endpoints, claims-based auth, exception
   middleware feeding the shared exception list, a `/api/slow` endpoint that stays
   in-flight (`!whttp`/`!wcookie`/`!wtoken`).
5. *(depends on 1, parallel with 2/3/4)* CoreWCF `IOrderService` (basicHttp/wsHttp) with
   parameterized ops + one long-running op (`!wservice`).
6. *(depends on 1)* SQL fixtures via `Microsoft.Data.SqlClient`, connection string via
   CLI/env var, mix of finished/idle/long-running commands (`!wsql`).
7. *(depends on 2-6)* Wire `Program.cs`: root fixtures, start Kestrel + CoreWCF +
   threads, emit readiness signal.
8. *(depends on 7)* `LoadGenerator`: >=10 concurrent HTTP + WCF calls, some left pending.
9. *(depends on 7, 8)* `scripts/capture-dump.sh`: per-TFM run -> wait ready -> load ->
   `dotnet-dump collect` -> terminate -> `manifest.json`.

## Relevant files
- `NetExtDumpLab.sln`
- `src/ScenarioHost/ScenarioHost.csproj`, `Program.cs`, `Fixtures/*.cs`, `Web/*.cs`,
  `Wcf/IOrderService.cs`, `Wcf/OrderService.cs`
- `src/LoadGenerator/LoadGenerator.csproj`, `Program.cs`
- `scripts/capture-dump.sh`, `.gitignore`

## Verification
1. `dotnet build` succeeds for every configured TFM.
2. Manual smoke test of ScenarioHost endpoints/cookies via curl.
3. `LoadGenerator` run produces >=10 concurrent HTTP+WCF calls (mixed
   completed/pending).
4. `capture-dump.sh` produces a dump + `manifest.json` per TFM.
5. Manual (user-driven): open a dump in NetExt (lldb+SOS) and confirm `!windex`/
   `!wheap`/`!wdo`/`!wselect`/`!wfrom`, `!wdict`/`!whash`/`!wconcurrentdict`, `!wxml`,
   `!wpe`/`!wdae`, `!wthreads`/`!wclrstack`/`!wk`/`!wstack`/`!wgchandles`, `!wsocket`,
   `!whttp`/`!wcookie`/`!wtoken`, `!wservice`, `!wsql`, `!wdomain` all return the
   expected fixture data.

## Excluded / out of scope
- `!widnauls`, `!wsetruntime`, `!wtime`, `!wapppool`, IIS-specific commands, `!wconfig`,
  `!wruntime`, and the classic .NET Framework/System.Web/WCF target.

## Further considerations
1. CoreWCF on Linux has no `netTcpBinding` equivalent - stick to HTTP-based bindings.
2. Kestrel's dev HTTPS cert won't be OS-trusted on Linux - `LoadGenerator`'s
   `HttpClient` bypasses cert validation (local-testing-only).
3. `net6.0` is EOL; drop it from `TargetFrameworks` if it fails to actually run the
   CoreWCF/SqlClient stack at runtime.
