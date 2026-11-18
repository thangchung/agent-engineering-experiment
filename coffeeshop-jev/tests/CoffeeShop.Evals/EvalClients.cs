using System.ClientModel;
using CounterService.Features.Orders.Agents;
using DecisionModel.Client;
using Microsoft.Agents.AI;
using Microsoft.Extensions.AI;
using OpenAI;

namespace CoffeeShop.Evals;

/// <summary>Builds the same clients the app builds (research.md §10.4: "prompts are shared, not
/// copied" - applies equally to the clients that carry them), pointed at whatever `EvalConfig`
/// resolved, for the live eval tests (each starts with an `EvalConfig.Require*()` call).</summary>
public static class EvalClients
{
    /// <summary>Built from the resolved Provider profile (model, path, key header, wire format), the way the counter's Program.cs does.</summary>
    public static DecisionModelClient DecisionModel()
    {
        var profile = EvalConfig.Profile;
        return new(
            new HttpClient { BaseAddress = new Uri(profile.NormalizeBaseUrl(EvalConfig.DecisionModelUrl!).TrimEnd('/') + "/") },
            new DecisionModelOptions
            {
                Model = profile.Model,
                ApiKey = EvalConfig.DecisionModelApiKey,
                Path = profile.Path,
                ApiKeyHeader = profile.ApiKeyHeader,
                Wire = profile.Wire,
                ProviderName = profile.Name,
            });
    }

    public static IChatClient ChatClient()
    {
        var endpoint = new Uri(EvalConfig.OpenAiBaseUrl!);
        var openAiClient = new OpenAIClient(new ApiKeyCredential(EvalConfig.OpenAiApiKey!), new OpenAIClientOptions { Endpoint = endpoint });
        return openAiClient.GetChatClient(EvalConfig.OpenAiModel!).AsIChatClient();
    }

    public static AIAgent CounterAgent() => CounterAgentFactory.Create(ChatClient(), enableSensitiveData: true);

    public static AIAgent BaristaAgent() => BaristaAgentFactory.Create(ChatClient(), enableSensitiveData: true);
}
