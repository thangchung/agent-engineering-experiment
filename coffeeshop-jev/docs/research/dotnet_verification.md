# Research: Verification for a .NET 11 repo, mapped to the Code Verification Atlas

Date: 2026-11-17. Question: for each of the 21 items in the Code Verification Atlas ([index.html](../../index.html)), which .NET 11 / C# tools apply, what this repo already has, what is missing, and what to do next? Current layers are in [docs/specs/verification.md](../specs/verification.md).

**TL;DR**
- The repo is already strong where most repos are weak: TLA+ models with expected results, formal-trace replay tests, architecture tests, and a live LLM eval harness with rubrics and a judge cascade.
- It is weak on the cheap, boring layers: code style is not enforced at build, no coverage number, no secret scan, no CI at all, and no supply-chain layer written down.
- Most P1 steps are one MSBuild property or one command. None needs a new NuGet package.
- Two tools the Atlas lists do not yet claim .NET 11 / C# 15: CodeQL (lists .NET up to 10, C# up to 14) and Semgrep (C# up to 13). Treat them as "later".
- Sanitizers (ASan/UBSan/MSan/TSan) do not apply to managed code. The repo has no `unsafe` code, so the .NET equivalents are the GC, bounds checks, and leak tools (`dotnet-gcdump`).

Short URLs used below (all fetched or checked on 2026-11-17):
- **[NET11-SDK]** = https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/sdk
- **[NET11-BRK]** = https://learn.microsoft.com/dotnet/core/compatibility/11
- **[CS15]** = https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-15
- **[CA]** = https://learn.microsoft.com/dotnet/fundamentals/code-analysis/overview
- **[MSB]** = https://learn.microsoft.com/dotnet/core/project-sdk/msbuild-props#code-analysis-properties
- **[AUDIT]** = https://learn.microsoft.com/nuget/concepts/auditing-packages
- **[AUDIT10]** = https://learn.microsoft.com/dotnet/core/compatibility/sdk/10.0/nugetaudit-transitive-packages
- **[TEST]** = https://learn.microsoft.com/dotnet/core/tools/dotnet-test
- **[COV]** = https://learn.microsoft.com/dotnet/core/testing/unit-testing-code-coverage
- **[MTPCOV]** = https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-code-coverage
- **[MSCOV]** = https://github.com/microsoft/codecoverage
- **[MEAI]** = https://learn.microsoft.com/dotnet/ai/evaluation/libraries
- **[NUGET]** = versions read from `https://api.nuget.org/v3-flatcontainer/<id>/index.json` on 2026-11-17
- **[GHAPI]** = repo status (archived, last push) read from `https://api.github.com/repos/<owner>/<repo>` on 2026-11-17

---

## 1. Summary

The repo verifies behaviour well and hygiene poorly. Behaviour: ~160 offline tests, TLA+ models, live evals with rubrics, and Playwright acceptance (A1–A8). Hygiene: `TreatWarningsAsErrors` and `AnalysisLevel=latest-recommended` are on, and NuGetAudit already blocks known vulnerable packages. But `.editorconfig` rules do not fail the build, nobody measures coverage, nothing scans for secrets, and there is no CI. The git root is the parent folder (`agent-engineering-experiment/`), not `coffeeshop-jev/`, so any CI or Dependabot config lives one level up. The best next steps are cheap: turn on code-style enforcement, measure coverage once, run gitleaks, and write two new layers into verification.md ("0. Build-time analysis", "5. Supply chain"). Bigger items (xUnit v3 + MTP, mutation testing, property tests) come next.

| # | Atlas item | Repo status | Recommended tool | Priority |
|---|---|---|---|---|
| S1 | Type checking (incl. nullable) | Have | Roslyn + `<Nullable>enable</Nullable>` + TWAE | done |
| S2 | Syntax checking | Have | Roslyn compiler | done |
| S3 | Semantic checking | Have | Roslyn compiler | done |
| S4 | Static analysis | Partial | `EnforceCodeStyleInBuild`, `dotnet format`, CA metrics rules | **P1** |
| S5 | SAST + secret detection | Gap | `AnalysisModeSecurity=All`, gitleaks; CodeQL later | **P1** |
| S6 | Formal verification | Have | TLA+ (keep); Coyote later | done / P3 |
| D1 | Unit testing | Have | xUnit v2 now; xUnit v3 + MTP next | P2 |
| D2 | Integration testing | Partial | `WebApplicationFactory` (have); `Aspire.Hosting.Testing` | P2 |
| D3 | End-to-end testing | Have | `playwright-cli` scripts (have) | done |
| D4 | Contract testing | Gap | OpenAPI snapshot test; Pact.Net skip | P3 |
| D5 | Property-based testing | Gap | CsCheck or FsCheck | P2 |
| D6 | Fuzz testing | Gap | SharpFuzz | P3 |
| D7 | Mutation testing | Gap | Stryker.NET | P2 |
| D8 | Runtime checking | Partial | Guard clauses, `Debug.Assert`, existing replay tests | P3 |
| D9 | DAST | Gap | OWASP ZAP baseline | P3 |
| D10 | Performance (load, benchmark, leaks) | Gap | BenchmarkDotNet, k6, `dotnet-counters` / `dotnet-gcdump` | P3 |
| D11 | Memory safety | N/A (managed, no `unsafe`) | GC + bounds checks; `dotnet-gcdump` for leaks | P3 |
| C1 | Code coverage | Gap | Microsoft.CodeCoverage (already restored) | **P1** |
| C2 | Maintainability (review, docs, SCA) | Partial | NuGetAudit (have), Dependabot, `dotnet list package --vulnerable` | **P1** (write down) / P2 |
| C3 | Compliance (licences, standards) | Gap | `nuget-license` | P2 |
| C4 | AI/ML verification | Have (own harness) | Keep harness; MEAI.Evaluation.Reporting optional | P2 |

