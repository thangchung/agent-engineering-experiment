# Spec: Hosting and configuration (Aspire AppHost)

Slice: `src/AppHost/AppHost.cs`, `src/ServiceDefaults/`. Run it with `aspire run`, or press F5 in VS Code using `.vscode/launch.json` (type `aspire`), which attaches the debugger to every service.

## Resources

| Resource | Kind | References / waits | Env given |
|---|---|---|---|
| `decision-model` | external service, HTTP health check `/health` | – | – |
| `catalog` | ProductCatalogService | – | – |
| `counter` | CounterService | references and **waits for** catalog; references decision-model **without** waiting | `DecisionModel__{BaseUrl, ApiKey, Provider, Model}`, `OPENAI_{BASE_URL, API_KEY, MODEL}` |
| `web` | WebApp | references and waits for counter; external endpoints | – |

## Parameters (`Parameters:*`, user secrets or appsettings)

- `decision-model-provider`: defaults to `typesafe`.
- `decision-model-{provider}-{url|model|api-key}`, falling back to `decision-model-{url|model|api-key}`.
- `openai-base-url`, `openai-api-key` (secret), `openai-model`.
  - An empty model defaults to `gpt-5.4-mini`.
  - An empty URL or key fails on the first LLM call, not at startup (`AiSetup.cs`).

## Rules

- **Never copy secret values into docs or commits.** `appsettings.Development.json` is untracked (PRD OQ4).
- `foundry-openai`: AppHost cuts the URL to scheme + host, so it accepts any Foundry URL, e.g. `…/openai/v1/responses`. Example user secrets:
  ```
  dotnet user-secrets --project src/AppHost set "Parameters:decision-model-provider" "foundry-openai"
  dotnet user-secrets --project src/AppHost set "Parameters:decision-model-foundry-openai-url" "https://<resource>.services.ai.azure.com/openai/v1"
  dotnet user-secrets --project src/AppHost set "Parameters:decision-model-foundry-openai-model" "<gpt-6-luna deployment name>"
  dotnet user-secrets --project src/AppHost set "Parameters:decision-model-foundry-openai-api-key" "<key>"   # omit to use Entra (az login)
  ```
- The `decision-model` external service health check (`/health`) shows unhealthy for the Foundry providers, which have no `/health`. That is cosmetic: `counter` doesn't wait for it.
- Every project targets net11.0 from `Directory.Build.props`. `TreatWarningsAsErrors` is on, so NuGet audit warnings (NU1903) break the build.
- ServiceDefaults: OTel (AspNetCore, HttpClient, runtime) exported over OTLP, service discovery, standard resilience, and `/health` + `/alive` in Development.

## Acceptance criteria

`ServiceDefaultsTests` and `AgentSetupTests` pass. `aspire run` starts all 4 resources, and the dashboard shows traces for one order.
