using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using CoffeeShop.Tests.Fakes;
using CounterService.Domain;
using CounterService.Features.Orders.Workflow;
using DecisionModel.Client;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Extensions.Configuration;

namespace CoffeeShop.Tests;

/// <summary>The foundry-openai Provider: Azure OpenAI Decisions wire (docs/adr/0008-one-client-two-wire-formats.md), offline.</summary>
public class FoundryOpenAIProviderTests
{
    private static readonly IReadOnlyList<MenuItem> Menu =
    [
        new("LATTE", "Latte", 4.50m, Station.Barista),
        new("MUFFIN", "Muffin", 3.00m, Station.Kitchen),
    ];

    [Fact]
    public async Task AskAsync_DecisionsWire_SendsArrayOfNamedQuestions_WithInputAndApiKeyHeader()
    {
        HttpRequestMessage? captured = null;
        JsonObject? body = null;
        var client = NewClient(async request =>
        {
            captured = request;
            body = JsonNode.Parse(await request.Content!.ReadAsStringAsync())!.AsObject();
            return Json("""{"model":"gpt-6-luna","answers":[]}""");
        }, apiKey: "k");

        await client.AskAsync(new { latest_message = "a latte" }, new Dictionary<string, DecisionModelQuestion>
        {
            ["intent"] = DecisionModelQuestion.Choice("What?", new Dictionary<string, string?> { ["place_order"] = "Orders", ["other"] = null }),
            ["level"] = DecisionModelQuestion.Score("How much?", ["Low", "High"]),
            ["on_menu"] = DecisionModelQuestion.Noul("On menu?", new Dictionary<string, string> { ["true"] = "all listed", ["false"] = "any missing" }),
        });

        Assert.Equal("https://res.services.ai.azure.com/openai/v1/decisions", captured!.RequestUri!.ToString());
        Assert.Equal("k", captured.Headers.GetValues("api-key").Single());
        Assert.Equal("gpt-6-luna", (string?)body!["model"]);
        Assert.Equal("""{"latest_message":"a latte"}""", (string?)body["input"]);

        var q = body["questions"]!.AsArray().Select(n => n!.AsObject()).ToArray();
        Assert.Equal(["intent", "level", "on_menu"], q.Select(x => (string?)x["name"]));
        Assert.Equal(["choice", "score", "predicate"], q.Select(x => (string?)x["type"]));
        Assert.Equal("place_order", (string?)q[0]["choices"]![0]!["value"]);
        Assert.Equal("Orders", (string?)q[0]["choices"]![0]!["description"]);
        Assert.False(q[0]["choices"]![1]!.AsObject().ContainsKey("description"));
        Assert.Equal(["Low", "High"], q[1]["levels"]!.AsArray().Select(l => (string?)l!["label"]));
        Assert.Equal("On menu? True: all listed. False: any missing.", (string?)q[2]["instructions"]);
    }

    [Fact]
    public async Task AskAsync_DecisionsWire_StringState_IsSentAsPlainInput()
    {
        JsonObject? body = null;
        var client = NewClient(async r => { body = JsonNode.Parse(await r.Content!.ReadAsStringAsync())!.AsObject(); return Json("""{"model":"m","answers":[]}"""); });

        await client.AskAsync("two lattes", new Dictionary<string, DecisionModelQuestion> { ["q"] = DecisionModelQuestion.Noul("Order?") });

        Assert.Equal("two lattes", (string?)body!["input"]);
    }