---

## 2. Static analysis branch

### S1. Type checking (incl. nullable)
- **(a) Tools.** The C# compiler (Roslyn) type-checks. Nullable reference types turn null-safety into compile-time warnings ([NRT](https://learn.microsoft.com/dotnet/csharp/nullable-references)). C# 15 is the default language version for `net11.0` [CS15]. It adds union types and closed hierarchies, which give exhaustive `switch` checks.
- **(b) Repo.** `Directory.Build.props`: `<Nullable>enable</Nullable>`, `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>`. So every nullable warning fails the build. Money uses `decimal` and an architecture test bans `float`/`double` for money (`tests/CoffeeShop.Tests/ArchitectureTests.cs`).
- **(c) Gap.** None that matters.
- **(d) Recommendation.** Done. Later: model closed sets (Intent, Station, answer types) as C# 15 closed hierarchies or unions, so a missing case is a compile error. Only when that code is touched anyway.

### S2. Syntax checking
- **(a) Tools.** Roslyn compiler. `dotnet format whitespace` for layout [FORMAT].
- **(b) Repo.** Every build. `.editorconfig` sets indentation, LF, final newline.
- **(c) Gap.** None.
- **(d) Recommendation.** Done.

### S3. Semantic checking
- **(a) Tools.** Roslyn compiler: undefined symbols, scope, overload resolution.
- **(b) Repo.** Every build, with warnings as errors.
- **(c) Gap.** None.
- **(d) Recommendation.** Done.

### S4. Static analysis (lint, style, complexity, smells, data-flow, control-flow, dependency)
- **(a) Tools.**
  - Built-in .NET analyzers (CAxxxx), set by `AnalysisLevel` / `AnalysisMode` and per-category `AnalysisMode<Category>` [MSB]. They ship in the SDK. The old `dotnet/roslyn-analyzers` repo is archived [GHAPI]. `Microsoft.CodeAnalysis.NetAnalyzers` 11.0.100 matches the SDK [NUGET]. .NET 11 improved CA1873 [NET11-SDK].
  - Code-style rules (IDExxxx) are **off on command-line builds** unless `EnforceCodeStyleInBuild=true` [CA].
  - `dotnet format --verify-no-changes` checks style and analyzer fixes [FORMAT]. In .NET 11 it only reads `.editorconfig` files above the files it formats [NET11-SDK].
  - Complexity: CA1502 (cyclomatic), CA1505, CA1506. They are **not** turned on even by `latest-all`; you enable them one by one [MSB], [CA1502].
  - Third-party analyzers (all active, [GHAPI]; versions [NUGET]): StyleCop.Analyzers 1.3.180, Roslynator.Analyzers 5.0.1, Meziantou.Analyzer 3.0.341, SonarAnalyzer.CSharp 10.36.
  - Dependency rules: BannedApiAnalyzers 5.6.0 [BANNED]; ArchUnitNET 0.13.5 (active) [ARCHUNIT]; NetArchTest.Rules 1.3.2, last NuGet release 2021 [NUGET], repo last push 2024-07 [GHAPI].
- **(b) Repo.**
  - `AnalysisLevel=latest-recommended`, TWAE on, `NoWarn` for CA1848, CA2007, CA1707, CA1711 (each explained in `Directory.Build.props`).
  - `.editorconfig` has `csharp_style_namespace_declarations = file_scoped:warning`. **This does not fire on `dotnet build`**, because `EnforceCodeStyleInBuild` is not set.
  - Dependency rules: `ArchitectureTests.cs` uses plain reflection (no package): no cross-feature references, Domain does not reference web/agents/MCP.
- **(c) Gap.** Style rules are IDE-only. No complexity gate. No `dotnet format` check.
- **(d) Recommendation.**
  - **Adopt (P1):** add `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>` to `Directory.Build.props`. Then run `dotnet format CoffeeShop.slnx --verify-no-changes`. Why: the editorconfig rule already exists but does nothing at build.
  - **Later (P2):** enable CA1502 with a threshold via `.editorconfig` (`dotnet_diagnostic.CA1502.severity = warning`). Why: cheap smell gate for executors and policies.
  - **Skip:** StyleCop / Roslynator / Sonar / Meziantou for now. Why: TWAE plus `latest-recommended` already gives a strict bar; more packages mean more `NoWarn` churn. Revisit if reviews keep finding the same smell.
  - **Skip:** NetArchTest / ArchUnitNET. Why: the reflection tests work and add no package. ArchUnitNET is the better pick if the rules grow.

