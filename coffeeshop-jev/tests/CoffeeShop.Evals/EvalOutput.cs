using System.Text.Json;
using CounterService.Features.Orders.Workflow;

namespace CoffeeShop.Evals;

/// <summary>`evals/out/*.jsonl` - shared by every eval test that writes rows for
/// <see cref="Report"/> to read back.</summary>
public static class EvalOutput
{
    private static readonly JsonSerializerOptions Web = new(JsonSerializerDefaults.Web);

    public static void WriteJsonl<T>(string fileName, IEnumerable<T> rows, JsonSerializerOptions json)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "evals", "out");
        Directory.CreateDirectory(dir);
        File.WriteAllLines(Path.Combine(dir, fileName), rows.Select(r => JsonSerializer.Serialize(r, json)));
    }

    /// <summary>Which Provider and cut-offs produced the rows, so <see cref="Report"/> can say so.</summary>
    public static void WriteProvider(DecisionProfile profile)
    {
        var dir = Path.Combine(AppContext.BaseDirectory, "evals", "out");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, "provider.json"), JsonSerializer.Serialize(
            new ProviderInfo(profile.Name, profile.Model, profile.IntentConfidence, profile.OnMenu, profile.StationReview, profile.StationConfirm),
            Web));
    }
}

/// <summary>`evals/out/provider.json`.</summary>
public sealed record ProviderInfo(string Name, string Model, double IntentConfidence, double OnMenu, double StationReview, double StationConfirm);
