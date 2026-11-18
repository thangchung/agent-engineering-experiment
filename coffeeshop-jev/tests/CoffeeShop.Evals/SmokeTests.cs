namespace CoffeeShop.Evals;

public class SmokeTests
{
    [Fact]
    public void Solution_Scaffold_Builds()
    {
        Assert.True(true);
    }

    [Fact]
    public void Require_ThrowsWithTheGivenMessage_WhenValueMissing()
    {
        // 2026-09-24: fail-fast, not skip - a human running the live evals with nothing
        // configured gets a clear reason and a fix, not a silent "Skipped" they might miss.
        // RequireDecisionModel/RequireOpenAi build on this; tested here directly (not through them)
        // since those two depend on whatever happens to be configured on this machine.
        var ex = Assert.Throws<InvalidOperationException>(() => EvalConfig.Require(null, "set it up"));
        Assert.Equal("set it up", ex.Message);
        EvalConfig.Require("configured", "unreachable"); // does not throw
    }

    [Fact]
    public void ResolveDecisionModel_NothingSet_IsTypesafeWithPlainSettings()
    {
        var s = EvalConfig.ResolveDecisionModel(name => new Dictionary<string, string?>
        {
            ["decision-model-url"] = "http://jev.local",
            ["decision-model-api-key"] = "plain-key",
        }.GetValueOrDefault(name));

        Assert.Equal("typesafe", s.Profile.Name);
        Assert.Equal(("http://jev.local", "plain-key"), (s.Url, s.ApiKey));
    }

    [Fact]
    public void ResolveDecisionModel_FoundryOpenAI_UsesItsOwnSettings_ProfileWireAndModel()
    {
        var s = EvalConfig.ResolveDecisionModel(name => new Dictionary<string, string?>
        {
            ["decision-model-provider"] = " Foundry-OpenAI ",
            ["decision-model-url"] = "http://other.local",
            ["decision-model-foundry-openai-url"] = "https://res.services.ai.azure.com/openai/v1/responses",
            ["decision-model-foundry-openai-model"] = "my-luna",
            ["decision-model-foundry-openai-api-key"] = "k",
        }.GetValueOrDefault(name));

        Assert.Equal(("foundry-openai", "my-luna", "openai/v1/decisions"), (s.Profile.Name, s.Profile.Model, s.Profile.Path));
        Assert.Equal(DecisionModel.Client.DecisionModelWire.OpenAIDecisions, s.Profile.Wire);
        Assert.Equal(("https://res.services.ai.azure.com/openai/v1/responses", "k"), (s.Url, s.ApiKey));
        Assert.Equal("https://res.services.ai.azure.com", s.Profile.NormalizeBaseUrl(s.Url!));
    }
}