### S5. SAST + secret detection
- **(a) Tools.**
  - Built-in security rules (CA2xxx/CA3xxx/CA5xxx) [SEC]. Turn them all on with `<AnalysisModeSecurity>All</AnalysisModeSecurity>` [MSB].
  - CodeQL for C#: the supported list says C# up to 14 and .NET up to 10 [CODEQL]. **.NET 11 / C# 15 not listed: unverified.**
  - Semgrep C#: GA, cross-file dataflow, "supports up to C# 13" [SEMGREP]. Same caveat.
  - Security Code Scan: repo not archived but last push 2024-07 [GHAPI]; NuGet 5.6.7 [NUGET]. Treat as unmaintained.
  - Secrets: gitleaks (`gitleaks git`, `gitleaks dir`) [GITLEAKS]; GitHub secret scanning and push protection if hosted on GitHub [SECRET].
- **(b) Repo.** Nothing beyond the `latest-recommended` defaults. Live secrets go through user-secrets (`UserSecretsId` in `src/AppHost/AppHost.csproj`) and `.gitignore` ignores `appsettings.Development.json`. But `src/AppHost/appsettings.json` is tracked in git.
- **(c) Gap.** No full security rule set, no secret scan of history, no SAST.
- **(d) Recommendation.**
  - **Adopt (P1):** `<AnalysisModeSecurity>All</AnalysisModeSecurity>` in `Directory.Build.props`. Why: one line, no package, runs on every build. Fix or justify each hit.
  - **Adopt (P1):** run `gitleaks git .` from the git root once, then on each commit (pre-commit hook or CI). Why: there are API keys in play (Decision Model, Foundry, OpenAI) and one tracked appsettings file.
  - **Later (P3):** CodeQL `csharp` in GitHub Actions once it lists .NET 11. Why: no CI today, and .NET 11 support is unverified.
  - **Skip:** Security Code Scan. Why: stale.

### S6. Formal verification
- **(a) Tools.**
  - TLA+ / TLC (model checking). Language-agnostic.
  - Coyote: systematic concurrency testing of real C# code. Repo active (push 2026-11) [GHAPI], but latest NuGet `Microsoft.Coyote` 1.7.11 is from 2024-03 [NUGET]. Its README describes rewriting tests into "concurrency unit tests" [COYOTE].
  - Dafny: a verified language that can compile to C# [DAFNY] (C# target flag not re-checked: unverified).
  - Design by contract: Code Contracts is gone from modern .NET (unverified as a doc citation; no .NET Core support). Today's contract tools are guard helpers (`ArgumentNullException.ThrowIfNull`, `ArgumentOutOfRangeException.ThrowIfNegative`) and `Debug.Assert`.
  - Abstract interpretation: no maintained .NET tool found.
- **(b) Repo.** Strong. `formal/` has `AskLoop.tla`, `Fulfilment.tla`, `AnswerChannel.tla`, configs, `expected.txt`, and `formal/run.sh` that fails on any mismatch ([ADR-0007](../adr/0007-tla-formal-models.md)). `FormalReplayTests` replays counterexamples. Open defects D1 (`agui-hostile`) and the legacy answer-channel are tracked.
- **(c) Gap.** The model and the C# code can drift. Only replay tests tie them.
- **(d) Recommendation.**
  - **Keep** TLA+. Clean up the stray `formal/ask-loop/.cfg` that verification.md already flags.
  - **Later (P3):** Coyote for the ask loop / answer channel only if a real race shows up. Why: the NuGet package has not shipped since 2024; check it runs on net11.0 first.
  - **Skip:** Dafny. Why: rewriting policies in Dafny is a big cost for a small pure-logic surface that property tests (D5) cover more cheaply.

---

## 3. Dynamic analysis branch

### D1. Unit testing
- **(a) Tools.** xUnit.net v2 and v3, MSTest, NUnit, TUnit. Two runners: VSTest (default) and Microsoft.Testing.Platform (MTP), picked in `global.json` (`"test": {"runner": "Microsoft.Testing.Platform"}`) [TEST]. .NET 11 adds `DOTNET_TEST_RUNNER`, `--timeout`, `--maximum-failed-tests`, `--no-dependencies`, an experimental affected-tests mode, and `dotnet new xunit --xunit-version v3` defaulting to MTP [NET11-SDK]. xUnit v3 has built-in MTP support [XUNITMTP]. Versions: `xunit.v3` 4.0.3, TUnit 1.86.0 (MTP only) [NUGET], [COV].
- **(b) Repo.** `tests/CoffeeShop.Tests`: ~160 offline tests on xUnit **2.9.3** (v2) + `xunit.runner.visualstudio` 4.0.0 + `Microsoft.NET.Test.Sdk` 18.10.1, VSTest runner (no `test` block in `global.json`). Fakes: `FakeChatClient`, `ScriptedDecisionModelHandler`.
- **(c) Gap.** Not using MTP, so no `--coverage`, `--timeout`, or affected-tests.
- **(d) Recommendation.** **Later (P2):** migrate both test projects to `xunit.v3` and set the MTP runner in `global.json` [XUNITMIG]. Why: unlocks the .NET 11 run policies and MTP coverage; low risk, same `[Fact]` model. Skip TUnit/MSTest: no reason to change framework.

