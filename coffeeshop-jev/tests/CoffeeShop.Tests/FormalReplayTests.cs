using CoffeeShop.Tests.Fakes;
using CounterService.Domain;
using CounterService.Features.Orders.Agents;
using CounterService.Features.Orders.Workflow;
using DecisionModel.Client;
using Microsoft.Agents.AI.Workflows;

namespace CoffeeShop.Tests;

/// <summary>
/// Replays of counterexamples that TLC found in formal/ (see the verify-* skills in .agents/skills).
/// Each test pins the fixed behaviour of a finding; it fails if the finding comes back.
/// </summary>
public class FormalReplayTests
{
    private static readonly IReadOnlyList<MenuItem> Menu = [new("LATTE", "Latte", 4.50m, Station.Barista)];

    /// <summary>formal/ask-loop/sse.cfg: the Gate accepts, Extract finds no lines, Clarify asks - that ask must count toward MaxAsks.</summary>
    [Fact]
    public async Task Sse_ExtractFailureLoop_IsCappedByMaxAsks()
    {
        var handler = new ScriptedDecisionModelHandler(Enumerable.Repeat(("place_order", 0.9, 0.95), 8));
        var decisionModel = new DecisionModelClient(new HttpClient(handler) { BaseAddress = new Uri("http://openjev.local/") }, new DecisionModelOptions());
        var counter = new FakeChatClient((messages, _) =>
            (messages[^1].Text ?? "").Contains("Extract the final order", StringComparison.Ordinal) ? """{"lines":[]}""" : "Could you say that again?");
        var barista = BaristaAgentFactory.Create(FakeChatClient.Returning("""{"items":[]}"""), enableSensitiveData: false);
        var kitchen = KitchenAgentFactory.Create(FakeChatClient.Returning("""{"items":[]}"""), enableSensitiveData: false);

        var workflow = OrderWorkflow.Build(decisionModel, Menu, CounterAgentFactory.Create(counter, enableSensitiveData: false), barista, kitchen);
        var run = await InProcessExecution.RunAsync(workflow, "uhh");

        var asks = 0;
        while (asks < 6 && await run.GetStatusAsync() == RunStatus.PendingRequests)
        {
            var request = run.NewEvents.ToList().OfType<RequestInfoEvent>().Single().Request;
            asks++;
            await run.ResumeAsync([request.CreateResponse($"answer {asks}")]);
        }

        Assert.Equal(IntentPolicy.MaxAsks, asks);
        var output = run.NewEvents.ToList().OfType<WorkflowOutputEvent>().Select(e => e.Data).OfType<OrderResult>().Single();
        Assert.Equal(RejectReason.AskCap, output.Reason);
    }
}
