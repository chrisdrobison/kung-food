using System.Collections.Concurrent;
using KungFood.StandIns;

namespace KungFood.Integration.Tests;

// A model the API talks to over the chat completions wire shape, on a loopback port in this process. It never reaches a provider.
// A test says what to answer for a schema when the user text holds some words; any other request gets the answer that says
// "nothing found", so a test that does not script it sees the model fall through.
public sealed class StandInModel : IAsyncDisposable
{
    private const string NothingForPage = """{"title":null,"ingredients":[],"steps":[]}""";
    private const string NothingForLines = """{"lines":[]}""";

    private readonly ConcurrentQueue<(string Schema, string Contains, string Answer)> _rules = [];
    private StandInChatCompletions _server = null!;

    public Uri BaseAddress => new(_server.Address, "/v1");

    public IEnumerable<RecordedChatRequest> Requests => _server.Requests;

    public static async Task<StandInModel> StartAsync()
    {
        var model = new StandInModel();
        model._server = await StandInChatCompletions.StartAsync(model.Reply);
        return model;
    }

    public void Answer(string schema, string whenTextHolds, string answerJson) =>
        _rules.Enqueue((schema, whenTextHolds, answerJson));

    private string Reply(RecordedChatRequest request)
    {
        var schema = request.SchemaName;
        var text = request.UserText;
        foreach (var rule in _rules.Reverse())
            if (rule.Schema == schema && text.Contains(rule.Contains, StringComparison.Ordinal))
                return rule.Answer;
        return schema == "IngredientLinesAnswer" ? NothingForLines : NothingForPage;
    }

    public ValueTask DisposeAsync() => _server.DisposeAsync();
}