### D2. Integration testing
- **(a) Tools.** `WebApplicationFactory<T>` from `Microsoft.AspNetCore.Mvc.Testing` for in-process HTTP tests [INTEG]. `Aspire.Hosting.Testing` (`DistributedApplicationTestingBuilder`) starts the whole AppHost for closed-box tests [ASPIRE]. Testcontainers for .NET 4.17.0 for real databases/brokers [TC], [NUGET].
- **(b) Repo.** `EndpointTests`, `AguiEndpointTests` and others use `Microsoft.AspNetCore.Mvc.Testing`. `Aspire.Hosting.Testing` 13.6.5 is pinned in `Directory.Packages.props` but **no project references it**.
- **(c) Gap.** No test boots the AppHost (service discovery, MCP catalog, wiring).
- **(d) Recommendation.** **Later (P2):** one AppHost smoke test with `DistributedApplicationTestingBuilder` (start, wait healthy, GET `/` on CounterService and ProductCatalogService), kept out of layer 1 because it needs Docker/DCP. If not wanted, delete the unused pin. Skip Testcontainers: there is no database.

### D3. End-to-end testing
- **(a) Tools.** Playwright for .NET (`Microsoft.Playwright` 1.64.1, also an xUnit v3 adapter) [PW], [NUGET]. The repo uses the Node `playwright-cli` instead.
- **(b) Repo.** `WebApp/acceptance/` A1–A8 JS scripts with `run.sh` against `aspire run` (verification.md layer 4).
- **(c) Gap.** Manual run only.
- **(d) Recommendation.** Done. Skip porting to Playwright .NET: the scripts work and the cost is a rewrite.

### D4. Contract testing
- **(a) Tools.** Pact.Net 5.0.1 (consumer-driven) [PACT], [NUGET]. Specmatic and Microcks (OpenAPI/AsyncAPI as executable contract) [SPECMATIC], [MICROCKS]. CounterService already serves an OpenAPI document (`AddOpenApi` / `MapOpenApi` in `src/CounterService/Program.cs`).
- **(b) Repo.** Implicit: `DecisionModelClientTests` pin the Decision Model wire shapes (two wire formats, [ADR-0008](../adr/0008-one-client-two-wire-formats.md)); `CatalogClientTests` pin the MCP catalog client.
- **(c) Gap.** No check that the published OpenAPI or AG-UI shape stays stable.
- **(d) Recommendation.** **Later (P3):** one snapshot test that GETs `/openapi/v1.json` via `WebApplicationFactory` and compares to a checked-in file. Why: catches breaking API changes with no new tool. Skip Pact/Specmatic: one team owns both sides.

