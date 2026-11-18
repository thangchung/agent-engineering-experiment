using CounterService.Features.Orders.Workflow;
using Microsoft.Extensions.Configuration;

namespace CoffeeShop.Evals;

/// <summary>
/// Live-eval config: reads the same `Parameters` the AppHost uses (research.md T30+), plus its
/// user-secrets store (`UserSecretsId` below matches `src/AppHost/AppHost.csproj` exactly), so
/// these tests hit the endpoints `aspire run` is already configured for without a developer
/// re-typing them as env vars or a secret ever being pasted into a file. Env vars still win, for
/// CI (T40) where there is no user-secrets store on disk.
/// </summary>
public static class EvalConfig
{
    private const string AppHostUserSecretsId = "351623b9-4467-4592-82cf-46a33cd69d60";

    private static readonly IConfiguration Root = Build();

    /// <summary>The Provider the evals run against, resolved like the AppHost does (<c>decision-model-provider</c>, default
    /// typesafe), with its own cut-offs, path, header and wire format. Env vars override any parameter by name:
    /// <c>decision-model-foundry-openai-url</c> is <c>DECISION_MODEL_FOUNDRY_OPENAI_URL</c>.</summary>
    public static DecisionProfile Profile => Settings.Value.Profile;

    public static string? DecisionModelUrl => Settings.Value.Url;

    public static string? DecisionModelApiKey => Settings.Value.ApiKey;

    private static readonly Lazy<DecisionModelSettings> Settings = new(() => ResolveDecisionModel(LookupParameter));

    /// <summary>Same rule as the AppHost's <c>Pick</c>: <c>decision-model-{provider}-{suffix}</c> first, then the plain
    /// <c>decision-model-{suffix}</c>. Pure so it is tested offline (<see cref="SmokeTests"/>).</summary>
    internal static DecisionModelSettings ResolveDecisionModel(Func<string, string?> lookup)
    {
        var provider = (lookup("decision-model-provider") ?? "").Trim().ToLowerInvariant();
        provider = provider.Length == 0 ? "typesafe" : provider;
        string? Pick(string suffix) => lookup($"decision-model-{provider}-{suffix}") is { Length: > 0 } own ? own : lookup($"decision-model-{suffix}");

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DecisionModel:Provider"] = provider,
            ["DecisionModel:Model"] = Pick("model"),
        }).Build();

        return new DecisionModelSettings(DecisionProfile.FromConfiguration(config), Pick("url"), Pick("api-key"));
    }

    private static string? LookupParameter(string name) =>
        Environment.GetEnvironmentVariable(name.Replace('-', '_').ToUpperInvariant()) is { Length: > 0 } fromEnv ? fromEnv : Root[$"Parameters:{name}"] ?? Root[name];

    public static string? OpenAiBaseUrl => Get("OPENAI_BASE_URL", "openai-base-url");

    public static string? OpenAiApiKey => Get("OPENAI_API_KEY", "openai-api-key");

    public static string? OpenAiModel => Get("OPENAI_MODEL", "openai-model");

    /// <summary>Fails fast, by design (2026-09-24 decision): a live eval test run with no
    /// decision model configured is a setup mistake, not a normal offline run - throwing here, instead
    /// of skipping, tells the human exactly what to set instead of leaving a silent "Skipped"
    /// they might not notice.</summary>
    public static void RequireDecisionModel()
    {
        Require(
            DecisionModelUrl,
            $"The decision model is not configured for provider '{Profile.Name}' (url is null/empty). Set env var DECISION_MODEL_URL, or run:\n" +
            $"  cd src/AppHost && dotnet user-secrets set \"decision-model-{Profile.Name}-url\" \"http://<host>:<port>\"\n" +
            "See README.md.");

        // Program.cs signs in with Entra ID when there is no key; the evals do not.
        if (Profile.EntraWhenNoKey)
        {
            Require(DecisionModelApiKey, $"Provider '{Profile.Name}' needs an API key for the evals (Entra sign-in is not supported here): set decision-model-{Profile.Name}-api-key.");
        }
    }

    /// <summary>Same fail-fast policy as <see cref="RequireDecisionModel"/>, for the OpenAI-compatible
    /// chat endpoint the 3 agents and the DecisionModelJudge escalation tier use.</summary>
    public static void RequireOpenAi()
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(OpenAiBaseUrl))
        {
            missing.Add("openai-base-url / OPENAI_BASE_URL");
        }

        if (string.IsNullOrWhiteSpace(OpenAiApiKey))
        {
            missing.Add("openai-api-key / OPENAI_API_KEY");
        }

        if (string.IsNullOrWhiteSpace(OpenAiModel))
        {
            missing.Add("openai-model / OPENAI_MODEL");
        }

        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"OpenAI chat endpoint is not configured. Missing: {string.Join(", ", missing)}. Set the env vars, or run:\n" +
                "  cd src/AppHost && dotnet user-secrets set \"openai-base-url\" \"...\"\n" +
                "  cd src/AppHost && dotnet user-secrets set \"openai-api-key\" \"...\"\n" +
                "  cd src/AppHost && dotnet user-secrets set \"openai-model\" \"...\"\n" +
                "See README.md.");
        }
    }

    /// <summary>The fail-fast primitive both Require* methods use - pure and testable on its
    /// own (<see cref="SmokeTests"/>), unlike testing RequireDecisionModel/RequireOpenAi directly,
    /// which would depend on whatever happens to be configured on the machine running the test.</summary>
    public static void Require(string? value, string errorMessage)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw new InvalidOperationException(errorMessage);
        }
    }

    // AppHost reads "Parameters:{name}" (appsettings), `dotnet user-secrets set "{name}"` writes the bare name: accept both.
    private static string? Get(string envVar, string name) =>
        Environment.GetEnvironmentVariable(envVar) is { Length: > 0 } fromEnv ? fromEnv : Root[$"Parameters:{name}"] ?? Root[name];

    private static IConfiguration Build()
    {
        var builder = new ConfigurationBuilder();
        if (FindAppHostDirectory() is { } appHostDir)
        {
            builder.SetBasePath(appHostDir)
                .AddJsonFile("appsettings.json", optional: true)
                .AddJsonFile("appsettings.Development.json", optional: true);
        }

        return builder.AddUserSecrets(AppHostUserSecretsId).Build();
    }

    private static string? FindAppHostDirectory()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "CoffeeShop.slnx")))
        {
            dir = dir.Parent;
        }

        return dir is null ? null : Path.Combine(dir.FullName, "src", "AppHost");
    }
}

/// <summary>The Provider resolved for the evals: its profile plus the URL and key the AppHost would pass to the counter.</summary>
internal sealed record DecisionModelSettings(DecisionProfile Profile, string? Url, string? ApiKey);
