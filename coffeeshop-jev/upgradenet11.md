# Upgrade to .NET 11 (wayfinder:map)

## Destination

Every project in `CoffeeShop.slnx` targets `net11.0` on the GA SDK `11.0.100`, built with 0 warnings and 0 errors under `TreatWarningsAsErrors`. `CoffeeShop.Tests` and `CoffeeShop.Evals` pass, and `aspire run` works end to end: WebApp chat, Scalar, and the Aspire dashboard.

## Notes

- Source: [Breaking changes in .NET 11](https://learn.microsoft.com/en-us/dotnet/core/compatibility/11) and [ASP.NET Core 11](https://learn.microsoft.com/en-us/aspnet/core/breaking-changes/11/overview).
- Before the upgrade, `WebApp` and `AppHost` set net11 in their own csproj files, and everything else got net10 from `Directory.Build.props`. After the upgrade, `Directory.Build.props` should be the only place the framework is set.
- Trial run (2026-11-13), done on a scratch copy of the repo, not committed: SDK 11.0.100, all projects net11.0, Aspire 13.6.5, `10.0.12` packages bumped to `11.0.0`. Result: build 0 warnings and 0 errors; `CoffeeShop.Tests` 140/140 passed. Evals not run because they need live endpoints.
- Skills: `codebase-design` (keep the framework setting in one place), `grilling` for the HITL tickets.

## Decisions so far

- **Aspire security advisory blocks the build today, before any net11 change**: `Aspire.Hosting` 13.6.1 is flagged by NU1903 (GHSA-f7vh-h5g3-7jrh), and `TreatWarningsAsErrors` turns that into a restore failure. Fix in its own PR: `AppHost.csproj` `Aspire.AppHost.Sdk/13.6.1` → `13.6.5`; `Aspire.Hosting.Testing` `13.5.4` → `13.6.5`.
- **Set the framework in one place**: `Directory.Build.props` `net10.0` → `net11.0`, and delete the `<TargetFramework>` line from `WebApp.csproj` and `AppHost.csproj`.
- **SDK pin**: `global.json` → `11.0.100`, and drop `allowPrerelease`.
- **Package bumps**: everything at `10.0.12` goes to `11.0.0` (`Microsoft.AspNetCore.OpenApi`, `Microsoft.AspNetCore.Mvc.Testing`, `Microsoft.Extensions.Configuration.Json/UserSecrets/EnvironmentVariables`). The `Microsoft.AspNetCore.Components.Web` pin moves `11.0.0-rc.1` → `11.0.0`.
- **Keep the WebApp workaround**: `Components.Web ExcludeAssets="all"` and the `NU1510;NU1605` suppression must stay. I tested removing them and restore fails with NU1109: the `Components.AI 0.1.0-preview.1` package pulls in `Components.Web 12.0.0-alpha`.
- **No NU1510 cleanup needed**: no project directly references any of the 9 `Microsoft.Extensions.*` packages that are now part of the shared framework.
- **Breaking changes that don't apply here**: crypto, Zip/Tar/Cbor, DateOnly/TimeOnly TryParse, Math.Round, Native AOT, MAUI, ConcurrencyLimiter, Blazor WebAssembly. A grep found none of these APIs in the code, and there is no `BackgroundService`.

- **Apply the upgrade on a branch (closed 2026-11-13)**: applied on branch `chore/upgrade-net11` (not committed). Build: 0 warnings, 0 errors. `CoffeeShop.Tests`: 140/140 passed on net11.0. `graphify update .` run afterwards.
- **Doc updates (closed 2026-11-13)**: updated the `README.md` prerequisites line and the eval report path, and the decision line in `WEBAPP_PROGRESS.md`. `research.md` and `jev_routing_research.md` were left unchanged: they record design history, and their net10 statements describe what was true when they were written.

## Open tickets

| Ticket | Type | Question | Blocked by |
|---|---|---|---|
| Scalar with OpenAPI 3.2 | task (HITL) | .NET 11 defaults the OpenAPI document to version 3.2 and moves to Microsoft.OpenApi 3.x. Does Scalar 2.17.8 still render `/openapi/v1.json`? If it doesn't, set `OpenApiVersion = OpenApi3_1` in `AddOpenApi`, or bump Scalar. | Apply the upgrade on a branch |
| Duplicate OpenTelemetry HTTP data | task (HITL) | ASP.NET Core hosting now emits OpenTelemetry HTTP tags by default, and HttpClient metrics now use observable counters. ServiceDefaults also calls `AddAspNetCoreInstrumentation`/`AddHttpClientInstrumentation`. Do spans or metrics show up twice in the Aspire dashboard? If so, remove the overlap in `src/ServiceDefaults/Extensions.cs`. | Apply the upgrade on a branch |
| Empty config value overriding the user secret | task (HITL) | `AppHost/appsettings.Development.json` sets `"decision-model-openjev-api-key": ""`. In .NET 11, empty strings in chained configuration override earlier providers. User secrets load after this file, so they should still win. Confirm the key resolves under `aspire run`. | Apply the upgrade on a branch |
| AG-UI streaming under stricter Kestrel | task (HITL) | Kestrel now enforces HTTP protocol rules more strictly. Run a full WebApp chat order (SSE) and an order-details flow and confirm both work. | Apply the upgrade on a branch |
| Live eval run | task (HITL) | Run `CoffeeShop.Evals` on net11 against live endpoints. Is gate/station accuracy the same as the net10 baseline? | Apply the upgrade on a branch |

## Not yet specified

- MAF 1.22 → 1.28 and M.E.AI 10.10 → 11.0.0. The AG-UI hosting preview has to move with MAF. Scope this only if a net11 ticket shows it is needed.

## Out of scope

- Replacing the `Components.AI` preview with a stable package. There is no stable release yet, and the workaround is still needed (see Decisions so far).
