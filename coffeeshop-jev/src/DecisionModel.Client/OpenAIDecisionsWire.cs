using System.Text.Json;
using System.Text.Json.Nodes;

namespace DecisionModel.Client;

/// <summary>Which request/response format the Provider speaks (docs/adr/0008-one-client-two-wire-formats.md).</summary>
public enum DecisionModelWire
{
    /// <summary>Jev-compatible <c>systemone</c>: <c>{model, state, questions:{id: q}}</c>, answers keyed by id.</summary>
    SystemOne,

    /// <summary>Azure OpenAI Decisions API (<c>/openai/v1/decisions</c>): <c>{model, input, questions:[{name, ...}]}</c>,
    /// answers as an array matched by <c>name</c>.</summary>
    OpenAIDecisions,
}

/// <summary>
/// Translates the systemone body the client always builds into the Azure OpenAI Decisions format, and the
/// Decisions response back into <see cref="DecisionModelResponse"/>, so callers never see the difference.
/// Schema: learn.microsoft.com/azure/foundry/openai/how-to/decisions (docs/research/openai_decisionmodel_research.md §B1).
/// </summary>
internal static class OpenAIDecisionsWire
{
    public static JsonObject ToRequest(JsonObject systemOne)
    {
        // input is a string or messages; our state is any JSON, so non-strings go as their JSON text.
        var state = systemOne["state"];
        var input = state is JsonValue v && v.TryGetValue<string>(out var s) ? s : state?.ToJsonString() ?? "";

        var questions = new JsonArray();
        foreach (var (name, node) in (JsonObject)systemOne["questions"]!)
        {
            questions.Add(ToQuestion(name, (JsonObject)node!));
        }

        return new JsonObject
        {
            ["model"] = systemOne["model"]?.DeepClone(),
            ["input"] = input,
            ["questions"] = questions,
        };
    }

    private static JsonObject ToQuestion(string name, JsonObject q)
    {
        var type = (string)q["type"]!;
        var instructions = (string)q["instructions"]!;
        var criteria = q["criteria"];

        switch (type)
        {
            case "choice":
                var choices = new JsonArray();
                foreach (var (value, description) in (JsonObject)criteria!)
                {
                    var choice = new JsonObject { ["value"] = value };
                    if (description is not null)
                    {
                        choice["description"] = description.DeepClone();
                    }

                    choices.Add(choice);
                }

                return new JsonObject { ["type"] = "choice", ["name"] = name, ["instructions"] = instructions, ["choices"] = choices };

            case "score":
                var levels = new JsonArray(((JsonArray)criteria!).Select(l => (JsonNode?)new JsonObject { ["label"] = l?.DeepClone() }).ToArray());
                return new JsonObject { ["type"] = "score", ["name"] = name, ["instructions"] = instructions, ["levels"] = levels };

            default: // "noul" -> "predicate". It has no true/false description field, so those go into the instructions.
                if (criteria is JsonObject tf)
                {
                    instructions += string.Concat(tf.Select(kv => $" {Capitalize(kv.Key)}: {kv.Value}."));
                }

                return new JsonObject { ["type"] = "predicate", ["name"] = name, ["instructions"] = instructions };
        }
    }

    public static DecisionModelResponse FromResponse(string text)
    {
        var root = JsonNode.Parse(text) as JsonObject ?? throw new JsonException("Decisions response is not a JSON object.");
        var answers = new Dictionary<string, DecisionModelAnswer>();

        foreach (var node in root["answers"] as JsonArray ?? [])
        {
            var a = (JsonObject)node!;
            var name = a["name"]?.ToString();
            if (name is null)
            {
                continue; // a refusal for an unnamed question; we always send names.
            }

            answers[name] = (string?)a["type"] switch
            {
                "predicate" => new DecisionModelAnswer { Type = "noul", Noul = (double?)a["probability"] },
                "choice" => new DecisionModelAnswer
                {
                    Type = "choice",
                    Choice = a["choice"]?.ToString(),
                    Probabilities = ToDictionary(a["probabilities"], p => p["value"]!.ToString()),
                    Confidence = (double?)a["confidence"],
                },
                "score" => new DecisionModelAnswer
                {
                    Type = "score",
                    Score = (double?)a["score"],
                    Probabilities = ToDictionary(a["probabilities"], p => p["value"]!.ToString()),
                    Legend = (a["probabilities"] as JsonArray)?.ToDictionary(p => p!["value"]!.ToString(), p => p!["label"]?.ToString() ?? ""),
                    Confidence = (double?)a["confidence"],
                },
                // "refusal" (glossary: Refusal) or anything new: no answer fields. Callers treat it as unsure.
                var other => new DecisionModelAnswer { Type = other ?? "refusal" },
            };
        }

        var usage = root["usage"];
        return new DecisionModelResponse
        {
            Model = root["model"]?.ToString() ?? "",
            Answers = answers,
            Usage = usage is null ? null : new DecisionModelUsage
            {
                InputTokens = (int?)usage["input_tokens"] ?? 0,
                OutputTokens = (int?)usage["output_tokens"] ?? 0,
            },
        };
    }

    private static Dictionary<string, double>? ToDictionary(JsonNode? probabilities, Func<JsonNode, string> key) =>
        (probabilities as JsonArray)?.ToDictionary(p => key(p!), p => (double)p!["probability"]!);

    private static string Capitalize(string s) => s.Length == 0 ? s : char.ToUpperInvariant(s[0]) + s[1..];
}