### D5. Property-based testing
- **(a) Tools.** FsCheck 3.6.0 (has `FsCheck.Xunit.v3`) [FSCHECK]; CsCheck 5.0.1 (C#-first, shrinking, also does model-based and concurrency checks) [CSCHECK], [NUGET].
- **(b) Repo.** None. Example-based tests only.
- **(c) Gap.** Pure logic with invariants is a natural fit: money arithmetic (`WebApp/Money.cs`), quantity clamp, `DecisionProfile` cut-offs, Gate fails closed / Split fails open ([ADR-0003](../adr/0003-gate-fails-closed-split-fails-open.md)).
- **(d) Recommendation.** **Adopt (P2):** add `CsCheck` to `CoffeeShop.Tests`; first properties: "any confidence below the Gate cut-off never yields Accepted", "Split never drops a line". Why: these are the TLA+ invariants restated over real code.

### D6. Fuzz testing
- **(a) Tools.** SharpFuzz 2.3.0 (AFL/libFuzzer for .NET; repo `Metalnem/sharpfuzz`, active 2026-06) [SHARPFUZZ], [NUGET].
- **(b) Repo.** None. The "injection", "typos" and "non_english" golden cases in evals are a semantic fuzz of the LLM path.
- **(c) Gap.** No byte-level fuzzing of parsers (SSE / AG-UI / Decision Model JSON mapping).
- **(d) Recommendation.** **Skip for now (P3).** Why: parsing is done by System.Text.Json, which Microsoft fuzzes; our own code maps already-parsed objects. Property tests (D5) give most of the value.

### D7. Mutation testing
- **(a) Tools.** Stryker.NET (`dotnet-stryker` 5.1.0, active) [STRYKER], [NUGET]: `dotnet tool install -g dotnet-stryker`, then `dotnet stryker` in the test project folder.
- **(b) Repo.** None.
- **(c) Gap.** No measure of how good the ~160 tests are. This matters more here because coding agents write many of the tests.
- **(d) Recommendation.** **Adopt (P2):** run `dotnet stryker --project CounterService.csproj` from `tests/CoffeeShop.Tests`, scoped to `Features/Orders/Workflow/*Policy*.cs` and executors. Manual, not a gate. Why: shows which branches tests run but never assert. Check xUnit v2 vs v3 support on the run (unverified).

### D8. Runtime checking (assertions, contracts)
- **(a) Tools.** `Debug.Assert`; guard helpers (`ArgumentNullException.ThrowIfNull`, `ArgumentOutOfRangeException.ThrowIfNegative...`); nullable annotations; `IValidateOptions<T>` / `ValidateOnStart` for config.
- **(b) Repo.** `grep` finds **zero** `Debug.Assert` / `ThrowIf*` / `ArgumentNullException` in `src/` and `WebApp/`. The design relies on fail-closed policies and on `DecisionProfile` throwing for unknown Providers (see `DecisionProfileTests`).
- **(c) Gap.** Small. Public entry points trust nullable annotations only.
- **(d) Recommendation.** **Later (P3):** add guards only at trust boundaries (Decision Model responses, AG-UI input, config). Why: nullable + TWAE already cover in-process calls; more asserts elsewhere is noise.

### D9. DAST
- **(a) Tools.** OWASP ZAP baseline scan in Docker (`zap-baseline.py -t <url>`) [ZAP].
- **(b) Repo.** None. Off-topic and injection prompts are covered in evals (rubric R-G3).
- **(c) Gap.** No HTTP-level scan of CounterService / WebApp.
- **(d) Recommendation.** **Later (P3).** Why: local demo app, no auth surface yet. Run one ZAP baseline against `aspire run` before any public deploy.

### D10. Performance (load, benchmark, leaks)
- **(a) Tools.**
  - Benchmark: BenchmarkDotNet 0.15.8 [BDN], [NUGET].
  - Load: k6 (JS, free) [K6]; NBomber 6.7.1 is C#, but free **for personal use only**; organisations need a licence [NBOMBER].
  - Diagnostics: `dotnet-counters`, `dotnet-trace`, `dotnet-dump`, `dotnet-gcdump` [DIAG]; leak walkthrough [LEAK].
- **(b) Repo.** None. Latency is dominated by LLM and Decision Model calls; Aspire dashboard shows OpenTelemetry traces.
- **(c) Gap.** No baseline for orders/second or memory under load.
- **(d) Recommendation.** **Later (P3).** Use `dotnet-counters monitor -n CounterService` during an eval run to spot leaks. Skip BenchmarkDotNet (no hot path) and NBomber (licence).

### D11. Memory safety
- **(a) Tools.** ASan / UBSan / MSan / TSan / LeakSanitizer / Miri are for native code: **N/A for managed .NET**. Managed code gets GC, bounds checks and type safety. `unsafe` code is the exception [UNSAFE]; C# 15 adds a **preview** "memory safety" feature with stricter rules for `unsafe` [CS15]. Data races: no TSan; Coyote (S6) is the closest tool. Leaks: `dotnet-gcdump` / `dotnet-dump` [DIAG].
- **(b) Repo.** No `unsafe`, `stackalloc` or `Marshal.` in `src/`, `WebApp/`, `tests/`; no `AllowUnsafeBlocks`.
- **(c) Gap.** None.
- **(d) Recommendation.** **Skip.** Why: nothing to check. If `unsafe` ever appears, add a banned-API rule for it.

---

## 4. Cross-cutting branch

### C1. Code coverage
- **(a) Tools.** VSTest: `dotnet test --collect "Code Coverage;Format=cobertura"` (Microsoft.CodeCoverage, comes with `Microsoft.NET.Test.Sdk`) [MSCOV], [COV]; or `coverlet.collector` 10.1.1 with `--collect:"XPlat Code Coverage"`. MTP: `Microsoft.Testing.Extensions.CodeCoverage` 18.12.0 with `dotnet test --coverage --coverage-output-format cobertura`, or `coverlet.MTP` [MTPCOV], [NUGET]. MTP 2.4 adds coverage thresholds (exit code 14) [MTPCOV]. HTML: ReportGenerator (`dotnet-reportgenerator-globaltool` 5.6.0) [RG].
- **(b) Repo.** `Microsoft.CodeCoverage` 18.10.1 is already restored (see `tests/*/obj/*.nuget.g.props`). Nobody runs it.
- **(c) Gap.** No number, no report.
- **(d) Recommendation.** **Adopt (P1):** `dotnet test tests/CoffeeShop.Tests --collect "Code Coverage;Format=cobertura"`, then `reportgenerator -reports:**/*.cobertura.xml -targetdir:coverage`. Why: zero new packages; gives a baseline. Do not gate on a percentage yet. After the xUnit v3 move, switch to `--coverage` and an MTP threshold.

### C2. Maintainability (code review, doc completeness, SCA)
- **(a) Tools.**
  - SCA: NuGetAudit runs in `dotnet restore`; for `net10.0`+ `NuGetAuditMode` defaults to `all` (transitive) [AUDIT10], [AUDIT]. With TWAE, NU1901–NU1904 fail restore [AUDIT]. `dotnet list package --vulnerable --include-transitive` and `dotnet nuget why <pkg>` for triage [SUPPLY]. .NET 11 adds `--min-publish-age-hours` for package sources [NET11-SDK]. Dependabot `nuget` ecosystem [DEPECO], [DEPOPT].
  - Docs: `GenerateDocumentationFile` + CS1591. API surface: `Microsoft.CodeAnalysis.PublicApiAnalyzers` 5.6.0 [PUBAPI].
  - Review: GitHub pull requests; this repo also has its own `.agents/skills/verify-*` skills.
- **(b) Repo.**
  - SCA: **already blocking**. `net11.0` + TWAE means a vulnerable transitive package fails the build. `Directory.Packages.props` shows this working: a transitive pin of MessagePack for GHSA-qhrr-8q5h-9q3h. `CentralPackageTransitivePinningEnabled=true`.
  - Docs: `GenerateDocumentationFile=false`. Domain docs live in `GLOSSARY.md`, `docs/prd.md`, `docs/specs/`, `docs/adr/`.
  - No Dependabot, no `nuget.config` (so no `auditSources` either; nuget.org is the default source).
  - Dead pins: `Aspire.Hosting.Testing`, `Microsoft.Extensions.AI.Evaluation` and `.Quality` are referenced, but no `.cs` file uses them (`grep "Evaluation" tests/CoffeeShop.Evals/*.cs` returns nothing).
- **(c) Gap.** Nothing proposes upgrades. SCA is not written down as a layer.
- **(d) Recommendation.**
  - **Adopt (P1):** write "5. Supply chain" into verification.md: "`dotnet restore` fails on NU1901–NU1904; fix by upgrade or transitive pin; never `NuGetAuditSuppress` without an ADR." Why: it already works; it just isn't a stated rule.
  - **Adopt (P2):** Dependabot at the git root `.github/dependabot.yml` with `package-ecosystem: nuget`, `directory: /coffeeshop-jev`. Why: the repo pins preview packages (MAF 1.22 vs 1.28 on NuGet, MEAI 10.10 vs 11.0) that drift fast.
  - **Skip:** PublicApiAnalyzers and XML doc completeness. Why: apps, not libraries.
  - **Clean up (P2):** drop the three unused pins, or use them (D2, C4).

### C3. Compliance (licences, coding standards)
- **(a) Tools.** `nuget-license` 4.0.19 (dotnet tool; validates licences against an allow-list, includes transitive) [NUGETLIC], [NUGET]. Semgrep Supply Chain can detect licences (commercial) [SEMGREP]. Coding standards: MISRA/AUTOSAR are C/C++ only; for C# the "standard" is the analyzer set + `.editorconfig` (S4).
- **(b) Repo.** None.
- **(c) Gap.** No licence report. Several packages are preview or third-party (AGUI.*, Scalar).
- **(d) Recommendation.** **Later (P2):** `dotnet tool install --global nuget-license`, then `nuget-license -i CoffeeShop.slnx -a allowed-licenses.json`. Why: one command, no build change. Run before any public release.

### C4. AI/ML verification (model behaviour, data validation, robustness)
- **(a) Tools.**
  - `Microsoft.Extensions.AI.Evaluation` family [MEAI]: Quality (LLM-judged relevance, completeness, fluency...), NLP (BLEU/GLEU/F1), Safety (Foundry Evaluation service), Reporting (response cache, result store, `dotnet aieval report`). On NuGet: core/Quality/Reporting/Console **11.0.0** stable; Safety and NLP still **preview** [NUGET].
  - Microsoft Agent Framework has its own evaluation layer (`LocalEvaluator`, `EvalChecks`, `IAgentEvaluator`) built on MEAI.Evaluation [MAFEVAL]. Whether MAF 1.22 (the repo's version) has it: unverified.
  - promptfoo: language-agnostic CLI eval and red-team runner [PROMPTFOO].
- **(b) Repo.** Strong and custom. `tests/CoffeeShop.Evals`: `golden/orders.jsonl` (22 tagged cases incl. injection, off_menu, non_english), rubrics R-G3, R-S2, R-S3 (+ R-C3, R-T4, R-D4 in `RubricSet`), `DecisionModelJudge` cascade, judge-variance report, Provider-aware config. Robustness: the injection / typos / qty_clamp tags.
- **(c) Gap.** No response cache (each run spends quota and is not repeatable). No safety evaluators. Golden data has no schema check.
- **(d) Recommendation.**
  - **Keep** the harness. Its rubrics encode domain rules no generic evaluator knows.
  - **Later (P2):** if repeatability matters, wrap the eval `IChatClient` with MEAI.Evaluation.Reporting's response cache and bump the pins to 11.0.0. Else drop the unused packages.
  - **Later (P3):** a test that every line of `golden/orders.jsonl` parses and has a known tag. Why: cheap data validation; stops a bad golden line from silently skipping.
  - **Skip:** promptfoo. Why: duplicates the C# harness in a second language.

---

## 5. Recommended rollout

Smallest steps first. Each names the verification.md layer it lands in. Two new layers are proposed: **0. Build-time analysis** (before today's layer 1) and **5. Supply chain**.

**P1 (now)**
1. **Layer 0: enforce style at build.** In `Directory.Build.props` add `<EnforceCodeStyleInBuild>true</EnforceCodeStyleInBuild>`. Run `dotnet build CoffeeShop.slnx` and fix hits. Add `dotnet format CoffeeShop.slnx --verify-no-changes` as the layer-0 command.
2. **Layer 0: security rules.** Add `<AnalysisModeSecurity>All</AnalysisModeSecurity>`. Fix or justify each hit in `NoWarn` with a comment, as the file already does.
3. **Layer 1: coverage baseline.** `dotnet test tests/CoffeeShop.Tests --collect "Code Coverage;Format=cobertura"`; `dotnet tool install -g dotnet-reportgenerator-globaltool`; `reportgenerator -reports:"tests/**/TestResults/**/*.cobertura.xml" -targetdir:coverage -reporttypes:TextSummary`. Record the number; no gate.
4. **Layer 0: secrets.** From the git root: `gitleaks git .` once (full history), then a pre-commit hook or CI step running `gitleaks git --staged` (flag name unverified; check `gitleaks git --help`).
5. **Layer 5: write supply chain down.** Add to verification.md: NuGetAudit fails restore on NU1901–NU1904; fix by upgrade or transitive pin in `Directory.Packages.props`; manual triage with `dotnet list package --vulnerable --include-transitive` and `dotnet nuget why`.

**P2 (next)**
6. **Layer 1: xUnit v3 + MTP.** Swap `xunit` → `xunit.v3`, add `"test": {"runner": "Microsoft.Testing.Platform"}` to `global.json`, then use `dotnet test --coverage --timeout 5m`. Check the eval `--filter` note in verification.md still works (MTP filter syntax differs: unverified).
7. **Layer 1: property tests.** Add `CsCheck` to `CoffeeShop.Tests`; 2–3 properties for Gate/Split/money.
8. **Layer 1 (manual): mutation score.** `dotnet stryker` on policies and executors; record the score in a research note.
9. **Layer 5: Dependabot** at the git root (`directory: /coffeeshop-jev`) and `nuget-license` run.
10. **Layer 3: evals.** Bump MEAI.Evaluation to 11.0.0 and use the response cache, or remove the unused pins. Same for `Aspire.Hosting.Testing` (use it for one AppHost smoke test, or remove).

**P3 (later / skip)**
11. CodeQL once it lists .NET 11. OWASP ZAP baseline before a public deploy. OpenAPI snapshot test. Coyote if a real race appears. `dotnet-counters` during eval runs. Skip: Dafny, SharpFuzz, NBomber, Pact, Security Code Scan, extra analyzer packs.

---

## 6. Open questions

1. **CI or not?** There is no `.github/workflows` anywhere, and the git root is `agent-engineering-experiment/`, shared with other projects. Do we add one workflow there (path filter `coffeeshop-jev/**`) for layers 0, 1 and `formal/run.sh`? Or stay local-only and rely on the `verify-*` skills?
2. **Test framework.** Move to xUnit v3 + MTP now (unlocks `--coverage`, `--timeout`, affected-tests in .NET 11), or stay on xUnit v2 + VSTest until something breaks?
3. **Coverage gate.** Measure only, or fail under a threshold? If a threshold, on which projects (exclude AppHost, WebApp)?
4. **Unused packages.** Keep `Aspire.Hosting.Testing` and `Microsoft.Extensions.AI.Evaluation*` pins for planned work, or delete them now?
5. **Secrets.** Is `src/AppHost/appsettings.json` meant to be tracked? (Not inspected for values on purpose.)
6. **Dependabot noise.** The repo pins previews (AG-UI hosting, Components.AI). Do we want weekly PRs for those, or only security updates?

---

## 7. Sources

Microsoft (.NET, NuGet, Aspire, AI):
- [NET11-SDK] https://learn.microsoft.com/dotnet/core/whats-new/dotnet-11/sdk
- [NET11-BRK] https://learn.microsoft.com/dotnet/core/compatibility/11 (SDK/MSBuild list: no analyzer breaking changes listed)
- [CS15] https://learn.microsoft.com/dotnet/csharp/whats-new/csharp-15
- [NRT] https://learn.microsoft.com/dotnet/csharp/nullable-references
- [CA] https://learn.microsoft.com/dotnet/fundamentals/code-analysis/overview
- [MSB] https://learn.microsoft.com/dotnet/core/project-sdk/msbuild-props#code-analysis-properties
- [CA1502] https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/ca1502
- [SEC] https://learn.microsoft.com/dotnet/fundamentals/code-analysis/quality-rules/security-warnings
- [FORMAT] https://learn.microsoft.com/dotnet/core/tools/dotnet-format
- [BANNED] https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/Microsoft.CodeAnalysis.BannedApiAnalyzers/BannedApiAnalyzers.Help.md
- [PUBAPI] https://github.com/dotnet/roslyn/blob/main/src/RoslynAnalyzers/PublicApiAnalyzers/PublicApiAnalyzers.Help.md
- https://github.com/dotnet/roslyn-analyzers (archived, per [GHAPI])
- [AUDIT] https://learn.microsoft.com/nuget/concepts/auditing-packages
- [AUDIT10] https://learn.microsoft.com/dotnet/core/compatibility/sdk/10.0/nugetaudit-transitive-packages
- [SUPPLY] https://learn.microsoft.com/nuget/concepts/security-best-practices
- [TEST] https://learn.microsoft.com/dotnet/core/tools/dotnet-test
- https://learn.microsoft.com/dotnet/core/testing/unit-testing-with-dotnet-test
- https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-intro
- [COV] https://learn.microsoft.com/dotnet/core/testing/unit-testing-code-coverage
- [MTPCOV] https://learn.microsoft.com/dotnet/core/testing/microsoft-testing-platform-code-coverage
- https://learn.microsoft.com/dotnet/core/additional-tools/dotnet-coverage
- [MSCOV] https://github.com/microsoft/codecoverage
- [INTEG] https://learn.microsoft.com/aspnet/core/test/integration-tests
- [ASPIRE] https://aspire.dev/testing/overview/
- [UNSAFE] https://learn.microsoft.com/dotnet/csharp/language-reference/unsafe-code
- [DIAG] https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-counters, https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-trace, https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-dump, https://learn.microsoft.com/dotnet/core/diagnostics/dotnet-gcdump
- [LEAK] https://learn.microsoft.com/dotnet/core/diagnostics/debug-memory-leak
- [MEAI] https://learn.microsoft.com/dotnet/ai/evaluation/libraries
- https://learn.microsoft.com/dotnet/ai/evaluation/evaluate-with-reporting
- https://learn.microsoft.com/dotnet/ai/evaluation/evaluate-safety
- [MAFEVAL] https://learn.microsoft.com/agent-framework/agents/evaluation
- [COYOTE] https://microsoft.github.io/coyote/, https://github.com/microsoft/coyote

Test frameworks and tools:
- [XUNITMTP] https://xunit.net/docs/getting-started/v3/microsoft-testing-platform
- [XUNITMIG] https://xunit.net/docs/getting-started/v3/migration
- https://tunit.dev/
- [TC] https://dotnet.testcontainers.org/
- [PW] https://playwright.dev/dotnet/docs/intro
- [PACT] https://docs.pact.io/implementation_guides/net
- [SPECMATIC] https://specmatic.io/
- [MICROCKS] https://microcks.io/
- [FSCHECK] https://fscheck.github.io/FsCheck/
- [CSCHECK] https://github.com/AnthonyLloyd/CsCheck
- [SHARPFUZZ] https://github.com/Metalnem/sharpfuzz
- [STRYKER] https://stryker-mutator.io/docs/stryker-net/getting-started/
- [ARCHUNIT] https://github.com/TNG/ArchUnitNET
- https://github.com/BenMorris/NetArchTest
- [BDN] https://benchmarkdotnet.org/
- [K6] https://grafana.com/docs/k6/latest/
- [NBOMBER] https://github.com/PragmaticFlow/NBomber (README licence FAQ)
- [RG] https://github.com/danielpalme/ReportGenerator
- [DAFNY] https://dafny.org/latest/DafnyRef/DafnyRef

Security and supply chain:
- [CODEQL] https://codeql.github.com/docs/codeql-overview/supported-languages-and-frameworks/
- [SEMGREP] https://semgrep.dev/docs/supported-languages
- https://github.com/security-code-scan/security-code-scan
- [GITLEAKS] https://github.com/gitleaks/gitleaks
- [SECRET] https://docs.github.com/en/code-security/secret-scanning/introduction/about-secret-scanning
- [DEPECO] https://docs.github.com/en/code-security/dependabot/ecosystems-supported-by-dependabot/supported-ecosystems-and-repositories
- [DEPOPT] https://docs.github.com/en/code-security/dependabot/working-with-dependabot/dependabot-options-reference
- [ZAP] https://www.zaproxy.org/docs/docker/baseline-scan/
- [NUGETLIC] https://github.com/sensslen/nuget-license
- [PROMPTFOO] https://www.promptfoo.dev/docs/intro/

Unverified (said so inline): CodeQL and Semgrep on .NET 11 / C# 15; Coyote on net11.0; Dafny C# target flag; Code Contracts status citation; MAF 1.22 having the evaluation layer; Stryker with xUnit v3; MTP filter syntax vs the current `--filter` note; gitleaks `--staged` flag.