    [Fact]
    public async Task AskAsync_DecisionsWire_MapsAllFourAnswerTypesByName()
    {
        var client = NewClient(_ => Task.FromResult(Json("""
            {"model":"gpt-6-luna-2026-09-22","answers":[
              {"type":"choice","name":"intent","choice":"place_order","probabilities":[{"value":"place_order","probability":0.9},{"value":"other","probability":0.1}],"confidence":0.8},
              {"type":"score","name":"level","score":1.1,"probabilities":[{"value":0,"label":"Low","probability":0.3},{"value":1,"label":"High","probability":0.7}],"confidence":0.55},
              {"type":"predicate","name":"on_menu","probability":0.95},
              {"type":"refusal","name":"station_0"}
            ],"usage":{"input_tokens":162,"output_tokens":0}}
            """)));

        var r = await client.AskAsync("x", new Dictionary<string, DecisionModelQuestion> { ["q"] = DecisionModelQuestion.Noul("?") });

        Assert.Equal("gpt-6-luna-2026-09-22", r.Model);
        Assert.Equal(162, r.Usage!.InputTokens);
        Assert.Equal(("choice", "place_order", 0.8, 0.9), (r.Answers["intent"].Type, r.Answers["intent"].Choice, r.Answers["intent"].Confidence, r.Answers["intent"].Probabilities!["place_order"]));
        Assert.Equal((1.1, "High", 0.7), (r.Answers["level"].Score!.Value, r.Answers["level"].Legend!["1"], r.Answers["level"].Probabilities!["1"]));
        Assert.Equal(("noul", 0.95), (r.Answers["on_menu"].Type, r.Answers["on_menu"].Noul!.Value));
        Assert.Equal("refusal", r.Answers["station_0"].Type);
        Assert.Null(r.Answers["station_0"].Choice);
    }

    [Fact]
    public async Task Gate_IntentRefused_IsUnclear_NeverAccepted()
    {
        var client = NewClient(_ => Task.FromResult(Json("""
            {"model":"m","answers":[{"type":"refusal","name":"intent"},{"type":"predicate","name":"on_menu","probability":0.99}]}
            """)));
        var gate = new GateExecutor(client, Menu, profile: DecisionProfile.FoundryOpenAI);
        var sink = new SinkExecutor();
        var workflow = new WorkflowBuilder(gate).AddEdge(gate, sink).WithOutputFrom(sink).Build();

        var run = await InProcessExecution.RunAsync(workflow, "two lattes and something for my kid");

        Assert.IsType<Unclear>(run.NewEvents.ToList().OfType<WorkflowOutputEvent>().Single().Data);
    }

    [Fact]
    public async Task Split_StationRefused_GoesToKitchenWithReview()
    {
        var client = NewClient(_ => Task.FromResult(Json("""
            {"model":"m","answers":[{"type":"choice","name":"station_0","choice":"barista","probabilities":[],"confidence":0.95},{"type":"refusal","name":"station_1"}]}
            """)));
        var lines = new OrderDraft([new OrderLine { Name = "LATTE", Qty = 1, Price = 4.5m }, new OrderLine { Name = "MUFFIN", Qty = 1, Price = 3m }]);

        var split = await new SplitExecutor(client, DecisionProfile.FoundryOpenAI).HandleAsync(lines, new NoopWorkflowContext());

        Assert.Equal((Station.Barista, Flag.None), (split.Lines[0].Station, split.Lines[0].Flag));
        Assert.Equal((Station.Kitchen, Flag.Review), (split.Lines[1].Station, split.Lines[1].Flag));
    }

    [Fact]
    public async Task GateQuestions_OnMenu_NamesMenuFirst_AndIgnoresQuantitiesAndPlurals_InBothGateModes()
    {
        var sent = new List<string>();
        var client = NewClient(async r =>
        {
            var q = JsonNode.Parse(await r.Content!.ReadAsStringAsync())!["questions"]!.AsArray().Single(x => (string?)x!["name"] == "on_menu")!;
            sent.Add((string)q["instructions"]!);
            return Json("""{"model":"m","answers":[]}""");
        });

        await client.AskAsync("x", GateQuestions.Build([], "2 lattes", Menu));
        await client.AskAsync("x", GateQuestions.BuildNoul(Menu));

        Assert.All(sent, s => Assert.Equal("The menu is: Latte, Muffin. Is every food or drink item the customer asks for on this menu (ignoring quantities and plural forms)?", s));
    }

    [Fact]
    public void FromConfiguration_FoundryOpenAI_ResolvesDecisionsWireAndScope()
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DecisionModel:Provider"] = "foundry-openai",
            ["DecisionModel:Model"] = "my-luna",
        }).Build();

        var p = DecisionProfile.FromConfiguration(config);

        Assert.Equal(("foundry-openai", "my-luna", "openai/v1/decisions", "api-key"), (p.Name, p.Model, p.Path, p.ApiKeyHeader));
        Assert.Equal((0.45, 0.45, 0.6, 0.85), (p.IntentConfidence, p.OnMenu, p.StationReview, p.StationConfirm));
        Assert.Equal(DecisionModelWire.OpenAIDecisions, p.Wire);
        Assert.Equal("https://ai.azure.com/.default", p.EntraScope);
        Assert.True(p.EntraWhenNoKey);
        Assert.Equal("https://cognitiveservices.azure.com/.default", DecisionProfile.Microsoft.EntraScope);
        Assert.Equal(DecisionModelWire.SystemOne, DecisionProfile.Microsoft.Wire);
    }

    // gpt-6-luna confidences measured 2026-11-17 with the app's compact JSON input (assets/weak-cases-compact-2026-11-17.md), through Decide.
    [Theory]
    [InlineData("ask_menu", 0.35, 0.00, "MenuRequested")]      // G15 "what do you have?"
    [InlineData("order_history", 0.96, 0.40, "HistoryRequested")] // "show my past orders"
    [InlineData("off_topic", 0.85, 0.00, "Rejected")]          // G17 weather
    [InlineData("off_topic", 0.49, 0.10, "Rejected")]          // G18 poem (best case; 0.25-0.54)
    [InlineData("off_topic", 0.37, 0.00, "Unclear")]           // G16 "hmm"
    [InlineData("other", 0.47, 0.05, "Rejected")]              // G16 "no" (0.39-0.62)
    [InlineData("place_order", 0.30, 0.01, "Unclear")]         // G14 "something sweet"
    [InlineData("place_order", 0.91, 0.57, "Accepted")]        // G10 "50 espressos"
    [InlineData("place_order", 0.98, 0.19, "Unclear")]         // mixed or off-menu order, worst measured on-menu score
    public void Decide_FoundryOpenAI_MeasuredAppValues_GiveTheGoldenOutcome(string intent, double confidence, double onMenu, string expected) =>
        Assert.Equal(expected, IntentPolicy.Decide(intent, confidence, onMenu, asks: 0, DecisionProfile.FoundryOpenAI).GetType().Name);

    [Theory]
    [InlineData("https://coffeeshop-project-resource.services.ai.azure.com/openai/v1/responses")]
    [InlineData("https://coffeeshop-project-resource.services.ai.azure.com/openai/v1")]
    [InlineData("https://coffeeshop-project-resource.services.ai.azure.com/api/projects/coffeeshop")]
    [InlineData("https://coffeeshop-project-resource.services.ai.azure.com/")]
    public void NormalizeBaseUrl_FoundryOpenAI_AnyFoundryUrl_BecomesSchemeAndHost(string url) =>
        Assert.Equal("https://coffeeshop-project-resource.services.ai.azure.com", DecisionProfile.FoundryOpenAI.NormalizeBaseUrl(url));

    private static DecisionModelClient NewClient(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond, string? apiKey = null) =>
        new(new HttpClient(new StubHandler(respond)) { BaseAddress = new Uri("https://res.services.ai.azure.com/") }, new DecisionModelOptions
        {
            Model = "gpt-6-luna",
            Path = DecisionProfile.FoundryOpenAI.Path,
            ApiKeyHeader = DecisionProfile.FoundryOpenAI.ApiKeyHeader,
            ApiKey = apiKey,
            Wire = DecisionModelWire.OpenAIDecisions,
        });

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };

    private sealed class StubHandler(Func<HttpRequestMessage, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => respond(request);
    }
}
